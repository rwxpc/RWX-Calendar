using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace YunCal;

public class AppSettings
{
	private bool _showWx = true;

	private string _ak = "";

	private List<CustomFest> _cf = new List<CustomFest>();

	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ApprovedKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run";

	public string Line1 { get; set; } = "yyyy-MM-dd HH:mm:ss";

	public string Line2 { get; set; } = "{星期} {温度}";

	public float FontSize { get; set; } = 9f;

	public string FontName { get; set; } = UiFont.Name;

	public int TextColorMode { get; set; }

	public bool ShowWeatherIcon { get; set; } = true;

	public bool ShowTrayIcon { get; set; } = true;

	public int ClockRev { get; set; }

	public int Win7Rev { get; set; }

	public bool LowMemory { get; set; }

	public bool ShowWeather
	{
		get
		{
			return _showWx;
		}
		set
		{
			_showWx = value;
			Weather.Hidden = !value;
		}
	}

	public int Mode { get; set; }

	public int OffsetX { get; set; }

	public int Position { get; set; }

	public bool WeekStartsMonday { get; set; } = true;

	public bool HourlyChime { get; set; }

	public bool HalfHourChime { get; set; }

	public int ChimeFromHour { get; set; }

	public int ChimeToHour { get; set; } = 23;

	public int ChimeVoice { get; set; }

	public string TimeServer { get; set; } = "ntp.aliyun.com";

	public bool TimeSyncAuto { get; set; }

	public DateTime LastTimeSync { get; set; } = DateTime.MinValue;

	public int LastTimeOffsetMs { get; set; }

	public bool AutoLocate { get; set; } = true;

	public int WeatherInterval { get; set; } = 30;

	public bool Use12Hour { get; set; }

	public bool WeatherSpeakDaily { get; set; }

	public string WeatherSpeakTime { get; set; } = "07:30";

	public int WeatherSpeakDays { get; set; } = 3;

	public bool ChimeWithWeather { get; set; }

	public bool ChimeWithAlert { get; set; } = true;

	public bool WeatherMusic { get; set; } = true;

	public string BgmFile { get; set; } = "";

	public int BgmVolume { get; set; } = 100;

	public string BgmName { get; set; } = "";

	public int BroadcastVoice { get; set; }

	public List<SavedCity> Cities { get; set; } = new List<SavedCity>();

	public List<IcsSub> IcsSubs { get; set; } = new List<IcsSub>();

	public int IcsHours { get; set; } = 6;

	public string PanelFont { get; set; } = UiFont.Name;

	public int PanelZoom { get; set; } = 100;

	public int PanelText { get; set; }

	public int PanelSub { get; set; }

	public int PanelAccent { get; set; }

	public int PanelClock { get; set; }

	public bool PanelScene { get; set; } = true;

	public bool PanelSceneAnim { get; set; } = true;

	public float FontSize2 { get; set; }

	public int Color1 { get; set; }

	public int Color2 { get; set; }

	public bool Bold1 { get; set; }

	public bool Bold2 { get; set; }

	public bool AlertEnabled { get; set; } = true;

	public bool AlertQuake { get; set; } = true;

	public bool AlertPopup { get; set; } = true;

	public bool EvWx { get; set; } = true;

	public List<string> EvWxSent { get; set; } = new List<string>();

	public List<string> SeenAlerts { get; set; } = new List<string>();

	public string RegionProv { get; set; } = "";

	public string RegionCity { get; set; } = "";

	public string RegionDist { get; set; } = "";

	public double RegionLat { get; set; }

	public double RegionLon { get; set; }

	public string CityName { get; set; } = "";

	public string AmapKey
	{
		get
		{
			return _ak;
		}
		set
		{
			_ak = (value ?? "").Trim();
			Amap.Key = _ak;
		}
	}

	public double Lat { get; set; }

	public double Lon { get; set; }

	public int WeatherSource { get; set; }

	public bool WeatherStrict { get; set; }

	public string CustomWxUrl { get; set; } = "";

	public string NmcStation { get; set; } = "";

