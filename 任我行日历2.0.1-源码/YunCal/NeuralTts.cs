using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class NeuralTts
{
	private const string Ver = "piper-2023.11.14-2-huayan-medium-fp16w-vc";

	private static readonly object _lock = new object();

	private const string LiteVer = "piper-2023.11.14-2-huayan-medium-dl";

	private const string PiperSha = "f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea";

	private const string ModelSha = "9929917bf8cabb26fd528ea44d3a6699c11e87317a14765312420be230be0f3d";

	private const string PiperPath = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip";

	private static readonly string[] PiperUrls = new string[3] { "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip", "https://ghfast.top/https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip", "https://gh-proxy.com/https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip" };

	private const string ModelPath = "rhasspy/piper-voices/resolve/v1.0.0/zh/zh_CN/huayan/medium/zh_CN-huayan-medium.onnx";

	private static readonly string[] ModelUrls = new string[2] { "https://hf-mirror.com/rhasspy/piper-voices/resolve/v1.0.0/zh/zh_CN/huayan/medium/zh_CN-huayan-medium.onnx", "https://huggingface.co/rhasspy/piper-voices/resolve/v1.0.0/zh/zh_CN/huayan/medium/zh_CN-huayan-medium.onnx" };

	private static Task<bool> _download;

	private static readonly object _dlLock = new object();

	private static string Dir => Path.Combine(Paths.Dir, "tts");

	public static bool Installed
	{
		get
		{
			string path = Path.Combine(Dir, "piper.exe");
			string path2 = Path.Combine(Dir, "model.onnx");
			string path3 = Path.Combine(Dir, "version.txt");
			try
			{
				return File.Exists(path) && File.Exists(path2) && File.Exists(path3) && File.ReadAllText(path3) == "piper-2023.11.14-2-huayan-medium-dl";
			}
			catch
			{
				return false;
			}
		}
	}

	public static bool Supported
	{
		get
		{
			if (Environment.Is64BitOperatingSystem)
			{
				return Native.OsVersion >= new Version(6, 2);
			}
			return false;
		}
	}

	private static bool Ensure()
	{
		if (Installed)
		{
			return true;
		}
		Task<bool> download;
		lock (_dlLock)
		{
			if (_download == null || (_download.IsCompleted && !_download.Result))
			{
				Notify("\ud83d\udd0a 正在下载离线语音", "第一次使用离线女声，正在下载语音模型（约 85 MB）。下载期间先用系统语音播报。");
				_download = Task.Run((Func<bool>)Download);
			}
			download = _download;
		}
		if (download.Wait(TimeSpan.FromSeconds(90.0)))
		{
			return download.Result;
		}
		return false;
	}

	private static void Notify(string head, string text)
	{
		Program.Ui?.Post((object? _) =>
		{
			try
			{
				new ReminderToast(head, text, null, Color.Empty).Show();
			}
			catch
			{
			}
		}, null);
	}

	private static bool Download()
	{
		string text = Dir + ".part";
		try
		{
			using HttpClient http = DownloadClient();
			if (Directory.Exists(text))
			{
				Directory.Delete(text, recursive: true);
			}
			Directory.CreateDirectory(text);
			string text2 = Path.Combine(text, "piper.zip");
			if (!Fetch(http, PiperUrls, text2, "f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea"))
			{
				throw new Exception("语音引擎下载失败（GitHub 及镜像都连不上）");
			}
			using (ZipArchive zipArchive = ZipFile.OpenRead(text2))
			{
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					if (entry.FullName.StartsWith("piper/") && !entry.FullName.EndsWith("/") && !entry.FullName.Contains("pkgconfig") && !(entry.Name == "libtashkeel_model.ort"))
					{
						string text3 = Path.Combine(text, entry.FullName.Substring(6).Replace('/', '\\'));
						Directory.CreateDirectory(Path.GetDirectoryName(text3));
						entry.ExtractToFile(text3, overwrite: true);
					}
				}
			}
			File.Delete(text2);
			if (!Fetch(http, ModelUrls, Path.Combine(text, "model.onnx"), "9929917bf8cabb26fd528ea44d3a6699c11e87317a14765312420be230be0f3d"))
			{
				throw new Exception("语音模型下载失败（HuggingFace 及镜像都连不上）");
			}
			Assembly assembly = typeof(NeuralTts).Assembly;
			string[] array = new string[4] { "model.onnx.json", "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" };
			foreach (string text4 in array)
			{
				using Stream stream = assembly.GetManifestResourceStream("tts." + text4);
				if (stream == null)
				{
					throw new Exception("程序缺少内置文件 " + text4);
				}
				using FileStream destination = File.Create(Path.Combine(text, text4));
				stream.CopyTo(destination);
			}
			File.WriteAllText(Path.Combine(text, "version.txt"), "piper-2023.11.14-2-huayan-medium-dl");
			if (Directory.Exists(Dir))
			{
				Directory.Delete(Dir, recursive: true);
			}
			Directory.Move(text, Dir);
			Notify("\ud83d\udd0a 离线语音已就绪", "离线女声下载完成，之后播报不再需要下载。");
			return true;
		}
		catch (Exception ex)
		{
			Program.Log(ex);
			try
			{
				if (Directory.Exists(text))
				{
					Directory.Delete(text, recursive: true);
				}
			}
			catch
			{
			}
			Notify("\ud83d\udd0a 离线语音下载失败", ex.Message + "。这次用系统语音播报，下次播报时会再试。");
			return false;
		}
	}

	private static HttpClient DownloadClient()
	{
#if NET48
		HttpClient httpClient = new HttpClient(Net.MakeSocket(false));
#else
		HttpClient httpClient = new HttpClient(new SocketsHttpHandler
		{
			ConnectTimeout = TimeSpan.FromSeconds(15.0),
			AutomaticDecompression = DecompressionMethods.None,
			ConnectCallback = Net.ConnectAsync,
			SslOptions = 
			{
				CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
				RemoteCertificateValidationCallback = (object _, X509Certificate? cert, X509Chain? chain, SslPolicyErrors err) => Paths.CertOk(err, chain, cert)
			}
		});
#endif
		httpClient.Timeout = Timeout.InfiniteTimeSpan;
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("YunCal/1.0");
		return httpClient;
	}

	private static bool Fetch(HttpClient http, string[] urls, string file, string sha)
	{
		foreach (string text in urls)
		{
			try
			{
				using CancellationTokenSource cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromMinutes(20.0));
				using HttpResponseMessage httpResponseMessage = http.GetAsync(text, HttpCompletionOption.ResponseHeadersRead, cancellationTokenSource.Token).GetAwaiter().GetResult();
				httpResponseMessage.EnsureSuccessStatusCode();
				using Stream stream = httpResponseMessage.Content.ReadAsStream(cancellationTokenSource.Token);
				using SHA256 sHA = SHA256.Create();
				using (FileStream fileStream = File.Create(file))
				{
					byte[] array = new byte[65536];
					while (true)
					{
						Task<int> task = stream.ReadAsync(array, 0, array.Length, cancellationTokenSource.Token);
						if (!task.Wait(TimeSpan.FromSeconds(30.0)))
						{
							cancellationTokenSource.Cancel();
							throw new TimeoutException("下载卡住");
						}
						int result = task.Result;
						if (result <= 0)
						{
							break;
						}
						fileStream.Write(array, 0, result);
						sHA.TransformBlock(array, 0, result, null, 0);
					}
					sHA.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
				}
				if (Convert.ToHexString(sHA.Hash).Equals(sha, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				Program.Log(new Exception("下载的文件校验不一致：" + text));
			}
			catch (Exception ex)
			{
				Program.Log(new Exception("下载失败 " + text + "：" + ex.Message));
			}
		}
		try
		{
			File.Delete(file);
		}
		catch
		{
		}
		return false;
	}

	public static byte[] Synthesize(string text)
	{
		if (!Supported)
		{
			return null;
		}
		lock (_lock)
		{
			if (!Ensure())
			{
				return null;
			}
			string text2 = Path.Combine(Path.GetTempPath(), "yuncal_tts_" + Guid.NewGuid().ToString("N") + ".wav");
			using Process process = Process.Start(new ProcessStartInfo(Path.Combine(Dir, "piper.exe"), $"--model \"{Path.Combine(Dir, "model.onnx")}\" --output_file \"{text2}\" --sentence_silence 0.25 --length_scale 1.02")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				WorkingDirectory = Dir,
				RedirectStandardInput = true,
				RedirectStandardError = true,
				RedirectStandardOutput = true,
#if !NET48
				StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
#endif
			});
			try
			{
				process.PriorityClass = ProcessPriorityClass.BelowNormal;
			}
			catch
			{
			}
			Task<string> task = process.StandardError.ReadToEndAsync();
			process.StandardOutput.ReadToEndAsync();
			process.StandardInput.Write(text.Replace("\r", " ").Replace("\n", " ") + "\n");
			process.StandardInput.Close();
			if (!process.WaitForExit(60000))
			{
				try
				{
					process.Kill();
				}
				catch
				{
				}
				Program.Log(new Exception("语音合成超时"));
				return null;
			}
			try
			{
				if (process.ExitCode != 0 || !File.Exists(text2))
				{
					Program.Log(new Exception($"语音合成失败({process.ExitCode})：{task.Result}"));
					return null;
				}
				return File.ReadAllBytes(text2);
			}
			finally
			{
				try
				{
					File.Delete(text2);
				}
				catch
				{
				}
			}
		}
	}
}
