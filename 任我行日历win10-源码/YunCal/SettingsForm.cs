using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

public sealed class SettingsForm : Form, IThemeAware
{
	[ComImport]
	[Guid("56FDF342-FD6D-11d0-958A-006097C9A090")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface ITaskbarList
	{
		void HrInit();

		void AddTab(nint h);

		void DeleteTab(nint h);

		void ActivateTab(nint h);

		void SetActiveAlt(nint h);
	}

	[ComImport]
	[Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
	private class CTaskbarList
	{
	}

	[ComImport]
	[Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IVirtualDesktopManager
	{
		[PreserveSig]
		int IsWindowOnCurrentVirtualDesktop(nint h, out int on);
	}

	[ComImport]
	[Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a")]
	private class CVirtualDesktopManager
	{
	}

	private UiSidebarTabs _tabs;

	private Action _featLoad;

	private Action _featSave;

	private readonly AppSettings S;

	private readonly TextBox _line1 = new TextBox();

	private readonly TextBox _line2 = new TextBox();

	// 周数和年进度：控件在「任务栏时钟」页构建，加载/保存回调在 BuildFeatures4，故作为字段共享
	private readonly CheckBox _wk = new CheckBox { Text = "显示周数、今年第几天、今年已过百分之几", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };

	private readonly ComboBox _wkM = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };

	private readonly DateTimePicker _wkStart = new DateTimePicker
	{
		Format = DateTimePickerFormat.Custom,
		CustomFormat = "yyyy-MM-dd",
		Width = 130,
		Value = DateTime.Today,
		Enabled = false
	};

	private readonly CheckBox _wkN = new CheckBox { Text = "周数", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };

	private readonly CheckBox _wkD = new CheckBox { Text = "第几天", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };

	private readonly CheckBox _wkP = new CheckBox { Text = "年进度", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };

	private readonly TextBox _city = new TextBox();

	private readonly ComboBox _font = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDown,
		Width = 240
	};

	private readonly NumericUpDown _size = new NumericUpDown
	{
		Minimum = 6m,
		Maximum = 20m,
		DecimalPlaces = 1,
		Increment = 0.5m
	};

	private readonly NumericUpDown _offset = new NumericUpDown
	{
		Minimum = -300m,
		Maximum = 300m
	};

	private readonly ComboBox _color = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly ComboBox _mode = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly ComboBox _pos = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly ComboBox _week = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly ComboBox _results = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly ComboBox _interval = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly Label _wxStatus = new Label
	{
		AutoSize = true,
		ForeColor = Color.DimGray,
		Margin = new Padding(3, 8, 3, 3)
	};

	private static readonly int[] Intervals = new int[8] { 10, 15, 30, 60, 120, 180, 360, 0 };

	public Func<Task> RefreshWeather;

	private readonly ComboBox _voice = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 150
	};

	private readonly ComboBox _ntp = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDown,
		Width = 150
	};

	private readonly CheckBox _ntpAuto = new CheckBox
	{
		Text = "每天自动校准",
		AutoSize = true,
		Margin = new Padding(6, 6, 3, 3)
	};

	private readonly Label _ntpStatus = new Label
	{
		AutoSize = true,
		ForeColor = Color.DimGray,
		Margin = new Padding(3, 8, 3, 3)
	};

	private readonly CheckBox _icon = new CheckBox
	{
		Text = "显示天气图标",
		AutoSize = true
	};

	private readonly CheckBox _showWx = new CheckBox
	{
		Text = "显示天气",
		AutoSize = true
	};

	private readonly CheckBox _lowMem = new CheckBox
	{
		Text = "省内存模式",
		AutoSize = true
	};

	private readonly CheckBox _trayIcon = new CheckBox
	{
		Text = "通知区域图标",
		AutoSize = true
	};

	private readonly CheckBox _anim = new CheckBox
	{
		Text = "天气图标动画",
		AutoSize = true
	};

	private readonly CheckBox _sysIcon = new CheckBox
	{
		Text = "{图标} 显示为彩色动态图标（Win11 读不到时钟位置时自动改为 Emoji，避免重叠）",
		AutoSize = true
	};

	private readonly NumericUpDown _icX = new NumericUpDown
	{
		Minimum = -200m,
		Maximum = 200m,
		Width = 60
	};

	private readonly NumericUpDown _icY = new NumericUpDown
	{
		Minimum = -60m,
		Maximum = 60m,
		Width = 60
	};

	private readonly CheckBox _auto = new CheckBox
	{
		Text = "自动定位城市",
		AutoSize = true
	};

	private readonly TextBox _amap = new TextBox
	{
		Width = 260,
		PlaceholderText = "高德 Web服务 Key（可留空）"
	};

	private readonly CheckBox _scene = new CheckBox
	{
		Text = "随天气变化的动态背景",
		AutoSize = true
	};

	private readonly CheckBox _sceneAnim = new CheckBox
	{
		Text = "播放动画",
		AutoSize = true
	};

	private readonly CheckBox _hourly = new CheckBox
	{
		Text = "整点报时",
		AutoSize = true
	};

	private readonly CheckBox _half = new CheckBox
	{
		Text = "半点报时",
		AutoSize = true
	};

	private readonly CheckBox _startup = new CheckBox
	{
		Text = "开机自动启动",
		AutoSize = true
	};

	private readonly CheckBox _fullscreen = new CheckBox
	{
		Text = "全屏时隐藏（覆盖模式）",
		AutoSize = true
	};

	private List<Weather.Place> _places = new List<Weather.Place>();

	private readonly Dictionary<string, HotkeyBox> _hk = new Dictionary<string, HotkeyBox>();

	private readonly Label _hkStatus = new Label
	{
		AutoSize = true,
		ForeColor = Color.DimGray,
		MaximumSize = new Size(470, 0),
		Margin = new Padding(3, 4, 3, 6)
	};

	public static Func<Dictionary<string, string>> HotkeyFailures;

	private readonly ComboBox _hour12 = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private readonly RadioButton _kSys = new RadioButton
	{
		Text = "系统时钟",
		AutoSize = true,
		Appearance = Appearance.Button,
		MinimumSize = new Size(86, 28),
		TextAlign = ContentAlignment.MiddleCenter
	};

	private readonly RadioButton _kOwn = new RadioButton
	{
		Text = "独立时钟",
		AutoSize = true,
		Appearance = Appearance.Button,
		MinimumSize = new Size(86, 28),
		TextAlign = ContentAlignment.MiddleCenter
	};

	private readonly RadioButton _sDef = new RadioButton
	{
		Text = "系统默认",
		AutoSize = true,
		Appearance = Appearance.Button,
		MinimumSize = new Size(86, 28),
		TextAlign = ContentAlignment.MiddleCenter
	};

	private readonly RadioButton _sCus = new RadioButton
	{
		Text = "自定义",
		AutoSize = true,
		Appearance = Appearance.Button,
		MinimumSize = new Size(86, 28),
		TextAlign = ContentAlignment.MiddleCenter
	};

	private readonly NumericUpDown _hitX = new NumericUpDown
	{
		Minimum = -400m,
		Maximum = 400m,
		Width = 60
	};

	private readonly NumericUpDown _hitW = new NumericUpDown
	{
		Minimum = -200m,
		Maximum = 300m,
		Width = 60
	};

	private readonly CheckBox _clockMenu = new CheckBox
	{
		Text = "右键任务栏时间弹出任我行日历菜单（菜单里仍可打开 Windows 任务栏菜单）",
		AutoSize = true
	};

	private readonly CheckBox _autoCover = new CheckBox
	{
		Text = "系统时钟显示不了自定义内容时（如 Win11 26H2）自动改为覆盖显示",
		AutoSize = true
	};

	private readonly CheckBox _sysClick = new CheckBox
	{
		Text = "点击系统时钟弹出任我行日历（不再打开 Windows 自带日历）",
		AutoSize = true
	};

	private readonly Label _sysPrev = new Label
	{
		AutoSize = true,
		ForeColor = Color.DimGray,
		MaximumSize = new Size(470, 0)
	};

	private readonly List<Control> _ownRows = new List<Control>();

	private readonly List<Control> _sysRows = new List<Control>();

	private readonly NumericUpDown _size2 = new NumericUpDown
	{
		Minimum = 0m,
		Maximum = 20m,
		DecimalPlaces = 1,
		Increment = 0.5m,
		Width = 70
	};

	private readonly CheckBox _bold1 = new CheckBox
	{
		Text = "加粗",
		AutoSize = true,
		Margin = new Padding(8, 6, 3, 3)
	};

	private readonly CheckBox _bold2 = new CheckBox
	{
		Text = "加粗",
		AutoSize = true,
		Margin = new Padding(8, 6, 3, 3)
	};

	private readonly CheckBox _alert = new CheckBox
	{
		Text = "气象灾害预警",
		AutoSize = true
	};

	private readonly CheckBox _quake = new CheckBox
	{
		Text = "附近地震信息",
		AutoSize = true
	};

	private readonly CheckBox _alertPop = new CheckBox
	{
		Text = "新预警弹窗提醒",
		AutoSize = true
	};

	private readonly CheckBox _evWx = new CheckBox
	{
		Text = "今天/明天有日程且有雨雪、大风、明显降温时弹窗提醒",
		AutoSize = true
	};

	private readonly CheckBox _alertVoice = new CheckBox
	{
		Text = "新预警语音播报",
		AutoSize = true
	};