	public bool CmaEnabled { get; set; }

	public string CmaKey { get; set; } = "";

	public string CmaPwd { get; set; } = "";

	[JsonIgnore]
	public string CmaPwdPlain
	{
		get
		{
			return Secret.Unprotect(CmaPwd);
		}
		set
		{
			CmaPwd = Secret.Protect(value);
		}
	}

	public List<CountdownItem> Countdowns { get; set; } = new List<CountdownItem>();

	public bool CdSound { get; set; } = true;

	public int CdSoundKind { get; set; }

	public int TimerAdjSec { get; set; } = 30;

	public string CdSoundFile { get; set; } = "";

	public bool CdTick { get; set; } = true;

	public int CdTickSec { get; set; } = 10;

	public TimerSave TimerState { get; set; }

	public bool HideInFullscreen { get; set; } = true;

	public List<CustomFest> CustomFestivals
	{
		get
		{
			return _cf;
		}
		set
		{
			_cf = value ?? new List<CustomFest>();
			FestDb.Custom = _cf;
		}
	}

	public int ClockKind { get; set; } = 1;

	public bool SysCustom { get; set; } = true;

	public int SysHitX { get; set; }

	public int SysHitW { get; set; }

	public bool SysClickPanel { get; set; } = true;

	public bool SysAutoCover { get; set; } = true;

	public bool ClockMenu { get; set; } = true;

	public bool SysColorIcon { get; set; } = true;

	public int SysIconX { get; set; }

	public int SysIconY { get; set; }

	public bool AnimWeatherIcon { get; set; } = true;

	public Dictionary<string, string> SysBackup { get; set; } = new Dictionary<string, string>();

	public bool EventVoice { get; set; } = true;

	public int EventAhead { get; set; }

	public string FestRemindTime { get; set; } = "09:00";

	public bool AutoBackup { get; set; } = true;

	public int BackupKeep { get; set; } = 14;

	public bool BackupRecover { get; set; } = true;

	public bool HookWarn { get; set; } = true;

	public bool TodoOn { get; set; } = true;

	public bool TodoRollover { get; set; } = true;

	public bool TodoQuadrant { get; set; } = true;

	public bool TodoRemind { get; set; } = true;

	public bool PomoLink { get; set; } = true;

	public int PomoMinutes { get; set; } = 25;

	public bool EvMulti { get; set; } = true;

	public List<int> EvDefaultReminders { get; set; } = new List<int> { 0 };

	public bool EvPersist { get; set; } = true;

	public int PersistEvery { get; set; } = 1;

	public int PersistMax { get; set; } = 30;

	public bool EvWorkday { get; set; } = true;

	public bool KeepAlive { get; set; } = true;

	public Dictionary<string, string> ForeignFeatures { get; set; } = new Dictionary<string, string>();

	public bool ViewsOn { get; set; } = true;

	public bool ViewWeek { get; set; } = true;

	public bool ViewList { get; set; } = true;

	public bool ViewYear { get; set; } = true;

	public bool ViewMonths { get; set; } = true;

	public int ListDays { get; set; } = 30;

	public int MonthsCount { get; set; } = 12;

	public int WeekFromHour { get; set; } = 7;

	public int WeekToHour { get; set; } = 22;

	public bool QuickAddOn { get; set; } = true;

	public bool AiOn { get; set; }

	public string AiUrl { get; set; } = "https://api.deepseek.com";

	public string AiKey { get; set; } = "";

	public string AiModel { get; set; } = "deepseek-chat";

	public bool WebDavOn { get; set; }

	public string WebDavUrl { get; set; } = "https://dav.jianguoyun.com/dav/任我行日历/";

	public string WebDavUser { get; set; } = "";

	public string WebDavPass { get; set; } = "";

	public string WebDavStatus { get; set; } = "";

	public int WebDavMinutes { get; set; } = 30;

	public DateTime WebDavLast { get; set; }

	public bool CalDavOn { get; set; }

	public string CalDavUrl { get; set; } = "";

	public string CalDavUser { get; set; } = "";

