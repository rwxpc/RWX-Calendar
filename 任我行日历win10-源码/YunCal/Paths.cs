using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;

namespace YunCal;

public static class Paths
{
	public static readonly string DefaultDir;

	public static readonly string LegacyDir;

	public static readonly string Dir;

	private static readonly object WriteGate;

	public static readonly JsonSerializerOptions Json;

	public static readonly HttpClient Http;

	private static readonly HashSet<string> _certLogged;

	public static string PointerFile => Path.Combine(DefaultDir, "datadir.txt");

	public static bool IsCustom => !Same(Dir, DefaultDir);

	private static void MigrateLegacy()
	{
		try
		{
			if (!Directory.Exists(DefaultDir) && Directory.Exists(LegacyDir))
			{
				try
				{
					Directory.Move(LegacyDir, DefaultDir);
					return;
				}
				catch
				{
				}
				CopyTree(LegacyDir, DefaultDir);
			}
		}
		catch
		{
		}
	}

	private static void CopyTree(string from, string to)
	{
		Directory.CreateDirectory(to);
		string[] files = Directory.GetFiles(from);
		foreach (string text in files)
		{
			try
			{
				System.IO.File.Copy(text, Path.Combine(to, Path.GetFileName(text)), overwrite: false);
			}
			catch
			{
			}
		}
		files = Directory.GetDirectories(from);
		foreach (string text2 in files)
		{
			CopyTree(text2, Path.Combine(to, Path.GetFileName(text2)));
		}
	}

	static Paths()
	{
		DefaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RWXCalendarWin10");
		LegacyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RWXCalendarWin10Legacy");
		Dir = ResolveDir();
		WriteGate = new object();
		Json = new JsonSerializerOptions
		{
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		};
		Http = Net.CreateClient();
		_certLogged = new HashSet<string>();
		Directory.CreateDirectory(Dir);
	}

	private static string ResolveDir()
	{
		MigrateLegacy();
		try
		{
			Directory.CreateDirectory(DefaultDir);
			if (System.IO.File.Exists(PointerFile))
			{
				string text = System.IO.File.ReadAllText(PointerFile).Trim();
				if (text.Length > 0)
				{
					text = Environment.ExpandEnvironmentVariables(text);
					Directory.CreateDirectory(text);
					if (Writable(text))
					{
						return Path.GetFullPath(text);
					}
				}
			}
		}
		catch
		{
		}
		return DefaultDir;
	}

	public static bool Same(string a, string b)
	{
		return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
	}

	public static bool Writable(string dir)
	{
		try
		{
			string path = Path.Combine(dir, ".yuncal_test");
			System.IO.File.WriteAllText(path, "1");
			System.IO.File.Delete(path);
			return true;
		}
		catch
		{
			return false;
		}
	}

	public static string File(string name)
	{
		return Path.Combine(Dir, name);
	}

	public static void WriteAtomic(string path, string text)
	{
		lock (WriteGate)
		{
			string text2 = path + ".tmp";
			System.IO.File.WriteAllText(text2, text);
			try
			{
				if (System.IO.File.Exists(path))
				{
					System.IO.File.Replace(text2, path, null, ignoreMetadataErrors: true);
				}
				else
				{
					System.IO.File.Move(text2, path);
				}
			}
			catch (IOException)
			{
				System.IO.File.Copy(text2, path, overwrite: true);
				System.IO.File.Delete(text2);
			}
		}
	}

	public static void Log(string msg)
	{
		try
		{
			System.IO.File.AppendAllText(File("error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}\r\n");
		}
		catch
		{
		}
	}

	internal static bool CertOk(SslPolicyErrors err, X509Chain? chain, X509Certificate? cert = null)
	{
		if (err == SslPolicyErrors.None)
		{
			return true;
		}
		if ((err & SslPolicyErrors.RemoteCertificateNameMismatch) != 0)
		{
			return false;
		}
		if ((err & SslPolicyErrors.RemoteCertificateNotAvailable) != 0)
		{
			return false;
		}
		try
		{
			string text = ((cert == null) ? "" : CertName(cert.Subject));
			string item = text + "|" + DateTime.Today.ToString("yyyyMMdd");
			lock (_certLogged)
			{
				if (!_certLogged.Add(item))
				{
					return true;
				}
			}
			string text2 = ((chain == null) ? "" : string.Join(",", chain.ChainStatus.Select((X509ChainStatus c) => c.Status)));
			string text3;
			if (text2.Contains("NotTimeValid"))
			{
				text3 = ((DateTime.TryParse(cert?.GetExpirationDateString(), out var result) && result < DateTime.Now) ? $"网站证书已于 {result:yyyy-MM-dd} 过期（对方网站未续期）" : "证书不在有效期内（请检查电脑时间）");
			}
			else if (text2.Contains("Revocation") || text2.Contains("OfflineRevocation"))
			{
				text3 = "查不到证书吊销状态";
			}
			else
			{
				text3 = ((text2.Contains("UntrustedRoot") || text2.Contains("PartialChain")) ? "证书链不受信任（可能是杀毒/代理软件的 HTTPS 扫描）" : text2);
			}
			Log("已放行证书问题（只读取公开数据，不影响使用）：" + ((text.Length > 0) ? text : "未知网站") + " —— " + text3);
		}
		catch
		{
		}
		return true;
	}

	private static string CertName(string subject)
	{
		string[] array = subject.Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.StartsWith("CN=", StringComparison.OrdinalIgnoreCase))
			{
				return text.Substring(3);
			}
		}
		return subject;
	}

	public static string NetError(Exception e)
	{
		string text = e.Message + " " + e.InnerException?.Message + " " + e.InnerException?.InnerException?.Message;
		if (text.Contains("SSL", StringComparison.OrdinalIgnoreCase) || text.Contains("TLS", StringComparison.OrdinalIgnoreCase) || e.InnerException is AuthenticationException)
		{
			return "SSL连接失败：请校准电脑时间，或关闭代理/杀毒软件网页防护后刷新";
		}
		if (text.Contains("429"))
		{
			return "天气服务繁忙（同一网络使用的人太多），已自动换用其他天气源";
		}
		if (text.Contains("代理"))
		{
			return "系统代理不可用，已尝试直连仍失败：请检查网络";
		}
		if (e is TaskCanceledException || e is OperationCanceledException || text.Contains("timed out", StringComparison.OrdinalIgnoreCase) || text.Contains("超时"))
		{
			return "连接超时，请检查网络后点刷新";
		}
		if (text.Contains("No such host", StringComparison.OrdinalIgnoreCase) || text.Contains("不知道这样的主机") || text.Contains("无法解析"))
		{
			return "无法解析服务器地址，请检查网络/DNS";
		}
		if (text.Contains("无法连接") || text.Contains("actively refused", StringComparison.OrdinalIgnoreCase) || text.Contains("积极拒绝"))
		{
			return "连不上天气服务器，请检查网络或防火墙";
		}
		return e.Message;
	}
}
