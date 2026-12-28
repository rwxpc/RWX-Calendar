using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace YunCal;

public static class Backup
{
	private const string Prefix = "任我行日历备份_";

	public static readonly List<string> Recovered = new List<string>();

	private static readonly string[] Skip = new string[5] { "weather", "wx_", "cache", "ics_", "alerts_cache" };

	public static string Dir => Path.Combine(Paths.Dir, "backups");

	private static string NoRecoverFlag => Path.Combine(Dir, "norecover.flag");

	public static void SetRecover(bool on)
	{
		try
		{
			Directory.CreateDirectory(Dir);
			if (on)
			{
				File.Delete(NoRecoverFlag);
			}
			else
			{
				File.WriteAllText(NoRecoverFlag, "off");
			}
		}
		catch
		{
		}
	}

	public static List<FileInfo> List()
	{
		try
		{
			return Directory.Exists(Dir) ? (from f in new DirectoryInfo(Dir).GetFiles("任我行日历备份_*.zip")
				orderby f.Name descending
				select f).ToList() : new List<FileInfo>();
		}
		catch
		{
			return new List<FileInfo>();
		}
	}

	private static IEnumerable<string> DataFiles()
	{
		return Directory.GetFiles(Paths.Dir, "*.json").Where((string f) =>
		{
			string n = Path.GetFileName(f).ToLowerInvariant();
			if (n.StartsWith("backup_"))
			{
				return false;
			}
			if (Skip.Any((string k) => n.StartsWith(k)))
			{
				return false;
			}
			try
			{
				return new FileInfo(f).Length < 8388608;
			}
			catch
			{
				return false;
			}
		});
	}

	public static string Run(AppSettings s, bool force = false, string tag = null)
	{
		if (!force && (s == null || !s.AutoBackup))
		{
			return null;
		}
		try
		{
			Directory.CreateDirectory(Dir);
			string path = "任我行日历备份_" + DateTime.Now.ToString(force ? "yyyyMMdd_HHmmss" : "yyyyMMdd") + ((tag == null) ? "" : ("_" + tag)) + ".zip";
			string text = Path.Combine(Dir, path);
			if (!force && File.Exists(text))
			{
				return null;
			}
			string text2 = text + ".tmp";
			try
			{
				File.Delete(text2);
			}
			catch
			{
			}
			using (FileStream stream = new FileStream(text2, FileMode.Create))
			{
				using ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Create);
				foreach (string item in DataFiles())
				{
					byte[] array;
					try
					{
						array = File.ReadAllBytes(item);
					}
					catch
					{
						continue;
					}
					using Stream stream2 = zipArchive.CreateEntry(Path.GetFileName(item), CompressionLevel.Optimal).Open();
					stream2.Write(array, 0, array.Length);
				}
			}
			if (File.Exists(text))
			{
				File.Delete(text);
			}
			File.Move(text2, text);
			Prune(s?.BackupKeep ?? 14);
			return text;
		}
		catch (Exception ex)
		{
			Paths.Log("自动备份失败：" + ex.Message);
			return null;
		}
	}

	private static void Prune(int keep)
	{
		keep = Math.Clamp(keep, 1, 365);
		List<FileInfo> list = (from f in List()
			where f.Name.Length == "任我行日历备份_yyyyMMdd.zip".Length
			select f).ToList();
		foreach (FileInfo item in list.Skip(keep))
		{
			try
			{
				item.Delete();
			}
			catch
			{
			}
		}
		foreach (FileInfo item2 in List().Except(list).Skip(10))
		{
			try
			{
				item2.Delete();
			}
			catch
			{
			}
		}
	}

	public static string Recover(string file, Func<string, bool> valid)
	{
		try
		{
			if (File.Exists(NoRecoverFlag))
			{
				return null;
			}
			string text = Path.Combine(Paths.Dir, file);
			if (!File.Exists(text))
			{
				return null;
			}
			foreach (FileInfo item in List())
			{
				try
				{
					using ZipArchive zipArchive = ZipFile.OpenRead(item.FullName);
					ZipArchiveEntry entry = zipArchive.GetEntry(file);
					if (entry == null)
					{
						continue;
					}
					using StreamReader streamReader = new StreamReader(entry.Open(), Encoding.UTF8);
					string text2 = streamReader.ReadToEnd();
					bool flag;
					try
					{
						flag = valid(text2);
					}
					catch
					{
						flag = false;
					}
					if (!flag)
					{
						continue;
					}
					try
					{
						File.Copy(text, text + ".bad", overwrite: true);
					}
					catch
					{
					}
					File.WriteAllText(text, text2);
					lock (Recovered)
					{
						Recovered.Add(file + "（来自 " + item.Name + "）");
					}
					Paths.Log($"数据文件 {file} 损坏，已用备份 {item.Name} 恢复");
					return text2;
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return null;
	}

	public static void Restore(AppSettings s, string zip)
	{
		Run(s, force: true, "还原前");
		using ZipArchive zipArchive = ZipFile.OpenRead(zip);
		foreach (ZipArchiveEntry entry in zipArchive.Entries)
		{
			if (entry.FullName.Contains("/") || entry.FullName.Contains("\\") || !entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			using Stream stream = entry.Open();
			using FileStream destination = new FileStream(Path.Combine(Paths.Dir, entry.FullName), FileMode.Create);
			stream.CopyTo(destination);
		}
	}

	public static string Label(FileInfo f)
	{
		string text = Path.GetFileNameWithoutExtension(f.Name).Substring("任我行日历备份_".Length);
		string text2 = "";
		if (text.Length > 8 && text[8] == '_')
		{
			text2 = text.Substring(9);
			text = text.Substring(0, 8);
		}
		DateTime.TryParseExact(text, "yyyyMMdd", null, DateTimeStyles.None, out var result);
		string value = ((text2.Length >= 6 && char.IsDigit(text2[0])) ? (" " + text2.Substring(0, 2) + ":" + text2.Substring(2, 2) + ((text2.Length > 7) ? ("（" + text2.Substring(7) + "）") : "（手动）")) : "");
		return $"{result:yyyy-MM-dd}{value}  {(double)f.Length / 1024.0:0.#} KB";
	}
}