	public string CalDavPass { get; set; } = "";

	public string CalDavStatus { get; set; } = "";

	public int CalDavMinutes { get; set; } = 30;

	public DateTime CalDavLast { get; set; }

	public List<string> Deleted { get; set; } = new List<string>();

	public bool BirthdayImport { get; set; } = true;

	public bool ShiftOn { get; set; } = true;

	public bool ShiftOnPanel { get; set; } = true;

	public bool CourseOn { get; set; } = true;

	public bool CourseRemind { get; set; } = true;

	public int CourseAhead { get; set; } = 10;

	public bool DeskOn { get; set; }

	public bool DeskMonth { get; set; } = true;

	public bool DeskTodo { get; set; } = true;

	public bool DeskCountdown { get; set; } = true;

	public int DeskOpacity { get; set; } = 85;

	public int DeskX { get; set; } = -1;

	public int DeskY { get; set; } = -1;

	public bool DeskLocked { get; set; }

	public bool SecClockOn { get; set; } = true;

	public bool AlmanacOn { get; set; } = true;

	public bool Alm72 { get; set; } = true;

	public bool AlmShuJiu { get; set; } = true;

	public bool AlmSanFu { get; set; } = true;

	public bool AlmMoon { get; set; } = true;

	public bool AlmTermTime { get; set; } = true;

	public bool LuckyOn { get; set; } = true;

	public bool DateCalcOn { get; set; } = true;

	public bool LeaveOn { get; set; } = true;

	public int LeaveMax { get; set; } = 5;

	public bool TicketOn { get; set; } = true;

	public int TicketAhead { get; set; } = 10;

	public bool TicketDayBefore { get; set; } = true;

	public bool BriefOn { get; set; }

	public bool BriefMorningOn { get; set; } = true;

	public string BriefMorning { get; set; } = "07:30";

	public bool BriefEveningOn { get; set; }

	public string BriefEvening { get; set; } = "22:00";

	public bool BriefDate { get; set; } = true;

	public bool BriefLunar { get; set; } = true;

	public bool BriefWeather { get; set; } = true;

	public bool BriefTempDiff { get; set; } = true;

	public bool BriefEvents { get; set; } = true;

	public bool BriefTodo { get; set; } = true;

	public bool BriefHoliday { get; set; } = true;

	public bool HabitOn { get; set; } = true;

	public bool HabitRemind { get; set; }

	public string HabitTime { get; set; } = "21:00";

	public bool ExportOn { get; set; } = true;

	public bool IcsPublish { get; set; }

	public string IcsPublishPath { get; set; } = "";

	public bool LockOn { get; set; }

	public bool LockNotes { get; set; } = true;

	public bool LockPrivate { get; set; } = true;

	public string LockHash { get; set; } = "";

	public string LockSalt { get; set; } = "";

	public int LockMinutes { get; set; } = 5;

	public bool DocOn { get; set; } = true;

	public string DocAheads { get; set; } = "30,7";

	public string DocTime { get; set; } = "09:00";

	public bool QuietOn { get; set; } = true;

	public bool QuietFullscreen { get; set; } = true;

	public bool QuietAppsOn { get; set; }

	public string QuietApps { get; set; } = "wemeetapp,Zoom,Teams,ms-teams,DingTalk,Feishu,Lark";

	public bool QuietFlush { get; set; } = true;

	public bool QuietDnd { get; set; } = true;

	public bool RestOn { get; set; }

	public bool RestSit { get; set; } = true;

	public int RestSitMin { get; set; } = 60;

	public bool RestWater { get; set; } = true;

	public int RestWaterMin { get; set; } = 90;

	public bool RestEye { get; set; }

	public int RestEyeMin { get; set; } = 20;

	public int RestIdle { get; set; } = 5;

	public string RestFrom { get; set; } = "09:00";

	public string RestTo { get; set; } = "18:00";

	public bool RestWorkday { get; set; } = true;

	public bool RestVoice { get; set; }

	public bool PayOn { get; set; } = true;

	public string PayTime { get; set; } = "09:00";

	public int PayAhead { get; set; } = 1;

