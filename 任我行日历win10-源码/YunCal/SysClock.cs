using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YunCal;

public static class SysClock
{
	private sealed class FlashForm : Form
	{
		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 134217896;
				return createParams;
			}
		}

		public FlashForm()
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			BackColor = Color.Red;
			Opacity = 0.5;
		}

		[DllImport("user32.dll")]
		private static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint f);

		public void Top2()
		{
			if (!IsHandleCreated)
			{
				CreateHandle();
			}
			SetWindowPos(Handle, new IntPtr(-1), Left, Top, Width, Height, 80u);
		}
	}

	private delegate nint LLProc(int code, nint wp, nint lp);

	private struct MSLL
	{
		public int x;

		public int y;

		public int data;

		public int flags;

		public int time;

		public nint extra;
	}

	private struct MSG
	{
		public nint h;

		public uint msg;

		public nint wp;

		public nint lp;

		public uint time;

		public int x;

		public int y;
	}

	private struct MI
	{
		public int dx;

		public int dy;

		public int data;

		public int flags;

		public int time;

		public nint extra;
	}

	private struct INP
	{
		public int type;

		public MI mi;

		public int p1;

		public int p2;
	}

	private delegate bool EnumProc(nint h, nint lp);

	private delegate void WinEventProc(nint hook, uint ev, nint hwnd, int obj, int child, uint thread, uint time);

	private const string Intl = "Control Panel\\International";

	private const string Adv = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced";

	private static readonly string[] Keys = new string[3] { "sShortTime", "sTimeFormat", "sShortDate" };

	private static string _lastApplied = "";

	public static readonly (string, string)[] Presets = new (string, string)[9]
	{
		("HH:mm {星期}", "yyyy-M-d"),
		("HH:mm {星期}", "M月d日 {农历日}"),
		("tt h:mm:ss", "yyyy/M/d {星期}"),
		("HH:mm:ss dddd {节日}", "yyyy年M月d日 {农历}"),
		("HH:mm:ss", "M月d日 {星期}"),
		("HH:mm:ss", "yyyy-M-d"),
		("tt h:mm:ss", "M月d日 {星期}"),
		("HH:mm:ss {星期} {节日}", "yyyy-M-d {农历日}"),
		("M月d日HH:mm:ss", "{农历日}{星期} {天气}{图标}{温度}")
	};

	private static readonly string TimeLetters = "hHmst";

	private static readonly string DateLetters = "yMdg";

	private static readonly string AllLetters = "yMdgHhmstfFzK";

	private static bool _cleaned;

	private static string _measSig = "";

	private static int _measW;

	private static nint _hook;

	private static LLProc? _proc;

	private static bool _down;

	private static bool _rdown;

	private static bool _hoverIn;

	private static Action? _onClick;

	private static Action? _onEnter;

	private static Action? _onLeave;

	private static Action? _onRight;

	public static bool OwnMenu = true;

	private static volatile bool _passRight;

	public static bool SwallowClick = true;

	private static SynchronizationContext? _ui;

	private static volatile object _hit = Rectangle.Empty;

	private static System.Windows.Forms.Timer? _poll;

	private static Thread? _hookThread;

	private static volatile uint _hookTid;

	private static bool _hkIn;

	private static readonly ClockShield _shield = new ClockShield();

	private static SysWxIcon? _wx;

	private static bool _colorIcon;

	public const string Slot = "\u3000\u3000";

	private static string _iconWhy = "";

	private static DateTime _verAt;

	private static int _miss;

	private static string _verSig = "";

	private static Font? _icFont;

	private static System.Windows.Forms.Timer? _tipTimer;

	private static DateTime _tipUntil;

	private static EnumProc? _enum;

	private static uint _explorerPid;

	private static readonly StringBuilder _cls = new StringBuilder(64);

	private static nint _tipHook;

	private static WinEventProc? _tipProc;

	private static readonly HashSet<string> _unknownTips = new HashSet<string>();

	private static readonly HashSet<nint> _offTips = new HashSet<nint>();

	private static int _lastWidth = -1;

	private static EnumProc? _childCb;

	private static DateTime _lastReq = DateTime.MinValue;

	private static int _reqWidth = -2;

	private static int _reqCount;

	private static DateTime _lastRelayout = DateTime.MinValue;

	private static System.Threading.Timer? _delay;

	private static Thread? _bcast;

	public static bool Active { get; private set; }

	public static bool HasFileBackup => File.Exists(BackupFile);

	private static string BackupFile => Path.Combine(Paths.DefaultDir, "sysclock_backup.json");

	public static bool Located { get; private set; }

	public static Rectangle HitRect
	{
		get
		{
			return (Rectangle)_hit;
		}
		set
		{
			if ((Rectangle)_hit != value)
			{
				_hit = value;
			}
		}
	}

	public static bool IconSlot
	{
		get
		{
			if (Active)
			{
				return _colorIcon;
			}
			return false;
		}
	}

	public static bool NotShown { get; private set; }

	/// <summary>
	/// 经典任务栏（Win7）用：把格式中的 {图标} 占位替换为天气图标字符（已带引号包裹，直接作为文字显示），
	/// 不开启独立图标叠加窗口。天气未显示或未开「显示天气图标」则替换为空。
	/// </summary>
	private static string EmbedIconInFormat(string fmt, DateTime now)
	{
		if (string.IsNullOrEmpty(fmt) || !fmt.Contains("{图标}"))
		{
			return fmt;
		}
		string ico = "";
		if (Weather.Shown && Weather.Cfg != null && Weather.Cfg.ShowWeatherIcon)
		{
			ico = Emoji(Weather.Code);
		}
		if (ico.Length == 0)
		{
			return fmt.Replace("{图标}", "");
		}
		// 用引号包起来，避免 Emoji 被系统当作格式字符解析
		return fmt.Replace("{图标}", "'" + ico + "'");
	}

	public static string Emoji(int code)
	{
		if (code >= 80)
		{
			if (code >= 95)
			{
				if (code >= 1020)
				{
					return "\ud83c\udf2b";
				}
				if (code < 100)
				{
					return "⛈";
				}
				switch (code)
				{
				case 1006:
				case 1017:
					return "\ud83c\udf28";
				case 1011:
				case 1012:
					return "\ud83c\udf27";
				}
			}
			else
			{
				if (code <= 82)
				{
					return "\ud83c\udf26";
				}
				if ((uint)(code - 85) <= 1u)
				{
					return "\ud83c\udf28";
				}
			}
		}
		else
		{
			switch (code)
			{
			case 0:
				return "☀";
			case 1:
				return "\ud83c\udf24";
			case 2:
				return "⛅";
			case 3:
				return "☁";
			case 45:
			case 48:
				return "\ud83c\udf2b";
			case 51:
			case 52:
			case 53:
			case 54:
			case 55:
			case 56:
			case 57:
			case 58:
			case 59:
			case 60:
			case 61:
			case 62:
			case 63:
			case 64:
			case 65:
			case 66:
			case 67:
				return "\ud83c\udf27";
			case 71:
			case 72:
			case 73:
			case 74:
			case 75:
			case 76:
			case 77:
				return "❄";
			}
		}
		return "";
	}

	public static string ToWin(string fmt, DateTime now, bool timeLine, bool dropSeconds = false, bool use12 = false)
	{
		if (string.IsNullOrWhiteSpace(fmt))
		{
			return "";
		}
		CultureInfo cultureInfo = CultureInfo.GetCultureInfo("zh-CN");
		StringBuilder sb = new StringBuilder();
		StringBuilder lit = new StringBuilder();
		if ((timeLine & use12) && !fmt.Contains('t') && !fmt.Contains('h'))
		{
			fmt = "tt " + fmt;
		}
		int num = 0;
		while (num < fmt.Length)
		{
			char c = fmt[num];
			if (c == '{')
			{
				int num2 = fmt.IndexOf('}', num);
				if (num2 > num)
				{
					string text = fmt.Substring(num + 1, num2 - num - 1);
					string v;
					if (text == "倒计时")
					{
						v = ((Weather.Cfg == null) ? "" : TimerService.TaskbarText(Weather.Cfg, now, coarse: true));
					}
					else
					{
						v = Fmt.Field(text, now);
					}
					Lit(v);
					num = num2 + 1;
					continue;
				}
			}
			if (c == '\'')
			{
				int num3 = fmt.IndexOf('\'', num + 1);
				if (num3 < 0)
				{
					num3 = fmt.Length;
				}
				Lit(fmt.Substring(num + 1, Math.Max(0, num3 - num - 1)));
				num = num3 + 1;
			}
			else if (AllLetters.IndexOf(c) >= 0)
			{
				int i;
				for (i = num; i < fmt.Length && fmt[i] == c; i++)
				{
				}
				string text2 = fmt.Substring(num, i - num);
				if ((c == 's') & dropSeconds)
				{
					if (sb.Length > 0 && lit.Length == 0)
					{
						StringBuilder stringBuilder = sb;
						if (":：.".IndexOf(stringBuilder[stringBuilder.Length - 1]) >= 0)
						{
							sb.Length--;
						}
					}
					num = i;
					continue;
				}
				if ((timeLine & use12) && c == 'H')
				{
					text2 = new string('h', text2.Length);
				}
				if ((timeLine ? TimeLetters : DateLetters).IndexOf(text2[0]) >= 0)
				{
					Flush();
					sb.Append(text2);
				}
				else
				{
					string v2;
					try
					{
						v2 = now.ToString((text2.Length == 1) ? ("%" + text2) : text2, cultureInfo);
					}
					catch
					{
						v2 = text2;
					}
					Lit(v2);
				}
				num = i;
			}
			else
			{
				if (c < '\u0080' && !char.IsLetter(c) && c != '"')
				{
					Flush();
					sb.Append(c);
				}
				else
				{
					Lit(c.ToString());
				}
				num++;
			}
		}
		Flush();
		string text3 = sb.ToString().Trim();
		if (text3.Length <= 79)
		{
			return text3;
		}
		return text3.Substring(0, 79);
		void Flush()
		{
			if (lit.Length > 0)
			{
				sb.Append('\'').Append(lit).Append('\'');
				lit.Clear();
			}
		}
		void Lit(string text4)
		{
			lit.Append(text4.Replace("'", "").Replace("\n", " ").Replace("\n", " "));
		}
	}

	public static string Preview(string fmt, DateTime now, bool timeLine = true)
	{
		try
		{
			string text = ToWin(fmt, now, timeLine);
			return (text == "") ? "" : now.ToString((text.Length == 1) ? ("%" + text) : text, CultureInfo.GetCultureInfo("zh-CN"));
		}
		catch
		{
			return "（格式有误）";
		}
	}

	public static (string l1, string l2) Lines(AppSettings S)
	{
		string text = S.Line1 ?? "";
		string text2 = S.Line2 ?? "";
		if (!S.ShowWeatherIcon || text.Contains("{图标}") || text2.Contains("{图标}"))
		{
			return (l1: text, l2: text2);
		}
		int num = text2.IndexOf("{温度}");
		if (num >= 0)
		{
			return (l1: text, l2: text2.Insert(num, "{图标}"));
		}
		num = text.IndexOf("{温度}");
		if (num >= 0)
		{
			return (l1: text.Insert(num, "{图标}"), l2: text2);
		}
		if (text2.Trim().Length > 0)
		{
			return (l1: text, l2: text2.TrimEnd() + " {图标}");
		}
		return (l1: text.TrimEnd() + " {图标}", l2: text2);
	}

	public static void Apply(AppSettings S, DateTime now)
	{
		Active = true;
		_colorIcon = (S.SysColorIcon && (!Win11Native() || TrayLocator.Precise)) || Native.IsWin7OrOlder;
		if (!_cleaned)
		{
			_cleaned = true;
			CleanupLegacy(S);
		}
		if (!S.SysCustom)
		{
			if (ClockHook.Clear())
			{
				Broadcast("intl", exiting: false, trayOnly: true);
				Relayout();
			}
			_lastWidth = -1;
			Dictionary<string, string> sysBackup = S.SysBackup;
			if (sysBackup != null && sysBackup.Count > 0)
			{
				RestoreFormats(S);
			}
			_lastApplied = "";
			return;
		}
		(string l1, string l2) tuple = Lines(S);
		string item = tuple.l1;
		string item2 = tuple.l2;
		string text = ToWin(item, now, timeLine: true, dropSeconds: false, S.Use12Hour);
		string text2 = ToWin(item2, now, timeLine: false);
		if (text == "")
		{
			text = "HH:mm";
		}
		bool flag = !InQuotesOnly(text, 's');
		string text3 = (flag ? ToWin(item, now, timeLine: true, dropSeconds: true, S.Use12Hour) : text);
		if (text3 == "")
		{
			text3 = "HH:mm";
		}
		if (text2 == "")
		{
			text2 = "' '";
		}
		// Win7 经典任务栏（有可见的 TrayClockWClass）不依赖 longrl4.dll 注入即可完整替换：
		// 直接用系统格式改写（ApplySystemFormats）完成，跳过 Ensure/注入，避免 Win7 上钩子失败、
		// 关机时 explorer 内 DLL 析构崩溃等问题；Win10/Win11 仍保留钩子（自定义格式/彩色图标/点击响应）。
		bool legacyTray = IsLegacyTray();
		bool flag2;
		if (legacyTray)
		{
			flag2 = false;
		}
		else
		{
			flag2 = ClockHook.Ensure();
			if (!flag2)
			{
				HookHelp.Report(S, ClockHook.LastError);
			}
			ClockHook.Publish(text, text3, text2);
		}
		// 系统时钟格式改写：不再只限 Win11。Win7 经典任务栏的时钟控件（TrayClockWClass）同样调用
		// GetTimeFormatW/GetDateFormatW；longrl4.dll 的 API 钩子在 Win7 上失效时（经典任务栏/受限会话/
		// 安全软件拦截注入），改由 Windows 自己的「日期/时间格式」机制接管：写 HKCU\Control Panel\International
		// 的 sShortTime / sTimeFormat / sShortDate 并广播 WM_SETTINGCHANGE。文字由系统自己格式化，
		// 不依赖任何注入，因此 Win7～Win11 都能稳定显示自定义样式。
		// 经典任务栏（Win7）：天气图标不另开叠加窗口（否则会出现「文字是系统格式的、旁边却单独飘一朵云」），
		// 而是把图标字符直接嵌入系统格式文本（{图标} → ☁ 等 Emoji），由系统时钟一起绘制。
		if (legacyTray)
		{
			text = EmbedIconInFormat(text, now);
			text3 = EmbedIconInFormat(text3, now);
			text2 = EmbedIconInFormat(text2, now);
		}
		ApplySystemFormats(S, text, text2);
		// Win7 经典任务栏：系统格式只能给「两行普通文字」，无法完整还原自定义时钟样式（字体/颜色/时段文字等），
		// 因此经典任务栏不写系统格式（避免把 Win7 自己的时钟文字改坏、退出又依赖还原），
		// 由 TaskbarClock 的覆盖窗（YunCalClock，与龙日历 3.2 方案一致）在系统时钟上方自绘完整样式。
		// 仅当覆盖窗不可用时才退回系统格式（下面的逻辑照常执行）。
		if (legacyTray && CanCoverLegacy())
		{
			// 若旧版本曾在 Win7 上写过系统格式残留，这里顺手还原一次（不恢复则系统时钟文字会一直是被改过的样子）
			Dictionary<string, string> bk = S.SysBackup;
			bool hasBk = (bk != null && bk.Count > 0) || HasFileBackup;
			if (hasBk)
			{
				RestoreFormats(S);
				Broadcast("intl", exiting: false, trayOnly: true);
			}
			_lastApplied = "";
			return;
		}
		int num = RenderedWidth(text, text2, now, flag);
		string text4 = text + "|" + text3 + "|" + text2 + "|" + flag + "|" + flag2 + "|" + num;
		if (text4 == _lastApplied)
		{
			return;
		}
		bool flag3 = num != _lastWidth;
		_lastWidth = num;
		try
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", writable: true))
			{
				int num2 = (flag ? 1 : 0);
				object obj = registryKey?.GetValue("ShowSecondsInSystemClock");
				if (registryKey != null && !object.Equals(obj, num2))
				{
					if (flag)
					{
						goto IL_022c;
					}
					Dictionary<string, string> sysBackup2 = S.SysBackup;
					if (sysBackup2 != null && sysBackup2.ContainsKey("ShowSeconds"))
					{
						goto IL_022c;
					}
				}
				goto end_IL_01db;
				IL_022c:
				if (S.SysBackup == null || !S.SysBackup.ContainsKey("ShowSeconds"))
				{
					S.SysBackup = new Dictionary<string, string> { ["ShowSeconds"] = ((obj == null) ? "missing" : obj.ToString()) };
					S.Save();
					SaveFileBackup(S.SysBackup);
				}
				registryKey.SetValue("ShowSecondsInSystemClock", num2, RegistryValueKind.DWord);
				Broadcast("TraySettings");
				end_IL_01db:;
			}
			Broadcast("intl", exiting: false, trayOnly: true);
			if (flag3)
			{
				Relayout();
			}
			_lastApplied = text4;
		}
		catch (Exception ex)
		{
			Paths.Log("SysClock.Apply " + ex.Message);
		}
	}

	/// <summary>
	/// 把自定义的两行格式写进系统区域格式（HKCU\Control Panel\International），系统时钟即按「时间 + 换行 + 日期」显示。
	/// Win11 新任务栏（XAML）与 Win7 经典任务栏（TrayClockWClass）都走这里；钩子注入失效时由它兜底。
	/// 第一次写入前把原值记进 S.SysBackup（并落盘为 sysclock_backup.json），恢复/退出时由 RestoreFormats 还原。
	/// 格式里「引号外的 / 冒号」等分隔符沿用系统原格式，避免把 Win7 的「H:mm:ss」变成带 AM/PM 的样式。
	/// </summary>
	private static void ApplySystemFormats(AppSettings S, string timeFormat, string dateFormat)
	{
		try
		{
			string t = (timeFormat ?? "").Trim();
			string d = (dateFormat ?? "").Trim();
			if (t == "") t = "HH:mm";
			if (d == "") d = "M'月'd'日'";
			using RegistryKey reg = Registry.CurrentUser.OpenSubKey("Control Panel\\International", writable: true);
			if (reg == null) return;
			if (S.SysBackup == null) S.SysBackup = new Dictionary<string, string>();
			bool changed = false;
			// 备份原值（只在第一次写时记录，之后保持原始值）
			foreach (string key in new[] { "sShortTime", "sTimeFormat", "sShortDate" })
			{
				if (!S.SysBackup.ContainsKey(key))
				{
					string cur = (reg.GetValue(key) as string) ?? "";
					if (!LooksOurs(cur)) S.SysBackup[key] = cur == "" ? "missing" : cur;
				}
			}
			// 写入（sShortTime 与 sTimeFormat 同为时间格式；sShortDate 为日期格式）
			if ((reg.GetValue("sShortTime") as string) != t) { reg.SetValue("sShortTime", t, RegistryValueKind.String); changed = true; }
			if ((reg.GetValue("sTimeFormat") as string) != t) { reg.SetValue("sTimeFormat", t, RegistryValueKind.String); changed = true; }
			if ((reg.GetValue("sShortDate") as string) != d) { reg.SetValue("sShortDate", d, RegistryValueKind.String); changed = true; }
			S.Save();
			SaveFileBackup(S.SysBackup);
			if (changed)
			{
				// 同时通知 TraySettings（Explorer 时钟控件在部分系统上只认这个广播）
				Broadcast("TraySettings", exiting: false, trayOnly: true);
				Broadcast("intl", exiting: false, trayOnly: true);
			}
		}
		catch (Exception ex)
		{
			Paths.Log("SysClock.ApplySystemFormats " + ex.Message);
		}
	}

	/// <summary>（兼容旧调用）Win11 专用入口，现统一走 ApplySystemFormats。</summary>
	private static void ApplyWin11Formats(AppSettings S, string timeFormat, string dateFormat) => ApplySystemFormats(S, timeFormat, dateFormat);

	public static void CleanupLegacy(AppSettings S)
	{
		try
		{
			bool flag = false;
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\International"))
			{
				if (registryKey != null)
				{
					string[] keys = Keys;
					foreach (string name in keys)
					{
						if (LooksOurs((registryKey.GetValue(name) as string) ?? ""))
						{
							flag = true;
						}
					}
				}
			}
			Dictionary<string, string> sysBackup = S.SysBackup;
			bool flag2 = (sysBackup != null && sysBackup.Keys.Any((string x) => Enumerable.Contains(Keys, x))) || (LoadFileBackup()?.Keys.Any((string x) => Enumerable.Contains(Keys, x)) ?? false);
			if (flag | flag2)
			{
				RestoreFormats(S);
				Paths.Log("SysClock: 已还原旧版本写入的系统日期/时间格式");
			}
		}
		catch (Exception ex)
		{
			Paths.Log("SysClock.CleanupLegacy " + ex.Message);
		}
	}

	private static bool InQuotesOnly(string w, char ch)
	{
		bool flag = false;
		foreach (char c in w)
		{
			if (c == '\'')
			{
				flag = !flag;
			}
			else if (c == ch && !flag)
			{
				return false;
			}
		}
		return true;
	}

	public static void Restore(AppSettings S, bool exiting = false)
	{
		Active = false;
		StopHook();
		DestroyWindows();
		bool flag = ClockHook.Clear();
		RestoreFormats(S, exiting);
		if (flag)
		{
			Broadcast("intl", exiting, trayOnly: true);
		}
		ClockHook.Unload();
	}

	public static void DestroyWindows()
	{
		try
		{
			_shield.Hide();
			if (_shield.Handle != IntPtr.Zero)
			{
				_shield.DestroyHandle();
			}
		}
		catch
		{
		}
		try
		{
			_wx?.Dispose();
		}
		catch
		{
		}
		_wx = null;
	}

	private static void SaveFileBackup(Dictionary<string, string> b)
	{
		try
		{
			Directory.CreateDirectory(Paths.DefaultDir);
			File.WriteAllText(BackupFile, JsonSerializer.Serialize(b));
		}
		catch
		{
		}
	}

	private static Dictionary<string, string>? LoadFileBackup()
	{
		try
		{
			return File.Exists(BackupFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(BackupFile)) : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool LooksOurs(string v)
	{
		if (string.IsNullOrEmpty(v))
		{
			return false;
		}
		bool flag = false;
		foreach (char c in v)
		{
			if (c == '\'')
			{
				flag = !flag;
			}
			else if (flag && c > '\u2e7f')
			{
				return true;
			}
		}
		return v.Length > 30;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetLocaleInfoEx(string? name, uint type, StringBuilder data, int len);

	public static string LocaleDefault(string key)
	{
		uint num;
		if (key == "sShortTime")
		{
			num = 121u;
		}
		else
		{
			num = ((key == "sTimeFormat") ? 4099u : 31u);
		}
		StringBuilder stringBuilder = new StringBuilder(100);
		try
		{
			if (GetLocaleInfoEx(null, num | 0x80000000u, stringBuilder, stringBuilder.Capacity) > 0)
			{
				return stringBuilder.ToString();
			}
		}
		catch
		{
		}
		if (!(key == "sShortTime"))
		{
			if (!(key == "sTimeFormat"))
			{
				return "yyyy/M/d";
			}
			return "H:mm:ss";
		}
		return "H:mm";
	}

	private static void RestoreFormats(AppSettings? S, bool exiting = false)
	{
		_lastApplied = "";
		Dictionary<string, string> dictionary = S?.SysBackup;
		Dictionary<string, string> dictionary2 = ((dictionary != null && dictionary.Count > 0) ? dictionary : LoadFileBackup());
		try
		{
			bool flag = false;
			bool flag2 = false;
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\International", writable: true))
			{
				if (registryKey != null)
				{
					string[] keys = Keys;
					foreach (string text in keys)
					{
						string text2 = (registryKey.GetValue(text) as string) ?? "";
						string text3;
						if (dictionary2 != null && dictionary2.TryGetValue(text, out var value) && value != "" && !LooksOurs(value))
						{
							text3 = value;
						}
						else
						{
							if (!LooksOurs(text2))
							{
								continue;
							}
							text3 = LocaleDefault(text);
						}
						if (text2 != text3)
						{
							registryKey.SetValue(text, text3);
							flag = true;
						}
					}
				}
			}
			if (dictionary2 != null && dictionary2.TryGetValue("ShowSeconds", out var value2))
			{
				using RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", writable: true);
				if (registryKey2 != null)
				{
					object value3 = registryKey2.GetValue("ShowSecondsInSystemClock");
					int result;
					if (value2 == "missing")
					{
						if (value3 != null)
						{
							registryKey2.DeleteValue("ShowSecondsInSystemClock", throwOnMissingValue: false);
							flag2 = true;
						}
					}
					else if (int.TryParse(value2, out result) && !object.Equals(value3, result))
					{
						registryKey2.SetValue("ShowSecondsInSystemClock", result, RegistryValueKind.DWord);
						flag2 = true;
					}
				}
			}
			if (flag2)
			{
				Broadcast("TraySettings", exiting);
			}
			if (flag | flag2)
			{
				Broadcast("intl", exiting);
			}
			if (S != null)
			{
				S.SysBackup = new Dictionary<string, string>();
				S.Save();
			}
			try
			{
				File.Delete(BackupFile);
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			Paths.Log("SysClock.Restore " + ex.Message);
		}
	}

	public static void ResetToWindowsDefault(AppSettings S)
	{
		try
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\International", writable: true))
			{
				if (registryKey != null)
				{
					string[] keys = Keys;
					foreach (string text in keys)
					{
						registryKey.SetValue(text, LocaleDefault(text));
					}
				}
			}
			using (RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", writable: true))
			{
				registryKey2?.DeleteValue("ShowSecondsInSystemClock", throwOnMissingValue: false);
			}
			S.SysBackup = new Dictionary<string, string>();
			S.SysCustom = false;
			S.Save();
			try
			{
				File.Delete(BackupFile);
			}
			catch
			{
			}
			_lastApplied = "";
			Broadcast("TraySettings");
			Broadcast("intl");
		}
		catch (Exception ex)
		{
			Paths.Log("SysClock.ResetDefault " + ex.Message);
		}
	}

	public static void RestoreStandalone(AppSettings? S = null)
	{
		Active = false;
		bool flag = false;
		try
		{
			flag = ClockHook.Clear();
		}
		catch
		{
		}
		try
		{
			RestoreFormats(S, exiting: true);
		}
		catch
		{
		}
		if (flag)
		{
			try
			{
				Broadcast("intl", exiting: true, trayOnly: true);
			}
			catch
			{
			}
		}
		try
		{
			ClockHook.Unload();
		}
		catch
		{
		}
	}

	public static Rectangle ClockRect(AppSettings S, DateTime now, bool raw = false)
	{
		Located = false;
		nint num = Native.FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero)
		{
			return Rectangle.Empty;
		}
		float num2 = (float)Native.GetDpiForWindow(num) / 96f;
		if (num2 <= 0f)
		{
			num2 = 1f;
		}
		int num3 = ((!raw) ? ((int)((float)S.SysHitX * num2)) : 0);
		int num4 = ((!raw) ? ((int)((float)S.SysHitW * num2)) : 0);
		nint num5 = Native.FindWindowEx(num, IntPtr.Zero, "TrayNotifyWnd", null);
		nint num6 = ((num5 != IntPtr.Zero) ? Native.FindWindowEx(num5, IntPtr.Zero, "TrayClockWClass", null) : IntPtr.Zero);
		if (Win11Native())
		{
			num6 = IntPtr.Zero;
		}
		if (num6 != IntPtr.Zero && Native.IsWindowVisible(num6) && Native.GetWindowRect(num6, out var r) && r.Right > r.Left)
		{
			var (num7, num8) = ClipToSiblings(num5, num6, Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
			if (num7 != r.Left || num8 != r.Right)
			{
				RequestRelayout();
			}
			Located = true;
			return new Rectangle(num7 + num3, r.Top, num8 - num7 + num4, r.Bottom - r.Top);
		}
		Native.GetWindowRect(num, out var r2);
		if (r2.Right - r2.Left < r2.Bottom - r2.Top)
		{
			return new Rectangle(r2.Left, r2.Bottom - (int)(64f * num2) + num3, r2.Right - r2.Left, (int)(52f * num2) + num4);
		}
		Rectangle clock = TrayLocator.Clock;
		string text = (S.SysCustom ? Preview(Lines(S).l1, now) : now.ToString("HH:mm"));
		string text2 = (S.SysCustom ? Preview(Lines(S).l2, now, timeLine: false) : now.ToString("yyyy/M/d"));
		string text3 = text.Length + "|" + text2 + "|" + num2;
		if (text3 != _measSig)
		{
			using Font font = new Font(UiFont.Name, 9f * num2, GraphicsUnit.Point);
			_measW = Math.Max(TextRenderer.MeasureText(text, font).Width, TextRenderer.MeasureText(text2, font).Width) + (int)(16f * num2);
			_measSig = text3;
		}
		if (!clock.IsEmpty && clock.Top >= r2.Top - 4 && clock.Bottom <= r2.Bottom + 4)
		{
			int num9 = _measW + (int)(24f * num2);
			Rectangle rectangle;
			if (TrayLocator.Precise || clock.Width <= num9)
			{
				rectangle = clock;
			}
			else
			{
				rectangle = ((clock.Width > num9) ? Rectangle.FromLTRB(clock.Right - num9, clock.Top, clock.Right, clock.Bottom) : clock);
			}
			Located = true;
			return new Rectangle(rectangle.X + num3, r2.Top, rectangle.Width + num4, r2.Bottom - r2.Top);
		}
		int num10 = r2.Right - (int)((float)((Environment.OSVersion.Version.Build >= 26100) ? 48 : 12) * num2);
		int num11 = Math.Max((int)(30f * num2), _measW - (int)(12f * num2));
		Rectangle hit = new Rectangle(num10 - num11 + num3, r2.Top, num11 + num4, r2.Bottom - r2.Top);
		if (Win11Native())
		{
			// Win11 任务栏时钟区域比按文字宽度估算的更宽（含天气/通知图标占位），
			// 把命中区放宽到「时钟文字 + 右侧图标」整块，右键/左键落在时钟上任何位置都能命中本程序。
			int left = Math.Min(hit.Left, r2.Right - (int)(150f * num2));
			int right = Math.Max(hit.Right, r2.Right - (int)(4f * num2));
			hit = Rectangle.FromLTRB(left, r2.Top, right, r2.Bottom);
		}
		return hit;
	}

	public static void Flash(AppSettings S)
	{
		Rectangle rectangle = ClockRect(S, DateTime.Now);
		Paths.Log($"闪烁响应区域：{rectangle}（{((!Located) ? "按文字宽度推算" : (TrayLocator.Precise ? "已确认真实位置" : "读到大致位置"))}）");
		if (rectangle.IsEmpty)
		{
			return;
		}
		FlashForm f = new FlashForm
		{
			Bounds = rectangle
		};
		int n = 0;
		System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer
		{
			Interval = 250
		};
		tm.Tick += (object? _, EventArgs _) =>
		{
			n++;
			if (n % 2 == 0)
			{
				f.Bounds = ClockRect(S, DateTime.Now);
				f.Top2();
			}
			else
			{
				Native.ShowWindow(f.Handle, 0);
			}
			if (n >= 9)
			{
				tm.Stop();
				tm.Dispose();
				f.Close();
				f.Dispose();
			}
		};
		f.Top2();
		tm.Start();
	}

	[DllImport("user32.dll")]
	private static extern nint SetWindowsHookEx(int id, LLProc p, nint mod, uint tid);

	[DllImport("user32.dll")]
	private static extern bool UnhookWindowsHookEx(nint h);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint h, int code, nint wp, nint lp);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? n);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SendMessageTimeout(nint h, uint msg, nint wp, string lp, uint flags, uint timeout, out nint res);

	private static void SetHover(bool inNow)
	{
		if (inNow == _hoverIn)
		{
			return;
		}
		_hoverIn = inNow;
		TrayLocator.Paused = inNow;
		if (inNow)
		{
			_shield.PassLeft = !SwallowClick;
			_shield.PassRight = !OwnMenu;
			_shield.Click = () =>
			{
				_onClick?.Invoke();
			};
			_shield.RightClick = () =>
			{
				_onRight?.Invoke();
			};
			_shield.ShowAt(HitRect);
			_onEnter?.Invoke();
			StartTipKiller();
		}
		else
		{
			_shield.Suspended = false;
			_shield.Hide();
			_onLeave?.Invoke();
			StopTipKiller();
		}
	}

	[DllImport("user32.dll")]
	private static extern bool GetCursorPos(out Native.POINT p);

	private static void Poll()
	{
		if (!Active || HitRect.IsEmpty || !GetCursorPos(out var p))
		{
			SetHover(inNow: false);
			return;
		}
		SetHover(HitRect.Contains(p.X, p.Y));
		if (_hoverIn && Native.IsWin7OrOlder)
		{
			_shield.ShowAt(HitRect);
		}
		Rectangle rectangle = Rectangle.Inflate(HitRect, 300, 120);
		_poll.Interval = (rectangle.Contains(p.X, p.Y) ? 30 : 150);
	}

	public static void StartHook(Action onClick, Action onEnter, Action onLeave, Action? onRight = null)
	{
		_onClick = onClick;
		_onEnter = onEnter;
		_onLeave = onLeave;
		_onRight = onRight;
		if (_poll == null)
		{
			_poll = new System.Windows.Forms.Timer
			{
				Interval = 150
			};
			_poll.Tick += (object? _, EventArgs _) =>
			{
				Poll();
			};
		}
		if (!_poll.Enabled)
		{
			_poll.Start();
		}
		if (_hookThread == null)
		{
			_ui = SynchronizationContext.Current;
			_hookThread = new Thread(HookLoop)
			{
				IsBackground = true,
				Name = "YunCal.MouseHook",
				Priority = ThreadPriority.AboveNormal
			};
			_hookThread.Start();
		}
	}

	[DllImport("user32.dll")]
	private static extern int GetMessage(out MSG m, nint h, uint min, uint max);

	[DllImport("user32.dll")]
	private static extern bool PostThreadMessage(uint tid, uint msg, nint wp, nint lp);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	private static void HookLoop()
	{
		_hookTid = GetCurrentThreadId();
		_proc = HookProc;
		_hook = SetWindowsHookEx(14, _proc, GetModuleHandle(null), 0u);
		MSG m;
		while (GetMessage(out m, IntPtr.Zero, 0u, 0u) > 0)
		{
		}
		if (_hook != IntPtr.Zero)
		{
			UnhookWindowsHookEx(_hook);
			_hook = IntPtr.Zero;
		}
		_hookTid = 0u;
	}

	public static void StopHook()
	{
		if (_hookThread != null)
		{
			Thread hookThread = _hookThread;
			_hookThread = null;
			if (_hookTid != 0)
			{
				PostThreadMessage(_hookTid, 18u, IntPtr.Zero, IntPtr.Zero);
			}
			try
			{
				hookThread.Join(600);
			}
			catch
			{
			}
		}
		_hkIn = false;
		_poll?.Stop();
		_down = false;
		SetHover(inNow: false);
	}

	private static void Post(Action? a)
	{
		if (a == null)
		{
			return;
		}
		if (_ui != null)
		{
			_ui.Post((object? _) =>
			{
				a();
			}, null);
		}
		else
		{
			a();
		}
	}

	private static nint HookProc(int code, nint wp, nint lp)
	{
		if (code >= 0 && !HitRect.IsEmpty)
		{
			int num = (int)wp;
			switch (num)
			{
			case 512:
			{
				MSLL mSLL2 = Marshal.PtrToStructure<MSLL>(lp);
				bool inNow = HitRect.Contains(mSLL2.x, mSLL2.y);
				if (inNow != _hkIn)
				{
					_hkIn = inNow;
					Post(() =>
					{
						SetHover(inNow);
					});
				}
				return CallNextHookEx(_hook, code, wp, lp);
			}
			case 516:
			case 517:
			{
				if (!OwnMenu || _passRight)
				{
					break;
				}
				MSLL mSLL = Marshal.PtrToStructure<MSLL>(lp);
				bool flag = HitRect.Contains(mSLL.x, mSLL.y);
				if ((num == 516) & flag)
				{
					_rdown = true;
					return 1;
				}
				if (num == 517 && _rdown)
				{
					_rdown = false;
					if (flag)
					{
						Post(_onRight);
					}
					return 1;
				}
				break;
			}
			}
			if (!SwallowClick || ((GetAsyncKeyState(17) & 0x8000) != 0 && !_down))
			{
				return CallNextHookEx(_hook, code, wp, lp);
			}
			if (num == 513 || num == 514)
			{
				MSLL mSLL3 = Marshal.PtrToStructure<MSLL>(lp);
				bool flag2 = HitRect.Contains(mSLL3.x, mSLL3.y);
				if ((num == 513) & flag2)
				{
					_down = true;
					return 1;
				}
				if (num == 514 && _down)
				{
					_down = false;
					if (flag2)
					{
						Post(_onClick);
					}
					return 1;
				}
			}
		}
		return CallNextHookEx(_hook, code, wp, lp);
	}

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vk);

	[DllImport("user32.dll")]
	private static extern bool SetCursorPos(int x, int y);

	[DllImport("user32.dll")]
	private static extern uint SendInput(uint n, INP[] i, int size);

	public static void ShowSystemMenu(Rectangle clock)
	{
		if (!clock.IsEmpty)
		{
			_passRight = true;
			_shield.Suspended = true;
			_shield.Hide();
			SetCursorPos(clock.X + clock.Width / 2, clock.Y + clock.Height / 2);
			INP[] i = new INP[2]
			{
				new INP
				{
					mi = new MI
					{
						flags = 8
					}
				},
				new INP
				{
					mi = new MI
					{
						flags = 16
					}
				}
			};
			SendInput(2u, i, Marshal.SizeOf<INP>());
			System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
			{
				Interval = 600
			};
			t.Tick += (object? _, EventArgs _) =>
			{
				t.Stop();
				t.Dispose();
				_passRight = false;
			};
			t.Start();
		}
	}

	/// <summary>
	/// Win7/Vista 经典任务栏（explorer 原生 TrayClockWClass 可见）：不依赖 longrl4.dll 注入，
	/// 由 TaskbarClock 的覆盖窗在其上方自绘完整样式；Win10 1809+ / Win11 的 XAML 任务栏没有可见的 TrayClockWClass。
	/// </summary>
	public static bool IsLegacyTray()
	{
		try
		{
			nint tray = Native.FindWindow("Shell_TrayWnd", null);
			if (tray == IntPtr.Zero)
			{
				return false;
			}
			nint notify = Native.FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null);
			nint clock = notify == IntPtr.Zero ? IntPtr.Zero : Native.FindWindowEx(notify, IntPtr.Zero, "TrayClockWClass", null);
			return clock != IntPtr.Zero && Native.IsWindowVisible(clock);
		}
		catch
		{
			return false;
		}
	}

	/// <summary>
	/// 经典任务栏（Win7/Vista）上能否用覆盖窗完整替换系统时钟：
	/// 只要能找到任务栏与时钟控件就返回 true（覆盖窗不注入、不依赖 DLL，无失败路径）。
	/// </summary>
	public static bool CanCoverLegacy()
	{
		try
		{
			nint tray = Native.FindWindow("Shell_TrayWnd", null);
			if (tray == IntPtr.Zero) return false;
			nint notify = Native.FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null);
			nint clock = notify == IntPtr.Zero ? IntPtr.Zero : Native.FindWindowEx(notify, IntPtr.Zero, "TrayClockWClass", null);
			return clock != IntPtr.Zero;
		}
		catch
		{
			return false;
		}
	}

	public static bool Win11Native()
	{
		if (Environment.OSVersion.Version.Build < 22000)
		{
			return false;
		}
		nint num = Native.FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		nint num2 = Native.FindWindowEx(num, IntPtr.Zero, "TrayNotifyWnd", null);
		nint num3 = ((num2 == IntPtr.Zero) ? IntPtr.Zero : Native.FindWindowEx(num2, IntPtr.Zero, "TrayClockWClass", null));
		if (num3 == IntPtr.Zero || !Native.IsWindowVisible(num3))
		{
			return true;
		}
		nint num4 = Native.FindWindowEx(num, IntPtr.Zero, "Windows.UI.Composition.DesktopWindowContentBridge", null);
		if (num4 != IntPtr.Zero)
		{
			return Native.IsWindowVisible(num4);
		}
		return false;
	}

	public static void UpdateIcon(AppSettings S, DateTime now, bool hide)
	{
		// 经典任务栏（Win7）：由 TaskbarClock 的覆盖窗自绘整块时钟（含天气图标），不再单独叠加图标窗
		if (IsLegacyTray())
		{
			try { _wx?.Hide(); } catch { }
			return;
		}
		Rectangle r = ((hide || !IconSlot || !S.SysCustom || !Weather.Shown) ? Rectangle.Empty : IconRect(S, now));
		string text;
		if (hide)
		{
			text = "全屏程序在前台";
		}
		else if (IconSlot)
		{
			if (S.SysCustom)
			{
				if (Weather.Shown)
				{
					if (r.IsEmpty)
					{
						if (NotShown)
						{
							text = "自定义内容未显示";
						}
						else
						{
							text = ((!Located) ? "没读到时钟位置" : "格式里没有图标位置");
						}
					}
					else
					{
						text = "显示于 " + r;
					}
				}
				else
				{
					text = "天气未显示";
				}
			}
			else
			{
				text = "系统时钟未用自定义";
			}
		}
		else
		{
			text = "未启用彩色图标";
		}
		if (text != _iconWhy)
		{
			_iconWhy = text;
			Paths.Log("系统时钟彩色图标：" + text);
		}
		if (r.IsEmpty)
		{
			_wx?.Hide();
			return;
		}
		if (_wx == null)
		{
			_wx = new SysWxIcon();
		}
		_wx.Place(r);
	}

	private static string Norm(string s)
	{
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		foreach (char c in s)
		{
			if (!char.IsWhiteSpace(c) && c != '\u3000' && c != '\u200e' && c != '\u200f' && c != '\u202a' && c != '\u202c' && !char.IsSurrogate(c))
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	public static void CheckShown(AppSettings S, DateTime now)
	{
		try
		{
			// Win11 与 Win7 经典任务栏一样走「系统格式」，都需要校验实际显示的时钟文字
			if (S.SysCustom && (Win11Native() || IsLegacyTray()))
			{
				Verify(S, now, ClockRect(S, now, raw: true));
			}
		}
		catch
		{
		}
	}

	private static void Verify(AppSettings S, DateTime now, Rectangle clock)
	{
		if (!S.SysCustom || !(Win11Native() || IsLegacyTray()))
		{
			NotShown = false;
			_miss = 0;
			return;
		}
		(string l1, string l2) tuple = Lines(S);
		string item = tuple.l1;
		string item2 = tuple.l2;
		string text = item + "|" + item2;
		string n;
		if (text != _verSig)
		{
			_verSig = text;
			_miss = 0;
			NotShown = false;
			_verAt = now;
		}
		else
		{
			if ((now - _verAt).TotalSeconds < 3.0)
			{
				return;
			}
			_verAt = now;
			string text2 = TrayLocator.ReadClockName(clock);
			if (string.IsNullOrEmpty(text2))
			{
				return;
			}
			n = Norm(text2);
			if (Has(item, timeLine: true) && (string.IsNullOrWhiteSpace(item2) || Has(item2, timeLine: false)))
			{
				if (NotShown)
				{
					Paths.Log("系统时钟自定义内容已正常显示");
				}
				_miss = 0;
				NotShown = false;
			}
			else if (++_miss >= 3 && !NotShown)
			{
				NotShown = true;
				Paths.Log("系统时钟自定义内容未显示（时钟实际文字：" + text2 + "），停止叠加彩色图标");
			}
		}
		bool Has(string fmt, bool timeLine)
		{
			string text3 = Norm(Preview(fmt.Replace("{图标}", ""), now, timeLine));
			if (text3.Length < 2)
			{
				return true;
			}
			int num = Math.Min(text3.Length, 5);
			if (!n.Contains(text3.Substring(0, num)))
			{
				return n.Contains(text3.Substring(text3.Length - num));
			}
			return true;
		}
	}

	private static Rectangle IconRect(AppSettings S, DateTime now)
	{
		(string l1, string l2) tuple = Lines(S);
		string item = tuple.l1;
		string item2 = tuple.l2;
		int num = ((!item.Contains("{图标}")) ? (item2.Contains("{图标}") ? 1 : (-1)) : 0);
		if (num < 0)
		{
			return Rectangle.Empty;
		}
		nint num2 = Native.FindWindow("Shell_TrayWnd", null);
		if (num2 == IntPtr.Zero)
		{
			return Rectangle.Empty;
		}
		Native.GetWindowRect(num2, out var r);
		Rectangle bounds = Screen.FromHandle(num2).Bounds;
		if (r.Bottom - 2 > bounds.Bottom || (r.Top + 2 < bounds.Top && r.Bottom < bounds.Top + 4))
		{
			return Rectangle.Empty;
		}
		Rectangle clock = ClockRect(S, now, raw: true);
		bool flag = Win11Native();
		if (clock.IsEmpty || !Located || (flag && !TrayLocator.Precise))
		{
			return Rectangle.Empty;
		}
		try
		{
			Verify(S, now, clock);
		}
		catch
		{
		}
		if (NotShown)
		{
			return Rectangle.Empty;
		}
		float num3 = (float)Native.GetDpiForWindow(num2) / 96f;
		if (num3 <= 0f)
		{
			num3 = 1f;
		}
		string text = ((num == 0) ? item : item2);
		int num4 = text.IndexOf("{图标}");
		string text2 = Preview(text, now, num == 0);
		string text3 = ((num4 > 0) ? Preview(text.Substring(0, num4), now, num == 0) : "");
		bool flag2 = !string.IsNullOrEmpty(Preview(item2, now, timeLine: false).Trim());
		if (_icFont == null || Math.Abs(_icFont.Size - 9f * num3) > 0.01f)
		{
			_icFont?.Dispose();
			_icFont = new Font(UiFont.Name, 9f * num3, GraphicsUnit.Point);
		}
		Font icFont = _icFont;
		TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
		int width = TextRenderer.MeasureText(text2, icFont, Size.Empty, flags).Width;
		int num5 = ((!string.IsNullOrEmpty(text3)) ? TextRenderer.MeasureText(text3.Replace(' ', '\u00a0'), icFont, Size.Empty, flags).Width : 0);
		int width2 = TextRenderer.MeasureText("\u3000\u3000", icFont, Size.Empty, flags).Width;
		int num6 = (int)Math.Ceiling(icFont.GetHeight());
		bool num7 = !flag && clock.Width < 2000 && Native.FindWindowEx(Native.FindWindowEx(num2, IntPtr.Zero, "TrayNotifyWnd", null), IntPtr.Zero, "TrayClockWClass", null) != IntPtr.Zero;
		int num8 = ((clock.Width >= width + (int)(14f * num3)) ? ((int)(8f * num3)) : 0);
		int num9 = (num7 ? (clock.X + (clock.Width - width) / 2) : (clock.Right - num8 - width));
		int num10 = ((!flag2) ? 1 : 2);
		int num11 = clock.Y + (clock.Height - num10 * num6) / 2 + (flag2 ? num : 0) * num6;
		int num12 = (int)Math.Min((double)width2 * 0.92, Math.Min((double)clock.Height * 0.62, (double)num6 * 1.7));
		int num13 = num9 + num5 + width2 / 2 + (int)((float)S.SysIconX * num3);
		return new Rectangle(y: num11 + num6 / 2 + (int)((float)S.SysIconY * num3) - num12 / 2, x: num13 - num12 / 2, width: num12, height: num12);
	}

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc p, nint lp);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint h, StringBuilder sb, int max);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint h, out uint pid);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint h, int cmd);

	[DllImport("user32.dll")]
	private static extern nint SetWinEventHook(uint min, uint max, nint mod, WinEventProc proc, uint pid, uint tid, uint flags);

	[DllImport("user32.dll")]
	private static extern bool UnhookWinEvent(nint h);

	private static void TipHookOn()
	{
		if (_tipHook != IntPtr.Zero)
		{
			return;
		}
		nint num = Native.FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero)
		{
			return;
		}
		GetWindowThreadProcessId(num, out _explorerPid);
		if (_tipProc == null)
		{
			_tipProc = (nint _, uint ev, nint h, int obj, int _, uint _, uint _) =>
			{
				if (obj == 0 && h != IntPtr.Zero && _hoverIn)
				{
					TryKillTip(h);
				}
			};
		}
		_tipHook = SetWinEventHook(32770u, 32770u, IntPtr.Zero, _tipProc, _explorerPid, 0u, 0u);
	}

	private static void TipHookOff()
	{
		if (_tipHook != IntPtr.Zero)
		{
			UnhookWinEvent(_tipHook);
			_tipHook = IntPtr.Zero;
		}
		foreach (nint offTip in _offTips)
		{
			try
			{
				SendMessageTimeoutP(offTip, 1025u, 1, IntPtr.Zero, 2u, 200u, out var _);
			}
			catch
			{
			}
		}
		_offTips.Clear();
	}

	private static void StartTipKiller()
	{
		TipHookOn();
		_tipUntil = DateTime.MaxValue;
		if (_tipTimer == null)
		{
			_tipTimer = new System.Windows.Forms.Timer
			{
				Interval = 30
			};
			_tipTimer.Tick += (object? _, EventArgs _) =>
			{
				HideTips();
				if (DateTime.Now > _tipUntil)
				{
					_tipTimer.Stop();
					if (!_hoverIn)
					{
						TipHookOff();
					}
				}
			};
		}
		HideTips();
		_tipTimer.Start();
	}

	private static void StopTipKiller()
	{
		_tipUntil = DateTime.Now.AddMilliseconds(800.0);
		HideTips();
	}

	private static void HideTips()
	{
		nint num = Native.FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero || HitRect.IsEmpty)
		{
			return;
		}
		GetWindowThreadProcessId(num, out _explorerPid);
		if (_enum == null)
		{
			_enum = (nint h, nint _) =>
			{
				TryKillTip(h);
				return true;
			};
		}
		EnumWindows(_enum, IntPtr.Zero);
	}

	private static void TryKillTip(nint h)
	{
		if (HitRect.IsEmpty || !Native.IsWindowVisible(h))
		{
			return;
		}
		GetWindowThreadProcessId(h, out var pid);
		if (pid != _explorerPid)
		{
			return;
		}
		_cls.Clear();
		GetClassName(h, _cls, 64);
		string text = _cls.ToString();
		if (!Native.GetWindowRect(h, out var r))
		{
			return;
		}
		Rectangle rectangle = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
		Rectangle rectangle2 = Rectangle.Inflate(HitRect, 0, 260);
		if (text != "tooltips_class32" && text != "Xaml_WindowedPopupClass" && text != "ClockTooltipWindow" && text != "SysShadow")
		{
			if (_hoverIn && rectangle2.IntersectsWith(rectangle) && !rectangle.IntersectsWith(Native.TaskbarRectOrEmpty()) && rectangle.Height < 300 && _unknownTips.Add(text))
			{
				Paths.Log("时钟上方未识别的提示窗：" + text + " " + rectangle);
			}
			return;
		}
		int num = rectangle.Left + rectangle.Width / 2;
		if (rectangle.Height > 160 || rectangle.Width > 520 || !rectangle2.IntersectsWith(rectangle) || num < HitRect.Left - 60 || num > HitRect.Right + 60)
		{
			return;
		}
		SetWindowPos(h, IntPtr.Zero, -32000, -32000, 0, 0, 149u);
		ShowWindow(h, 0);
		Repaint(rectangle);
		if (!(text == "tooltips_class32") || !_hoverIn || !_offTips.Add(h))
		{
			return;
		}
		try
		{
			SendMessageTimeoutP(h, 1025u, IntPtr.Zero, IntPtr.Zero, 2u, 200u, out var _);
		}
		catch
		{
		}
	}

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint f);

	[DllImport("user32.dll")]
	private static extern bool RedrawWindow(nint h, ref Native.RECT r, nint rgn, uint f);

	private static void Repaint(Rectangle rr)
	{
		Rectangle a = Rectangle.Inflate(rr, 8, 8);
		Go();
		int[] array = new int[2] { 60, 250 };
		foreach (int interval in array)
		{
			System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
			{
				Interval = interval
			};
			t.Tick += (object? _, EventArgs _) =>
			{
				t.Stop();
				t.Dispose();
				Go();
			};
			t.Start();
		}
		void Go()
		{
			Native.RECT r = new Native.RECT
			{
				Left = a.Left,
				Top = a.Top,
				Right = a.Right,
				Bottom = a.Bottom
			};
			RedrawWindow(IntPtr.Zero, ref r, IntPtr.Zero, 1413u);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool EnumChildWindows(nint parent, EnumProc cb, nint lp);

	private static (int left, int right) ClipToSiblings(nint notify, nint clk, Rectangle c)
	{
		int left = c.Left;
		int right = c.Right;
		int mid = c.Left + c.Width / 2;
		try
		{
			_childCb = (nint h, nint _) =>
			{
				if (h == clk || !Native.IsWindowVisible(h) || !Native.GetWindowRect(h, out var r))
				{
					return true;
				}
				Rectangle rectangle = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
				if (rectangle.Width <= 0 || rectangle.Height <= 0 || !rectangle.IntersectsWith(c))
				{
					return true;
				}
				if (rectangle.Left <= c.Left && rectangle.Right >= c.Right)
				{
					return true;
				}
				if (rectangle.Left + rectangle.Width / 2 < mid)
				{
					left = Math.Max(left, Math.Min(rectangle.Right, mid - 8));
				}
				else
				{
					right = Math.Min(right, Math.Max(rectangle.Left, mid + 8));
				}
				return true;
			};
			EnumChildWindows(notify, _childCb, IntPtr.Zero);
		}
		catch
		{
		}
		return (left: left, right: Math.Max(right, left + 16));
	}

	private static void RequestRelayout()
	{
		if (_reqWidth != _lastWidth)
		{
			_reqWidth = _lastWidth;
			_reqCount = 0;
		}
		if (_reqCount < 3 && !((DateTime.Now - _lastReq).TotalSeconds < 5.0))
		{
			_reqCount++;
			_lastReq = DateTime.Now;
			Relayout();
		}
	}

	private static int RenderedWidth(string time, string date, DateTime now, bool secs)
	{
		try
		{
			CultureInfo ci = CultureInfo.GetCultureInfo("zh-CN");
			string text = N(F(time));
			string text2 = N(F(date));
			using (Font font = new Font("Segoe UI", 9f))
			{
				return Math.Max(TextRenderer.MeasureText(text, font).Width, TextRenderer.MeasureText(text2, font).Width) / 4;
			}
			string F(string f)
			{
				try
				{
					return now.ToString((f.Length == 1) ? ("%" + f) : f, ci);
				}
				catch
				{
					return f;
				}
			}
		}
		catch
		{
			return (time + date).Length;
		}
		static string N(string x)
		{
			char[] array = x.ToCharArray();
			for (int i = 0; i < array.Length; i++)
			{
				if (char.IsDigit(array[i]))
				{
					array[i] = '0';
				}
			}
			return new string(array);
		}
	}

	private static void Relayout()
	{
		if ((DateTime.Now - _lastRelayout).TotalMilliseconds < 1500.0)
		{
			Delay();
			return;
		}
		_lastRelayout = DateTime.Now;
		Thread prev = _bcast;
		Thread thread = new Thread(() =>
		{
			try
			{
				prev?.Join(2000);
			}
			catch
			{
			}
			try
			{
				Thread.Sleep(120);
				List<nint> list = new List<nint>();
				list.Add(Native.FindWindow("Shell_TrayWnd", null));
				list.AddRange(SecondaryTrays.All());
				foreach (nint item in list)
				{
					if (item != IntPtr.Zero)
					{
						nint num = Native.FindWindowEx(item, IntPtr.Zero, "TrayNotifyWnd", null);
						nint num2 = ((num != IntPtr.Zero) ? Native.FindWindowEx(num, IntPtr.Zero, "TrayClockWClass", null) : IntPtr.Zero);
						nint res;
						if (num2 != IntPtr.Zero)
						{
							SendMessageTimeoutP(num2, 30u, IntPtr.Zero, IntPtr.Zero, 2u, 1000u, out res);
						}
						SendMessageTimeoutP(item, 30u, IntPtr.Zero, IntPtr.Zero, 2u, 1000u, out res);
						SendMessageTimeout(item, 26u, IntPtr.Zero, "TraySettings", 2u, 1500u, out res);
						if (num != IntPtr.Zero && Native.GetWindowRect(num, out var r))
						{
							SendMessageTimeoutP(num, 5u, IntPtr.Zero, (r.Bottom - r.Top << 16) | ((r.Right - r.Left) & 0xFFFF), 2u, 1000u, out res);
						}
						Native.GetWindowRect(item, out var r2);
						SendMessageTimeoutP(item, 5u, IntPtr.Zero, (r2.Bottom - r2.Top << 16) | ((r2.Right - r2.Left) & 0xFFFF), 2u, 1000u, out res);
					}
				}
			}
			catch
			{
			}
		});
		thread.IsBackground = true;
		thread.Name = "YunCal.Relayout";
		thread.Start();
		_bcast = thread;
	}

	private static void Delay()
	{
		if (_delay == null)
		{
			_delay = new System.Threading.Timer((object? _) =>
			{
				_lastRelayout = DateTime.MinValue;
				Relayout();
			});
		}
		_delay.Change(1600, -1);
	}

	[DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
	private static extern nint SendMessageTimeoutP(nint h, uint msg, nint wp, nint lp, uint flags, uint timeout, out nint res);

	private static void Broadcast(string what, bool exiting = false, bool trayOnly = false)
	{
		Thread prev = _bcast;
		Thread thread = new Thread(() =>
		{
			try
			{
				prev?.Join(2000);
			}
			catch
			{
			}
			try
			{
				List<nint> list = new List<nint>();
				list.Add(Native.FindWindow("Shell_TrayWnd", null));
				list.AddRange(SecondaryTrays.All());
				nint res;
				foreach (nint item in list)
				{
					if (item != IntPtr.Zero)
					{
						SendMessageTimeout(item, 26u, IntPtr.Zero, what, 2u, 1500u, out res);
					}
				}
				if (!trayOnly)
				{
					SendMessageTimeout(65535, 26u, IntPtr.Zero, what, 2u, 300u, out res);
				}
			}
			catch
			{
			}
		})
		{
			IsBackground = true,
			Name = "YunCal.Broadcast"
		};
		thread.Start();
		_bcast = thread;
		if (exiting)
		{
			try
			{
				thread.Join(2500);
			}
			catch
			{
			}
		}
	}

	public static void WaitBroadcast()
	{
		try
		{
			_bcast?.Join(2500);
		}
		catch
		{
		}
	}
}
