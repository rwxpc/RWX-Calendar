using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class Holidays
{
	public record Info(bool OffDay, string Name);

	private class HDay
	{
		public string name { get; set; }

		public string date { get; set; }

		public bool isOffDay { get; set; }
	}

	private class HFile
	{
		public int year { get; set; }

		public List<HDay> days { get; set; }
	}

	private static readonly Dictionary<DateTime, Info> Map = new Dictionary<DateTime, Info>();

	private static readonly HashSet<int> Loaded = new HashSet<int>();

	private static readonly object Gate = new object();

	private static int _busy;

	private static DateTime _lastTry = DateTime.MinValue;

	private static readonly JsonSerializerOptions RelaxedJson = new JsonSerializerOptions
	{
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	public static DateTime LastCheck { get; private set; } = DateTime.MinValue;

	public static string LastResult { get; private set; } = "";

	public static int LatestYear
	{
		get
		{
			int year = DateTime.Now.Year;
			for (int num = year + 2; num >= year - 1; num--)
			{
				if (HasYear(num))
				{
					return num;
				}
			}
			return 0;
		}
	}

	public static string StatusText
	{
		get
		{
			int latestYear = LatestYear;
			string text = ((latestYear > 0) ? $"节假日数据：已更新到 {latestYear} 年" : "节假日数据：暂无");
			if (_busy != 0)
			{
				return text + "（正在检查…）";
			}
			if (LastResult.Length > 0)
			{
				text = text + "（" + LastResult + "）";
			}
			return text;
		}
	}

	public static event Action Changed;

	public static Info Get(DateTime d)
	{
		lock (Gate)
		{
			EnsureYear(d.Year);
			Info value;
			return Map.TryGetValue(d.Date, out value) ? value : null;
		}
	}

	private static void EnsureYear(int y)
	{
		if (Loaded.Contains(y))
		{
			return;
		}
		Loaded.Add(y);
		string text = null;
		try
		{
			string path = Paths.File($"holidays{y}.json");
			if (File.Exists(path))
			{
				text = File.ReadAllText(path);
			}
		}
		catch
		{
		}
		if (text == null || !Parse(text, y))
		{
			string text2 = BuiltIn(y);
			if (text2 != null)
			{
				Parse(text2, y);
			}
		}
	}

	private static bool Parse(string json, int y)
	{
		HFile hFile = Read(json, y);
		if (hFile == null)
		{
			return false;
		}
		foreach (DateTime item in Map.Keys.Where((DateTime k) => k.Year == y).ToList())
		{
			Map.Remove(item);
		}
		foreach (HDay day in hFile.days)
		{
			if (DateTime.TryParse(day.date, out var result))
			{
				Map[result.Date] = new Info(day.isOffDay, day.name);
			}
		}
		return true;
	}

	private static HFile Read(string json, int y)
	{
		try
		{
			HFile hFile = JsonSerializer.Deserialize<HFile>(json);
			if (hFile?.days == null || hFile.days.Count < 5)
			{
				return null;
			}
			int num = 0;
			foreach (HDay day in hFile.days)
			{
				if (DateTime.TryParse(day.date, out var result) && result.Year == y)
				{
					num++;
				}
			}
			return (num * 2 >= hFile.days.Count) ? hFile : null;
		}
		catch
		{
			return null;
		}
	}

	private static string Sig(HFile f)
	{
		if (f != null)
		{
			return string.Join(";", (from d in f.days
				select (!DateTime.TryParse(d.date, out var result)) ? "" : (result.ToString("yyyy-MM-dd") + (d.isOffDay ? "1" : "0")) into x
				where x.Length > 0
				select x).Distinct().OrderBy((string x) => x, StringComparer.Ordinal));
		}
		return "";
	}

	private static string BuiltIn(int y)
	{
		try
		{
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"holidays{y}.json");
			return (stream == null) ? null : new StreamReader(stream).ReadToEnd();
		}
		catch
		{
			return null;
		}
	}

	private static bool HasYear(int y)
	{
		try
		{
			string path = Paths.File($"holidays{y}.json");
			if (File.Exists(path) && Read(File.ReadAllText(path), y) != null)
			{
				return true;
			}
		}
		catch
		{
		}
		string text = BuiltIn(y);
		if (text != null)
		{
			return Read(text, y) != null;
		}
		return false;
	}

	public static async Task<bool> RefreshAsync(bool force = false)
	{
		string mark = Paths.File("holidays_check.txt");
		if (!force)
		{
			if ((DateTime.Now - _lastTry).TotalHours < 2.0)
			{
				return false;
			}
			try
			{
				if (File.Exists(mark) && (DateTime.Now - File.GetLastWriteTime(mark)).TotalHours < 20.0)
				{
					return false;
				}
			}
			catch
			{
			}
		}
		if (Interlocked.Exchange(ref _busy, 1) == 1)
		{
			return false;
		}
		_lastTry = DateTime.Now;
		bool changed = false;
		bool anyReached = false;
		bool anyOk = false;
		try
		{
			Changed?.Invoke();
			int year = DateTime.Now.Year;
			int[] array = new int[2]
			{
				year,
				year + 1
			};
			foreach (int y in array)
			{
				(bool, string) tuple = await Download(y).ConfigureAwait(continueOnCapturedContext: false);
				bool item = tuple.Item1;
				string item2 = tuple.Item2;
				anyReached |= item;
				if (item2 == null)
				{
					continue;
				}
				anyOk = true;
				string text = null;
				try
				{
					string path = Paths.File($"holidays{y}.json");
					if (File.Exists(path))
					{
						text = File.ReadAllText(path);
					}
				}
				catch
				{
				}
				if (text == null)
				{
					text = BuiltIn(y);
				}
				HFile f = Read(item2, y);
				if (text == null || !(Sig(Read(text, y)) == Sig(f)))
				{
					try
					{
						File.WriteAllText(Paths.File($"holidays{y}.json"), item2);
					}
					catch (Exception e)
					{
						Program.Log(e);
						continue;
					}
					lock (Gate)
					{
						Parse(item2, y);
						Loaded.Add(y);
					}
					changed = true;
				}
			}
			LastCheck = DateTime.Now;
			string lastResult;
			if (changed)
			{
				lastResult = "刚刚更新";
			}
			else
			{
				lastResult = ((anyOk | anyReached) ? "已是最新" : "联网失败，继续使用本地数据");
			}
			LastResult = lastResult;
			if (anyReached)
			{
				try
				{
					File.WriteAllText(mark, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
				}
				catch
				{
				}
			}
		}
		catch (Exception e2)
		{
			Program.Log(e2);
			LastResult = "检查失败，继续使用本地数据";
		}
		finally
		{
			Interlocked.Exchange(ref _busy, 0);
		}
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
		return changed;
	}

	private static async Task<(bool reached, string data)> Download(int y)
	{
		bool reached = false;
		string[] array = new string[2]
		{
			$"https://registry.npmmirror.com/chinese-days/latest/files/dist/years/{y}.json",
			$"https://cdn.jsdelivr.net/npm/chinese-days/dist/years/{y}.json"
		};
		for (int i = 0; i < array.Length; i++)
		{
			(bool, string) tuple = await TryGet(array[i]).ConfigureAwait(continueOnCapturedContext: false);
			bool item = tuple.Item1;
			string item2 = tuple.Item2;
			reached |= item;
			string text = ((item2 == null) ? null : FromChineseDays(item2, y));
			if (text != null && Read(text, y) != null)
			{
				return (reached: true, data: text);
			}
		}
		array = new string[3]
		{
			$"https://fastly.jsdelivr.net/gh/NateScarlet/holiday-cn@master/{y}.json",
			$"https://cdn.jsdelivr.net/gh/NateScarlet/holiday-cn@master/{y}.json",
			$"https://raw.githubusercontent.com/NateScarlet/holiday-cn/master/{y}.json"
		};
		for (int i = 0; i < array.Length; i++)
		{
			(bool, string) tuple2 = await TryGet(array[i]).ConfigureAwait(continueOnCapturedContext: false);
			bool item3 = tuple2.Item1;
			string item4 = tuple2.Item2;
			reached |= item3;
			if (item4 != null && Read(item4, y) != null)
			{
				return (reached: true, data: item4);
			}
		}
		return (reached: reached, data: null);
	}

	private static async Task<(bool reached, string body)> TryGet(string url)
	{
		_ = 1;
		try
		{
			using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(8.0));
			using HttpResponseMessage r = await Paths.Http.GetAsync(url, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
			if (!r.IsSuccessStatusCode)
			{
				return (reached: true, body: null);
			}
			return (reached: true, body: await r.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false));
		}
		catch
		{
			return (reached: false, body: null);
		}
	}

	private static string FromChineseDays(string json, int y)
	{
		try
		{
			JsonElement root = Json.Root(json);
			HFile f = new HFile
			{
				year = y,
				days = new List<HDay>()
			};
			Add("holidays", off: true);
			Add("workdays", off: false);
			f.days = f.days.OrderBy((HDay d) => d.date, StringComparer.Ordinal).ToList();
			return (f.days.Count == 0) ? null : JsonSerializer.Serialize(f, RelaxedJson);
			void Add(string key, bool off)
			{
				if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Object)
				{
					return;
				}
				foreach (JsonProperty item in value.EnumerateObject())
				{
					if (item.Name.StartsWith(y + "-"))
					{
						string[] array = ((item.Value.ValueKind == JsonValueKind.String) ? item.Value.GetString() : "").Split(',');
						string text = ((array.Length > 1) ? array[1] : array[0]);
						switch (text)
						{
						case "清明":
						case "端午":
						case "中秋":
							text += "节";
							break;
						}
						f.days.Add(new HDay
						{
							date = item.Name,
							isOffDay = off,
							name = text
						});
					}
				}
			}
		}
		catch
		{
			return null;
		}
	}
}