	public bool LunarRuleOn { get; set; } = true;

	public int LunarLeapRule { get; set; }

	public int Lunar30Rule { get; set; }

	public bool CopyOn { get; set; } = true;

	public string CopyFormats { get; set; } = "";

	public bool HoverOn { get; set; } = true;

	public int HoverDelay { get; set; } = 600;

	public bool HoverEvents { get; set; } = true;

	public bool HoverAlmanac { get; set; } = true;

	public bool HoverWeather { get; set; } = true;

	public bool WeekInfoOn { get; set; } = true;

	public int WeekNumMode { get; set; }

	/// <summary>周数算法「自定义开始日期」（yyyy-MM-dd），WeekNumMode=2 时生效：该日为第 1 周第 1 天。</summary>
	public string WeekNumStart { get; set; } = "";

	public bool WeekShowNum { get; set; } = true;

	public bool ShowDayOfYear { get; set; } = true;

	public bool ShowYearPct { get; set; } = true;

	public bool HotkeyConflictTip { get; set; } = true;

	public bool PowerOn { get; set; }

	public int PowerAction { get; set; }

	public bool PowerDaily { get; set; }

	public string PowerTime { get; set; } = "23:30";

	public string PowerDate { get; set; } = "";

	public bool PowerWarn { get; set; } = true;

	public bool BabyOn { get; set; } = true;

	public bool BabyVaccine { get; set; }

	public bool BabyCheckup { get; set; }

	public int BabyAhead { get; set; } = 3;

	public string BabyTime { get; set; } = "09:00";

	public bool PinOn { get; set; } = true;

	public int PinMax { get; set; } = 3;

	public bool PinNotify { get; set; } = true;

	public List<AlarmItem> Alarms { get; set; } = new List<AlarmItem>();

	public bool AlarmEnabled { get; set; } = true;

	public bool AlarmVoice { get; set; } = true;

	public int AlarmRounds { get; set; } = 3;

	public int AlarmSnooze { get; set; } = 5;

	public int AlertMinLevel { get; set; }

	public List<string> AlertIgnored { get; set; } = new List<string>();

	public List<string> AlertMuted { get; set; } = new List<string>();

	public List<AlertRecord> AlertHistory { get; set; } = new List<AlertRecord>();

	public bool AlertVoice { get; set; }

	public List<string> WorldCities { get; set; } = new List<string> { "北京", "东京", "伦敦", "巴黎", "纽约", "洛杉矶", "悉尼" };

	public Dictionary<string, int[]> ColWidths { get; set; } = new Dictionary<string, int[]>();

	public Dictionary<string, string> Hotkeys { get; set; } = new Dictionary<string, string>
	{
		["panel"] = "Ctrl+Alt+C",
		["speakTime"] = "Ctrl+Alt+T",
		["speakWx"] = "Ctrl+Alt+W",
		["history"] = "Ctrl+Alt+H",
		["world"] = "Ctrl+Alt+Z",
		["fest"] = "Ctrl+Alt+J"
	};

	private static string StartExe
	{
		get
		{
			string environmentVariable = Environment.GetEnvironmentVariable("LONGRILI_LAUNCHER");
			if (!string.IsNullOrEmpty(environmentVariable) && File.Exists(environmentVariable))
			{
				return environmentVariable;
			}
			string text = Path.Combine(Path.GetDirectoryName(AppContext.BaseDirectory.TrimEnd('\\', '/')) ?? "", "任我行日历.exe");
			if (Path.GetFileName(Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "").Equals("app", StringComparison.OrdinalIgnoreCase) && File.Exists(text))
			{
				return text;
			}
			return Environment.ProcessPath;
		}
	}

	private static string RunValue => "\"" + StartExe + "\" --autostart";