	private readonly ComboBox _alertLevel = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 150
	};

	private readonly CheckBox _alarmOn = new CheckBox
	{
		Text = "启用闹钟",
		AutoSize = true,
		Margin = new Padding(3, 5, 3, 3)
	};

	private readonly CheckBox _alarmVoice = new CheckBox
	{
		Text = "响铃后用中文语音播报闹钟详情",
		AutoSize = true,
		Margin = new Padding(3, 5, 3, 3)
	};

	private readonly ComboBox _alarmRounds = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 110
	};

	private readonly ComboBox _alarmSnooze = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 110
	};

	private static readonly int[] SnoozeMins = new int[5] { 3, 5, 10, 15, 30 };

	private readonly CheckBox _wsDaily = new CheckBox
	{
		Text = "每天定时播报",
		AutoSize = true,
		Margin = new Padding(3, 6, 3, 3)
	};

	private readonly ComboBox _wsTime = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDown,
		Width = 70
	};

	private readonly ComboBox _wsDays = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 130
	};

	private readonly ComboBox _chFrom = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 80
	};

	private readonly ComboBox _chTo = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 80
	};

	private readonly CheckBox _chimeWx = new CheckBox
	{
		Text = "整点报时后附带当前天气",
		AutoSize = true
	};

	private readonly CheckBox _chimeAlert = new CheckBox
	{
		Text = "整点报时后播报灾害预警（无预警不报）",
		AutoSize = true
	};

	private readonly ComboBox _bvoice = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 220
	};

	private readonly CheckBox _wsMusic = new CheckBox
	{
		Text = "播报时加背景音乐",
		AutoSize = true
	};

	private readonly CheckBox _evVoice = new CheckBox
	{
		Text = "到点用语音播报日程（倒计时、节日提醒也一起播报）",
		AutoSize = true,
		Margin = new Padding(3, 5, 3, 3)
	};

	private readonly ComboBox _evAhead = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList
	};

	private static readonly int[] AheadMins = new int[6] { 0, 5, 10, 15, 30, 60 };

	private string _bgmFile = "";

	private string _bgmCustomName = "";

	private Action _showBgm;

	private readonly ToolTip _tip = new ToolTip();

	private readonly Label _bgmName = new Label
	{
		AutoSize = true,
		Margin = new Padding(0, 7, 6, 0),
		MaximumSize = new Size(170, 0),
		AutoEllipsis = true
	};

	private readonly TrackBar _bgmVol = new TrackBar
	{
		Minimum = 10,
		Maximum = 150,
		TickFrequency = 20,
		SmallChange = 5,
		LargeChange = 10,
		Width = 110,
		AutoSize = false,
		Height = 28,
		Value = 100
	};

	private readonly Label _bgmVolText = new Label
	{
		AutoSize = false,
		Size = new Size(46, 20),
		Margin = new Padding(0, 7, 0, 0)
	};

	private readonly ListBox _cityList = new ListBox
	{
		Width = 220,
		Height = 70,
		IntegralHeight = false
	};

	private List<SavedCity> _cities = new List<SavedCity>();

	private int _c1;

	private int _c2;

	private int _pText;

	private int _pSub;

	private int _pAccent;

	private int _pClock;

	private readonly ComboBox _pFont = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDown,
		Width = 200
	};

	private readonly NumericUpDown _pZoom = new NumericUpDown
	{
		Minimum = 70m,
		Maximum = 160m,
		Increment = 5m,
		Width = 70
	};

	private readonly ComboBox _wxSrc = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 150
	};

	private readonly CheckBox _wxStrict = new CheckBox
	{
		Text = "只用所选天气源（不自动换源、不补充）",
		AutoSize = true,
		Margin = new Padding(8, 6, 3, 3)
	};

	private readonly TextBox _wxUrl = new TextBox
	{
		Width = 300,
		PlaceholderText = "Open-Meteo 兼容地址，可用 {lat} {lon} 占位"
	};

	private readonly ComboBox _nmcSt = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 230,
		MaxDropDownItems = 20
	};

	private readonly TextBox _nmcQ = new TextBox
	{
		Width = 90,
		PlaceholderText = "站点名"
	};

	private readonly CheckBox _cmaOn = new CheckBox
	{
		Text = "启用",
		AutoSize = true,
		Margin = new Padding(3, 6, 6, 3)
	};

	private readonly TextBox _cmaKey = new TextBox
	{
		Width = 130,
		PlaceholderText = "API 账号"
	};

	private readonly TextBox _cmaPwd = new TextBox
	{
		Width = 120,
		PlaceholderText = "密码",
		UseSystemPasswordChar = true
	};

	private readonly Label _srcStatus = new Label
	{
		AutoSize = true,
		ForeColor = Color.DimGray,
		MaximumSize = new Size(470, 0),
		Margin = new Padding(3, 2, 3, 6)
	};

	private List<Nmc.Station> _nmcItems = new List<Nmc.Station>();

	public const int MaxCities = 10;

	public bool Silent;

	private bool _bgWarm;

	private Action _warmPages;

	private Label _statusLbl;

	private Action _loadSrc;

	private Action _load;

	private bool _reallyClose;

	private const int GWL_EXSTYLE = -20;

	private const long WS_EX_TOOLWINDOW = 128L;

	private const long WS_EX_APPWINDOW = 262144L;

	private const long WS_EX_COMPOSITED = 33554432L;

	private const int WM_SETREDRAW = 11;

	private const uint RDW_INVALIDATE = 1u;

	private const uint RDW_ERASE = 4u;

	private const uint RDW_ALLCHILDREN = 128u;

	private const uint RDW_UPDATENOW = 256u;

	private const uint RDW_FRAME = 1024u;

	private Timer _compOff;

	private Action _prepare;

	private Font _secFont;

	private readonly List<Timer> _debouncers = new List<Timer>();

	private Action _holShow;

	private nint _prevFg;

	private static object _taskbar;

	private static int _lastTab;

	private static Icon _appIcon;

	private bool _locApplied;

	protected override bool ShowWithoutActivation => Silent;

	public bool Parked { get; private set; }

	private static Icon AppIcon => _appIcon ?? (_appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath));

	public event Action<string> RestoreRequested;

	public event Action Applied;

	public event Action ExitRequested;

	public event Action ResetRequested;

	public event Action DataDirRequested;

	public event Action DataDirDefaultRequested;

	public event Action ExportRequested;

	public event Action ImportRequested;

	public event Action Hidden;

	private void BuildFeatures(Action<string> Page, Action<string> Section, Action<string, Control> Row, Action<Control> Full)
	{
		Page("待办与提醒");
		Section("待办清单");
		CheckBox todoOn = Chk("启用待办清单（工具窗口“待办”页、右键菜单、快捷键）");
		CheckBox roll = Chk("过了截止日期还没完成的待办自动顺延到今天");
		CheckBox quad = Chk("四象限视图（重要/紧急）");
		CheckBox tRem = Chk("截止当天提醒未完成的待办（在“节日提醒时间”）");
		CheckBox pomo = Chk("番茄钟关联待办（完成一个番茄记到这条待办上）");
		NumericUpDown pomoMin = Num(5, 120);
		Full(todoOn);
		Full(roll);
		Full(quad);
		Full(tRem);
		Full(pomo);
		Row("番茄钟时长", Flow(new Control[2]
		{
			pomoMin,
			L("分钟")
		}));
		todoOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			TodoDeps();
		};
		pomo.CheckedChanged += (object? _, EventArgs _) =>
		{
			TodoDeps();
		};
		Section("日程多次提醒");
		CheckBox multi = Chk("日程可设置多个提醒（提前 1 周、1 天、1 小时……），点日程即可编辑");
		CheckedListBox defRem = new CheckedListBox
		{
			CheckOnClick = true,
			Width = 320,
			Height = 96,
			MultiColumn = true,
			ColumnWidth = 155,
			IntegralHeight = false
		};
		int[] choices = EventEditForm.Choices;
		foreach (int m in choices)
		{
			defRem.Items.Add(EventEditForm.ChoiceText(m));
		}
		CheckBox persist = Chk("允许“持续提醒到确认为止”（在日程里单独勾选）");
		NumericUpDown pEvery = Num(1, 30);
		NumericUpDown pMax = Num(1, 240);
		CheckBox workday = Chk("日程可按“法定工作日”重复（含调休上班，节假日不提醒）");
		Full(multi);
		Row("新日程默认提醒", defRem);
		Full(persist);
		Row("持续提醒", Flow(new Control[5]
		{
			L("每"),
			pEvery,
			L("分钟一次，最长"),
			pMax,
			L("分钟")
		}));
		Full(workday);
		Full(Tip("关闭“多次提醒”后，所有日程恢复为只按上面“提前提醒”设置提醒一次。"));
		multi.CheckedChanged += (object? _, EventArgs _) =>
		{
			MultiDeps();
		};
		persist.CheckedChanged += (object? _, EventArgs _) =>
		{
			MultiDeps();
		};
		Section("自动备份");
		CheckBox bk = Chk("每天自动备份数据（设置、日程、待办、记事本、倒计时、闹钟等）");
		NumericUpDown keep = Num(1, 365);
		CheckBox rec = Chk("数据文件损坏时自动用最近的备份恢复");
		Button button = new Button
		{
			Text = "立即备份",
			AutoSize = true
		};
		Button button2 = new Button
		{
			Text = "还原备份…",
			AutoSize = true
		};
		Button button3 = new Button
		{
			Text = "打开备份文件夹",
			AutoSize = true
		};
		Full(bk);
		Row("保留", Flow(new Control[3]
		{
			L("最近"),
			keep,
			L("份")
		}));
		Full(rec);
		Row("备份", Flow(new Control[3] { button, button2, button3 }));
		Label bkInfo = Tip("");
		Full(bkInfo);
		button.Click += (object? _, EventArgs _) =>
		{
			string text = Backup.Run(S, force: true);
			BkShow();
			MessageBox.Show(this, (text != null) ? "已备份。" : "备份失败，详见 error.log。", "任我行日历");
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			try
			{
				Directory.CreateDirectory(Backup.Dir);
				Process.Start("explorer.exe", "\"" + Backup.Dir + "\"")?.Dispose();
			}
			catch
			{
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			RestoreDialog();
		};
		bk.CheckedChanged += (object? _, EventArgs _) =>
		{
			BkDeps();
		};
		Section("安全软件");
		CheckBox hw = Chk("任务栏时钟钩子被安全软件拦截时弹出提示");
		Button button4 = new Button
		{
			Text = "加白名单说明…",
			AutoSize = true
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			HookHelp.Show();
		};
		Full(hw);
		Row("被拦截怎么办", button4);
		Full(Tip("说明：给程序做“代码签名”可减少误报，但需要购买证书（个人/企业每年约几百到几千元），任我行日历目前没有签名。"));
		_featLoad = () =>
		{
			todoOn.Checked = S.TodoOn;
			roll.Checked = S.TodoRollover;
			quad.Checked = S.TodoQuadrant;
			tRem.Checked = S.TodoRemind;
			pomo.Checked = S.PomoLink;
			pomoMin.Value = Math.Clamp(S.PomoMinutes, 5, 120);
			multi.Checked = S.EvMulti;
			persist.Checked = S.EvPersist;
			pEvery.Value = Math.Clamp(S.PersistEvery, 1, 30);
			pMax.Value = Math.Clamp(S.PersistMax, 1, 240);
			workday.Checked = S.EvWorkday;
			for (int i = 0; i < defRem.Items.Count; i++)
			{
				defRem.SetItemChecked(i, S.EvDefaultReminders?.Contains(EventEditForm.Choices[i]) ?? false);
			}
			bk.Checked = S.AutoBackup;
			keep.Value = Math.Clamp(S.BackupKeep, 1, 365);
			rec.Checked = S.BackupRecover;
			hw.Checked = S.HookWarn;
			TodoDeps();
			MultiDeps();
			BkDeps();
			BkShow();
		};
		_featSave = () =>
		{
			S.TodoOn = todoOn.Checked;
			S.TodoRollover = roll.Checked;
			S.TodoQuadrant = quad.Checked;
			S.TodoRemind = tRem.Checked;
			S.PomoLink = pomo.Checked;
			S.PomoMinutes = (int)pomoMin.Value;
			S.EvMulti = multi.Checked;
			S.EvPersist = persist.Checked;
			S.PersistEvery = (int)pEvery.Value;
			S.PersistMax = (int)pMax.Value;
			S.EvWorkday = workday.Checked;
			S.EvDefaultReminders = (from i in Enumerable.Range(0, defRem.Items.Count).Where(defRem.GetItemChecked)
				select EventEditForm.Choices[i]).ToList();
			S.AutoBackup = bk.Checked;
			S.BackupKeep = (int)keep.Value;
			S.BackupRecover = rec.Checked;
			Backup.SetRecover(rec.Checked);
			S.HookWarn = hw.Checked;
		};
		void BkDeps()
		{
			keep.Enabled = bk.Checked;
		}
		void BkShow()
		{
			List<FileInfo> list = Backup.List();
			bkInfo.Text = ((list.Count == 0) ? "还没有备份。备份保存在数据文件夹的 backups 里。" : $"共 {list.Count} 份，最新：{Backup.Label(list[0])}。备份保存在数据文件夹的 backups 里。");
		}
		static CheckBox Chk(string t)
		{
			return new CheckBox
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(3, 5, 3, 3)
			};
		}
		static FlowLayoutPanel Flow(Control[] c)
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.AutoSize = true;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.Margin = new Padding(0);
			flowLayoutPanel.Controls.AddRange(c);
			return flowLayoutPanel;
		}
		static Label L(string t)
		{
			return new Label
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(4, 7, 3, 0)
			};
		}
		void MultiDeps()
		{
			CheckedListBox checkedListBox = defRem;
			bool enabled = (persist.Enabled = multi.Checked);
			checkedListBox.Enabled = enabled;
			NumericUpDown numericUpDown = pEvery;
			enabled = (pMax.Enabled = multi.Checked && persist.Checked);
			numericUpDown.Enabled = enabled;
		}
		static NumericUpDown Num(int min, int max)
		{
			return new NumericUpDown
			{
				Minimum = min,
				Maximum = max,
				Width = 80
			};
		}
		static Label Tip(string t)
		{
			return new Label
			{
				AutoSize = true,
				ForeColor = Color.DimGray,
				MaximumSize = new Size(460, 0),
				Text = t
			};
		}
		void TodoDeps()
		{
			CheckBox checkBox = roll;
			CheckBox checkBox2 = quad;
			CheckBox checkBox3 = tRem;
			bool flag = (pomo.Enabled = todoOn.Checked);
			bool flag3 = (checkBox3.Enabled = flag);
			bool enabled = (checkBox2.Enabled = flag3);
			checkBox.Enabled = enabled;
			pomoMin.Enabled = todoOn.Checked && pomo.Checked;
		}
	}

	private void RestoreDialog()
	{
		List<FileInfo> list = Backup.List();
		if (list.Count == 0)
		{
			MessageBox.Show(this, "还没有备份。", "任我行日历");
			return;
		}
		using Form form = new Form
		{
			Text = "还原备份",
			StartPosition = FormStartPosition.CenterParent,
			AutoScaleMode = AutoScaleMode.Dpi,
			Font = Font,
			ClientSize = new Size(420, 320),
			MinimizeBox = false,
			MaximizeBox = false,
			ShowInTaskbar = false
		};
		ListBox listBox = new ListBox
		{
			Dock = DockStyle.Fill,
			IntegralHeight = false
		};
		foreach (FileInfo item in list)
		{
			listBox.Items.Add(Backup.Label(item));
		}
		listBox.SelectedIndex = 0;
		Label value = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = false,
			Height = 40,
			Padding = new Padding(6),
			Text = "选一份备份还原。还原前会先把当前数据另存一份，还原后任我行日历自动重启。"
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(6)
		};
		Button button = new Button
		{
			Text = "还原并重启",
			AutoSize = true,
			DialogResult = DialogResult.OK
		};
		Button button2 = new Button
		{
			Text = "取消",
			AutoSize = true,
			DialogResult = DialogResult.Cancel
		};
		flowLayoutPanel.Controls.AddRange(new Control[2] { button2, button });
		form.Controls.Add(listBox);
		form.Controls.Add(value);
		form.Controls.Add(flowLayoutPanel);
		form.AcceptButton = button;
		form.CancelButton = button2;
		if (form.ShowDialog(this) != DialogResult.OK || listBox.SelectedIndex < 0)
		{
			return;
		}
		try
		{
			S.Save();
			RestoreRequested?.Invoke(list[listBox.SelectedIndex].FullName);
		}
		catch (Exception ex)
		{
			Program.Log(ex);
			MessageBox.Show(this, "还原失败：" + ex.Message, "任我行日历");
		}
	}

	private void BuildFeatures2(Action<string> Page, Action<string> Section, Action<string, Control> Row, Action<Control> Full)
	{
		Page("视图与同步");
		Section("日程视图");
		CheckBox vOn = Chk("启用日程视图窗口（右键菜单“日程视图”，可设快捷键）");
		CheckBox vW = Chk("周视图（时间轴）");
		CheckBox vL = Chk("日程列表");
		CheckBox vY = Chk("年视图（标出班/休）");
		CheckBox vM = Chk("多月连续滚动");
		NumericUpDown listDays = Num(1, 366);
		NumericUpDown months = Num(2, 36);
		NumericUpDown hFrom = Num(0, 23);
		NumericUpDown hTo = Num(1, 24);
		Full(vOn);
		Full(Flow(new Control[4] { vW, vL, vY, vM }));
		Row("日程列表", Flow(new Control[3]
		{
			L("显示"),
			listDays,
			L("天")
		}));
		Row("多月视图", Flow(new Control[3]
		{
			L("显示"),
			months,
			L("个月")
		}));
		Row("周视图时间轴", Flow(new Control[4]
		{
			hFrom,
			L("点 到"),
			hTo,
			L("点")
		}));
		vOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			VDeps();
		};
		Section("快速添加");
		CheckBox qOn = Chk("启用快速添加（快捷键弹出输入框，用一句话添加日程）");
		Full(qOn);
		Full(Tip("默认快捷键 Ctrl+Alt+N（在“常规 → 快捷键”里改）。本地识别：今天/明天/后天、下周三、12月25日、3天后；上午9点、下午3点半、19:30；每天/每周/每月/每年/工作日；提前10分钟/1小时/1天。"));
		CheckBox aiOn = Chk("可选：AI 识别（OpenAI 兼容接口，自己填 Key，如 DeepSeek、通义千问、Kimi）");
		TextBox aiUrl = Box();
		TextBox aiKey = Box(300, pwd: true);
		TextBox aiModel = Box(160);
		Full(aiOn);
		Row("接口地址", aiUrl);
		Row("API Key", aiKey);
		Row("模型", aiModel);
		Full(Tip("AI 识别只在你点“AI 识别”按钮时把那一句话发给你填的接口；Key 只保存在本机，不会导出。"));
		qOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			QDeps();
		};
		aiOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			QDeps();
		};
		Section("WebDAV 同步（免账号，推荐坚果云）");
		CheckBox cOn = Chk("启用 CalDAV 双向同步（本地日程 ↔ 服务器日历）");
		TextBox cUrl = Box();
		TextBox cUser = Box(220);
		TextBox cPass = Box(220, pwd: true);
		NumericUpDown cMin = Num(5, 1440);
		Button cNow = new Button
		{
			Text = "立即同步",
			AutoSize = true
		};
		Label cStat = Tip("");
		CheckBox wOn = Chk("启用 WebDAV 同步（电脑和手机都填同一个网盘，自动互相合并）");
		TextBox wUrl = Box();
		TextBox wUser = Box(220);
		TextBox wPass = Box(220, pwd: true);
		NumericUpDown wMin = Num(5, 1440);
		Button wNow = new Button
		{
			Text = "立即同步",
			AutoSize = true
		};
		Label wStat = Tip("");
		Full(wOn);
		Row("服务器地址", wUrl);
		Row("账号", wUser);
		Row("应用密码", wPass);
		Row("自动同步", Flow(new Control[4]
		{
			L("每"),
			wMin,
			L("分钟"),
			wNow
		}));
		Full(wStat);
		Full(Tip("坚果云：网页版 → 账户信息 → 安全选项 → 添加应用 → 生成“应用密码”。地址填 https://dav.jianguoyun.com/dav/任我行日历/ 。删除的内容也会同步删除。"));
		wNow.Click += async (object? _, EventArgs _) =>
		{
			SaveDav();
			wNow.Enabled = false;
			wStat.Text = "同步中…";
			Label label = wStat;
			label.Text = await Dav.WebDavSync(S);
			wNow.Enabled = true;
		};
		wOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			WDeps();
		};
		Section("CalDAV 双向同步（飞书、钉钉、企业微信、QQ 邮箱、iCloud 等）");
		Full(cOn);
		Row("日历地址", cUrl);
		Row("账号", cUser);
		Row("密码/专用密码", cPass);
		Row("自动同步", Flow(new Control[4]
		{
			L("每"),
			cMin,
			L("分钟"),
			cNow
		}));
		Full(cStat);
		Full(Tip("在对应服务的设置里开启 CalDAV，复制“服务器地址/日历地址”、用户名和专用密码填到这里（iCloud 用 Apple ID 的 App 专用密码）。两边同时改了同一条日程时以服务器为准。农历重复只有任我行日历认识，服务器上显示为单次。"));
		cNow.Click += async (object? _, EventArgs _) =>
		{
			SaveDav();
			cNow.Enabled = false;
			cStat.Text = "同步中…";
			Label label = cStat;
			label.Text = await Dav.CalDavSync(S);
			cNow.Enabled = true;
		};
		cOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			CDeps();
		};
		Section("生日导入");
		CheckBox bOn = Chk("显示“导入生日”（从手机通讯录导出的名片文件 .vcf 导入，生成每年提醒的自定义节日）");
		Button bBtn = new Button
		{
			Text = "从名片文件导入生日…",
			AutoSize = true
		};
		Full(bOn);
		Row("导入", bBtn);
		Full(Tip("安卓版可以直接读取通讯录里的生日，也能把日程写进手机系统日历；电脑上没有系统通讯录/日历可写，所以用名片文件导入。"));
		bBtn.Click += (object? _, EventArgs _) =>
		{
			ImportVcf();
		};
		bOn.CheckedChanged += (object? _, EventArgs _) =>
		{
			bBtn.Enabled = bOn.Checked;
		};
		_featLoad = (Action)Delegate.Combine(_featLoad, (Action)(() =>
		{
			vOn.Checked = S.ViewsOn;
			vW.Checked = S.ViewWeek;
			vL.Checked = S.ViewList;
			vY.Checked = S.ViewYear;
			vM.Checked = S.ViewMonths;
			listDays.Value = Math.Clamp(S.ListDays, 1, 366);
			months.Value = Math.Clamp(S.MonthsCount, 2, 36);
			hFrom.Value = Math.Clamp(S.WeekFromHour, 0, 23);
			hTo.Value = Math.Clamp(S.WeekToHour, 1, 24);
			qOn.Checked = S.QuickAddOn;
			aiOn.Checked = S.AiOn;
			aiUrl.Text = S.AiUrl;
			aiKey.Text = Dav.Unprotect(S.AiKey);
			aiModel.Text = S.AiModel;
			wOn.Checked = S.WebDavOn;
			wUrl.Text = S.WebDavUrl;
			wUser.Text = S.WebDavUser;
			wPass.Text = (string.IsNullOrEmpty(S.WebDavPass) ? "" : "********");
			wMin.Value = Math.Clamp(S.WebDavMinutes, 5, 1440);
			wStat.Text = S.WebDavStatus;
			cOn.Checked = S.CalDavOn;
			cUrl.Text = S.CalDavUrl;
			cUser.Text = S.CalDavUser;
			cPass.Text = (string.IsNullOrEmpty(S.CalDavPass) ? "" : "********");
			cMin.Value = Math.Clamp(S.CalDavMinutes, 5, 1440);
			cStat.Text = S.CalDavStatus;
			bOn.Checked = S.BirthdayImport;
			bBtn.Enabled = bOn.Checked;
			VDeps();
			QDeps();
			WDeps();
			CDeps();
		}));
		_featSave = (Action)Delegate.Combine(_featSave, (Action)(() =>
		{
			S.ViewsOn = vOn.Checked;
			S.ViewWeek = vW.Checked;
			S.ViewList = vL.Checked;
			S.ViewYear = vY.Checked;
			S.ViewMonths = vM.Checked;
			S.ListDays = (int)listDays.Value;
			S.MonthsCount = (int)months.Value;
			S.WeekFromHour = (int)hFrom.Value;
			S.WeekToHour = Math.Max(S.WeekFromHour + 1, (int)hTo.Value);
			S.QuickAddOn = qOn.Checked;
			S.AiOn = aiOn.Checked;
			S.AiUrl = aiUrl.Text.Trim();
			S.AiKey = Dav.Protect(aiKey.Text.Trim());
			S.AiModel = aiModel.Text.Trim();
			SaveDav();
			S.BirthdayImport = bOn.Checked;
		}));
		static TextBox Box(int w = 300, bool pwd = false)
		{
			return new TextBox
			{
				Width = w,
				UseSystemPasswordChar = pwd
			};
		}
		void CDeps()
		{
			TextBox textBox = cUrl;
			TextBox textBox2 = cUser;
			TextBox textBox3 = cPass;
			NumericUpDown numericUpDown = cMin;
			bool flag = (cNow.Enabled = cOn.Checked);
			bool flag3 = (numericUpDown.Enabled = flag);
			bool flag5 = (textBox3.Enabled = flag3);
			bool enabled = (textBox2.Enabled = flag5);
			textBox.Enabled = enabled;
		}
		static CheckBox Chk(string t)
		{
			return new CheckBox
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(3, 5, 3, 3)
			};
		}
		static FlowLayoutPanel Flow(Control[] c)
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.AutoSize = true;
			flowLayoutPanel.WrapContents = false;
			flowLayoutPanel.Margin = new Padding(0);
			flowLayoutPanel.Controls.AddRange(c);
			return flowLayoutPanel;
		}
		static Label L(string t)
		{
			return new Label
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(4, 7, 3, 0)
			};
		}
		static NumericUpDown Num(int min, int max)
		{
			return new NumericUpDown
			{
				Minimum = min,
				Maximum = max,
				Width = 80
			};
		}
		void QDeps()
		{
			aiOn.Enabled = qOn.Checked;
			TextBox textBox = aiUrl;
			TextBox textBox2 = aiKey;
			bool flag = (aiModel.Enabled = qOn.Checked && aiOn.Checked);
			bool enabled = (textBox2.Enabled = flag);
			textBox.Enabled = enabled;
		}
		void SaveDav()
		{
			S.WebDavOn = wOn.Checked;
			S.WebDavUrl = wUrl.Text.Trim();
			S.WebDavUser = wUser.Text.Trim();
			if (wPass.Text != "********")
			{
				S.WebDavPass = Dav.Protect(wPass.Text);
			}
			S.WebDavMinutes = (int)wMin.Value;
			S.CalDavOn = cOn.Checked;
			S.CalDavUrl = cUrl.Text.Trim();
			S.CalDavUser = cUser.Text.Trim();
			if (cPass.Text != "********")
			{
				S.CalDavPass = Dav.Protect(cPass.Text);
			}
			S.CalDavMinutes = (int)cMin.Value;
		}
		static Label Tip(string t)
		{
			return new Label
			{
				AutoSize = true,
				ForeColor = Color.DimGray,
				MaximumSize = new Size(460, 0),
				Text = t
			};
		}
		void VDeps()
		{
			CheckBox checkBox = vW;
			CheckBox checkBox2 = vL;
			CheckBox checkBox3 = vY;
			CheckBox checkBox4 = vM;
			NumericUpDown numericUpDown = listDays;
			NumericUpDown numericUpDown2 = months;
			NumericUpDown numericUpDown3 = hFrom;
			bool flag = (hTo.Enabled = vOn.Checked);
			bool flag3 = (numericUpDown3.Enabled = flag);
			bool flag5 = (numericUpDown2.Enabled = flag3);
			bool flag7 = (numericUpDown.Enabled = flag5);
			bool flag9 = (checkBox4.Enabled = flag7);
			bool flag11 = (checkBox3.Enabled = flag9);
			bool enabled = (checkBox2.Enabled = flag11);
			checkBox.Enabled = enabled;
		}
		void WDeps()
		{
			TextBox textBox = wUrl;
			TextBox textBox2 = wUser;
			TextBox textBox3 = wPass;
			NumericUpDown numericUpDown = wMin;
			bool flag = (wNow.Enabled = wOn.Checked);
			bool flag3 = (numericUpDown.Enabled = flag);
			bool flag5 = (textBox3.Enabled = flag3);
			bool enabled = (textBox2.Enabled = flag5);
			textBox.Enabled = enabled;
		}
	}

	private void ImportVcf()
	{
		using OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = "名片文件 (*.vcf)|*.vcf|所有文件|*.*",
			Title = "选择通讯录导出的名片文件"
		};
		if (openFileDialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		int num = 0;
		try
		{
			string[] array = File.ReadAllText(openFileDialog.FileName).Replace("\r\n ", "").Replace("\n ", "")
				.Split(new string[1] { "BEGIN:VCARD" }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string obj in array)
			{
				string text = "";
				string text2 = "";
				string[] array2 = obj.Split('\n');
				for (int j = 0; j < array2.Length; j++)
				{
					string text3 = array2[j].TrimEnd('\r');
					int num2 = text3.IndexOf(':');
					if (num2 > 0)
					{
						string text4 = text3.Substring(0, num2).Split(';')[0].ToUpperInvariant();
						string text5 = text3.Substring(num2 + 1).Trim();
						if (text4 == "FN")
						{
							text = text5;
						}
						else if (text4 == "BDAY")
						{
							text2 = text5;
						}
					}
				}
				if (text.Length == 0 || text2.Length == 0)
				{
					continue;
				}
				Match match = Regex.Match(text2.Replace("-", ""), "^(\\d{4})?(\\d{2})(\\d{2})");
				if (!match.Success)
				{
					continue;
				}
				int num3 = (match.Groups[1].Success ? int.Parse(match.Groups[1].Value) : 0);
				int num4 = int.Parse(match.Groups[2].Value);
				int num5 = int.Parse(match.Groups[3].Value);
				if (num4 >= 1 && num4 <= 12 && num5 >= 1 && num5 <= 31)
				{
					string fn = text + "生日";
					if (!S.CustomFestivals.Any((CustomFest f) => f.Name == fn))
					{
						S.CustomFestivals.Add(new CustomFest
						{
							Name = fn,
							Month = num4,
							Day = num5,
							Year = ((num3 > 1900) ? num3 : 0),
							Remind = 1
						});
						num++;
					}
				}
			}
			S.CustomFestivals = S.CustomFestivals;
			S.Save();
			MessageBox.Show(this, (num > 0) ? $"已导入 {num} 个生日（自定义节日，提前 1 天提醒）。" : "没有找到带生日的联系人。", "任我行日历");
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "导入失败：" + ex.Message, "任我行日历");
		}
	}

	private void BuildFeatures3(Action<string> Page, Action<string> Section, Action<string, Control> Row, Action<Control> Full)
	{
		Button button = new Button
		{
			Text = "打开百宝箱…",
			AutoSize = true
		};
		button.Click += (object? _, EventArgs _) =>
		{
			PlusForm.ShowOnce(S);
		};
		Page("百宝箱");
		Full(Flow(new Control[2]
		{
			button,
			L("（右键任务栏时间 → 百宝箱，也可设快捷键）")
		}));
		Section("历法");
		CheckBox alm = Chk("历法补充（黄历页、百宝箱）");
		CheckBox a72 = Chk("七十二候");
		CheckBox aJ = Chk("数九");
		CheckBox aF = Chk("三伏");
		CheckBox aM = Chk("月相");
		CheckBox aT = Chk("节气精确到时分");
		Full(alm);
		Full(Flow(new Control[5] { a72, aJ, aF, aM, aT }));
		Section("排班与课程表");
		CheckBox sh = Chk("排班（大小周、做一休一、四班三倒等）");
		CheckBox shP = Chk("在日历格子左上角显示排班");
		CheckBox co = Chk("课程表（教学周）");
		CheckBox coR = Chk("上课前提醒");
		NumericUpDown coA = Num(0, 120);
		Full(sh);
		Full(shP);
		Full(co);
		Row("上课提醒", Flow(new Control[4]
		{
			coR,
			L("提前"),
			coA,
			L("分钟")
		}));
		Section("查询工具");
		CheckBox lk = Chk("吉日查询（按用途筛选，一键加入日程）");
		CheckBox dc = Chk("日期计算（相差天数、N 个工作日后）");
		CheckBox lv = Chk("拼假攻略");
		NumericUpDown lvMax = Num(1, 10);
		Full(lk);
		Full(dc);
		Row("拼假", Flow(new Control[4]
		{
			lv,
			L("最多请"),
			lvMax,
			L("天")
		}));
		Section("抢票提醒（12306 预售期 15 天）");
		CheckBox tk = Chk("抢票提醒");
		NumericUpDown tkA = Num(0, 120);
		CheckBox tkB = Chk("开售前一天晚上 8 点也提醒");
		Full(tk);
		Row("提前", Flow(new Control[2]
		{
			tkA,
			L("分钟提醒")
		}));
		Full(tkB);
		Section("早安 / 晚安语音简报");
		CheckBox br = Chk("每天语音简报（用“报时与播报”里选的声音）");
		CheckBox bm = Chk("早安");
		TextBox bmT = Hm();
		CheckBox be = Chk("晚安（播报明天）");
		TextBox beT = Hm();
		CheckBox bDate = Chk("日期");
		CheckBox bLun = Chk("农历和节日");
		CheckBox bWx = Chk("天气");
		CheckBox bDiff = Chk("比昨天冷/热几度");
		CheckBox bEv = Chk("日程和课程");
		CheckBox bTd = Chk("到期待办");
		CheckBox bHol = Chk("离下个假期还有几天");
		Button button2 = new Button
		{
			Text = "试听早安",
			AutoSize = true
		};
		Full(br);
		Row("时间", Flow(new Control[4] { bm, bmT, be, beT }));
		Row("内容", Flow(new Control[7] { bDate, bLun, bWx, bDiff, bEv, bTd, bHol }));
		Row("", button2);
		Section("习惯打卡");
		CheckBox hb = Chk("习惯打卡（连续天数、热力图）");
		CheckBox hbR = Chk("没打卡时提醒");
		TextBox hbT = Hm();
		Full(hb);
		Row("提醒", Flow(new Control[3]
		{
			hbR,
			L("每天"),
			hbT
		}));
		Section("桌面挂件");
		CheckBox dk = Chk("在桌面上显示挂件（半透明，双击记事）");
		CheckBox dM = Chk("月历");
		CheckBox dT = Chk("待办");
		CheckBox dC = Chk("倒计时");
		NumericUpDown dO = Num(30, 100);
		CheckBox dL = Chk("锁定位置");
		Full(dk);
		Row("显示", Flow(new Control[3] { dM, dT, dC }));
		Row("不透明度", Flow(new Control[3]
		{
			dO,
			L("%"),
			dL
		}));
		Section("副屏任务栏");
		CheckBox sc = Chk("多显示器时，副屏任务栏也显示任我行日历时钟");
		Full(sc);
		Full(Tip("系统时钟模式：副屏的系统时钟与主屏共用钩子，Windows 在副屏显示时钟时会一起变成任我行日历格式（Win11 需在任务栏设置里打开“在所有任务栏上显示时钟”）。独立时钟模式：任我行日历在每个副屏任务栏右侧另画一个。"));
		Section("打印与导出");
		CheckBox ex = Chk("打印月历、导出 Excel/CSV/PDF、发布 ICS");
		CheckBox icsA = Chk("自动发布 ICS 到文件（每 30 分钟）");
		TextBox icsP = new TextBox
		{
			Width = 260
		};
		Button button3 = new Button
		{
			Text = "选择…",
			AutoSize = true
		};
		Full(ex);
		Full(icsA);
		Row("ICS 文件", Flow(new Control[2] { icsP, button3 }));
		button3.Click += (object? _, EventArgs _) =>
		{
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Filter = "iCalendar (*.ics)|*.ics",
				FileName = "任我行日历.ics"
			};
			if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				icsP.Text = saveFileDialog.FileName;
			}
		};
		Full(Tip("把 ICS 文件放在坚果云、OneDrive 等同步盘里，用网盘的分享链接就能让手机日历、Outlook 订阅（只读）。私密日程不会发布。"));
		Section("密码锁");
		CheckBox lo = Chk("密码锁");
		CheckBox lN = Chk("锁记事本");
		CheckBox lP = Chk("锁私密日程（日程编辑里勾“私密日程”）");
		NumericUpDown lMin = Num(1, 120);
		Button button4 = new Button
		{
			Text = "设置/修改密码…",
			AutoSize = true
		};
		Label pwdInfo = L("");
		Full(lo);
		Full(Flow(new Control[2] { lN, lP }));
		Row("解锁后", Flow(new Control[2]
		{
			lMin,
			L("分钟内不再询问")
		}));
		Row("密码", Flow(new Control[2] { button4, pwdInfo }));
		Full(Tip("密码只以加盐哈希保存在本机，忘记密码可以在这里关掉密码锁再重新设置（需要输入旧密码）。数据文件本身不加密。"));
		button4.Click += (object? _, EventArgs _) =>
		{
			if (string.IsNullOrEmpty(S.LockHash) || Plus.Unlock(S, this))
			{
				string text = PlusForm.Prompt("设置密码", "新密码（至少 4 位）：", "");
				if (text.Length < 4)
				{
					if (text.Length > 0)
					{
						MessageBox.Show(this, "密码至少 4 位。", "任我行日历");
					}
				}
				else
				{
					string text2 = PlusForm.Prompt("设置密码", "再输入一次：", "");
					if (text != text2)
					{
						MessageBox.Show(this, "两次输入不一样。", "任我行日历");
					}
					else
					{
						string text3 = Convert.ToBase64String(Guid.NewGuid().ToByteArray());
						S.LockSalt = text3;
						S.LockHash = Plus.HashPwd(text, text3);
						S.Save();
						pwdInfo.Text = "已设置";
					}
				}
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			_featSave?.Invoke();
			SoundQueue.Speak(S, Plus.Brief(S, morning: true));
		};
		_featLoad = (Action)Delegate.Combine(_featLoad, (Action)(() =>
		{
			alm.Checked = S.AlmanacOn;
			a72.Checked = S.Alm72;
			aJ.Checked = S.AlmShuJiu;
			aF.Checked = S.AlmSanFu;
			aM.Checked = S.AlmMoon;
			aT.Checked = S.AlmTermTime;
			sh.Checked = S.ShiftOn;
			shP.Checked = S.ShiftOnPanel;
			co.Checked = S.CourseOn;
			coR.Checked = S.CourseRemind;
			coA.Value = Math.Clamp(S.CourseAhead, 0, 120);
			lk.Checked = S.LuckyOn;
			dc.Checked = S.DateCalcOn;
			lv.Checked = S.LeaveOn;
			lvMax.Value = Math.Clamp(S.LeaveMax, 1, 10);
			tk.Checked = S.TicketOn;
			tkA.Value = Math.Clamp(S.TicketAhead, 0, 120);
			tkB.Checked = S.TicketDayBefore;
			br.Checked = S.BriefOn;
			bm.Checked = S.BriefMorningOn;
			bmT.Text = S.BriefMorning;
			be.Checked = S.BriefEveningOn;
			beT.Text = S.BriefEvening;
			bDate.Checked = S.BriefDate;
			bLun.Checked = S.BriefLunar;
			bWx.Checked = S.BriefWeather;
			bDiff.Checked = S.BriefTempDiff;
			bEv.Checked = S.BriefEvents;
			bTd.Checked = S.BriefTodo;
			bHol.Checked = S.BriefHoliday;
			hb.Checked = S.HabitOn;
			hbR.Checked = S.HabitRemind;
			hbT.Text = S.HabitTime;
			dk.Checked = S.DeskOn;
			dM.Checked = S.DeskMonth;
			dT.Checked = S.DeskTodo;
			dC.Checked = S.DeskCountdown;
			dO.Value = Math.Clamp(S.DeskOpacity, 30, 100);
			dL.Checked = S.DeskLocked;
			sc.Checked = S.SecClockOn;
			ex.Checked = S.ExportOn;
			icsA.Checked = S.IcsPublish;
			icsP.Text = S.IcsPublishPath;
			lo.Checked = S.LockOn;
			lN.Checked = S.LockNotes;
			lP.Checked = S.LockPrivate;
			lMin.Value = Math.Clamp(S.LockMinutes, 1, 120);
			pwdInfo.Text = (string.IsNullOrEmpty(S.LockHash) ? "还没有设置" : "已设置");
		}));
		_featSave = (Action)Delegate.Combine(_featSave, (Action)(() =>
		{
			S.AlmanacOn = alm.Checked;
			S.Alm72 = a72.Checked;
			S.AlmShuJiu = aJ.Checked;
			S.AlmSanFu = aF.Checked;
			S.AlmMoon = aM.Checked;
			S.AlmTermTime = aT.Checked;
			S.ShiftOn = sh.Checked;
			S.ShiftOnPanel = shP.Checked;
			S.CourseOn = co.Checked;
			S.CourseRemind = coR.Checked;
			S.CourseAhead = (int)coA.Value;
			S.LuckyOn = lk.Checked;
			S.DateCalcOn = dc.Checked;
			S.LeaveOn = lv.Checked;
			S.LeaveMax = (int)lvMax.Value;
			S.TicketOn = tk.Checked;
			S.TicketAhead = (int)tkA.Value;
			S.TicketDayBefore = tkB.Checked;
			S.BriefOn = br.Checked;
			S.BriefMorningOn = bm.Checked;
			S.BriefMorning = HmOr(bmT, "07:30");
			S.BriefEveningOn = be.Checked;
			S.BriefEvening = HmOr(beT, "22:00");
			S.BriefDate = bDate.Checked;
			S.BriefLunar = bLun.Checked;
			S.BriefWeather = bWx.Checked;
			S.BriefTempDiff = bDiff.Checked;
			S.BriefEvents = bEv.Checked;
			S.BriefTodo = bTd.Checked;
			S.BriefHoliday = bHol.Checked;
			S.HabitOn = hb.Checked;
			S.HabitRemind = hbR.Checked;
			S.HabitTime = HmOr(hbT, "21:00");
			S.DeskOn = dk.Checked;
			S.DeskMonth = dM.Checked;
			S.DeskTodo = dT.Checked;
			S.DeskCountdown = dC.Checked;
			S.DeskOpacity = (int)dO.Value;
			S.DeskLocked = dL.Checked;
			S.SecClockOn = sc.Checked;
			S.ExportOn = ex.Checked;
			S.IcsPublish = icsA.Checked;
			S.IcsPublishPath = icsP.Text.Trim();
			S.LockOn = lo.Checked && !string.IsNullOrEmpty(S.LockHash);
			S.LockNotes = lN.Checked;
			S.LockPrivate = lP.Checked;
			S.LockMinutes = (int)lMin.Value;
		}));
		static CheckBox Chk(string t)
		{
			return new CheckBox
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(3, 5, 3, 3)
			};
		}
		static FlowLayoutPanel Flow(Control[] c)
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.AutoSize = true;
			flowLayoutPanel.WrapContents = true;
			flowLayoutPanel.Margin = new Padding(0);
			flowLayoutPanel.MaximumSize = new Size(480, 0);
			flowLayoutPanel.Controls.AddRange(c);
			return flowLayoutPanel;
		}
		static TextBox Hm(int w = 60)
		{
			return new TextBox
			{
				Width = w
			};
		}
		static string HmOr(TextBox b, string def)
		{
			if (TimeSpan.TryParse(b.Text.Trim(), out var result) && result.TotalHours < 24.0)
			{
				return $"{result.Hours:00}:{result.Minutes:00}";
			}
			return def;
		}
		static Label L(string t)
		{
			return new Label
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(4, 7, 3, 0)
			};
		}
		static NumericUpDown Num(int min, int max)
		{
			return new NumericUpDown
			{
				Minimum = min,
				Maximum = max,
				Width = 70
			};
		}
		static Label Tip(string t)
		{
			return new Label
			{
				AutoSize = true,
				ForeColor = Color.DimGray,
				MaximumSize = new Size(460, 0),
				Text = t
			};
		}
	}

	private void BuildFeatures4(Action<string> Page, Action<string> Section, Action<string, Control> Row, Action<Control> Full)
	{
		Page("生活助手");
		Section("证件和到期提醒");
		CheckBox doc = Chk("证件和到期提醒（身份证、驾照、护照、车险、年检、保修、会员续费…）");
		TextBox docA = new TextBox
		{
			Width = 90
		};
		TextBox docT = Hm();
		Full(doc);
		Row("提前", Flow(new Control[2]
		{
			docA,
			L("天提醒（逗号分隔），当天也提醒")
		}));
		Row("提醒时间", docT);
		Row("", Open("管理证件…", "docs"));
		Section("全屏时不打扰");
		CheckBox qt = Chk("全屏时不打扰");
		CheckBox qF = Chk("看视频、玩游戏、放 PPT（全屏或演示模式）");
		CheckBox qA = Chk("以下会议/共享软件运行时");
		TextBox qApps = new TextBox
		{
			Width = 300
		};
		CheckBox qFl = Chk("结束后补发弹窗和语音提醒");
		Full(qt);
		Full(qF);
		Full(qA);
		Row("程序名", qApps);
		Full(qFl);
		Full(Tip("免打扰时：整点/半点报时跳过；日程、待办、到期等弹窗和语音推迟，结束后补发；闹钟铃声照常响。Windows 没有提供“正在共享屏幕”的接口，所以共享屏幕按会议软件是否在运行来判断（程序名不带 .exe，逗号分隔）。"));
		Section("休息提醒");
		CheckBox rs = Chk("休息提醒（只计算连续使用电脑的时间，空闲时不计时）");
		CheckBox rSit = Chk("久坐");
		NumericUpDown rSitM = Num(10, 240);
		CheckBox rW = Chk("喝水");
		NumericUpDown rWM = Num(10, 240);
		CheckBox rE = Chk("护眼 20-20-20");
		NumericUpDown rEM = Num(5, 120);
		NumericUpDown rIdle = Num(1, 60);
		TextBox rFrom = Hm();
		TextBox rTo = Hm();
		CheckBox rWd = Chk("只在工作日");
		CheckBox rV = Chk("同时语音提醒");
		Full(rs);
		Row("久坐", Flow(new Control[4]
		{
			rSit,
			L("每"),
			rSitM,
			L("分钟")
		}));
		Row("喝水", Flow(new Control[4]
		{
			rW,
			L("每"),
			rWM,
			L("分钟")
		}));
		Row("护眼", Flow(new Control[4]
		{
			rE,
			L("每"),
			rEM,
			L("分钟（看 6 米外 20 秒）")
		}));
		Row("空闲", Flow(new Control[3]
		{
			L("键盘鼠标"),
			rIdle,
			L("分钟没动算离开，重新计时")
		}));
		Row("时间段", Flow(new Control[4]
		{
			rFrom,
			L("～"),
			rTo,
			rWd
		}));
		Full(rV);
		Section("发薪日和还款日");
		CheckBox pay = Chk("发薪日和还款日（结合法定节假日和调休）");
		TextBox payT = Hm();
		NumericUpDown payA = Num(0, 30);
		Full(pay);
		Row("提醒", Flow(new Control[4]
		{
			L("提前"),
			payA,
			L("天和当天的"),
			payT
		}));
		Row("", Open("管理发薪/还款日…", "pay"));
		Section("农历生日换算");
		CheckBox lr = Chk("按下面的规则把农历生日、纪念日换算成每年的公历日期");
		ComboBox lLeap = Combo(new string[2] { "闰月出生：每年都过平月（民间常见）", "闰月出生：有同一个闰月的年份过闰月，其余年份过平月" });
		ComboBox l30 = Combo(new string[2] { "生在三十、当年这个月只有廿九：提前到廿九（月末）", "生在三十、当年这个月只有廿九：顺延到下个月初一" });
		Full(lr);
		Row("闰月", lLeap);
		Row("大小月", l30);
		Full(Tip("用于倒计时（每年重复、农历）、农历每年重复的日程和自定义农历节日。闰月出生的倒计时在编辑时勾“闰月”。关掉则沿用旧规则（平月、取月末）。"));
		Section("右键复制日期");
		CheckBox cp = Chk("在日历上右键日期，一键复制");
		TextBox cpF = new TextBox
		{
			Multiline = true,
			Width = 300,
			Height = 120,
			ScrollBars = ScrollBars.Vertical,
			AcceptsReturn = true
		};
		Label cpPrev = Tip("");
		Button button = new Button
		{
			Text = "恢复默认格式",
			AutoSize = true
		};
		Full(cp);
		Row("格式（一行一个）", Flow(new Control[2] { cpF, button }));
		Full(cpPrev);
		Full(Tip("日期写法：yyyy 年、M/MM 月、d/dd 日、HH:mm 时间；字段：{星期} {周} {农历} {农历年} {干支} {生肖} {节气} {周数} {第几天}。"));
		Action prevT = Debounce(Prev, 150);
		cpF.TextChanged += (object? _, EventArgs _) =>
		{
			prevT();
		};
		Section("悬停预览");
		CheckBox hv = Chk("鼠标停在日历的日期上，预览当天");
		NumericUpDown hvD = Num(200, 3000);
		CheckBox hvE = Chk("日程");
		CheckBox hvA = Chk("黄历宜忌");
		CheckBox hvW = Chk("天气");
		hvD.Increment = 100m;
		Full(hv);
		Row("延迟", Flow(new Control[2]
		{
			hvD,
			L("毫秒")
		}));
		Row("显示", Flow(new Control[3] { hvE, hvA, hvW }));
		Section("快捷键唤出主窗口");
		CheckBox hk = Chk("启动时快捷键被其他程序占用，弹出提示");
		Full(Tip("唤出/隐藏日历面板的快捷键在 常规 → 快捷键 第一项“打开/关闭日历面板”，可自定义；保存设置时也会提示冲突。"));
		Full(hk);
		Section("定时关机 / 重启 / 睡眠（仅电脑版）");
		CheckBox pw = Chk("定时");
		ComboBox pwA = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 70
		};
		ComboBox.ObjectCollection items = pwA.Items;
		object[] names = Power.Names;
		items.AddRange(names);
		pwA.SelectedIndex = 0;
		RadioButton pwOnce = new RadioButton
		{
			Text = "一次",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(3, 6, 3, 0)
		};
		RadioButton pwDaily = new RadioButton
		{
			Text = "每天",
			AutoSize = true,
			Margin = new Padding(3, 6, 3, 0)
		};
		DateTimePicker pwDate = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd",
			Width = 110
		};
		TextBox pwT = Hm();
		CheckBox pwW = Chk("到点前 1 分钟语音提示（可以取消）");
		Full(Flow(new Control[2] { pw, pwA }));
		Row("时间", Flow(new Control[4] { pwOnce, pwDate, pwDaily, pwT }));
		Full(pwW);
		Full(Tip("到点前 1 分钟弹出倒计时窗口，可以“取消”或“立即执行”。“一次”执行或取消后自动关闭此开关。"));
		pwOnce.CheckedChanged += (object? _, EventArgs _) =>
		{
			pwDate.Enabled = pwOnce.Checked;
		};
		Section("宝宝月龄和孕周");
		CheckBox bb = Chk("宝宝月龄 / 孕周（日历上显示，百宝箱里管理）");
		CheckBox bV = Chk("疫苗提醒");
		CheckBox bC = Chk("产检提醒");
		NumericUpDown bA = Num(0, 30);
		TextBox bT = Hm();
		Full(bb);
		Row("提醒", Flow(new Control[6]
		{
			bV,
			bC,
			L("提前"),
			bA,
			L("天和当天的"),
			bT
		}));
		Row("", Open("管理宝宝/孕期…", "baby"));
		Full(Tip("疫苗按国家免疫规划疫苗儿童免疫程序（2026 年版），产检按中华医学会《孕前和孕期保健指南》的常规时间。仅供参考，以医生和接种门诊的安排为准。"));
		Section("倒数日置顶");
		CheckBox pin = Chk("把倒数日 / 纪念日置顶到任务栏（{倒计时} 字段和悬停卡片）");
		NumericUpDown pinN = Num(1, 5);
		Full(pin);
		Row("悬停卡片最多显示", Flow(new Control[2]
		{
			pinN,
			L("个")
		}));
		Full(Tip("在 倒计时 里给某一项勾“在任务栏 / 悬停卡片显示”就会置顶。安卓版显示在常驻通知里。"));
		_featLoad = (Action)Delegate.Combine(_featLoad, (Action)(() =>
		{
			doc.Checked = S.DocOn;
			docA.Text = S.DocAheads;
			docT.Text = S.DocTime;
			qt.Checked = S.QuietOn;
			qF.Checked = S.QuietFullscreen;
			qA.Checked = S.QuietAppsOn;
			qApps.Text = S.QuietApps;
			qFl.Checked = S.QuietFlush;
			rs.Checked = S.RestOn;
			rSit.Checked = S.RestSit;
			rSitM.Value = Math.Clamp(S.RestSitMin, 10, 240);
			rW.Checked = S.RestWater;
			rWM.Value = Math.Clamp(S.RestWaterMin, 10, 240);
			rE.Checked = S.RestEye;
			rEM.Value = Math.Clamp(S.RestEyeMin, 5, 120);
			rIdle.Value = Math.Clamp(S.RestIdle, 1, 60);
			rFrom.Text = S.RestFrom;
			rTo.Text = S.RestTo;
			rWd.Checked = S.RestWorkday;
			rV.Checked = S.RestVoice;
			pay.Checked = S.PayOn;
			payT.Text = S.PayTime;
			payA.Value = Math.Clamp(S.PayAhead, 0, 30);
			lr.Checked = S.LunarRuleOn;
			lLeap.SelectedIndex = Math.Clamp(S.LunarLeapRule, 0, 1);
			l30.SelectedIndex = Math.Clamp(S.Lunar30Rule, 0, 1);
			cp.Checked = S.CopyOn;
			cpF.Text = (string.IsNullOrWhiteSpace(S.CopyFormats) ? "yyyy-MM-dd\nyyyy/M/d\nyyyy年M月d日\nyyyy年M月d日 {星期}\n农历{农历}\n{农历年}{农历}\n{干支}\nyyyyMMdd" : S.CopyFormats).Replace("\r", "").Replace("\n", "\r\n");
			Prev();
			hv.Checked = S.HoverOn;
			hvD.Value = Math.Clamp(S.HoverDelay, 200, 3000);
			hvE.Checked = S.HoverEvents;
			hvA.Checked = S.HoverAlmanac;
			hvW.Checked = S.HoverWeather;
			_wk.Checked = S.WeekInfoOn;
			_wkM.SelectedIndex = Math.Clamp(S.WeekNumMode, 0, 2);
			_wkStart.Enabled = _wkM.SelectedIndex == 2;
			if (DateTime.TryParseExact((S.WeekNumStart ?? "").Trim(), "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateTime wkStartDt))
			{
				try { _wkStart.Value = wkStartDt; } catch { }
			}
			_wkN.Checked = S.WeekShowNum;
			_wkD.Checked = S.ShowDayOfYear;
			_wkP.Checked = S.ShowYearPct;
			hk.Checked = S.HotkeyConflictTip;
			pw.Checked = S.PowerOn;
			pwA.SelectedIndex = Math.Clamp(S.PowerAction, 0, 2);
			pwDaily.Checked = S.PowerDaily;
			pwOnce.Checked = !S.PowerDaily;
			pwT.Text = S.PowerTime;
			pwW.Checked = S.PowerWarn;
			try
			{
				pwDate.Value = ((DateTime.TryParse(S.PowerDate, out var result) && result >= DateTime.Today) ? result : DateTime.Today);
			}
			catch
			{
			}
			pwDate.Enabled = !S.PowerDaily;
			bb.Checked = S.BabyOn;
			bV.Checked = S.BabyVaccine;
			bC.Checked = S.BabyCheckup;
			bA.Value = Math.Clamp(S.BabyAhead, 0, 30);
			bT.Text = S.BabyTime;
			pin.Checked = S.PinOn;
			pinN.Value = Math.Clamp(S.PinMax, 1, 5);
		}));
		_featSave = (Action)Delegate.Combine(_featSave, (Action)(() =>
		{
			S.DocOn = doc.Checked;
			List<int> list = Life.Aheads(docA.Text);
			S.DocAheads = ((list.Count > 0) ? string.Join(",", list) : "30,7");
			S.DocTime = HmOr(docT, "09:00");
			S.QuietOn = qt.Checked;
			S.QuietFullscreen = qF.Checked;
			S.QuietAppsOn = qA.Checked;
			S.QuietApps = qApps.Text.Trim();
			S.QuietFlush = qFl.Checked;
			S.RestOn = rs.Checked;
			S.RestSit = rSit.Checked;
			S.RestSitMin = (int)rSitM.Value;
			S.RestWater = rW.Checked;
			S.RestWaterMin = (int)rWM.Value;
			S.RestEye = rE.Checked;
			S.RestEyeMin = (int)rEM.Value;
			S.RestIdle = (int)rIdle.Value;
			S.RestFrom = HmOr(rFrom, "09:00");
			S.RestTo = HmOr(rTo, "18:00");
			S.RestWorkday = rWd.Checked;
			S.RestVoice = rV.Checked;
			S.PayOn = pay.Checked;
			S.PayTime = HmOr(payT, "09:00");
			S.PayAhead = (int)payA.Value;
			S.LunarRuleOn = lr.Checked;
			S.LunarLeapRule = lLeap.SelectedIndex;
			S.Lunar30Rule = l30.SelectedIndex;
			S.CopyOn = cp.Checked;
			string text = cpF.Text.Replace("\r", "").Trim();
			S.CopyFormats = ((text == "yyyy-MM-dd\nyyyy/M/d\nyyyy年M月d日\nyyyy年M月d日 {星期}\n农历{农历}\n{农历年}{农历}\n{干支}\nyyyyMMdd") ? "" : text);
			S.HoverOn = hv.Checked;
			S.HoverDelay = (int)hvD.Value;
			S.HoverEvents = hvE.Checked;
			S.HoverAlmanac = hvA.Checked;
			S.HoverWeather = hvW.Checked;
			S.WeekInfoOn = _wk.Checked;
			S.WeekNumMode = _wkM.SelectedIndex;
			if (_wkM.SelectedIndex == 2)
			{
				S.WeekNumStart = _wkStart.Value.ToString("yyyy-MM-dd");
			}
			S.WeekShowNum = _wkN.Checked;
			S.ShowDayOfYear = _wkD.Checked;
			S.ShowYearPct = _wkP.Checked;
			S.HotkeyConflictTip = hk.Checked;
			S.PowerOn = pw.Checked;
			S.PowerAction = pwA.SelectedIndex;
			S.PowerDaily = pwDaily.Checked;
			S.PowerTime = HmOr(pwT, "23:30");
			S.PowerDate = pwDate.Value.ToString("yyyy-MM-dd");
			S.PowerWarn = pwW.Checked;
			if (S.PowerOn && !Power.Next(S, DateTime.Now).HasValue)
			{
				S.PowerOn = false;
				MessageBox.Show(this, "定时关机的时间已经过了，没有开启。", "任我行日历");
			}
			S.BabyOn = bb.Checked;
			S.BabyVaccine = bV.Checked;
			S.BabyCheckup = bC.Checked;
			S.BabyAhead = (int)bA.Value;
			S.BabyTime = HmOr(bT, "09:00");
			S.PinOn = pin.Checked;
			S.PinMax = (int)pinN.Value;
		}));
		static CheckBox Chk(string t)
		{
			return new CheckBox
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(3, 5, 3, 3)
			};
		}
		static ComboBox Combo(string[] items2)
		{
			ComboBox comboBox = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = 240
			};
			comboBox.Items.AddRange(items2);
			comboBox.SelectedIndex = 0;
			return comboBox;
		}
		static FlowLayoutPanel Flow(Control[] c)
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel();
			flowLayoutPanel.AutoSize = true;
			flowLayoutPanel.WrapContents = true;
			flowLayoutPanel.Margin = new Padding(0);
			flowLayoutPanel.MaximumSize = new Size(480, 0);
			flowLayoutPanel.Controls.AddRange(c);
			return flowLayoutPanel;
		}
		static TextBox Hm(int w = 60)
		{
			return new TextBox
			{
				Width = w
			};
		}
		static string HmOr(TextBox b, string def)
		{
			if (TimeSpan.TryParse(b.Text.Trim(), out var result) && result.TotalHours < 24.0)
			{
				return $"{result.Hours:00}:{result.Minutes:00}";
			}
			return def;
		}
		static Label L(string t)
		{
			return new Label
			{
				Text = t,
				AutoSize = true,
				Margin = new Padding(4, 7, 3, 0)
			};
		}
		static NumericUpDown Num(int min, int max)
		{
			return new NumericUpDown
			{
				Minimum = min,
				Maximum = max,
				Width = 70
			};
		}
		Button Open(string t, string page)
		{
			Button button2 = new Button();
			button2.Text = t;
			button2.AutoSize = true;
			button2.Click += (object? _, EventArgs _) =>
			{
				_featSave?.Invoke();
				PlusForm.ShowOnce(S, page);
			};
			return button2;
		}
		void Prev()
		{
			DateTime d = DateTime.Today;
			cpPrev.Text = "今天预览：" + string.Join("\u3000", from x in (from x in cpF.Lines
					select x.Trim() into x
					where x.Length > 0
					select x).Take(6)
				select Life.Format(x, d));
		}
		static Label Tip(string t)
		{
			return new Label
			{
				AutoSize = true,
				ForeColor = Color.DimGray,
				MaximumSize = new Size(460, 0),
				Text = t
			};
		}
	}

	private int VoiceIdx()
	{
		if (_voice.SelectedIndex != 1)
		{
			return (_voice.SelectedIndex == 2) ? 1 : 0;
		}
		return 2;
	}

	public void WarmPages()
	{
		if (IsHandleCreated)
		{
			_warmPages?.Invoke();
		}
	}

	private static void MakeHandles(Control c)
	{
		if (!c.IsHandleCreated)
		{
			_ = c.Handle;
		}
		foreach (Control control in c.Controls)
		{
			MakeHandles(control);
		}
	}

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern nint GetWL64(nint h, int i);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	private static extern nint SetWL64(nint h, int i, nint v);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
	private static extern int GetWL32(nint h, int i);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
	private static extern int SetWL32(nint h, int i, int v);

	private static nint GetWL(nint h, int i)
	{
		if (IntPtr.Size != 8)
		{
			return new IntPtr(GetWL32(h, i));
		}
		return GetWL64(h, i);
	}

	private static nint SetWL(nint h, int i, nint v)
	{
		if (IntPtr.Size != 8)
		{
			return new IntPtr(SetWL32(h, i, ((IntPtr)v).ToInt32()));
		}
		return SetWL64(h, i, v);
	}

	[DllImport("user32.dll")]
	private static extern nint SendMessage(nint h, int msg, nint wp, nint lp);

	[DllImport("user32.dll")]
	private static extern bool RedrawWindow(nint h, nint rc, nint rgn, uint f);

	private void Composite(bool on)
	{
		if (!IsHandleCreated)
		{
			return;
		}
		try
		{
			long num = ((IntPtr)GetWL(Handle, -20)).ToInt64();
			long num2 = (on ? (num | 0x2000000) : (num & -33554433));
			if (num2 != num)
			{
				SetWL(Handle, -20, new IntPtr(num2));
			}
			if (on)
			{
				if (_compOff == null)
				{
					_compOff = new Timer
					{
						Interval = 600
					};
				}
				_compOff.Stop();
				_compOff.Tick -= CompTick;
				_compOff.Tick += CompTick;
				_compOff.Start();
			}
		}
		catch
		{
		}
	}

	public void CompositeDone()
	{
		_compOff?.Stop();
		Composite(on: false);
	}

	private void CompTick(object sender, EventArgs e)
	{
		_compOff.Stop();
		Composite(on: false);
	}

	private static void Redraw(Control c, bool on)
	{
		if (c != null && c.IsHandleCreated)
		{
			SendMessage(c.Handle, 11, on ? 1 : IntPtr.Zero, IntPtr.Zero);
			if (on)
			{
				RedrawWindow(c.Handle, IntPtr.Zero, IntPtr.Zero, 1413u);
			}
		}
	}

	private static void Dbl(Control c)
	{
		try
		{
			typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(c, true);
		}
		catch
		{
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			foreach (Timer debouncer in _debouncers)
			{
				debouncer.Dispose();
			}
			_debouncers.Clear();
			_compOff?.Dispose();
		}
		base.Dispose(disposing);
		if (disposing)
		{
			_secFont?.Dispose();
			_secFont = null;
		}
	}

	private Action Debounce(Action a, int ms)
	{
		Timer tm = new Timer
		{
			Interval = ms
		};
		_debouncers.Add(tm);
		tm.Tick += (object? _, EventArgs _) =>
		{
			tm.Stop();
			try
			{
				a();
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		};
		return () =>
		{
			tm.Stop();
			tm.Start();
		};
	}

	public void PrepareShow()
	{
		if (!Parked)
		{
			Composite(on: true);
		}
		try
		{
			_prepare?.Invoke();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		try
		{
			Update();
		}
		catch
		{
		}
	}

	protected override void OnVisibleChanged(EventArgs e)
	{
		if (!Visible)
		{
			Parked = false;
		}
		if (Visible && !Parked)
		{
			Composite(on: true);
		}
		base.OnVisibleChanged(e);
	}

	public void Stealth(bool on)
	{
		if (IsHandleCreated)
		{
			long num = ((IntPtr)GetWL(Handle, -20)).ToInt64();
			num = (on ? ((num | 0x80) & -262145) : (num & -129));
			SetWL(Handle, -20, new IntPtr(num));
			Text = (on ? "" : "任我行日历 设置");
		}
	}

	public void Reload(string status)
	{
		Stealth(on: false);
		_statusLbl.Text = "当前状态：" + status;
		_load?.Invoke();
	}

	public void NoteForeground()
	{
		try
		{
			nint foregroundWindow = GetForegroundWindow();
			if (foregroundWindow != (IsHandleCreated ? Handle : IntPtr.Zero))
			{
				_prevFg = foregroundWindow;
			}
		}
		catch
		{
		}
	}

	public bool Park(bool giveBackFocus)
	{
		if (!IsHandleCreated || !Visible || WindowState != FormWindowState.Normal || Environment.OSVersion.Version < new Version(6, 2))
		{
			return false;
		}
		try
		{
			if (giveBackFocus && Form.ActiveForm == this)
			{
				nint num = ((_prevFg != IntPtr.Zero && IsWindow(_prevFg) && IsWindowVisible(_prevFg)) ? _prevFg : FindWindow("Shell_TrayWnd", null));
				if (num == IntPtr.Zero || !SetForegroundWindow(num) || GetForegroundWindow() == Handle)
				{
					return false;
				}
			}
			Parked = true;
			Cloak(on: true);
			Stealth(on: true);
			Tab(show: false);
			Location = new Point(-32000, -32000);
			return true;
		}
		catch (Exception e)
		{
			Program.Log(e);
			Parked = false;
			Cloak(on: false);
			return false;
		}
	}

	public bool Unpark(Point at)
	{
		if (!Parked)
		{
			return false;
		}
		if (!OnCurrentDesktop())
		{
			Hide();
			return false;
		}
		Parked = false;
		Location = at;
		Stealth(on: false);
		Tab(show: true);
		Cloak(on: false);
		Activate();
		_warmPages?.Invoke();
		return true;
	}

	private void Cloak(bool on)
	{
		try
		{
			int v = (on ? 1 : 0);
			DwmSetWindowAttribute(Handle, 13, ref v, 4);
		}
		catch
		{
		}
	}

	private void Tab(bool show)
	{
		try
		{
			if (_taskbar == null)
			{
				ITaskbarList taskbarList = (ITaskbarList)new CTaskbarList();
				taskbarList.HrInit();
				_taskbar = taskbarList;
			}
			ITaskbarList taskbarList2 = (ITaskbarList)_taskbar;
			if (show)
			{
				taskbarList2.AddTab(Handle);
			}
			else
			{
				taskbarList2.DeleteTab(Handle);
			}
		}
		catch
		{
		}
	}

	private bool OnCurrentDesktop()
	{
		try
		{
			int on;
			return ((IVirtualDesktopManager)new CVirtualDesktopManager()).IsWindowOnCurrentVirtualDesktop(Handle, out on) != 0 || on != 0;
		}
		catch
		{
			return true;
		}
	}

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint h);

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint h);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint h);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindow(string cls, string name);

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint h, int attr, ref int v, int size);

	public void CloseForReal()
	{
		_reallyClose = true;
		Close();
	}

	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		FitToScreen();
	}

	protected override void OnDpiChanged(DpiChangedEventArgs e)
	{
		base.OnDpiChanged(e);
		BeginInvoke(FitToScreen);
	}

	private void FitToScreen()
	{
		try
		{
			Rectangle workingArea = Screen.FromControl(this).WorkingArea;
			int num = Math.Min(Width, workingArea.Width - 16);
			int num2 = Math.Min(Height, workingArea.Height - 16);
			if (MinimumSize.Width > num || MinimumSize.Height > num2)
			{
				MinimumSize = new Size(Math.Min(MinimumSize.Width, num), Math.Min(MinimumSize.Height, num2));
			}
			Size = new Size(num, num2);
			Location = new Point(workingArea.Left + Math.Max(0, (workingArea.Width - num) / 2), workingArea.Top + Math.Max(0, (workingArea.Height - num2) / 2));
		}
		catch
		{
		}
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if (!_reallyClose && e.CloseReason == CloseReason.UserClosing)
		{
			e.Cancel = true;
			if (!Park(giveBackFocus: true))
			{
				Hide();
				Stealth(on: true);
			}
			Hidden?.Invoke();
		}
		else
		{
			base.OnFormClosing(e);
		}
	}

	public void ApplyUiTheme()
	{
		UiTheme.Apply(this);
		_tabs?.ApplyUiTheme();
		Invalidate(true);
	}

	public SettingsForm(AppSettings s, string status)
	{
		S = s;
		SuspendLayout();
		Text = "任我行日历 设置";
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = true;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9f);
		ClientSize = new Size(700, 760);
		MinimumSize = new Size(520, 400);
		Icon = AppIcon;
		UiTheme.Apply(this);
		UiSidebarTabs tabs = new UiSidebarTabs
		{
			Dock = DockStyle.Fill
		};
		_tabs = tabs;
		Dbl(tabs);
		Dbl(this);
		List<Action> prepFits = new List<Action>();
		List<TableLayoutPanel> tables = new List<TableLayoutPanel>();
		TableLayoutPanel t = null;
		List<(TableLayoutPanel t, Label l)> wraps = new List<(TableLayoutPanel, Label)>();
		List<Action> fits = new List<Action>();
		List<Action> softFits = new List<Action>();
		List<Action> warmFits = new List<Action>();
		List<Action> staleMarks = new List<Action>();
		Page("任务栏时钟");
		TableLayoutPanel clockT = t;
		_mode.Items.AddRange(new object[2] { "嵌入任务栏（推荐，Win7/Win10 原生、StartAllBack 都可用）", "覆盖在系统时钟上" });
		_pos.Items.AddRange(new object[2] { "任务栏最右边", "托盘图标左侧" });
		_color.Items.AddRange(new object[3] { "跟随系统", "白色", "黑色" });
		_week.Items.AddRange(new object[2] { "周一", "周日" });
		_statusLbl = new Label
		{
			Text = "当前状态：" + status,
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(3, 0, 3, 8)
		};
		Full(_statusLbl);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		flowLayoutPanel.Controls.AddRange(new Control[2] { _kSys, _kOwn });
		Row("时钟模式", flowLayoutPanel);
		Label c = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(600, 0),
			Margin = new Padding(3, 0, 3, 6),
			Text = "系统时钟：直接让 Windows 自带的右下角时钟显示自定义内容（第一行、第二行），Win7 ~ Win11 原生任务栏都可用；系统的短日期/时间格式会一起改变，退出任我行日历时自动还原。\n独立时钟：任我行日历自己画时钟，可自定义字体、颜色和天气图标。\n时钟样式中的星期均为全称（星期一～星期日）；第二行的 {周数} 与本页「周数和年进度」里的「周数」同步，关闭时不显示。"
		};
		Full(c);
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true,
			Margin = new Padding(0),
			MaximumSize = new Size(500, 0)
		};
		Font presetFont = new Font(UiFont.Name, 8f);
		flowLayoutPanel2.Disposed += (object? _, EventArgs _) =>
		{
			presetFont.Dispose();
		};
		// 时钟样式：星期一律用全称（星期一～星期日），第二行末尾统一加入与本页「周数和年进度」同步的 {周数}；不再包含农历日字段
		// 时钟样式：两行都含星期字段时，仅保留第一行的星期（{星期}/{星期全}/dddd）
		(string, string)[] presets = new (string, string)[9]
		{
			("HH:mm {星期}", "yyyy-M-d {周数}"),
			("HH:mm {星期}", "M月d日 {周数}"),
			("tt h:mm:ss", "yyyy/M/d {星期} {周数}"),
			("HH:mm:ss dddd {节日}", "yyyy年M月d日 {周数}"),
			("HH:mm:ss", "M月d日 {星期} {周数}"),
			("HH:mm:ss", "yyyy-M-d {周数}"),
			("tt h:mm:ss", "M月d日 {星期} {周数}"),
			("HH:mm:ss {星期} {节日}", "yyyy-M-d {周数}"),
			("M月d日HH:mm:ss", "{星期} {天气}{图标}{温度} {周数}")
		};
		for (int num = 0; num < presets.Length; num++)
		{
			(string, string) tuple = presets[num];
			string a = tuple.Item1;
			string b = tuple.Item2;
			Button button = new Button
			{
				AutoSize = true,
				Text = SysClock.Preview(a, DateTime.Now) + "\n" + SysClock.Preview(b, DateTime.Now, timeLine: false),
				Margin = new Padding(2),
				Font = presetFont
			};
			button.Click += (object? _, EventArgs _) =>
			{
				_line1.Text = a;
				_line2.Text = b;
			};
			flowLayoutPanel2.Controls.Add(button);
		}
		Row("时钟样式", flowLayoutPanel2);
		_hour12.Items.AddRange(new object[2] { "24 小时制（15:30）", "12 小时制（下午 3:30）" });
		Row("时间制式", _hour12);
		Row("第一行", _line1);
		Row("第二行", _line2);
		Full(_sysPrev);
		Action prevT = Debounce(Prev, 150);
		_line1.TextChanged += (object? _, EventArgs _) =>
		{
			prevT();
		};
		_line2.TextChanged += (object? _, EventArgs _) =>
		{
			prevT();
		};
		int count = t.Controls.Count;
		FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		LinkLabel linkLabel = new LinkLabel
		{
			Text = "还原 Windows 默认格式",
			AutoSize = true,
			Margin = new Padding(12, 7, 0, 0)
		};
		linkLabel.Click += (object? _, EventArgs _) =>
		{
			if (MessageBox.Show(this, "把任务栏时钟的时间、日期格式和“显示秒数”恢复为 Windows 默认（" + SysClock.LocaleDefault("sShortTime") + "  " + SysClock.LocaleDefault("sShortDate") + "）？\n\n适合以前的版本退出后格式没有还原的情况。若当前选的是“自定义”，保存后仍会显示自定义格式。", "任我行日历", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
			{
				SysClock.ResetToWindowsDefault(S);
				_sDef.Checked = true;
				MessageBox.Show(this, "已恢复为 Windows 默认格式。", "任我行日历");
			}
		};
		flowLayoutPanel3.Controls.AddRange(new Control[3] { _sDef, _sCus, linkLabel });
		Row("系统时钟样式", flowLayoutPanel3);
		FlowLayoutPanel flowLayoutPanel4 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		LinkLabel linkLabel2 = new LinkLabel
		{
			Text = "闪烁位置",
			AutoSize = true,
			Margin = new Padding(3, 7, 8, 0)
		};
		linkLabel2.Click += (object? _, EventArgs _) =>
		{
			S.SysHitX = (int)_hitX.Value;
			S.SysHitW = (int)_hitW.Value;
			SysClock.Flash(S);
		};
		LinkLabel linkLabel3 = new LinkLabel
		{
			Text = "重置",
			AutoSize = true,
			Margin = new Padding(3, 7, 12, 0)
		};
		linkLabel3.Click += (object? _, EventArgs _) =>
		{
			_hitX.Value = 0m;
			_hitW.Value = 0m;
		};
		flowLayoutPanel4.Controls.AddRange(new Control[6]
		{
			linkLabel2,
			linkLabel3,
			new Label
			{
				Text = "位置",
				AutoSize = true,
				Margin = new Padding(3, 7, 2, 0)
			},
			_hitX,
			new Label
			{
				Text = "大小",
				AutoSize = true,
				Margin = new Padding(10, 7, 2, 0)
			},
			_hitW
		});
		Row("微调响应区域", flowLayoutPanel4);
		_hitX.ValueChanged += (object? _, EventArgs _) =>
		{
			S.SysHitX = (int)_hitX.Value;
		};
		_hitW.ValueChanged += (object? _, EventArgs _) =>
		{
			S.SysHitW = (int)_hitW.Value;
		};
		Full(_autoCover);
		Full(_sysClick);
		Full(_clockMenu);
		Full(_sysIcon);
		FlowLayoutPanel flowLayoutPanel5 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		LinkLabel linkLabel4 = new LinkLabel
		{
			Text = "重置",
			AutoSize = true,
			Margin = new Padding(3, 7, 12, 0)
		};
		linkLabel4.Click += (object? _, EventArgs _) =>
		{
			_icX.Value = 0m;
			_icY.Value = 0m;
		};
		_icX.ValueChanged += (object? _, EventArgs _) =>
		{
			S.SysIconX = (int)_icX.Value;
		};
		_icY.ValueChanged += (object? _, EventArgs _) =>
		{
			S.SysIconY = (int)_icY.Value;
		};
		flowLayoutPanel5.Controls.AddRange(new Control[5]
		{
			linkLabel4,
			new Label
			{
				Text = "左右",
				AutoSize = true,
				Margin = new Padding(3, 7, 2, 0)
			},
			_icX,
			new Label
			{
				Text = "上下",
				AutoSize = true,
				Margin = new Padding(10, 7, 2, 0)
			},
			_icY
		});
		Row("微调图标位置", flowLayoutPanel5);
		for (int num2 = count; num2 < t.Controls.Count; num2++)
		{
			_sysRows.Add(t.Controls[num2]);
		}
		int count2 = t.Controls.Count;
		Row("显示模式", _mode);
		Row("位置", _pos);
		for (int num3 = count2; num3 < t.Controls.Count; num3++)
		{
			_ownRows.Add(t.Controls[num3]);
		}
		_kSys.CheckedChanged += (object? _, EventArgs _) =>
		{
			Kind();
			void Kind()
			{
				clockT.SuspendLayout();
				foreach (Control sysRow in _sysRows)
				{
					sysRow.Visible = _kSys.Checked;
				}
				foreach (Control ownRow in _ownRows)
				{
					ownRow.Visible = !_kSys.Checked;
				}
				clockT.ResumeLayout(performLayout: true);
			}
		};
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "日期时间用 yyyy MM dd HH mm ss；字段用花括号：{星期} {星期全} {温度} {天气} {城市} {空气} {AQI} {紫外线} {预警} {节日} {干支} {生肖} {周数} {年第几天} {年进度} {更新}（天气刷新时间） {倒计时}（计时器或勾选了“任务栏显示”的倒计时） {图标}（天气图标 ☀）。第一行和第二行都含星期时仅保留第一行。"
		});
		ComboBox.ObjectCollection items = _font.Items;
		object[] names = FontCache.Names;
		items.AddRange(names);
		_font.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
		_font.AutoCompleteSource = AutoCompleteSource.ListItems;
		_font.Dock = DockStyle.None;
		Button button2 = new Button
		{
			Text = "选择字体…",
			AutoSize = true
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			using FontDialog fontDialog = new FontDialog
			{
				ShowEffects = false,
				AllowVerticalFonts = false,
				FontMustExist = true,
				MinSize = 6,
				MaxSize = 20
			};
			try
			{
				fontDialog.Font = new Font(string.IsNullOrWhiteSpace(_font.Text) ? UiFont.Name : _font.Text, (float)_size.Value);
			}
			catch
			{
			}
			if (fontDialog.ShowDialog(this) == DialogResult.OK)
			{
				_font.Text = fontDialog.Font.Name;
				_size.Value = (decimal)Math.Clamp(Math.Round(fontDialog.Font.SizeInPoints * 2f) / 2.0, (double)_size.Minimum, (double)_size.Maximum);
			}
		};
		FlowLayoutPanel flowLayoutPanel6 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel6.Controls.AddRange(new Control[2] { _font, button2 });
		Row("字体", flowLayoutPanel6);
		Row("第一行字号", _size);
		Row("文字颜色", _color);
		FlowLayoutPanel flowLayoutPanel7 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button c2 = ColorBtn(() => _c1, (int v) =>
		{
			_c1 = v;
		});
		flowLayoutPanel7.Controls.AddRange(new Control[3]
		{
			c2,
			ResetBtn(c2, (int v) =>
			{
				_c1 = v;
			}),
			_bold1
		});
		Row("第一行样式", flowLayoutPanel7);
		FlowLayoutPanel flowLayoutPanel8 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button c3 = ColorBtn(() => _c2, (int v) =>
		{
			_c2 = v;
		});
		flowLayoutPanel8.Controls.AddRange(new Control[5]
		{
			new Label
			{
				Text = "字号",
				AutoSize = true,
				Margin = new Padding(3, 8, 3, 3)
			},
			_size2,
			c3,
			ResetBtn(c3, (int v) =>
			{
				_c2 = v;
			}),
			_bold2
		});
		Row("第二行样式", flowLayoutPanel8);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Text = "第二行字号填 0 表示与第一行相同；“默认”恢复为上面的文字颜色。"
		});
		_wkM.Items.AddRange(new string[3] { "ISO 周数（周一起始，跨年周算到多数天所在的年）", "周日起始（1 月 1 日所在的周为第 1 周）", "自定义开始日期（该日为第 1 周的第 1 天）" });
		_wkM.SelectedIndex = 0;
		Section("周数和年进度");
		_wkM.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			// 只有选「自定义开始日期」时日期选择器才可用，避免误改
			_wkStart.Enabled = _wkM.SelectedIndex == 2;
		};
		Full(_wk);
		Row("周数算法", _wkM);
		Row("开始日期", _wkStart);
		FlowLayoutPanel wkRow = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		wkRow.Controls.AddRange(new Control[3] { _wkN, _wkD, _wkP });
		Row("显示", wkRow);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "「自定义开始日期」：以所选日期为第 1 周的第 1 天，每 7 天一周（跨年连续编号），只影响周数显示，不影响其他功能。显示在面板顶部日期右边、任务栏悬停卡片里；任务栏格式里可用 {周数} {年第几天} {年进度}。"
		});
		Page("日历面板");
		Section("外观");
		ComboBox.ObjectCollection items2 = _pFont.Items;
		names = FontCache.Names;
		items2.AddRange(names);
		_pFont.Width = 260;
		_pFont.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
		_pFont.AutoCompleteSource = AutoCompleteSource.ListItems;
		Row("面板字体", _pFont);
		FlowLayoutPanel flowLayoutPanel9 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel9.Controls.AddRange(new Control[2]
		{
			_pZoom,
			new Label
			{
				Text = "%（文字和面板一起放大缩小，70–160）",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(3, 8, 3, 3)
			}
		});
		Row("文字大小", flowLayoutPanel9);
		FlowLayoutPanel flowLayoutPanel10 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel10.Controls.AddRange(new Control[2] { _scene, _sceneAnim });
		_scene.CheckedChanged += (object? _, EventArgs _) =>
		{
			_sceneAnim.Enabled = _scene.Checked;
		};
		Row("天气背景", flowLayoutPanel10);
		FlowLayoutPanel prClock = ColorRow(() => _pClock, (int v) =>
		{
			_pClock = v;
		});
		FlowLayoutPanel prText = ColorRow(() => _pText, (int v) =>
		{
			_pText = v;
		});
		FlowLayoutPanel prSub = ColorRow(() => _pSub, (int v) =>
		{
			_pSub = v;
		});
		FlowLayoutPanel prAcc = ColorRow(() => _pAccent, (int v) =>
		{
			_pAccent = v;
		});
		Section("颜色");
		Row("大时钟颜色", prClock);
		Row("主文字颜色", prText);
		Row("次要文字颜色", prSub);
		Row("强调色", prAcc);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "强调色用于今天/选中日期、按钮和标签下划线；“默认”跟随系统深浅色主题。下次打开面板生效。"
		});
		Section("其他");
		Row("水平微调 (px)", _offset);
		Row("每周起始", _week);
		FlowLayoutPanel flowLayoutPanel11 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_city.Width = 260;
		_city.PlaceholderText = "城市/区县/街道/道路，如：杭州西湖区文三路";
		Button search = new Button
		{
			Text = "搜索",
			AutoSize = true
		};
		Button locate = new Button
		{
			Text = "定位",
			AutoSize = true
		};
		flowLayoutPanel11.Controls.AddRange(new Control[3] { _city, search, locate });
		locate.Click += async (object? _, EventArgs _) =>
		{
			try
			{
				locate.Enabled = false;
				locate.Text = "定位中…";
				_results.Items.Clear();
				Weather.Place place = await Weather.LocateAsync();
				if (place == null)
				{
					MessageBox.Show(this, "定位失败。请打开 Windows 设置→隐私和安全性→位置，并允许桌面应用访问位置；或者直接搜索地名。", "任我行日历");
				}
				else
				{
					_places = new List<Weather.Place> { place };
					_results.Items.Add(place.Name + "  —  " + place.Detail);
					_results.SelectedIndex = 0;
					_city.Text = place.Name;
					_auto.Checked = true;
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "定位失败：" + ex.Message, "任我行日历");
			}
			finally
			{
				locate.Enabled = true;
				locate.Text = "定位";
			}
		};
		Page("天气");
		Section("位置");
		Row("天气位置", flowLayoutPanel11);
		FlowLayoutPanel flowLayoutPanel12 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button amapTest = new Button
		{
			Text = "测试",
			AutoSize = true
		};
		flowLayoutPanel12.Controls.AddRange(new Control[2] { _amap, amapTest });
		amapTest.Click += async (object? _, EventArgs _) =>
		{
			string k = _amap.Text.Trim();
			if (k.Length == 0)
			{
				MessageBox.Show(this, "Key 为空：地名解析和搜索将使用 OpenStreetMap。", "任我行日历");
			}
			else
			{
				amapTest.Enabled = false;
				amapTest.Text = "测试中…";
				string text = await Amap.TestAsync(k);
				amapTest.Enabled = true;
				amapTest.Text = "测试";
				if (text == null)
				{
					Amap.Key = k;
				}
				MessageBox.Show(this, (text == null) ? "高德 Key 可用，搜索已改用高德。点“保存”后永久生效。" : ("Key 不可用：" + text + "\n请确认创建的是“Web服务”类型的 Key。"), "任我行日历");
			}
		};
		Row("高德 Key", flowLayoutPanel12);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "填了高德 Key 后，定位地名、街道和城市搜索都改用高德（国内网络更快，名称与地图 App 一致）；留空或 Key 出错时自动用 OpenStreetMap。申请：lbs.amap.com → 控制台 → 应用管理 → 创建新应用 → 添加 Key，服务平台选“Web服务”。"
		});
		_results.DropDownWidth = 520;
		_results.Width = 380;
		Row("搜索结果", _results);
		FlowLayoutPanel flowLayoutPanel13 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		FlowLayoutPanel flowLayoutPanel14 = new FlowLayoutPanel
		{
			AutoSize = true,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false
		};
		Button button3 = new Button
		{
			Text = "添加城市…",
			AutoSize = true
		};
		Button button4 = new Button
		{
			Text = "删除",
			AutoSize = true
		};
		Button button5 = new Button
		{
			Text = "上移",
			AutoSize = true
		};
		flowLayoutPanel14.Controls.AddRange(new Control[3] { button3, button4, button5 });
		flowLayoutPanel13.Controls.AddRange(new Control[2] { _cityList, flowLayoutPanel14 });
		Row("更多城市", flowLayoutPanel13);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "最多 10 个。添加后在日历面板点实时天气里的城市名即可切换；任务栏仍显示上面的天气位置。"
		});
		button3.Click += (object? _, EventArgs _) =>
		{
			if (_cities.Count >= 10)
			{
				MessageBox.Show(this, $"最多添加 {10} 个城市。", "任我行日历");
				return;
			}
			using AddCityDialog addCityDialog = new AddCityDialog();
			if (addCityDialog.ShowDialog(this) == DialogResult.OK && addCityDialog.Result != null)
			{
				SavedCity result = addCityDialog.Result;
				string name = result.Name;
				int num9 = 2;
				while (_cities.Any((SavedCity savedCity) => savedCity.Name == name))
				{
					name = result.Name + num9++;
				}
				_cities.Add(new SavedCity
				{
					Name = name,
					Lat = result.Lat,
					Lon = result.Lon
				});
				RefreshCityList();
			}
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			int selectedIndex = _cityList.SelectedIndex;
			if (selectedIndex >= 0)
			{
				_cities.RemoveAt(selectedIndex);
				RefreshCityList();
			}
		};
		button5.Click += (object? _, EventArgs _) =>
		{
			int selectedIndex = _cityList.SelectedIndex;
			if (selectedIndex > 0)
			{
				List<SavedCity> cities = _cities;
				int index = selectedIndex - 1;
				List<SavedCity> cities2 = _cities;
				int index2 = selectedIndex;
				SavedCity value4 = _cities[selectedIndex];
				SavedCity value5 = _cities[selectedIndex - 1];
				cities[index] = value4;
				cities2[index2] = value5;
				RefreshCityList();
				_cityList.SelectedIndex = selectedIndex - 1;
			}
		};
		_cities = S.Cities.Select((SavedCity savedCity) => new SavedCity
		{
			Name = savedCity.Name,
			Lat = savedCity.Lat,
			Lon = savedCity.Lon
		}).ToList();
		RefreshCityList();
		FlowLayoutPanel flowLayoutPanel15 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button refresh = new Button
		{
			Text = "立即刷新天气",
			AutoSize = true
		};
		flowLayoutPanel15.Controls.AddRange(new Control[3] { _interval, refresh, _wxStatus });
		_interval.Width = 110;
		_interval.Items.AddRange(new object[8] { "每 10 分钟", "每 15 分钟", "每 30 分钟", "每 1 小时", "每 2 小时", "每 3 小时", "每 6 小时", "仅手动刷新" });
		Row("天气更新", flowLayoutPanel15);
		Section("更新与数据源");
		ComboBox.ObjectCollection items3 = _wxSrc.Items;
		names = WxSources.SourceNames;
		items3.AddRange(names);
		FlowLayoutPanel flowLayoutPanel16 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel16.Controls.AddRange(new Control[2] { _wxSrc, _wxStrict });
		Row("天气源", flowLayoutPanel16);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(470, 0),
			Text = "自动：国内位置以中央气象台（国家站实况 + 官方 7 天预报 + 空气质量，与天气地图同源）为主，国外以 Open-Meteo 为主；两个源同时获取，一个连不上自动用另一个，并互相补齐 15 天预报、31 天历史、降水概率和紫外线。"
		});
		FlowLayoutPanel flowLayoutPanel17 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button urlTest = new Button
		{
			Text = "测试",
			AutoSize = true
		};
		flowLayoutPanel17.Controls.AddRange(new Control[2] { _wxUrl, urlTest });
		Row("自定义接口", flowLayoutPanel17);
		urlTest.Click += async (object? _, EventArgs _) =>
		{
			string u = _wxUrl.Text.Trim();
			if (u.Length == 0)
			{
				MessageBox.Show(this, "请先填写接口地址。\n例如自建的 Open-Meteo：http://192.168.1.10:8080/v1/forecast\n或带占位符：https://example.com/forecast?latitude={lat}&longitude={lon}&{query}", "任我行日历");
				return;
			}
			double la = ((S.Lat == 0.0) ? 39.9 : S.Lat);
			double lo = ((S.Lon == 0.0) ? 116.4 : S.Lon);
			urlTest.Enabled = false;
			urlTest.Text = "测试中…";
			try
			{
				CityWx cityWx = await OpenMeteo.FetchAsync("测试", la, lo, u, "自定义接口");
				MessageBox.Show(this, cityWx.Ok ? $"接口可用：当前 {Math.Round(cityWx.Temp)}℃ {Weather.Text(cityWx.Code)}，预报 {cityWx.Days.Count} 天。\n把“天气源”选为“自定义接口”并保存后生效。" : "接口有返回，但没有可用的天气数据。", "任我行日历");
			}
			catch (Exception e)
			{
				MessageBox.Show(this, "接口不可用：" + Paths.NetError(e) + "\n\n实际请求：" + OpenMeteo.BuildUrl(u, la, lo), "任我行日历");
			}
			finally
			{
				urlTest.Enabled = true;
				urlTest.Text = "测试";
			}
		};
		FlowLayoutPanel flowLayoutPanel18 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button stFind = new Button
		{
			Text = "查找",
			AutoSize = true
		};
		flowLayoutPanel18.Controls.AddRange(new Control[3] { _nmcSt, _nmcQ, stFind });
		Row("气象台站点", flowLayoutPanel18);
		stFind.Click += (object? _, EventArgs _) =>
		{
			string text = _nmcQ.Text.Trim();
			string keep = ((_nmcSt.SelectedIndex <= 0 || _nmcSt.SelectedIndex >= _nmcItems.Count) ? "" : _nmcItems[_nmcSt.SelectedIndex]?.Code);
			List<Nmc.Station> list = ((text.Length > 0) ? Nmc.Search(text) : (from x in Nmc.NearestN(S.Lat, S.Lon, 20)
				select x.st).ToList());
			if (list.Count == 0)
			{
				MessageBox.Show(this, "没有找到这个站点。站点一般以区县名命名，如“道里”“昌平”“鄞州”。", "任我行日历");
			}
			else
			{
				FillStations(list, keep);
				_nmcSt.SelectedIndex = Math.Min(1, _nmcSt.Items.Count - 1);
				_nmcSt.DroppedDown = true;
			}
		};
		_nmcQ.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				stFind.PerformClick();
			}
		};
		FlowLayoutPanel flowLayoutPanel19 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button cmaTest = new Button
		{
			Text = "测试",
			AutoSize = true
		};
		flowLayoutPanel19.Controls.AddRange(new Control[4] { _cmaOn, _cmaKey, _cmaPwd, cmaTest });
		Row("中国气象数据网", flowLayoutPanel19);
		LinkLabel linkLabel5 = new LinkLabel
		{
			AutoSize = true,
			MaximumSize = new Size(470, 0),
			Margin = new Padding(3, 0, 3, 4),
			Text = "用中国气象数据网“位置服务接口”的格点实况（按经纬度，比站点更贴近你的位置）覆盖当前温度、湿度、风和天气；预报仍来自上面的天气源。需要先在 data.cma.cn 申请 API 账号（免费，审核通过后可用）。点此打开申请页面。"
		};
		linkLabel5.LinkArea = new LinkArea(linkLabel5.Text.Length - 8, 8);
		linkLabel5.LinkClicked += (object? _, LinkLabelLinkClickedEventArgs _) =>
		{
			try
			{
				Process.Start(new ProcessStartInfo("https://data.cma.cn/weatherGis/interface/interfaceIndex")
				{
					UseShellExecute = true
				})?.Dispose();
			}
			catch
			{
			}
		};
		Full(linkLabel5);
		cmaTest.Click += async (object? _, EventArgs _) =>
		{
			if (_cmaKey.Text.Trim().Length == 0 || _cmaPwd.Text.Length == 0)
			{
				MessageBox.Show(this, "请填写 API 账号和密码。", "任我行日历");
			}
			else
			{
				double lat = ((S.Lat == 0.0) ? 39.9 : S.Lat);
				double lon = ((S.Lon == 0.0) ? 116.4 : S.Lon);
				cmaTest.Enabled = false;
				cmaTest.Text = "测试中…";
				string text = await Cma.TestAsync(_cmaKey.Text.Trim(), _cmaPwd.Text, lat, lon);
				cmaTest.Enabled = true;
				cmaTest.Text = "测试";
				MessageBox.Show(this, (text == null) ? "账号可用。勾选“启用”并保存后，当前天气改用中国气象数据网的实况。" : ("不可用：" + text), "任我行日历");
				if (text == null)
				{
					_cmaOn.Checked = true;
				}
			}
		};
		Full(_srcStatus);
		_loadSrc = () =>
		{
			IEnumerable<Nmc.Station> list;
			if (!Nmc.Covers(S.Lat, S.Lon))
			{
				IEnumerable<Nmc.Station> enumerable = Enumerable.Empty<Nmc.Station>();
				list = enumerable;
			}
			else
			{
				list = from x in Nmc.NearestN(S.Lat, S.Lon, 15)
					select x.st;
			}
			FillStations(list, S.NmcStation);
			ShowSrc();
			void ShowSrc()
			{
				List<string> list2 = new List<string>();
				if (Weather.Ok && Weather.Source.Length > 0)
				{
					list2.Add("当前数据：" + Weather.Source + (Weather.FromCache ? "（上次缓存，还没联网成功）" : ""));
				}
				if (Weather.Station.Length > 0)
				{
					list2.Add("站点：" + Weather.Station);
				}
				if (Net.Route.Length > 0)
				{
					list2.Add("网络：" + Net.Route);
				}
				if (Cma.LastError.Length > 0 && S.CmaEnabled)
				{
					list2.Add("中国气象数据网：" + Cma.LastError);
				}
				_srcStatus.Text = string.Join("\u3000", list2);
			}
		};
		FlowLayoutPanel flowLayoutPanel20 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel20.Controls.AddRange(new Control[4] { _alert, _quake, _alertPop, _alertVoice });
		Section("灾害预警");
		Row("提醒内容", flowLayoutPanel20);
		_alertLevel.Items.AddRange(new object[4] { "全部（含蓝色）", "黄色及以上", "橙色及以上", "仅红色" });
		Button button6 = new Button
		{
			Text = "预警管理…",
			AutoSize = true
		};
		button6.Click += (object? _, EventArgs _) =>
		{
			AlertManagerForm.ShowOnce(S);
		};
		FlowLayoutPanel flowLayoutPanel21 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		flowLayoutPanel21.Controls.AddRange(new Control[2] { _alertLevel, button6 });
		Row("显示等级", flowLayoutPanel21);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "在“预警管理”里可以忽略单条预警、屏蔽某一类预警（如大风），查看历史预警。地震信息不受等级限制。"
		});
		Row("日程天气", _evWx);
		Button button7 = new Button
		{
			Text = "打开天气详情…",
			AutoSize = true
		};
		button7.Click += (object? _, EventArgs _) =>
		{
			WxDetailForm.ShowOnce(S);
		};
		Row("天气详情", button7);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "天气详情：气压、能见度、日出日落、短时降水（每 15 分钟）、24 小时曲线、空气质量（PM2.5/PM10/臭氧等）、12 项生活指数、今日时辰吉凶。也可在日历面板“未来15天天气”底部或“更多”里打开；字号跟随“日历面板缩放”。"
		});
		FlowLayoutPanel flowLayoutPanel22 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_voice.Items.AddRange(new object[3] { "中文语音（Windows，推荐）", "仅提示音（不播报）", "中文语音 + 提示音" });
		_voice.Width = 210;
		Button button8 = new Button
		{
			Text = "试听整点",
			AutoSize = true
		};
		Button button9 = new Button
		{
			Text = "试听半点",
			AutoSize = true
		};
		flowLayoutPanel22.Controls.AddRange(new Control[3] { _voice, button8, button9 });
		Page("报时与播报");
		Section("整点报时");
		Row("报时声音", flowLayoutPanel22);
		for (int num4 = 0; num4 < 24; num4++)
		{
			_chFrom.Items.Add($"{num4:00}:00");
			_chTo.Items.Add($"{num4:00}:00");
		}
		FlowLayoutPanel flowLayoutPanel23 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel23.Controls.AddRange(new Control[4]
		{
			_chFrom,
			new Label
			{
				Text = "至",
				AutoSize = true,
				Margin = new Padding(4, 7, 4, 0)
			},
			_chTo,
			new Label
			{
				Text = "只在此时段内报时，可跨夜",
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(6, 7, 0, 0)
			}
		});
		Row("报时时段", flowLayoutPanel23);
		button8.Click += (object? _, EventArgs _) =>
		{
			Chime.PlayTime(new AppSettings
			{
				ChimeVoice = VoiceIdx(),
				BroadcastVoice = Math.Max(0, _bvoice.SelectedIndex)
			}, DateTime.Now.Hour, 0);
		};
		button9.Click += (object? _, EventArgs _) =>
		{
			Chime.PlayTime(new AppSettings
			{
				ChimeVoice = VoiceIdx(),
				BroadcastVoice = Math.Max(0, _bvoice.SelectedIndex)
			}, DateTime.Now.Hour, 30);
		};
		for (int num5 = 5; num5 <= 23; num5++)
		{
			_wsTime.Items.Add($"{num5:00}:00");
			_wsTime.Items.Add($"{num5:00}:30");
		}
		_wsDays.Items.AddRange(new object[3] { "只播今天", "今天 + 未来3天", "今天 + 未来7天" });
		FlowLayoutPanel flowLayoutPanel24 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button button10 = new Button
		{
			Text = "试听",
			AutoSize = true
		};
		flowLayoutPanel24.Controls.AddRange(new Control[4] { _wsDaily, _wsTime, _wsDays, button10 });
		Section("天气播报");
		Row("定时播报", flowLayoutPanel24);
		FlowLayoutPanel flowLayoutPanel25 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true,
			MaximumSize = new Size(470, 0),
			Margin = new Padding(0)
		};
		flowLayoutPanel25.Controls.AddRange(new Control[3] { _chimeWx, _chimeAlert, _wsMusic });
		Row("", flowLayoutPanel25);
		Button button11 = new Button
		{
			Text = "选择音乐…",
			AutoSize = true
		};
		Button bgmReset = new Button
		{
			Text = "恢复内置",
			AutoSize = true
		};
		FlowLayoutPanel flowLayoutPanel26 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true,
			MaximumSize = new Size(470, 0),
			Margin = new Padding(0)
		};
		flowLayoutPanel26.Controls.AddRange(new Control[6]
		{
			_bgmName,
			button11,
			bgmReset,
			new Label
			{
				Text = "音量",
				AutoSize = true,
				Margin = new Padding(8, 7, 0, 0)
			},
			_bgmVol,
			_bgmVolText
		});
		Row("背景音乐", flowLayoutPanel26);
		_bgmVol.ValueChanged += (object? _, EventArgs _) =>
		{
			_bgmVolText.Text = _bgmVol.Value + "%";
		};
		button11.Click += (object? _, EventArgs _) =>
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "选择播报背景音乐",
				Filter = "音乐文件 (*.mp3;*.wav)|*.mp3;*.wav|所有文件|*.*"
			};
			try
			{
				if (File.Exists(_bgmFile))
				{
					openFileDialog.InitialDirectory = Path.GetDirectoryName(_bgmFile);
				}
				else
				{
					openFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
				}
			}
			catch
			{
			}
			if (openFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				Cursor = Cursors.WaitCursor;
				bool flag2 = WeatherVoice.TryMusic(openFileDialog.FileName, out string error);
				Cursor = Cursors.Default;
				if (!flag2)
				{
					MessageBox.Show(this, "这个文件不能用作背景音乐：" + error, "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
				}
				else
				{
					try
					{
						string text = Path.Combine(Paths.Dir, "bgm_custom" + Path.GetExtension(openFileDialog.FileName).ToLowerInvariant());
						string[] array = new string[2] { "bgm_custom.mp3", "bgm_custom.wav" };
						foreach (string path in array)
						{
							string text2 = Path.Combine(Paths.Dir, path);
							if (text2 != text && File.Exists(text2))
							{
								File.Delete(text2);
							}
						}
						File.Copy(openFileDialog.FileName, text, overwrite: true);
						_bgmFile = text;
					}
					catch
					{
						_bgmFile = openFileDialog.FileName;
					}
					_bgmCustomName = Path.GetFileName(openFileDialog.FileName);
					ShowBgm();
					_bgmName.Text = _bgmCustomName;
					_wsMusic.Checked = true;
				}
			}
		};
		bgmReset.Click += (object? _, EventArgs _) =>
		{
			_bgmFile = "";
			_bgmCustomName = "";
			ShowBgm();
		};
		_showBgm = () =>
		{
			ShowBgm();
			if (!string.IsNullOrEmpty(_bgmCustomName) && !string.IsNullOrEmpty(_bgmFile))
			{
				_bgmName.Text = _bgmCustomName;
			}
		};
		ComboBox.ObjectCollection items4 = _bvoice.Items;
		names = WeatherVoice.BroadcastVoices;
		items4.AddRange(names);
		Row("播报声音", _bvoice);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "所有播报统一使用 Windows 内置中文语音，清晰可懂、无需联网。"
		});
		Section("日程提醒");
		FlowLayoutPanel flowLayoutPanel27 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		Button tryEv = new Button
		{
			Text = "试听",
			AutoSize = true
		};
		int[] aheadMins = AheadMins;
		foreach (int num6 in aheadMins)
		{
			_evAhead.Items.Add((num6 == 0) ? "不提前，到点提醒" : $"提前 {num6} 分钟再提醒一次");
		}
		_evAhead.Width = 200;
		flowLayoutPanel27.Controls.AddRange(new Control[2] { _evAhead, tryEv });
		Row("语音播报", _evVoice);
		Row("提前提醒", flowLayoutPanel27);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Text = "用上面选的“播报声音”读出日程时间和内容，例如“日程提醒，现在是下午3点整，部门例会”。关闭后只弹窗并响一声。"
		});
		_evVoice.CheckedChanged += (object? _, EventArgs _) =>
		{
			tryEv.Enabled = _evVoice.Checked;
		};
		Section("闹钟");
		for (int num7 = 1; num7 <= 5; num7++)
		{
			_alarmRounds.Items.Add($"响 {num7} 轮");
		}
		aheadMins = SnoozeMins;
		foreach (int value in aheadMins)
		{
			_alarmSnooze.Items.Add($"{value} 分钟");
		}
		Button button12 = new Button
		{
			Text = "管理闹钟…",
			AutoSize = true
		};
		button12.Click += (object? _, EventArgs _) =>
		{
			AlarmService.RequestOpen();
		};
		FlowLayoutPanel flowLayoutPanel28 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		flowLayoutPanel28.Controls.AddRange(new Control[2] { _alarmOn, button12 });
		Row("闹钟", flowLayoutPanel28);
		Row("语音播报", _alarmVoice);
		FlowLayoutPanel flowLayoutPanel29 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		flowLayoutPanel29.Controls.AddRange(new Control[3]
		{
			_alarmRounds,
			new Label
			{
				Text = "稍后提醒",
				AutoSize = true,
				Margin = new Padding(10, 7, 3, 0)
			},
			_alarmSnooze
		});
		Row("响铃", flowLayoutPanel29);
		Full(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(460, 0),
			Text = "一轮 = 铃声 + 中文语音读出闹钟时间、名称和详情（用上面选的“播报声音”）。闹钟、日程提醒和整点报时同时到点时，先报时，报完再响闹钟和提醒。"
		});
		tryEv.Click += (object? _, EventArgs _) =>
		{
			int num9 = AheadMins[Math.Max(0, _evAhead.SelectedIndex)];
			TimeSpan timeOfDay = DateTime.Now.AddMinutes((num9 != 0) ? num9 : 0).TimeOfDay;
			string text = ((num9 == 0) ? ("日程提醒，现在是" + AppCore.SpokenTime(DateTime.Now.TimeOfDay) + "，部门例会。") : $"日程提醒，{num9}分钟后，{AppCore.SpokenTime(timeOfDay)}，部门例会。");
			WeatherVoice.Speak(new AppSettings
			{
				BroadcastVoice = Math.Max(0, _bvoice.SelectedIndex)
			}, text, music: false);
		};
		button10.Click += (object? _, EventArgs _) =>
		{
			int future = (new int[3] { 0, 3, 7 })[Math.Max(0, _wsDays.SelectedIndex)];
			WeatherVoice.Speak(new AppSettings
			{
				BroadcastVoice = Math.Max(0, _bvoice.SelectedIndex),
				WeatherMusic = _wsMusic.Checked,
				BgmFile = _bgmFile,
				BgmVolume = _bgmVol.Value
			}, WeatherVoice.Script(Weather.Main, future));
		};
		BuildFeatures(Page, Section, Row, Full);
		BuildFeatures2(Page, Section, Row, Full);
		BuildFeatures3(Page, Section, Row, Full);
		BuildFeatures4(Page, Section, Row, Full);
		Page("常规");
		Section("快捷键");
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			AutoSize = true,
			ColumnCount = 4,
			Margin = new Padding(0)
		};
		(string, string)[] actions = HotkeyManager.Actions;
		for (int num = 0; num < actions.Length; num++)
		{
			(string, string) tuple2 = actions[num];
			string item = tuple2.Item1;
			string item2 = tuple2.Item2;
			HotkeyBox hotkeyBox = new HotkeyBox
			{
				Width = 120,
				Margin = new Padding(2, 2, 10, 2)
			};
			_hk[item] = hotkeyBox;
			bool flag = HotkeyManager.IsEnabled?.Invoke(item) ?? true;
			hotkeyBox.Enabled = flag;
			tableLayoutPanel.Controls.Add(new Label
			{
				Text = (flag ? item2 : (item2 + "（已关闭）")),
				AutoSize = true,
				Margin = new Padding(0, 6, 4, 0),
				ForeColor = (flag ? SystemColors.ControlText : SystemColors.GrayText)
			});
			tableLayoutPanel.Controls.Add(hotkeyBox);
		}
		Row("全局快捷键", tableLayoutPanel);
		Button button13 = new Button
		{
			Text = "恢复默认快捷键",
			AutoSize = true
		};
		button13.Click += (object? _, EventArgs _) =>
		{
			Dictionary<string, string> hotkeys = new AppSettings().Hotkeys;
			foreach (var (key, hotkeyBox3) in _hk)
			{
				hotkeyBox3.Text = (hotkeys.TryGetValue(key, out var value4) ? value4 : "");
			}
		};
		FlowLayoutPanel flowLayoutPanel30 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		flowLayoutPanel30.Controls.AddRange(new Control[2]
		{
			button13,
			new Label
			{
				Text = "点输入框后直接按组合键，Backspace 清除；全局有效",
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(6, 7, 0, 0)
			}
		});
		Row("", flowLayoutPanel30);
		Row("", _hkStatus);
		FlowLayoutPanel flowLayoutPanel31 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		ComboBox.ObjectCollection items5 = _ntp.Items;
		names = TimeSync.Servers;
		items5.AddRange(names);
		Button check = new Button
		{
			Text = "检查",
			AutoSize = true
		};
		Button sync = new Button
		{
			Text = "立即同步",
			AutoSize = true
		};
		flowLayoutPanel31.Controls.AddRange(new Control[4] { _ntp, check, sync, _ntpAuto });
		Section("时间同步");
		Row("校时服务器", flowLayoutPanel31);
		Row("", _ntpStatus);
		check.Click += async (object? _, EventArgs _) =>
		{
			check.Enabled = false;
			await Check();
			check.Enabled = true;
		};
		sync.Click += async (object? _, EventArgs _) =>
		{
			sync.Enabled = false;
			try
			{
				if ((await Check()).HasValue)
				{
					_ntpStatus.Text = "正在校准（需要管理员权限）…";
					if (!(await Task.Run(() => TimeSync.RunElevatedSync(Server()))))
					{
						_ntpStatus.Text = "未能校准：需要在弹出的窗口中点“是”授予管理员权限";
					}
					else
					{
						S.LastTimeSync = DateTime.Now;
						S.TimeServer = Server();
						S.Save();
						await Check();
						_ntpStatus.Text += "，已同步";
					}
				}
			}
			finally
			{
				if (!IsDisposed)
				{
					sync.Enabled = true;
				}
			}
		};
		FlowLayoutPanel flowLayoutPanel32 = new FlowLayoutPanel
		{
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			WrapContents = false
		};
		flowLayoutPanel32.Controls.AddRange(new Control[4] { _auto, _showWx, _icon, _anim });
		FlowLayoutPanel flowLayoutPanel33 = new FlowLayoutPanel
		{
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			WrapContents = false
		};
		flowLayoutPanel33.Controls.AddRange(new Control[3] { _hourly, _half, _lowMem });
		_showWx.CheckedChanged += (object? _, EventArgs _) =>
		{
			CheckBox icon = _icon;
			bool enabled = (_anim.Enabled = _showWx.Checked);
			icon.Enabled = enabled;
		};
		new ToolTip().SetToolTip(_lowMem, "日历面板和设置窗口关闭 1 分钟后完全释放，下次打开时重新创建（第一次点开会慢一点，常驻内存更少）。适合内存小的电脑");
		new ToolTip().SetToolTip(_showWx, "关掉后，任务栏时钟和悬停卡片都不显示天气、温度、天气图标、空气质量和预警");
		Section("显示与启动");
		Full(flowLayoutPanel32);
		Full(flowLayoutPanel33);
		FlowLayoutPanel flowLayoutPanel34 = new FlowLayoutPanel
		{
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			WrapContents = false
		};
		flowLayoutPanel34.Controls.AddRange(new Control[2] { _startup, _fullscreen });
		Full(flowLayoutPanel34);
		TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel
		{
			ColumnCount = 4,
			AutoSize = true,
			Margin = new Padding(0)
		};
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		for (int num8 = 0; num8 < 3; num8++)
		{
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		}
		TextBox textBox = new TextBox
		{
			Text = Paths.Dir,
			ReadOnly = true,
			Dock = DockStyle.Fill,
			Margin = new Padding(0, 4, 4, 0)
		};
		Button button14 = new Button
		{
			Text = "更改…",
			AutoSize = true
		};
		Button button15 = new Button
		{
			Text = "打开",
			AutoSize = true
		};
		Button button16 = new Button
		{
			Text = "恢复默认",
			AutoSize = true,
			Enabled = Paths.IsCustom
		};
		button14.Click += (object? _, EventArgs _) =>
		{
			DataDirRequested?.Invoke();
		};
		button16.Click += (object? _, EventArgs _) =>
		{
			DataDirDefaultRequested?.Invoke();
		};
		button15.Click += (object? _, EventArgs _) =>
		{
			try
			{
				Process.Start("explorer.exe", "\"" + Paths.Dir + "\"")?.Dispose();
			}
			catch
			{
			}
		};
		tableLayoutPanel2.Controls.AddRange(new Control[4] { textBox, button14, button15, button16 });
		Section("数据");
		Row("数据保存位置", tableLayoutPanel2);
		new ToolTip().SetToolTip(textBox, Paths.Dir);
		FlowLayoutPanel flowLayoutPanel35 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		Button button17 = new Button
		{
			Text = "导出数据…",
			AutoSize = true
		};
		Button button18 = new Button
		{
			Text = "导入数据…",
			AutoSize = true
		};
		button17.Click += (object? _, EventArgs _) =>
		{
			ExportRequested?.Invoke();
		};
		button18.Click += (object? _, EventArgs _) =>
		{
			ImportRequested?.Invoke();
		};
		flowLayoutPanel35.Controls.AddRange(new Control[2] { button17, button18 });
		new ToolTip().SetToolTip(button17, "把日程、自定义节日、记事本、倒计时、城市、订阅日历导出成一个文件。拷到手机后在安卓版“设置 → 数据 → 导入数据”导入，即可同步（不经过任何云服务）");
		new ToolTip().SetToolTip(button18, "导入电脑版或安卓版导出的“任我行日历同步”文件，可选合并或覆盖");
		Row("电脑/手机同步", flowLayoutPanel35);
		FlowLayoutPanel flowLayoutPanel36 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		Label holLbl = new Label
		{
			AutoSize = true,
			Margin = new Padding(0, 7, 8, 0)
		};
		Button holBtn = new Button
		{
			Text = "立即更新",
			AutoSize = true
		};
		flowLayoutPanel36.Controls.AddRange(new Control[2] { holLbl, holBtn });
		Action holChanged = () =>
		{
			try
			{
				if (IsHandleCreated && !IsDisposed)
				{
					BeginInvoke(HolShow);
				}
			}
			catch
			{
			}
		};
		Holidays.Changed += holChanged;
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			Holidays.Changed -= holChanged;
		};
		holBtn.Click += async (object? _, EventArgs _) =>
		{
			holBtn.Enabled = false;
			try
			{
				await Task.Run(() => Holidays.RefreshAsync(force: true));
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
			finally
			{
				if (!IsDisposed)
				{
					holBtn.Enabled = true;
					HolShow();
				}
			}
		};
		new ToolTip().SetToolTip(holBtn, "从国内镜像（失败时改用 jsDelivr / GitHub）下载今年和明年的法定节假日、调休安排；联网失败时继续使用已有数据");
		Row("法定节假日", flowLayoutPanel36);
		_holShow = HolShow;
		Button button19 = Btn("保存");
		Button button20 = Btn("取消");
		Button button21 = Btn("恢复默认格式");
		Button button22 = Btn("退出任我行日历");
		button22.ForeColor = Color.Firebrick;
		Button button23 = Btn("重置软件…");
		button19.Font = new Font(Font, FontStyle.Bold);
		button23.Click += (object? _, EventArgs _) =>
		{
			ResetRequested?.Invoke();
		};
		button22.Click += (object? _, EventArgs _) =>
		{
			if (MessageBox.Show(this, "退出任我行日历？任务栏时间会恢复为系统时钟。", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				ExitRequested?.Invoke();
			}
		};
		FlowLayoutPanel flowLayoutPanel37 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Anchor = AnchorStyles.Left,
			Margin = new Padding(0)
		};
		flowLayoutPanel37.Controls.AddRange(new Control[2] { button22, button23 });
		FlowLayoutPanel flowLayoutPanel38 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Anchor = AnchorStyles.Right,
			Margin = new Padding(0)
		};
		flowLayoutPanel38.Controls.AddRange(new Control[3] { button21, button20, button19 });
		TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			ColumnCount = 2,
			RowCount = 1,
			Padding = new Padding(10, 10, 12, 10)
		};
		tableLayoutPanel3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		tableLayoutPanel3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		tableLayoutPanel3.Controls.Add(flowLayoutPanel37, 0, 0);
		tableLayoutPanel3.Controls.Add(flowLayoutPanel38, 1, 0);
		Label value2 = new Label
		{
			Dock = DockStyle.Bottom,
			Height = 1,
			AutoSize = false,
			BackColor = Color.FromArgb(222, 226, 232)
		};
		Panel findBar = new Panel
		{
			Dock = DockStyle.Top,
			Height = 34,
			Padding = new Padding(10, 6, 12, 4)
		};
		TextBox findBox = new TextBox
		{
			Dock = DockStyle.Right,
			Width = 240
		};
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(findBox, "搜索设置，如 报时、背景、预警");
		}
		catch
		{
		}
		Label value3 = new Label
		{
			Text = "搜索",
			Dock = DockStyle.Right,
			AutoSize = false,
			Width = 44,
			TextAlign = ContentAlignment.MiddleCenter
		};
		findBar.Controls.Add(value3);
		findBar.Controls.Add(findBox);
		ListBox findList = new ListBox
		{
			Visible = false,
			IntegralHeight = false,
			BorderStyle = BorderStyle.FixedSingle
		};
		Controls.Add(findList);
		List<(int tab, Control ctl, string text)> hits = new List<(int, Control, string)>();
		Timer findTimer = new Timer
		{
			Interval = 180
		};
		findTimer.Tick += (object? _, EventArgs _) =>
		{
			findTimer.Stop();
			Search();
		};
		findBox.TextChanged += (object? _, EventArgs _) =>
		{
			findTimer.Stop();
			findTimer.Start();
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			findTimer.Dispose();
		};
		findBox.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Down && findList.Visible && hits.Count > 0)
			{
				findList.Focus();
				findList.SelectedIndex = 0;
				e.Handled = true;
			}
			else if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				if (findTimer.Enabled)
				{
					findTimer.Stop();
					Search();
				}
				Go(0);
			}
			else if (e.KeyCode == Keys.Escape)
			{
				e.SuppressKeyPress = true;
				findBox.Text = "";
			}
		};
		findList.MouseClick += (object? _, MouseEventArgs _) =>
		{
			Go(findList.SelectedIndex);
		};
		findList.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				Go(findList.SelectedIndex);
			}
			else if (e.KeyCode == Keys.Escape)
			{
				findList.Visible = false;
				findBox.Focus();
			}
		};
		findBox.LostFocus += (object? _, EventArgs _) =>
		{
			BeginInvoke(() =>
			{
				if (!findList.Focused && !findBox.Focused)
				{
					findList.Visible = false;
				}
			});
		};
		findBox.GotFocus += (object? _, EventArgs _) =>
		{
			if (findBox.Text.Trim().Length > 0)
			{
				Search();
			}
		};
		Controls.Add(tabs);
		Controls.Add(findBar);
		Controls.Add(value2);
		Controls.Add(tableLayoutPanel3);
		tabs.BringToFront();
		findList.BringToFront();
		foreach (TableLayoutPanel item4 in tables)
		{
			item4.ResumeLayout(performLayout: true);
		}
		foreach (Action item5 in fits)
		{
			item5();
		}
		bool frozen = false;
		tabs.Selecting += (object? _, TabControlCancelEventArgs e) =>
		{
			if (e.TabPageIndex < 0 || e.TabPageIndex >= prepFits.Count)
			{
				return;
			}
			if (!frozen && tabs.IsHandleCreated && Visible)
			{
				Redraw(tabs, on: false);
				frozen = true;
			}
			try
			{
				prepFits[e.TabPageIndex]();
			}
			catch (Exception e2)
			{
				Program.Log(e2);
			}
		};
		tabs.Selected += (object? _, TabControlEventArgs _) =>
		{
			if (frozen)
			{
				frozen = false;
				Redraw(tabs, on: true);
			}
		};
		tabs.Deselecting += (object? _, TabControlCancelEventArgs e) =>
		{
			if (e.Cancel & frozen)
			{
				frozen = false;
				Redraw(tabs, on: true);
			}
		};
		tabs.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			foreach (Action item6 in softFits)
			{
				item6();
			}
			if (frozen)
			{
				frozen = false;
				Redraw(tabs, on: true);
			}
		};
		_prepare = () =>
		{
			int selectedIndex = tabs.SelectedIndex;
			if (selectedIndex >= 0 && selectedIndex < prepFits.Count)
			{
				prepFits[selectedIndex]();
			}
			PerformLayout();
		};
		Shown += (object? _, EventArgs _) =>
		{
			foreach (Action item7 in softFits)
			{
				item7();
			}
		};
		Queue<int> warmQ = new Queue<int>();
		Timer warmTm = new Timer
		{
			Interval = 30
		};
		_debouncers.Add(warmTm);
		warmTm.Tick += (object? _, EventArgs _) =>
		{
			if (IsDisposed || !IsHandleCreated || warmQ.Count == 0)
			{
				warmTm.Stop();
			}
			else
			{
				int num9 = warmQ.Dequeue();
				if (num9 != tabs.SelectedIndex && num9 < tabs.TabCount)
				{
					_bgWarm = true;
					try
					{
						MakeHandles(tabs.TabPages[num9]);
						if (num9 < warmFits.Count)
						{
							warmFits[num9]();
						}
					}
					catch (Exception e)
					{
						Program.Log(e);
					}
					finally
					{
						_bgWarm = false;
					}
				}
			}
		};
		_warmPages = () =>
		{
			warmQ.Clear();
			for (int i = 1; i < tabs.TabCount; i++)
			{
				warmQ.Enqueue((tabs.SelectedIndex + i + tabs.TabCount) % tabs.TabCount);
			}
			warmTm.Stop();
			warmTm.Start();
		};
		Shown += (object? _, EventArgs _) =>
		{
			_warmPages();
		};
		VisibleChanged += (object? _, EventArgs _) =>
		{
			if (Visible && IsHandleCreated)
			{
				_warmPages();
			}
			else if (!Visible)
			{
				warmTm.Stop();
			}
		};
		DpiChanged += (object? _, DpiChangedEventArgs _) =>
		{
			BeginInvoke(() =>
			{
				foreach (Action item8 in fits)
				{
					item8();
				}
			});
		};
		if (_lastTab >= 0 && _lastTab < tabs.TabCount)
		{
			tabs.SelectedIndex = _lastTab;
		}
		tabs.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			_lastTab = tabs.SelectedIndex;
		};
		ResumeLayout(performLayout: true);
		CancelButton = button20;
		_load = () =>
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			SuspendLayout();
			foreach (TableLayoutPanel item9 in tables)
			{
				item9.SuspendLayout();
			}
			try
			{
				LoadValues();
				void LoadValues()
				{
					_holShow?.Invoke();
					_mode.SelectedIndex = S.Mode;
					_pos.SelectedIndex = Math.Clamp(S.Position, 0, 1);
					_line1.Text = S.Line1;
					_line2.Text = S.Line2;
					_font.Text = S.FontName;
					_size.Value = (decimal)Math.Clamp(S.FontSize, 6f, 20f);
					_color.SelectedIndex = S.TextColorMode;
					_offset.Value = S.OffsetX;
					_week.SelectedIndex = ((!S.WeekStartsMonday) ? 1 : 0);
					_city.Text = S.CityName;
					_auto.Checked = S.AutoLocate;
					_amap.Text = S.AmapKey;
					_lowMem.Checked = S.LowMemory;
					_trayIcon.Checked = S.ShowTrayIcon;
					_showWx.Checked = S.ShowWeather;
					CheckBox icon = _icon;
					bool enabled = (_anim.Enabled = S.ShowWeather);
					icon.Enabled = enabled;
					_icon.Checked = S.ShowWeatherIcon;
					_anim.Checked = S.AnimWeatherIcon;
					_sysIcon.Checked = S.SysColorIcon;
					_icX.Value = Math.Clamp(S.SysIconX, -200, 200);
					_icY.Value = Math.Clamp(S.SysIconY, -60, 60);
					_hourly.Checked = S.HourlyChime;
					_half.Checked = S.HalfHourChime;
					int num9 = Array.IndexOf(Intervals, S.WeatherInterval);
					_interval.SelectedIndex = ((num9 >= 0) ? num9 : 2);
					ShowWx();
					_voice.SelectedIndex = ((S.ChimeVoice == 1) ? 2 : ((S.ChimeVoice == 2) ? 1 : 0));
					_chFrom.SelectedIndex = Math.Clamp(S.ChimeFromHour, 0, 23);
					_chTo.SelectedIndex = Math.Clamp(S.ChimeToHour, 0, 23);
					_ntp.Text = S.TimeServer;
					_ntpAuto.Checked = S.TimeSyncAuto;
					_ntpStatus.Text = ((S.LastTimeSync == DateTime.MinValue) ? "可校准电脑时间；Windows 时间服务也会改用所选服务器" : $"上次同步：{S.LastTimeSync:M月d日 HH:mm}");
					_startup.Checked = AppSettings.AutoStart;
					_hour12.SelectedIndex = (S.Use12Hour ? 1 : 0);
					((S.ClockKind == 1) ? _kSys : _kOwn).Checked = true;
					(S.SysCustom ? _sCus : _sDef).Checked = true;
					_sysClick.Checked = S.SysClickPanel;
					_autoCover.Checked = S.SysAutoCover;
					_clockMenu.Checked = S.ClockMenu;
					_hitX.Value = Math.Clamp(S.SysHitX, -400, 400);
					_hitW.Value = Math.Clamp(S.SysHitW, -200, 300);
					foreach (Control sysRow2 in _sysRows)
					{
						sysRow2.Visible = S.ClockKind == 1;
					}
					foreach (Control ownRow2 in _ownRows)
					{
						ownRow2.Visible = S.ClockKind != 1;
					}
					_featLoad?.Invoke();
					_evVoice.Checked = S.EventVoice;
					_evAhead.SelectedIndex = Math.Max(0, Array.IndexOf(AheadMins, S.EventAhead));
					_wsMusic.Checked = S.WeatherMusic;
					_bgmFile = (File.Exists(S.BgmFile) ? S.BgmFile : "");
					_bgmCustomName = S.BgmName ?? "";
					_bgmVol.Value = Math.Clamp(S.BgmVolume, 10, 150);
					_showBgm?.Invoke();
					_bvoice.SelectedIndex = Math.Clamp(S.BroadcastVoice, 0, WeatherVoice.BroadcastVoices.Length - 1);
					_wsDaily.Checked = S.WeatherSpeakDaily;
					_wsTime.Text = S.WeatherSpeakTime;
					_chimeWx.Checked = S.ChimeWithWeather;
					_chimeAlert.Checked = S.ChimeWithAlert;
					_wsDays.SelectedIndex = ((S.WeatherSpeakDays >= 7) ? 2 : ((S.WeatherSpeakDays >= 3) ? 1 : 0));
					_size2.Value = (decimal)Math.Clamp(S.FontSize2, 0f, 20f);
					_bold1.Checked = S.Bold1;
					_bold2.Checked = S.Bold2;
					_c1 = S.Color1;
					_c2 = S.Color2;
					((Action)c2.Tag)();
					((Action)c3.Tag)();
					_scene.Checked = S.PanelScene;
					_sceneAnim.Checked = S.PanelSceneAnim;
					_sceneAnim.Enabled = S.PanelScene;
					_pFont.Text = S.PanelFont;
					_pZoom.Value = Math.Clamp(S.PanelZoom, 70, 160);
					_pText = S.PanelText;
					_pSub = S.PanelSub;
					_pAccent = S.PanelAccent;
					_pClock = S.PanelClock;
					FlowLayoutPanel[] array = new FlowLayoutPanel[4] { prClock, prText, prSub, prAcc };
					for (int j = 0; j < array.Length; j++)
					{
						((Action)((Button)array[j].Tag).Tag)();
					}
					_wxSrc.SelectedIndex = Math.Clamp(S.WeatherSource, 0, WxSources.SourceNames.Length - 1);
					_wxStrict.Checked = S.WeatherStrict;
					_wxUrl.Text = S.CustomWxUrl;
					_cmaOn.Checked = S.CmaEnabled;
					_cmaKey.Text = S.CmaKey;
					_cmaPwd.Text = S.CmaPwdPlain;
					_loadSrc?.Invoke();
					_alert.Checked = S.AlertEnabled;
					_quake.Checked = S.AlertQuake;
					_alertPop.Checked = S.AlertPopup;
					_alertVoice.Checked = S.AlertVoice;
					_evWx.Checked = S.EvWx;
					_alertLevel.SelectedIndex = Math.Clamp(S.AlertMinLevel, 0, 3);
					_alarmOn.Checked = S.AlarmEnabled;
					_alarmVoice.Checked = S.AlarmVoice;
					_alarmRounds.SelectedIndex = Math.Clamp(S.AlarmRounds, 1, 5) - 1;
					_alarmSnooze.SelectedIndex = Math.Max(0, Array.IndexOf(SnoozeMins, S.AlarmSnooze));
					_fullscreen.Checked = S.HideInFullscreen;
					_cities = S.Cities.Select((SavedCity savedCity) => new SavedCity
					{
						Name = savedCity.Name,
						Lat = savedCity.Lat,
						Lon = savedCity.Lon
					}).ToList();
					RefreshCityList();
					_results.Items.Clear();
					_places = new List<Weather.Place>();
					_locApplied = false;
					foreach (var (key, hotkeyBox3) in _hk)
					{
						hotkeyBox3.Text = (S.Hotkeys.TryGetValue(key, out string value4) ? value4 : "");
					}
					Dictionary<string, string> dictionary = HotkeyFailures?.Invoke();
					_hkStatus.ForeColor = ((dictionary != null && dictionary.Count > 0) ? Color.IndianRed : Color.DimGray);
					_hkStatus.Text = ((dictionary != null && dictionary.Count > 0) ? ("以下快捷键被其他程序占用，未生效：" + string.Join("，", dictionary.Select((KeyValuePair<string, string> f) => (HotkeyManager.Actions.FirstOrDefault(((string key, string name) tuple3) => tuple3.key == f.Key).name ?? f.Key) + " " + f.Value))) : "快捷键全部生效。");
				}
			}
			finally
			{
				_ = tabs.SelectedIndex;
				for (int i = 0; i < tables.Count; i++)
				{
					if (i >= staleMarks.Count)
					{
						tables[i].ResumeLayout(performLayout: true);
					}
					else
					{
						tables[i].ResumeLayout(performLayout: false);
						staleMarks[i]();
					}
				}
				ResumeLayout(performLayout: true);
			}
			if (stopwatch.ElapsedMilliseconds > 500)
			{
				Paths.Log($"设置窗口填值用了 {stopwatch.ElapsedMilliseconds} 毫秒");
			}
		};
		_load();
		refresh.Click += async (object? _, EventArgs _) =>
		{
			ApplyLocation();
			S.Save();
			refresh.Enabled = false;
			_wxStatus.Text = "刷新中…";
			try
			{
				if (RefreshWeather != null)
				{
					await RefreshWeather();
				}
			}
			finally
			{
				if (!IsDisposed)
				{
					refresh.Enabled = true;
					ShowWx();
					_loadSrc?.Invoke();
				}
			}
		};
		search.Click += async (object? _, EventArgs _) =>
		{
			try
			{
				search.Enabled = false;
				_results.Items.Clear();
				List<Weather.Place> places = await Weather.SearchAsync(_city.Text.Trim());
				_places = places;
				foreach (Weather.Place place2 in _places)
				{
					_results.Items.Add(string.IsNullOrEmpty(place2.Detail) ? place2.Name : (place2.Name + "  —  " + place2.Detail));
				}
				if (_places.Count > 0)
				{
					_results.SelectedIndex = 0;
					_auto.Checked = false;
				}
				else
				{
					MessageBox.Show(this, "没找到这个地点。可以写得更完整，比如“深圳市南山区粤海街道”。", "任我行日历");
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "搜索失败：" + ex.Message, "任我行日历");
			}
			finally
			{
				search.Enabled = true;
			}
		};
		_city.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				search.PerformClick();
			}
		};
		button21.Click += (object? _, EventArgs _) =>
		{
			AppSettings appSettings = new AppSettings();
			_line1.Text = appSettings.Line1;
			_line2.Text = appSettings.Line2;
			_font.Text = appSettings.FontName;
			_size.Value = (decimal)appSettings.FontSize;
		};
		button20.Click += (object? _, EventArgs _) =>
		{
			Close();
		};
		button19.Click += (object? _, EventArgs _) =>
		{
			S.AmapKey = _amap.Text.Trim();
			S.Mode = _mode.SelectedIndex;
			S.Position = _pos.SelectedIndex;
			S.Line1 = _line1.Text;
			S.Line2 = Fmt.DedupeWeekday(S.Line1, _line2.Text);
			_line2.Text = S.Line2;
			S.FontName = (string.IsNullOrWhiteSpace(_font.Text) ? UiFont.Name : _font.Text.Trim());
			S.FontSize = (float)_size.Value;
			S.TextColorMode = _color.SelectedIndex;
			S.OffsetX = (int)_offset.Value;
			S.WeekStartsMonday = _week.SelectedIndex == 0;
			S.ShowWeatherIcon = _icon.Checked;
			S.ShowWeather = _showWx.Checked;
			S.LowMemory = _lowMem.Checked;
			S.ShowTrayIcon = _trayIcon.Checked;
			S.AnimWeatherIcon = _anim.Checked;
			S.SysColorIcon = _sysIcon.Checked;
			S.SysIconX = (int)_icX.Value;
			S.SysIconY = (int)_icY.Value;
			S.HourlyChime = _hourly.Checked;
			S.HalfHourChime = _half.Checked;
			S.HideInFullscreen = _fullscreen.Checked;
			S.WeatherInterval = Intervals[Math.Max(0, _interval.SelectedIndex)];
			S.Use12Hour = _hour12.SelectedIndex == 1;
			S.ClockKind = (_kSys.Checked ? 1 : 0);
			S.SysCustom = _sCus.Checked;
			S.SysClickPanel = _sysClick.Checked;
			S.SysAutoCover = _autoCover.Checked;
			S.ClockMenu = _clockMenu.Checked;
			S.SysHitX = (int)_hitX.Value;
			S.SysHitW = (int)_hitW.Value;
			_featSave?.Invoke();
			S.EventVoice = _evVoice.Checked;
			S.EventAhead = AheadMins[Math.Max(0, _evAhead.SelectedIndex)];
			S.WeatherMusic = _wsMusic.Checked;
			S.BgmFile = _bgmFile;
			S.BgmName = (string.IsNullOrEmpty(_bgmFile) ? "" : _bgmCustomName);
			S.BgmVolume = _bgmVol.Value;
			WeatherVoice.SetBgm(S.BgmFile, S.BgmVolume);
			S.BroadcastVoice = Math.Max(0, _bvoice.SelectedIndex);
			S.Cities = _cities;
			S.WeatherSpeakDaily = _wsDaily.Checked;
			S.ChimeWithWeather = _chimeWx.Checked;
			S.ChimeWithAlert = _chimeAlert.Checked;
			S.WeatherSpeakDays = (new int[3] { 0, 3, 7 })[Math.Max(0, _wsDays.SelectedIndex)];
			if (TimeSpan.TryParse(_wsTime.Text.Trim(), out var result) && result.TotalHours < 24.0)
			{
				S.WeatherSpeakTime = $"{result.Hours:00}:{result.Minutes:00}";
			}
			S.PanelFont = (string.IsNullOrWhiteSpace(_pFont.Text) ? UiFont.Name : _pFont.Text.Trim());
			S.PanelZoom = (int)_pZoom.Value;
			S.PanelScene = _scene.Checked;
			S.PanelSceneAnim = _sceneAnim.Checked;
			S.PanelText = _pText;
			S.PanelSub = _pSub;
			S.PanelAccent = _pAccent;
			S.PanelClock = _pClock;
			S.FontSize2 = (float)_size2.Value;
			S.Bold1 = _bold1.Checked;
			S.Bold2 = _bold2.Checked;
			S.Color1 = _c1;
			S.Color2 = _c2;
			Dictionary<string, string> dictionary = _hk.ToDictionary((KeyValuePair<string, HotkeyBox> x) => x.Key, (KeyValuePair<string, HotkeyBox> x) => x.Value.Text.Trim());
			IGrouping<string, KeyValuePair<string, string>> grouping = dictionary.Where((KeyValuePair<string, string> x) => x.Value != "").GroupBy((KeyValuePair<string, string> x) => x.Value, StringComparer.OrdinalIgnoreCase).FirstOrDefault((IGrouping<string, KeyValuePair<string, string>> g) => g.Count() > 1);
			if (grouping != null)
			{
				MessageBox.Show(this, "快捷键 " + grouping.Key + " 被设置了多次，请改成不同的组合。", "任我行日历");
			}
			else
			{
				S.Hotkeys = dictionary;
				S.AlertEnabled = _alert.Checked;
				S.AlertQuake = _quake.Checked;
				S.AlertPopup = _alertPop.Checked;
				S.AlertVoice = _alertVoice.Checked;
				S.EvWx = _evWx.Checked;
				bool flag2 = S.AlertMinLevel != Math.Max(0, _alertLevel.SelectedIndex);
				S.AlertMinLevel = Math.Max(0, _alertLevel.SelectedIndex);
				if (flag2)
				{
					Alerts.Apply(S);
				}
				S.AlarmEnabled = _alarmOn.Checked;
				S.AlarmVoice = _alarmVoice.Checked;
				S.AlarmRounds = Math.Max(0, _alarmRounds.SelectedIndex) + 1;
				S.AlarmSnooze = SnoozeMins[Math.Max(0, _alarmSnooze.SelectedIndex)];
				if (_wxSrc.SelectedIndex == 3 && _wxUrl.Text.Trim().Length == 0)
				{
					MessageBox.Show(this, "天气源选了“自定义接口”，请填写接口地址（或改回“自动”）。", "任我行日历");
				}
				else if (_cmaOn.Checked && (_cmaKey.Text.Trim().Length == 0 || _cmaPwd.Text.Length == 0))
				{
					MessageBox.Show(this, "启用中国气象数据网需要填写 API 账号和密码。", "任我行日历");
				}
				else
				{
					S.WeatherSource = Math.Max(0, _wxSrc.SelectedIndex);
					S.WeatherStrict = _wxStrict.Checked;
					S.CustomWxUrl = _wxUrl.Text.Trim();
					S.NmcStation = ((_nmcSt.SelectedIndex <= 0 || _nmcSt.SelectedIndex >= _nmcItems.Count) ? "" : (_nmcItems[_nmcSt.SelectedIndex]?.Code ?? ""));
					S.CmaEnabled = _cmaOn.Checked;
					S.CmaKey = _cmaKey.Text.Trim();
					S.CmaPwdPlain = _cmaPwd.Text;
					S.ChimeVoice = VoiceIdx();
					S.ChimeFromHour = Math.Max(0, _chFrom.SelectedIndex);
					S.ChimeToHour = Math.Max(0, _chTo.SelectedIndex);
					S.TimeServer = Server();
					S.TimeSyncAuto = _ntpAuto.Checked;
					ApplyLocation();
					try
					{
						AppSettings.AutoStart = _startup.Checked;
					}
					catch
					{
					}
					S.Save();
					Applied?.Invoke();
					Close();
				}
			}
		};
		static Button Btn(string text)
		{
			return new Button
			{
				Text = text,
				AutoSize = true,
				MinimumSize = new Size(84, 30),
				Margin = new Padding(4, 0, 4, 0)
			};
		}
		async Task<TimeSpan?> Check()
		{
			_ntpStatus.Text = "正在连接 " + Server() + "…";
			try
			{
				TimeSpan value4 = await TimeSync.QueryOffsetAsync(Server());
				double totalMilliseconds = value4.TotalMilliseconds;
				_ntpStatus.Text = ((Math.Abs(totalMilliseconds) < 500.0) ? $"本机时间准确（偏差 {totalMilliseconds:+0;-0;0} 毫秒）" : $"本机时间{((totalMilliseconds > 0.0) ? "慢" : "快")}了 {Math.Abs(totalMilliseconds) / 1000.0:0.0} 秒");
				return value4;
			}
			catch (Exception ex)
			{
				_ntpStatus.Text = "连接失败：" + ex.Message;
				return null;
			}
		}
		Button ColorBtn(Func<int> get, Action<int> set)
		{
			Button b2 = new Button
			{
				Text = "自定义颜色…",
				AutoSize = true
			};
			b2.Click += (object? _, EventArgs _) =>
			{
				using ColorDialog colorDialog = new ColorDialog
				{
					FullOpen = true,
					Color = ((get() == 0) ? Color.White : Color.FromArgb(get()))
				};
				if (colorDialog.ShowDialog(this) == DialogResult.OK)
				{
					set(colorDialog.Color.ToArgb() | -16777216);
					Upd();
				}
			};
			b2.Tag = new Action(Upd);
			Upd();
			return b2;
			void Upd()
			{
				int num9 = get();
				b2.BackColor = ((num9 == 0) ? SystemColors.Control : Color.FromArgb(255, Color.FromArgb(num9)));
				b2.ForeColor = ((num9 != 0 && Color.FromArgb(num9).GetBrightness() < 0.5f) ? Color.White : Color.Black);
				b2.Text = ((num9 == 0) ? "自定义颜色…" : ("#" + (num9 & 0xFFFFFF).ToString("X6")));
			}
		}
		FlowLayoutPanel ColorRow(Func<int> get, Action<int> set)
		{
			FlowLayoutPanel flowLayoutPanel39 = new FlowLayoutPanel
			{
				AutoSize = true,
				WrapContents = false
			};
			Button button24 = ColorBtn(get, set);
			flowLayoutPanel39.Controls.AddRange(new Control[2]
			{
				button24,
				ResetBtn(button24, set)
			});
			flowLayoutPanel39.Tag = button24;
			return flowLayoutPanel39;
		}
		void FillStations(IEnumerable<Nmc.Station> list, string keep)
		{
			_nmcItems = new List<Nmc.Station> { null };
			_nmcItems.AddRange(list.Where((Nmc.Station x) => x != null).DistinctBy((Nmc.Station x) => x.Code));
			Nmc.Station station = Nmc.ByCode(keep);
			if (station != null && !_nmcItems.Contains(station))
			{
				_nmcItems.Insert(1, station);
			}
			_nmcSt.BeginUpdate();
			_nmcSt.Items.Clear();
			double lat = S.Lat;
			double lon = S.Lon;
			foreach (Nmc.Station nmcItem in _nmcItems)
			{
				_nmcSt.Items.Add((nmcItem == null) ? "自动（离天气位置最近的站点）" : (nmcItem.Display + ((lat != 0.0) ? $"  {Nmc.KmTo(nmcItem, lat, lon):0} 公里" : "")));
			}
			_nmcSt.EndUpdate();
			int val = ((!(station == null)) ? _nmcItems.IndexOf(station) : 0);
			_nmcSt.SelectedIndex = Math.Max(0, val);
		}
		void Full(Control control)
		{
			t.Controls.Add(control);
			t.SetColumnSpan(control, 2);
			if (control is Label { AutoSize: not false } label)
			{
				label.MaximumSize = new Size(Math.Max(label.MaximumSize.Width, 460), 0);
				wraps.Add((t, label));
				if (label.Margin == new Padding(3))
				{
					label.Margin = new Padding(3, 0, 3, 8);
				}
			}
		}
		void Go(int k)
		{
			if (k >= 0 && k < hits.Count)
			{
				var (selectedIndex, ctl, _) = hits[k];
				findList.Visible = false;
				tabs.SelectedIndex = selectedIndex;
				BeginInvoke(() =>
				{
					try
					{
						if (ctl.Parent?.Parent is ScrollableControl scrollableControl)
						{
							scrollableControl.ScrollControlIntoView(ctl);
						}
						Color old = ctl.BackColor;
						bool hadOwn = ctl.BackColor != (ctl.Parent?.BackColor ?? ctl.BackColor);
						ctl.BackColor = Color.FromArgb(255, 241, 168);
						Timer tm = new Timer
						{
							Interval = 1600
						};
						tm.Tick += (object? _, EventArgs _) =>
						{
							tm.Stop();
							tm.Dispose();
							if (!ctl.IsDisposed)
							{
								if (hadOwn)
								{
									ctl.BackColor = old;
								}
								else
								{
									ctl.ResetBackColor();
								}
							}
						};
						tm.Start();
						if (ctl.CanFocus)
						{
							ctl.Focus();
						}
					}
					catch (Exception e)
					{
						Program.Log(e);
					}
				});
			}
		}
		void HolShow()
		{
			if (!IsDisposed)
			{
				holLbl.Text = Holidays.StatusText;
			}
		}
		void Page(string title)
		{
			Panel host = new Panel
			{
				Dock = DockStyle.Fill,
				AutoScroll = true,
				Padding = new Padding(0)
			};
			t = new TableLayoutPanel
			{
				Location = new Point(0, 0),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				Padding = new Padding(16, 12, 18, 16)
			};
			try
			{
				typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(t, true);
			}
			catch
			{
			}
			try
			{
				typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(host, true);
			}
			catch
			{
			}
			t.SuspendLayout();
			t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			TabPage tabPage = new TabPage(title)
			{
				UseVisualStyleBackColor = true,
				Padding = new Padding(0)
			};
			Dbl(tabPage);
			host.Controls.Add(t);
			tabPage.Controls.Add(host);
			tabs.TabPages.Add(tabPage);
			tables.Add(t);
			TableLayoutPanel mine = t;
			bool busy = false;
			int lastW = -1;
			bool dirty = true;
			bool queued = false;
			bool stale = false;
			bool lastSb = true;
			host.Resize += (object? _, EventArgs _) =>
			{
				Request(changed: false);
			};
			host.VisibleChanged += (object? _, EventArgs _) =>
			{
				if (host.Visible)
				{
					Unstale();
					Request(changed: false);
				}
			};
			mine.SizeChanged += (object? _, EventArgs _) =>
			{
				if (!busy && host.AutoScrollMinSize.Height != mine.Height)
				{
					Request(changed: true);
				}
			};
			fits.Add(() =>
			{
				stale = false;
				dirty = true;
				Fit(force: true);
			});
			softFits.Add(() =>
			{
				if (host.Visible)
				{
					Unstale();
				}
				Fit();
			});
			prepFits.Add(() =>
			{
				Unstale();
				Fit(force: true);
			});
			warmFits.Add(() =>
			{
				if (stale | dirty)
				{
					Unstale();
					Fit(force: true);
				}
			});
			staleMarks.Add(() =>
			{
				stale = true;
			});
			void Fit(bool force = false)
			{
				if (busy || host.IsDisposed || host.Width <= 0 || (!force && !host.Visible) || (!dirty && host.Width == lastW))
				{
					return;
				}
				busy = true;
				Stopwatch stopwatch = Stopwatch.StartNew();
				mine.SuspendLayout();
				bool flag2 = true;
				try
				{
					int verticalScrollBarWidthForDpi = SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi);
					int width = host.Width;
					int num9 = 0;
					int num10 = 0;
					bool flag3 = lastSb;
					for (int i = 0; i < 2; i++)
					{
						num10 = Math.Max(240, flag3 ? (width - verticalScrollBarWidthForDpi) : width);
						int num11 = Math.Max(200, num10 - mine.Padding.Horizontal - 12);
						foreach (var (tableLayoutPanel4, label) in wraps)
						{
							if (tableLayoutPanel4 == mine && label.MaximumSize.Width != num11)
							{
								label.MaximumSize = new Size(num11, 0);
							}
						}
						if (mine.MinimumSize.Width != num10)
						{
							mine.MinimumSize = new Size(num10, 0);
						}
						if (mine.MaximumSize.Width != num10)
						{
							mine.MaximumSize = new Size(num10, 0);
						}
						Limit(num10);
						num9 = mine.GetPreferredSize(new Size(num10, 0)).Height;
						bool flag4 = num9 > host.Height;
						if (flag4 == flag3)
						{
							break;
						}
						flag3 = flag4;
					}
					lastSb = flag3;
					mine.Size = new Size(num10, num9);
					flag2 = false;
					mine.ResumeLayout(performLayout: true);
					host.AutoScrollMinSize = new Size(0, num9);
					if (host.ClientSize.Width > 0 && host.ClientSize.Width != num10)
					{
						num10 = Math.Max(240, host.ClientSize.Width);
						mine.SuspendLayout();
						flag2 = true;
						int num12 = Math.Max(200, num10 - mine.Padding.Horizontal - 12);
						foreach (var (tableLayoutPanel5, label2) in wraps)
						{
							if (tableLayoutPanel5 == mine && label2.MaximumSize.Width != num12)
							{
								label2.MaximumSize = new Size(num12, 0);
							}
						}
						mine.MinimumSize = new Size(num10, 0);
						mine.MaximumSize = new Size(num10, 0);
						Limit(num10);
						num9 = mine.GetPreferredSize(new Size(num10, 0)).Height;
						mine.Size = new Size(num10, num9);
						flag2 = false;
						mine.ResumeLayout(performLayout: true);
						host.AutoScrollMinSize = new Size(0, num9);
					}
					lastW = host.Width;
					dirty = false;
					void Limit(int cw)
					{
						int[] columnWidths = mine.GetColumnWidths();
						int num13 = ((columnWidths != null && columnWidths.Length > 0) ? columnWidths[0] : 120);
						int num14 = Math.Max(160, cw - mine.Padding.Horizontal - num13 - 10);
						int num15 = Math.Max(200, cw - mine.Padding.Horizontal - 10);
						foreach (Control control2 in mine.Controls)
						{
							int num16 = ((mine.GetColumnSpan(control2) >= 2) ? num15 : num14);
							if (control2 is FlowLayoutPanel { FlowDirection: FlowDirection.LeftToRight } flowLayoutPanel39)
							{
								if (!flowLayoutPanel39.WrapContents)
								{
									flowLayoutPanel39.WrapContents = true;
								}
								if (flowLayoutPanel39.MaximumSize.Width != num16 || flowLayoutPanel39.MaximumSize.Height != 0)
								{
									flowLayoutPanel39.MaximumSize = new Size(num16, 0);
								}
							}
							else if ((control2 is TextBox || control2 is ComboBox) && control2.Width > num16)
							{
								control2.Width = num16;
							}
						}
					}
				}
				finally
				{
					if (flag2)
					{
						mine.ResumeLayout(performLayout: true);
					}
					busy = false;
					if (stopwatch.ElapsedMilliseconds > 150 && Visible && !_bgWarm)
					{
						Paths.Log($"设置“{title}”页排版用了 {stopwatch.ElapsedMilliseconds} 毫秒（{mine.Controls.Count} 个控件）");
					}
				}
			}
			void Request(bool changed)
			{
				if (changed)
				{
					dirty = true;
				}
				if (queued || host.IsDisposed || !host.IsHandleCreated)
				{
					if (!host.IsHandleCreated)
					{
						Fit();
					}
				}
				else
				{
					queued = true;
					host.BeginInvoke(() =>
					{
						queued = false;
						Fit();
					});
				}
			}
			void Unstale()
			{
				if (stale)
				{
					stale = false;
					dirty = true;
				}
			}
		}
		void Prev()
		{
			_sysPrev.Text = "系统时钟预览：" + SysClock.Preview(_line1.Text, DateTime.Now) + "  /  " + SysClock.Preview(_line2.Text, DateTime.Now, timeLine: false);
		}
		void RefreshCityList()
		{
			_cityList.Items.Clear();
			foreach (SavedCity city in _cities)
			{
				_cityList.Items.Add(city.Name);
			}
		}
		static Button ResetBtn(Button cb, Action<int> set)
		{
			Button button24 = new Button();
			button24.Text = "默认";
			button24.AutoSize = true;
			button24.Click += (object? _, EventArgs _) =>
			{
				set(0);
				((Action)cb.Tag)();
			};
			return button24;
		}
		void Row(string label, Control control)
		{
			t.Controls.Add(new Label
			{
				Text = label,
				AutoSize = true,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left),
				Margin = new Padding(3, 7, 14, 3)
			});
			if (control is NumericUpDown numericUpDown)
			{
				numericUpDown.Width = 80;
				numericUpDown.Anchor = AnchorStyles.Top | AnchorStyles.Left;
				numericUpDown.Dock = DockStyle.None;
			}
			else if (control is ComboBox { Width: var val } comboBox)
			{
				foreach (object item10 in comboBox.Items)
				{
					val = Math.Max(val, TextRenderer.MeasureText(item10?.ToString() ?? "", comboBox.Font).Width + 36);
				}
				comboBox.Width = Math.Min(Math.Max(val, 140), 380);
				comboBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
				comboBox.Dock = DockStyle.None;
			}
			else
			{
				control.Dock = DockStyle.Fill;
			}
			t.Controls.Add(control);
		}
		void Search()
		{
			hits.Clear();
			findList.BeginUpdate();
			try
			{
				SearchFill();
				void SearchFill()
				{
					findList.Items.Clear();
					string[] array = findBox.Text.Trim().ToLowerInvariant().Split(new char[2] { ' ', '\u3000' }, StringSplitOptions.RemoveEmptyEntries);
					if (array.Length == 0)
					{
						findList.Visible = false;
						findList.Items.Clear();
					}
					else
					{
						for (int i = 0; i < tables.Count && i < tabs.TabPages.Count; i++)
						{
							TableLayoutPanel tableLayoutPanel4 = tables[i];
							string text = "";
							SortedDictionary<int, List<Control>> sortedDictionary = new SortedDictionary<int, List<Control>>();
							foreach (Control control3 in tableLayoutPanel4.Controls)
							{
								int row = tableLayoutPanel4.GetPositionFromControl(control3).Row;
								if (!sortedDictionary.TryGetValue(row, out var value4))
								{
									value4 = (sortedDictionary[row] = new List<Control>());
								}
								value4.Add(control3);
							}
							foreach (KeyValuePair<int, List<Control>> item11 in sortedDictionary)
							{
								List<Control> value5 = item11.Value;
								if (value5.Count == 1 && value5[0].Tag is string text2 && text2.StartsWith("sec:"))
								{
									text = text2.Substring(4);
								}
								else
								{
									string text3 = ((value5.Count > 1 && value5[0] is Label label) ? label.Text : "");
									string all = (tabs.TabPages[i].Text + " " + text + " " + string.Join(" ", value5.Select(TextOf))).ToLowerInvariant();
									if (array.All((string w) => all.Contains(w)))
									{
										string text4 = ((text3.Length > 0) ? text3 : TextOf(value5[0]).Trim());
										if (text4.Length > 28)
										{
											text4 = text4.Substring(0, 28) + "…";
										}
										Control item3 = ((value5.Count > 1) ? value5[1] : value5[0]);
										hits.Add((i, item3, text4));
										findList.Items.Add(tabs.TabPages[i].Text + ((text.Length > 0) ? (" › " + text) : "") + " › " + text4);
									}
								}
								static string TextOf(Control x)
								{
									StringBuilder sb = new StringBuilder();
									Walk(x);
									return sb.ToString();
									void Walk(Control control2)
									{
										if (control2 is ComboBox comboBox)
										{
											if (comboBox.Items.Count <= 40)
											{
												foreach (object item12 in comboBox.Items)
												{
													sb.Append(item12).Append(' ');
												}
											}
										}
										else if (!(control2 is TextBox) && !(control2 is NumericUpDown) && !string.IsNullOrEmpty(control2.Text))
										{
											sb.Append(control2.Text).Append(' ');
										}
										foreach (Control control4 in control2.Controls)
										{
											Walk(control4);
										}
									}
								}
							}
						}
						if (hits.Count == 0)
						{
							findList.Items.Add("没有找到相关设置");
						}
					}
				}
			}
			finally
			{
				findList.EndUpdate();
			}
			int itemHeight = findList.ItemHeight;
			findList.SetBounds(findBar.Left + 10, findBar.Bottom, Math.Max(findBox.Width + 26, ClientSize.Width - 20), Math.Min(10, findList.Items.Count) * itemHeight + 4);
			if (findList.Items.Count > 0)
			{
				findList.Visible = true;
				findList.BringToFront();
			}
		}
		void Section(string title)
		{
			Panel p = new Panel
			{
				Height = 30,
				Dock = DockStyle.Fill,
				Margin = new Padding(0, (t.Controls.Count != 0) ? 10 : 0, 0, 2)
			};
			if (_secFont == null)
			{
				_secFont = new Font(UiFont.Name, 9.5f, FontStyle.Bold);
			}
			Label l = new Label
			{
				Text = title,
				AutoSize = true,
				Location = new Point(0, 6),
				Font = _secFont,
				ForeColor = Color.FromArgb(0, 95, 184)
			};
			Label line = new Label
			{
				AutoSize = false,
				Height = 1,
				BackColor = Color.FromArgb(222, 226, 232),
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
			};
			p.Tag = "sec:" + title;
			p.Controls.Add(l);
			p.Controls.Add(line);
			p.Layout += (object? _, LayoutEventArgs _) =>
			{
				line.Location = new Point(l.Right + 8, 16);
				line.Width = Math.Max(0, p.Width - l.Right - 8);
			};
			t.Controls.Add(p);
			t.SetColumnSpan(p, 2);
		}
		string Server()
		{
			if (!string.IsNullOrWhiteSpace(_ntp.Text))
			{
				return _ntp.Text.Trim();
			}
			return TimeSync.Servers[0];
		}
		void ShowBgm()
		{
			bool flag2 = !string.IsNullOrEmpty(_bgmFile);
			_bgmName.Text = (flag2 ? Path.GetFileName(_bgmFile) : "内置（天气预报风格）");
			_tip.SetToolTip(_bgmName, flag2 ? _bgmFile : "程序自带的原创轻音乐伴奏");
			bgmReset.Enabled = flag2;
			_bgmVolText.Text = _bgmVol.Value + "%";
		}
		void ShowWx()
		{
			Label wxStatus = _wxStatus;
			string text;
			if (Weather.Refreshing)
			{
				text = "刷新中…";
			}
			else
			{
				text = (Weather.Ok ? ($"{Weather.City} 更新于 {Weather.Updated:HH:mm}" + ((S.WeatherInterval > 0) ? $"，下次约 {Weather.Updated.AddMinutes(S.WeatherInterval):HH:mm}" : "（仅手动刷新）")) : Weather.LastError);
			}
			wxStatus.Text = text;
		}
	}

	private void ApplyLocation()
	{
		if (_results.SelectedIndex >= 0 && _results.SelectedIndex < _places.Count)
		{
			Weather.Place place = _places[_results.SelectedIndex];
			if (!_locApplied || S.Lat != place.Lat || S.Lon != place.Lon)
			{
				S.Lat = place.Lat;
				S.Lon = place.Lon;
				S.CityName = place.Name;
				S.AutoLocate = _auto.Checked && place.Detail.StartsWith(Weather.LocateSource) && Weather.LocateSource.Length > 0;
				_locApplied = true;
			}
		}
		else
		{
			bool autoLocate = S.AutoLocate;
			S.AutoLocate = _auto.Checked;
			if (S.AutoLocate && !autoLocate)
			{
				S.Lat = 0.0;
				S.Lon = 0.0;
			}
		}
	}
}