	public static bool AutoStart
	{
		get
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
			if (registryKey == null || registryKey.GetValue("YunCal") == null)
			{
				return false;
			}
			using RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run");
			return !(registryKey2?.GetValue("YunCal") is byte[] array) || array.Length == 0 || (array[0] & 1) != 1;
		}
		set
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
			if (value)
			{
				registryKey.SetValue("YunCal", RunValue);
				SetApproved(on: true);
			}
			else
			{
				registryKey.DeleteValue("YunCal", throwOnMissingValue: false);
				SetApproved(on: false);
			}
			try
			{
				string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "任我行日历.lnk");
				if (!value && File.Exists(path))
				{
					File.Delete(path);
				}
			}
			catch
			{
			}
		}
	}

	/// <summary>首次运行（没有 settings.json）时默认开启开机自动启动，符合「常规对话框默认勾选开机自动启动」。</summary>
	public static bool FirstRunAutoStart = true;

	public static bool SystemDark
	{
		get
		{
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
				return !(registryKey?.GetValue("SystemUsesLightTheme") is int num) || num == 0;
			}
			catch
			{
				return true;
			}
		}
	}

	public static bool AppsDark
	{
		get
		{
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
				return registryKey?.GetValue("AppsUseLightTheme") is int num && num == 0;
			}
			catch
			{
				return false;
			}
		}
	}

	public bool ChimeAllowed(int hour, int minute)
	{
		int num = hour * 60 + minute;
		int num2 = ChimeFromHour * 60;
		int num3 = ChimeToHour * 60;
		if (ChimeFromHour == 0 && ChimeToHour == 23)
		{
			return true;
		}
		if (num2 > num3)
		{
			if (num < num2)
			{
				return num <= num3;
			}
			return true;
		}
		if (num >= num2)
		{
			return num <= num3;
		}
		return false;
	}

	/// <summary>加载旧配置时自动清理已废弃的农历日字段，避免任务栏继续显示农历日。</summary>
	private static string StripLunarDay(string format)
	{
		if (string.IsNullOrEmpty(format)) return format;
		string s = format.Replace("{农历日}", "").Replace("{农历}", "");
		while (s.Contains("  ")) s = s.Replace("  ", " ");
		return s.Trim();
	}

	private static AppSettings Parse(string json)
	{
		AppSettings s = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
		s.Line1 = StripLunarDay(s.Line1);
		s.Line2 = Fmt.DedupeWeekday(s.Line1, StripLunarDay(s.Line2));
		// 旧版「真人语音 / 离线女声 / 系统语音」索引统一归到中文语音（Windows SAPI）
		if (s.BroadcastVoice < 0 || s.BroadcastVoice > 1) s.BroadcastVoice = 0;
		if (s.ChimeVoice < 0 || s.ChimeVoice > 2) s.ChimeVoice = 0;
		return s;
	}

	public static AppSettings Load()
	{
		try
		{
			return Parse(File.ReadAllText(Paths.File("settings.json")));
		}
		catch
		{
			string text = Backup.Recover("settings.json", (string x) => JsonSerializer.Deserialize<AppSettings>(x) != null);
			if (text != null)
			{
				try
				{
					return Parse(text);
				}
				catch
				{
				}
			}
			return new AppSettings();
		}
	}

	public void Save()
	{
		Paths.WriteAtomic(Paths.File("settings.json"), JsonSerializer.Serialize(this, Paths.Json));
	}

	public static void FixAutoStartPath()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			string text = registryKey?.GetValue("YunCal") as string;
			if (text != null && text != RunValue)
			{
				registryKey.SetValue("YunCal", RunValue);
			}
			if (text != null)
			{
				SetApproved(on: true);
			}
			else if (FirstRunAutoStart)
			{
				// 没有 Run 记录（首次运行）：默认就开启开机自动启动（常规对话框默认勾选）
				AutoStart = true;
			}
		}
		catch
		{
		}
	}

	private static void SetApproved(bool on)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run");
			if (on)
			{
				registryKey.SetValue("YunCal", new byte[12]
				{
					2, 0, 0, 0, 0, 0, 0, 0, 0, 0,
					0, 0
				}, RegistryValueKind.Binary);
			}
			else
			{
				registryKey.DeleteValue("YunCal", throwOnMissingValue: false);
			}
		}
		catch
		{
		}
	}
}
