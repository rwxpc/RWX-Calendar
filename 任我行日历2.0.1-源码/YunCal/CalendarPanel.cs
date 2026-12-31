using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

public sealed class CalendarPanel : Form, IThemeAware
{
	private readonly AppSettings S;

	private Theme T;

	private float K = 1f;

	private DateTime _month;

	private DateTime _sel;

	private int _hoverCell = -1;

	private int _tab;

	private bool _expanded;

	private int _collapsedX = int.MinValue;

	private readonly TextBox _title = new TextBox();

	private readonly ComboBox _time = new NoFocusCombo();

	private readonly ComboBox _repeat = new NoFocusCombo();

	private readonly ComboBox _yearBox = new NoFocusCombo();

	private readonly ComboBox _monthBox = new NoFocusCombo();

	private readonly Button _add = new Button();

	private readonly Timer _clock = new Timer
	{
		Interval = 500
	};

	private readonly Timer _anim = new Timer
	{
		Interval = 50
	};

	private readonly Stopwatch _animSw = Stopwatch.StartNew();

	private bool _sceneOn;

	public DateTime LastHidden = DateTime.MinValue;

	private readonly List<(RectangleF rect, CalEvent ev)> _delRects = new List<(RectangleF, CalEvent)>();

	private readonly List<(RectangleF rect, CalEvent ev)> _evRects = new List<(RectangleF, CalEvent)>();

	private ContextMenuStrip? _dayMenu;

	private RectangleF _prevBtn;

	private RectangleF _nextBtn;

	private RectangleF _todayBtn;

	private RectangleF _gridRect;

	private RectangleF _settingsBtn;

	private readonly RectangleF[] _tabRects = new RectangleF[5];

	private bool _syncing;

	private int _lastSec = -1;

	public Action<int> SpeakWeather;

	private RectangleF _wxSpeakBtn;

	private readonly List<(RectangleF rect, int days)> _speakBtns = new List<(RectangleF, int)>();

	private readonly List<(RectangleF rect, WeatherDay day)> _dayRects = new List<(RectangleF, WeatherDay)>();

	private readonly List<(RectangleF rect, int idx)> _cityRects = new List<(RectangleF, int)>();

	private int _cityIdx;

	private RectangleF _exitBtn;

	private RectangleF _alertBadge;

	private readonly List<(RectangleF rect, string url)> _alertRects = new List<(RectangleF, string)>();

	private readonly List<(RectangleF rect, AlertItem al)> _alertItems = new List<(RectangleF, AlertItem)>();

	private RectangleF _alertManage;

	public Func<Task> RefreshWeather;

	private RectangleF _wxRefreshBtn;

	private const int LW = 380;

	private const int RW = 400;

	private const int W = 780;

	private const int CityRowH = 24;

	private const int MaxCityRows = 3;

	private int _ex;

	private readonly List<(RectangleF rect, int idx)> _leftCityRects = new List<(RectangleF, int)>();

	private RectangleF _cityPick;

	private ContextMenuStrip _cityMenu;

	private readonly ToolTip _cityTip = new ToolTip
	{
		InitialDelay = 400,
		ReshowDelay = 200,
		AutoPopDelay = 8000
	};

	private readonly ToolTip _dayTip = new ToolTip
	{
		AutoPopDelay = 20000
	};

	private readonly Timer _dayTipTimer = new Timer();

	private int _dayTipCell = -1;

	private Point _dayTipAt;

	private ContextMenuStrip _copyMenu;

	private string _cityFull = "";

	private string _cityShown = "";

	private RectangleF _cityTipRect;

	private bool _cityTipOn;

	private const float CellH = 48f;

	private const float Pad = 14f;

	private const float RX = 386f;

	private static readonly string[] TabNames = new string[5] { "日程", "黄历", "未来15天天气", "订阅日历", "更多" };

	private readonly List<(RectangleF rect, string key)> _moreRects = new List<(RectangleF, string)>();

	private int _moreHot = -1;

	private static readonly (string key, string text, string desc)[] MoreItems = new (string, string, string)[17]
	{
		("settings", "设置…", "任务栏格式、天气、报时、语音等"),
		("refresh", "刷新天气", "立即重新获取天气和预警"),
		("speak", "播报天气", "按设置的天数语音播报"),
		("wxdetail", "天气详情", "气压能见度、短时降水、24 小时、空气质量、生活指数"),
		("history", "历史上的今天", "这一天发生过的大事、名人诞辰与逝世"),
		("world", "世界时间", "各地当前时间、时差与时间换算"),
		("fest", "节日查询 / 自定义节日", "中国与世界节日（公历、农历），添加自己的节日"),
		("notes", "记事本 / 倒计时", "随手记事；纪念日倒计时、计时器（番茄钟）"),
		("alarm", "闹钟", "定时响铃，中文语音播报闹钟详情；工作日/节假日重复"),
		("alerts", "预警管理", "忽略、屏蔽某类预警，最低等级，历史预警"),
		("datetime", "日期和时间设置", "打开 Windows 日期和时间"),
		("folder", "打开数据文件夹", "设置和日程保存位置"),
		("sync", "导出 / 导入数据", "与安卓版互相同步，不用云"),
		("explorer", "重启资源管理器", "任务栏显示异常时使用"),
		("about", "关于任我行日历", "版本号与全部功能介绍"),
		("reset", "重置软件", "恢复默认设置并重新启动"),
		("exit", "退出任我行日历", "任务栏恢复为系统时钟")
	};

	private Font _ctlFont;

	private bool _flip;

	private readonly Dictionary<(float, FontStyle), Font> _fonts = new Dictionary<(float, FontStyle), Font>();

	private string _pfn;

	private readonly Dictionary<int, SolidBrush> _brushes = new Dictionary<int, SolidBrush>();

	private readonly Dictionary<int, StringFormat> _formats = new Dictionary<int, StringFormat>();

	private static readonly string[] HeadMon = new string[7] { "一", "二", "三", "四", "五", "六", "日" };

	private static readonly string[] HeadSun = new string[7] { "日", "一", "二", "三", "四", "五", "六" };

	private RectangleF _closeRight;

	private int _tabHot = -1;

	private bool _dialogOpen;

	private readonly List<(RectangleF rect, string key, int idx)> _subRects = new List<(RectangleF, string, int)>();

	private static readonly int[] SubHours = new int[5] { 1, 3, 6, 12, 24 };

	private RectangleF _mapLink;

	private RectangleF _detLink;

	private ContextMenuStrip _alertMenu;

	private float SceneH => 189 + _ex;

	private int H => 582 + _ex;

	private float NavY => 190 + _ex;

	private float GridTop => 228 + _ex;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 128;
			return createParams;
		}
	}

	private int LWp => (int)(380f * K);

	private int RWp => ClientSize.Width - (int)(380f * K);

	private string PanelFontName => _pfn ?? (_pfn = ((string.IsNullOrWhiteSpace(S.PanelFont) || !FontCache.Has(S.PanelFont)) ? UiFont.Name : S.PanelFont));

	private Color ClockColor
	{
		get
		{
			if (S.PanelClock == 0)
			{
				return T.Text;
			}
			return Color.FromArgb(255, Color.FromArgb(S.PanelClock));
		}
	}

	public event Action OpenSettings;

	public event Action ExitRequested;

	public event Action Closed2;

	public event Action<string> MenuAction;

	private CityWx SelCity()
	{
		if (_cityIdx <= 0 || _cityIdx > S.Cities.Count)
		{
			_cityIdx = 0;
			return Weather.Main;
		}
		SavedCity savedCity = S.Cities[_cityIdx - 1];
		if (Weather.Others.TryGetValue(savedCity.Name, out CityWx value) && value.Ok && (DateTime.Now - value.Updated).TotalMinutes < 30.0)
		{
			return value;
		}
		if (value == null || !value.Loading)
		{
			Weather.RefreshOthersAsync(S).ContinueWith((Task _) =>
			{
				try
				{
					if (IsHandleCreated)
					{
						BeginInvoke((Action)Invalidate);
					}
				}
				catch
				{
				}
			});
		}
		return value ?? new CityWx
		{
			Name = savedCity.Name,
			Loading = true
		};
	}

	private void DayTipArm(int c, Point p)
	{
		if (c != _dayTipCell)
		{
			_dayTipCell = c;
			_dayTipTimer.Stop();
			_dayTip.Hide(this);
			if (c >= 0 && S.HoverOn)
			{
				_dayTipAt = p;
				_dayTipTimer.Interval = Math.Clamp(S.HoverDelay, 200, 3000);
				_dayTipTimer.Tick -= DayTipShow;
				_dayTipTimer.Tick += DayTipShow;
				_dayTipTimer.Start();
			}
		}
	}

	private void DayTipShow(object sender, EventArgs e)
	{
		_dayTipTimer.Stop();
		if (_dayTipCell >= 0 && Visible)
		{
			DateTime d = GridStart().AddDays(_dayTipCell);
			_dayTip.Show(Life.Preview(S, d), this, ToPhys(new Point(_dayTipAt.X + 14, _dayTipAt.Y + 18)), 20000);
		}
	}

	/// <summary>日期右键菜单（截图 1）：设置日程 / 查看当日日程 / 回到今天。</summary>
	private void DayMenu(DateTime d, Point p)
	{
		_dayMenu?.Dispose();
		_dayMenu = new ContextMenuStrip
		{
			ShowImageMargin = false,
			Font = F(13f)
		};
		_dayMenu.Items.Add("设置日程", null, (object? _, EventArgs _) =>
		{
			_sel = d.Date;
			HidePanel();
			SchedulePanel.ShowOnce(S, d.Date);
		});
		_dayMenu.Items.Add("查看当日日程", null, (object? _, EventArgs _) =>
		{
			_sel = d.Date;
			HidePanel();
			SchedulePanel.ShowOnce(S, d.Date);
		});
		_dayMenu.Items.Add(new ToolStripSeparator());
		_dayMenu.Items.Add("回到今天", null, (object? _, EventArgs _) =>
		{
			DateTime today = DateTime.Today;
			_sel = today;
			if (_month != new DateTime(today.Year, today.Month, 1))
			{
				_month = new DateTime(today.Year, today.Month, 1);
				SyncBoxes();
			}
			Invalidate();
		});
		_dayMenu.Show(this, p);
	}

	private void CopyMenu(DateTime d, Point p)
	{
		_copyMenu?.Dispose();
		_dayTip.Hide(this);
		_dayTipTimer.Stop();
		_copyMenu = new ContextMenuStrip
		{
			ShowImageMargin = false,
			Font = F(13f)
		};
		_copyMenu.Items.Add(new ToolStripLabel("复制日期")
		{
			ForeColor = SystemColors.GrayText
		});
		foreach (string item in Life.Formats(S))
		{
			string text = Life.Format(item, d);
			if (text.Length == 0)
			{
				continue;
			}
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(text);
			toolStripMenuItem.Click += (object? _, EventArgs _) =>
			{
				try
				{
					Clipboard.SetText(text);
				}
				catch
				{
				}
			};
			_copyMenu.Items.Add(toolStripMenuItem);
		}
		_copyMenu.Items.Add(new ToolStripSeparator());
		ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("自定义格式…");
		toolStripMenuItem2.Click += (object? _, EventArgs _) =>
		{
			HidePanel();
			OpenSettings?.Invoke();
		};
		_copyMenu.Items.Add(toolStripMenuItem2);
		_copyMenu.Show(this, ToPhys(p));
	}

	private void SetCityTip(string full, string shown, RectangleF r)
	{
		_cityFull = full ?? "";
		_cityShown = shown ?? "";
		_cityTipRect = r;
	}

	private string FitPlace(Graphics g, string pre, string city, string post, float avail, Font f)
	{
		foreach (string item in PlaceVariants(city))
		{
			if (TextW(g, pre + item + post, f) <= avail)
			{
				return item;
			}
		}
		return null;
	}

	internal static List<string> PlaceVariants(string name)
	{
		List<string> list = new List<string>();
		name = (name ?? "").Trim();
		Add(name);
		List<string> list2 = (from Match m in Regex.Matches(name, ".+?(特别行政区|自治区|自治州|自治县|自治旗|地区|街道|省|市|州|盟|区|县|旗|镇|乡|$)")
			select m.Value.Trim() into v
			where v.Length > 0
			select v).ToList();
		if (list2.Count >= 2)
		{
			int num;
			for (num = 0; num < list2.Count - 1 && Regex.IsMatch(list2[num], "(省|自治区|特别行政区)$"); num++)
			{
			}
			List<string> list3 = list2.Skip(num).ToList();
			Add(string.Concat(list3));
			if (list3.Count >= 2)
			{
				Add(((list3[0].Length > 2 && list3[0].EndsWith("市")) ? list3[0].Substring(0, list3[0].Length - 1) : list3[0]) + "·" + list3[list3.Count - 1]);
				Add(list3[list3.Count - 1]);
				Add(list3[0]);
			}
		}
		string[] array = name.Split(new char[3] { ',', '，', ' ' }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Length > 1)
		{
			Add(array[0]);
		}
		return list;
		void Add(string x)
		{
			x = (x ?? "").Trim();
			if (x.Length > 0 && !list.Contains(x))
			{
				list.Add(x);
			}
		}
	}

	private void UpdateCityTip(Point p)
	{
		bool flag = _cityTipRect.Contains(p) && _cityFull.Length > 0 && !_cityShown.Contains(_cityFull);
		if (flag != _cityTipOn)
		{
			_cityTipOn = flag;
			if (flag)
			{
				_cityTip.Show(_cityFull, this, ToPhys(new Point((int)_cityTipRect.X, (int)_cityTipRect.Bottom + 2)), 6000);
			}
			else
			{
				_cityTip.Hide(this);
			}
		}
	}

	private void ShowCityMenu()
	{
		_cityMenu?.Dispose();
		_cityMenu = new ContextMenuStrip
		{
			ShowImageMargin = false,
			Font = F(13f)
		};
		List<string> list = new List<string> { "本地 · " + (string.IsNullOrEmpty(Weather.City) ? "定位中" : Weather.City) };
		list.AddRange(from c in S.Cities.Take(10)
			select c.Name);
		for (int num = 0; num < list.Count; num++)
		{
			int idx = num;
			Weather.Others.TryGetValue((idx == 0) ? "" : list[idx], out CityWx value);
			string text;
			if (idx != 0)
			{
				text = ((value != null && value.Ok) ? $"   {Weather.Text(value.Code)} {Math.Round(value.Temp)}℃" : "");
			}
			else
			{
				text = (Weather.Ok ? $"   {Weather.Text(Weather.Code)} {Math.Round(Weather.Temp)}℃" : "");
			}
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(((idx == _cityIdx) ? "✓ " : "    ") + list[num] + text);
			if (idx == _cityIdx)
			{
				toolStripMenuItem.Font = F(13f, FontStyle.Bold);
			}
			toolStripMenuItem.Click += (object? _, EventArgs _) =>
			{
				_cityIdx = idx;
				Invalidate();
			};
			_cityMenu.Items.Add(toolStripMenuItem);
		}
		_cityMenu.Items.Add(new ToolStripSeparator());
		ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("    ＋ 管理城市…");
		toolStripMenuItem2.Click += (object? _, EventArgs _) =>
		{
			HidePanel();
			OpenSettings?.Invoke();
		};
		_cityMenu.Items.Add(toolStripMenuItem2);
		_cityMenu.Show(this, ToPhys(new Point((int)_cityPick.X, (int)_cityPick.Bottom)));
		Weather.RefreshOthersAsync(S).ContinueWith((Task _) =>
		{
			try
			{
				if (IsHandleCreated)
				{
					BeginInvoke((Action)Invalidate);
				}
			}
			catch
			{
			}
		});
	}

	public CalendarPanel(AppSettings s)
	{
		S = s;
		T = MakeTheme();
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		TopMost = true;
		StartPosition = FormStartPosition.Manual;
		KeyPreview = true;
		DoubleBuffered = true;
		AutoScaleMode = AutoScaleMode.None;
		base.Text = "任我行日历";
		_month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
		_sel = DateTime.Today;
		_time.DropDownStyle = ComboBoxStyle.DropDown;
		_time.Items.Add("全天");
		for (int i = 0; i < 24; i++)
		{
			_time.Items.Add($"{i:00}:00");
			_time.Items.Add($"{i:00}:30");
		}
		_time.Text = "全天";
		_repeat.DropDownStyle = ComboBoxStyle.DropDownList;
		_repeat.Items.AddRange(new object[6] { "不重复", "每天", "每周", "每月", "每年", "每年(农历)" });
		if (S.EvWorkday)
		{
			_repeat.Items.Add("法定工作日");
		}
		_repeat.SelectedIndex = 0;
		_yearBox.DropDownStyle = ComboBoxStyle.DropDownList;
		_yearBox.MaxDropDownItems = 15;
		for (int j = 1901; j <= 2100; j++)
		{
			_yearBox.Items.Add(j + "年");
		}
		_monthBox.DropDownStyle = ComboBoxStyle.DropDownList;
		_monthBox.MaxDropDownItems = 12;
		for (int k = 1; k <= 12; k++)
		{
			_monthBox.Items.Add(k + "月");
		}
		_yearBox.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			FromBoxes();
		};
		_monthBox.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			FromBoxes();
		};
		_title.PlaceholderText = "新建日程，回车添加";
		_add.Text = "添加";
		_add.FlatStyle = FlatStyle.Flat;
		_add.Click += (object? _, EventArgs _) =>
		{
			AddEvent();
		};
		_title.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				AddEvent();
			}
		};
		Controls.AddRange(new Control[6] { _title, _time, _repeat, _add, _yearBox, _monthBox });
		_clock.Tick += (object? _, EventArgs _) =>
		{
			int second = DateTime.Now.Second;
			if (second != _lastSec)
			{
				_lastSec = second;
				Inv(new Rectangle(0, 0, (int)(380f * K), (int)(96f * K)));
			}
		};
		_anim.Tick += (object? _, EventArgs _) =>
		{
			if (_sceneOn)
			{
				Inv(R(0f, 0f, 380f, SceneH));
			}
			if (WxIcon.Animate)
			{
				Inv(R(16f, 100f, 54f, 54f));
			}
		};
		Deactivate += (object? _, EventArgs _) =>
		{
			if (!_dialogOpen && !_yearBox.DroppedDown && !_monthBox.DroppedDown)
			{
				ContextMenuStrip cityMenu = _cityMenu;
				if (cityMenu == null || !cityMenu.Visible)
				{
					HidePanel();
				}
			}
		};
		ApplyScale();
		SyncBoxes();
		UpdateTabControls();
	}

	private void ApplyScale()
	{
		K = (float)DeviceDpi / 96f * (float)Math.Clamp(S.PanelZoom, 70, 160) / 100f;
		try
		{
			Rectangle workingArea = Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
			float num = Math.Min((float)(workingArea.Height - 8) / (float)(582 + _ex), (float)(workingArea.Width - 8) / (float)(_expanded ? 780 : 380));
			if (num > 0.3f && K > num)
			{
				K = num;
			}
		}
		catch
		{
		}
		_ex = 0;
		ClientSize = new Size((int)((float)(_expanded ? 780 : 380) * K), (int)((float)H * K));
		if (_ctlFont == null || Math.Abs(_ctlFont.Size - 13f * K) > 0.01f || _ctlFont.Name != PanelFontName)
		{
			Font font = new Font(PanelFontName, 13f * K, GraphicsUnit.Pixel);
			Control[] array = new Control[6] { _title, _time, _repeat, _add, _yearBox, _monthBox };
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Font = font;
			}
			_ctlFont?.Dispose();
			_ctlFont = font;
		}
		PlaceControls();
		ApplyTheme();
	}

	private void PlaceControls()
	{
		float num = H - 44;
		_title.Bounds = PhysRect(R(394f, num, 130f, 28f));
		_time.Bounds = PhysRect(R(528f, num, 66f, 28f));
		_repeat.Bounds = PhysRect(R(598f, num, 58f, 28f));
		_add.Bounds = PhysRect(R(720f, num - 1f, 46f, 30f));
		_yearBox.Bounds = PhysRect(R(14f, NavY, 86f, 28f));
		_monthBox.Bounds = PhysRect(R(106f, NavY, 62f, 28f));
	}

	private Point ToLog(Point p)
	{
		if (_flip)
		{
			if (p.X >= RWp)
			{
				return new Point(p.X - RWp, p.Y);
			}
			return new Point(p.X + LWp, p.Y);
		}
		return p;
	}

	private Point ToPhys(Point p)
	{
		if (_flip)
		{
			if (p.X >= LWp)
			{
				return new Point(p.X - LWp, p.Y);
			}
			return new Point(p.X + RWp, p.Y);
		}
		return p;
	}

	private Rectangle PhysRect(Rectangle r)
	{
		if (!_flip)
		{
			return r;
		}
		if (r.Right <= LWp + 1)
		{
			r.Offset(RWp, 0);
			return r;
		}
		if (r.Left >= LWp - 1)
		{
			r.Offset(-LWp, 0);
			return r;
		}
		return ClientRectangle;
	}

	private void Inv(Rectangle r)
	{
		Invalidate(PhysRect(r));
	}

	private Point CurLog()
	{
		return ToLog(PointToClient(System.Windows.Forms.Cursor.Position));
	}

	private MouseEventArgs LogE(MouseEventArgs e)
	{
		if (!_flip)
		{
			return e;
		}
		Point point = ToLog(e.Location);
		return new MouseEventArgs(e.Button, e.Clicks, point.X, point.Y, e.Delta);
	}

	private Rectangle R(float x, float y, float w, float h)
	{
		return new Rectangle((int)(x * K), (int)(y * K), (int)(w * K), (int)(h * K));
	}

	private void ApplyTheme()
	{
		BackColor = T.Back;
		Control[] array = new Control[5] { _title, _time, _repeat, _yearBox, _monthBox };
		foreach (Control obj in array)
		{
			obj.BackColor = T.Card;
			obj.ForeColor = T.Text;
		}
		_add.BackColor = T.Accent;
		_add.ForeColor = T.AccentText;
		_add.FlatAppearance.BorderSize = 0;
	}

	public void ApplyUiTheme()
	{
		T = Theme.Current();
		ApplyTheme();
		Invalidate();
	}

	private void SyncBoxes()
	{
		_syncing = true;
		_yearBox.SelectedIndex = Math.Clamp(_month.Year - 1901, 0, 199);
		_monthBox.SelectedIndex = _month.Month - 1;
		_syncing = false;
	}

	private void FromBoxes()
	{
		if (!_syncing && _yearBox.SelectedIndex >= 0 && _monthBox.SelectedIndex >= 0)
		{
			_month = new DateTime(1901 + _yearBox.SelectedIndex, _monthBox.SelectedIndex + 1, 1);
			Invalidate();
		}
	}

	private void UpdateTabControls()
	{
		bool flag = _expanded && _tab == 0;
		TextBox title = _title;
		ComboBox time = _time;
		ComboBox repeat = _repeat;
		bool flag2 = (_add.Visible = flag);
		bool flag4 = (repeat.Visible = flag2);
		bool visible = (time.Visible = flag4);
		title.Visible = visible;
	}

	protected override void OnDpiChanged(DpiChangedEventArgs e)
	{
		base.OnDpiChanged(e);
		ApplyScale();
		Invalidate();
	}

	public void ShowAt(Rectangle anchor)
	{
		T = MakeTheme();
		ApplyTheme();
		_expanded = false;
		_flip = false;
		_collapsedX = int.MinValue;
		UpdateTabControls();
		_month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
		_sel = DateTime.Today;
		SyncBoxes();
		Screen screen = Screen.FromPoint(new Point(anchor.Left + anchor.Width / 2, anchor.Top + anchor.Height / 2));
		if (!Visible)
		{
			Location = new Point(-32000, -32000);
			Show();
		}
		ApplyScale();
		Rectangle workingArea = screen.WorkingArea;
		int num = (int)(10f * K);
		int val = Math.Min(anchor.Right, workingArea.Right - num) - Width;
		val = Math.Max(workingArea.Left + num, Math.Min(val, workingArea.Right - Width - num));
		int y;
		if (anchor.Top >= workingArea.Bottom - 2)
		{
			y = workingArea.Bottom - Height - num;
		}
		else
		{
			y = ((anchor.Bottom <= workingArea.Top + 2) ? (workingArea.Top + num) : Math.Max(workingArea.Top + num, anchor.Top - Height - num));
		}
		Location = new Point(val, y);
		Native.StyleWin11(Handle, T.Dark);
		Activate();
		Native.SetForegroundWindow(Handle);
		_clock.Start();
		if ((S.PanelScene && S.PanelSceneAnim) || WxIcon.Animate)
		{
			_anim.Start();
		}
		else
		{
			_anim.Stop();
		}
		Invalidate();
	}

	private void OpenTab(int i, bool toggle = true)
	{
		if ((_expanded && _tab == i) & toggle)
		{
			SetExpanded(on: false);
			return;
		}
		_tab = i;
		if (!_expanded)
		{
			SetExpanded(on: true);
			return;
		}
		UpdateTabControls();
		Invalidate();
	}

	private void SetExpanded(bool on)
	{
		if (_expanded == on)
		{
			return;
		}
		Rectangle workingArea = Screen.FromControl(this).WorkingArea;
		int num = (int)(10f * K);
		SuspendLayout();
		if (on)
		{
			_collapsedX = Left;
			_expanded = true;
			int num2 = (int)(780f * K);
			int num3 = num2 - (int)(380f * K);
			int num4;
			if (Left - num3 >= workingArea.Left)
			{
				_flip = true;
				num4 = Left - num3;
			}
			else
			{
				_flip = false;
				num4 = Left;
				if (num4 + num2 > workingArea.Right - num)
				{
					num4 = Math.Max(workingArea.Left + num, workingArea.Right - num - num2);
				}
			}
			Bounds = new Rectangle(num4, Top, num2, (int)((float)H * K));
		}
		else
		{
			_expanded = false;
			_flip = false;
			Bounds = new Rectangle((_collapsedX != int.MinValue) ? _collapsedX : Left, Top, (int)(380f * K), (int)((float)H * K));
		}
		PlaceControls();
		UpdateTabControls();
		ResumeLayout();
		Invalidate();
	}

	public void HidePanel()
	{
		if (!Visible)
		{
			return;
		}
		_clock.Stop();
		_anim.Stop();
		Hide();
		LastHidden = DateTime.Now;
		if (_sel.Date != DateTime.Today || _month != new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1))
		{
			_month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
			_sel = DateTime.Today;
			try
			{
				SyncBoxes();
			}
			catch
			{
			}
		}
		Closed2?.Invoke();
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if (keyData == Keys.Escape)
		{
			HidePanel();
			return true;
		}
		if (!_title.Focused && !_time.Focused)
		{
			switch (keyData)
			{
			case Keys.Prior:
				ShiftMonth(-1);
				return true;
			case Keys.Next:
				ShiftMonth(1);
				return true;
			case Keys.Prior | Keys.Control:
				ShiftMonth(-12);
				return true;
			case Keys.Next | Keys.Control:
				ShiftMonth(12);
				return true;
			}
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}

	private void ShiftMonth(int d)
	{
		DateTime month = _month.AddMonths(d);
		if (month.Year >= 1901 && month.Year <= 2100)
		{
			_month = month;
			SyncBoxes();
			Invalidate();
		}
	}

	private void AddEvent()
	{
		string text = _title.Text.Trim();
		if (text.Length == 0)
		{
			return;
		}
		string text2 = _time.Text.Trim();
		if (text2 == "全天" || text2.Length == 0)
		{
			text2 = "";
		}
		else
		{
			if (!TimeSpan.TryParse(text2, out var result) || !(result.TotalHours < 24.0))
			{
				_time.Text = "全天";
				MessageBox.Show(this, "时间格式应为 HH:mm，例如 08:30", "任我行日历");
				return;
			}
			text2 = $"{result.Hours:00}:{result.Minutes:00}";
		}
		CalEvent calEvent = new CalEvent
		{
			Title = text,
			Date = _sel.Date,
			Time = text2,
			Repeat = (Repeat)_repeat.SelectedIndex
		};
		if (S.EvMulti && S.EvDefaultReminders != null && S.EvDefaultReminders.Count > 0 && (S.EvDefaultReminders.Count != 1 || S.EvDefaultReminders[0] != 0))
		{
			calEvent.Reminders = S.EvDefaultReminders.ToList();
		}
		if (calEvent.Repeat == Repeat.LunarYearly && Lunar.InRange(_sel))
		{
			Lunar.LunarDate lunarDate = Lunar.Get(_sel);
			calEvent.LunarMonth = lunarDate.Month;
			calEvent.LunarDay = lunarDate.Day;
		}
		if (text2 != "" && calEvent.Repeat == Repeat.None && _sel.Date + TimeSpan.Parse(text2) <= DateTime.Now)
		{
			calEvent.LastFired = DateTime.Today.ToString("yyyy-MM-dd");
		}
		EventStore.All.Add(calEvent);
		EventStore.Save();
		_title.Text = "";
		_repeat.SelectedIndex = 0;
		Invalidate();
	}

	private Theme MakeTheme()
	{
		Theme theme = Theme.Current();
		if (S.PanelText != 0)
		{
			theme.Text = C(S.PanelText);
		}
		if (S.PanelSub != 0)
		{
			theme.Sub = C(S.PanelSub);
		}
		if (S.PanelAccent != 0)
		{
			theme.Accent = C(S.PanelAccent);
			theme.AccentText = ((theme.Accent.GetBrightness() > 0.6f) ? Color.Black : Color.White);
		}
		return theme;
		static Color C(int v)
		{
			return Color.FromArgb(255, Color.FromArgb(v));
		}
	}

	private void Gear(Graphics g, RectangleF r, Color c)
	{
		float num = r.X + r.Width / 2f;
		float num2 = r.Y + r.Height / 2f;
		float num3 = Math.Min(r.Width, r.Height) / 16f;
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		using GraphicsPath graphicsPath = new GraphicsPath();
		float num4 = 5.9f * num3;
		float num5 = 4.5f * num3;
		List<PointF> list = new List<PointF>();
		for (int i = 0; i < 8; i++)
		{
			double num6 = Math.PI * 2.0 * (double)i / 8.0;
			double num7 = Math.PI / 4.0;
			double[] array = new double[4]
			{
				num6 - num7 * 0.3,
				num6 - num7 * 0.18,
				num6 + num7 * 0.18,
				num6 + num7 * 0.3
			};
			float[] array2 = new float[4] { num5, num4, num4, num5 };
			for (int j = 0; j < 4; j++)
			{
				list.Add(new PointF(num + (float)Math.Cos(array[j]) * array2[j], num2 + (float)Math.Sin(array[j]) * array2[j]));
			}
		}
		graphicsPath.AddPolygon(list.ToArray());
		float num8 = 2f * num3;
		graphicsPath.AddEllipse(num - num8, num2 - num8, num8 * 2f, num8 * 2f);
		using SolidBrush brush = new SolidBrush(c);
		g.FillPath(brush, graphicsPath);
		g.SmoothingMode = smoothingMode;
	}

	private void Cross(Graphics g, Color c, RectangleF r, float pt)
	{
		float num = r.X + r.Width / 2f;
		float num2 = r.Y + r.Height / 2f;
		float num3 = pt * K * 0.36f;
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		using Pen pen = new Pen(c, Math.Max(1.2f, 1.3f * K))
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		g.DrawLine(pen, num - num3, num2 - num3, num + num3, num2 + num3);
		g.DrawLine(pen, num - num3, num2 + num3, num + num3, num2 - num3);
		g.SmoothingMode = smoothingMode;
	}

	private void Speaker(Graphics g, RectangleF r, Color c)
	{
		float num = r.X + r.Width / 2f;
		float num2 = r.Y + r.Height / 2f;
		float num3 = Math.Min(r.Width, r.Height) / 16f;
		using SolidBrush brush = new SolidBrush(c);
		g.FillPolygon(brush, new PointF[6]
		{
			new PointF(num - 6f * num3, num2 - 2.5f * num3),
			new PointF(num - 3.5f * num3, num2 - 2.5f * num3),
			new PointF(num + 0.5f * num3, num2 - 6f * num3),
			new PointF(num + 0.5f * num3, num2 + 6f * num3),
			new PointF(num - 3.5f * num3, num2 + 2.5f * num3),
			new PointF(num - 6f * num3, num2 + 2.5f * num3)
		});
		using Pen pen = new Pen(c, 1.4f * num3)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		g.DrawArc(pen, num - 1f * num3, num2 - 3f * num3, 5f * num3, 6f * num3, -50f, 100f);
		g.DrawArc(pen, num - 1.5f * num3, num2 - 6f * num3, 9f * num3, 12f * num3, -50f, 100f);
	}

	private static void Snowflake(Graphics g, RectangleF r)
	{
		float num = r.X + r.Width / 2f;
		float num2 = r.Y + r.Height / 2f;
		float num3 = Math.Min(r.Width, r.Height) / 2f;
		using Pen pen = new Pen(Color.FromArgb(70, 170, 245), Math.Max(1.2f, num3 / 3.5f))
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		using SolidBrush brush = new SolidBrush(Color.FromArgb(150, 110, 240));
		for (int i = 0; i < 6; i++)
		{
			double num4 = Math.PI / 3.0 * (double)i + Math.PI / 2.0;
			float num5 = (float)Math.Cos(num4) * num3 * 0.85f;
			float num6 = (float)Math.Sin(num4) * num3 * 0.85f;
			g.DrawLine(pen, num, num2, num + num5, num2 + num6);
			float num7 = num3 / 3.2f;
			g.FillEllipse(brush, num + num5 - num7 / 2f, num2 + num6 - num7 / 2f, num7, num7);
		}
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(40, 140, 230));
		float num8 = num3 / 2.6f;
		g.FillEllipse(brush2, num - num8 / 2f, num2 - num8 / 2f, num8, num8);
	}

	private static void Drop(Graphics g, RectangleF r)
	{
		using GraphicsPath graphicsPath = new GraphicsPath();
		float width = r.Width;
		float height = r.Height;
		float x = r.X;
		float y = r.Y;
		graphicsPath.AddBezier(x + width / 2f, y, x + width * 0.15f, y + height * 0.45f, x - width * 0.05f, y + height, x + width / 2f, y + height);
		graphicsPath.AddBezier(x + width / 2f, y + height, x + width * 1.05f, y + height, x + width * 0.85f, y + height * 0.45f, x + width / 2f, y);
		using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(x, y - 1f, width, height + 2f), Color.FromArgb(110, 215, 255), Color.FromArgb(25, 110, 235), 90f))
		{
			g.FillPath(brush, graphicsPath);
		}
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(200, 255, 255, 255));
		g.FillEllipse(brush2, x + width * 0.28f, y + height * 0.52f, width * 0.2f, height * 0.22f);
	}

	private Font F(float px, FontStyle st = FontStyle.Regular)
	{
		(float, FontStyle) key = (px * K, st);
		if (!_fonts.TryGetValue(key, out Font value))
		{
			value = (_fonts[key] = new Font(PanelFontName, px * K, st, GraphicsUnit.Pixel));
		}
		return value;
	}

	public void ReleaseCaches()
	{
		if (!Visible)
		{
			ClearFonts();
			WxScene.ClearCache();
		}
	}

	public void WarmUp()
	{
		try
		{
			_ = Handle;
			using Bitmap bitmap = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
			DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
		}
		catch
		{
		}
	}

	private void ClearFonts()
	{
		foreach (Font value in _fonts.Values)
		{
			value.Dispose();
		}
		_fonts.Clear();
	}

	private RectangleF RF(float x, float y, float w, float h)
	{
		return new RectangleF(x * K, y * K, w * K, h * K);
	}

	private static GraphicsPath Round(RectangleF r, float rad)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		float num = rad * 2f;
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	private void Fill(Graphics g, RectangleF r, Color c, float rad)
	{
		using GraphicsPath path = Round(r, rad * K);
		using SolidBrush brush = new SolidBrush(c);
		g.FillPath(brush, path);
	}

	private void DrawT(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false)
	{
		g.DrawString(Native.Glyph(s), f, BrushOf(c), r, FormatOf(h, v, wrap));
	}

	private SolidBrush BrushOf(Color c)
	{
		int key = c.ToArgb();
		if (_brushes.TryGetValue(key, out SolidBrush value))
		{
			return value;
		}
		if (_brushes.Count > 96)
		{
			foreach (SolidBrush value2 in _brushes.Values)
			{
				value2.Dispose();
			}
			_brushes.Clear();
		}
		return _brushes[key] = new SolidBrush(c);
	}

	private StringFormat FormatOf(StringAlignment h, StringAlignment v, bool wrap)
	{
		int key = (int)h * 16 + (int)v * 2 + (wrap ? 1 : 0);
		if (_formats.TryGetValue(key, out StringFormat value))
		{
			return value;
		}
		value = new StringFormat
		{
			Alignment = h,
			LineAlignment = v,
			Trimming = StringTrimming.EllipsisCharacter
		};
		if (!wrap)
		{
			value.FormatFlags = StringFormatFlags.NoWrap;
		}
		return _formats[key] = value;
	}

	private void DrawH(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false)
	{
		if (_sceneOn)
		{
			RectangleF r2 = r;
			r2.Offset(K, K);
			DrawT(g, s, f, Color.FromArgb(90, 0, 0, 0), r2, h, v, wrap);
		}
		DrawT(g, s, f, c, r, h, v, wrap);
	}

	private DateTime GridStart()
	{
		int dayOfWeek = (int)_month.DayOfWeek;
		int num = (S.WeekStartsMonday ? ((dayOfWeek + 6) % 7) : dayOfWeek);
		return _month.AddDays(-num);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		Rectangle clipRectangle = e.ClipRectangle;
		if (_flip)
		{
			int rWp = RWp;
			bool flag = clipRectangle.Bottom <= (int)(SceneH * K) + 1 && clipRectangle.Left >= rWp;
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(new Rectangle(rWp, 0, LWp, ClientSize.Height));
			graphics.TranslateTransform(rWp, 0f);
			PaintLeft(graphics, flag);
			graphics.Restore(gstate);
			if (!flag)
			{
				if (clipRectangle.Left < rWp)
				{
					gstate = graphics.Save();
					graphics.SetClip(new Rectangle(0, 0, rWp, ClientSize.Height));
					graphics.TranslateTransform(-LWp, 0f);
					PaintRight(graphics);
					graphics.Restore(gstate);
				}
				using Pen pen = new Pen(T.Line, 1f);
				graphics.DrawLine(pen, rWp - 1, 12f * K, rWp - 1, (float)(H - 12) * K);
			}
		}
		else if (clipRectangle.Bottom <= (int)(SceneH * K) + 1 && clipRectangle.Right <= (int)(380f * K))
		{
			PaintLeft(graphics, headerOnly: true);
		}
		else
		{
			PaintLeft(graphics);
			PaintRight(graphics);
		}
	}

	private void DrawSelDayWx(Graphics g, CityWx wc, Color hMain, Color hSub)
	{
		WeatherDay weatherDay = wc.DayOf(_sel);
		int days = (_sel.Date - DateTime.Today).Days;
		string value;
		if (days == 1)
		{
			value = "明天";
		}
		else if (days == 2)
		{
			value = "后天";
		}
		else if (days == -1)
		{
			value = "昨天";
		}
		else if (days == -2)
		{
			value = "前天";
		}
		else
		{
			value = ((days > 0) ? $"{days}天后" : $"{-days}天前");
		}
		string text = (wc.IsMain ? Weather.City : wc.Name);
		string s = $"{_sel:M月d日} {Lunar.WeekNames[(int)_sel.DayOfWeek]} · {value}";
		DrawH(g, s, F(12f), hSub, RF(154f, 104f, 152f, 22f), StringAlignment.Far);
		if (weatherDay == null)
		{
			DrawH(g, text + ((S.Cities.Count > 0) ? " ▾" : ""), F(14f, FontStyle.Bold), hMain, RF(26f, 104f, 150f, 26f));
			DrawH(g, (days > 0) ? "暂无这一天的预报（可查看未来 15 天）" : "暂无这一天的天气（可查看过去 31 天）", F(12f), hSub, RF(26f, 130f, 328f, 22f));
			DrawH(g, "关闭面板或点“今”回到今天", F(11f), hSub, RF(26f, 153f, 328f, 22f));
			if (S.Cities.Count > 0)
			{
				_cityPick = RF(14f, 100f, 170f, 30f);
			}
			return;
		}
		WxIcon.Draw(g, RF(20f, 104f, 46f, 46f), Weather.Kind(weatherDay.Code), night: false, WxIcon.T);
		DrawH(g, $"{Math.Round(weatherDay.Min)}~{Math.Round(weatherDay.Max)}℃", F(20f, FontStyle.Bold), hMain, RF(70f, 101f, 130f, 30f));
		string text2 = Weather.Text(weatherDay.Code) + " · ";
		string text3 = ((S.Cities.Count > 0) ? " ▾" : "");
		string text4 = ((weatherDay.Wind >= 0.0) ? $"{Weather.DirText(weatherDay.WindDir)}{((weatherDay.WindDir < 0.0) ? "风" : "")} {Weather.WindLevel(weatherDay.Wind)}级" : "");
		float num = 70f;
		float num2 = 360f;
		float num3 = ((text4.Length > 0) ? TextW(g, text4, F(12f)) : 0f);
		string text5 = FitPlace(g, text2, text, text3, num2 - num3 - 8f - num, F(12f));
		if (text5 == null && num3 > 0f)
		{
			num3 = 0f;
			text5 = FitPlace(g, text2, text, text3, num2 - num, F(12f));
		}
		if (text5 == null)
		{
			List<string> list = PlaceVariants(text);
			text5 = list[list.Count - 1];
		}
		string text6 = text2 + text5 + text3;
		if (num3 > 0f)
		{
			DrawH(g, text4, F(12f), hSub, RF(num2 - num3, 128f, num3, 22f), StringAlignment.Far);
		}
		float num4 = Math.Max(40f, num2 - num3 - 8f - num);
		DrawH(g, text6, F(12f), hSub, RF(num, 128f, num4, 22f));
		SetCityTip(text, text6, RF(num, 126f, num4, 26f));
		if (S.Cities.Count > 0)
		{
			_cityPick = RF(14f, 100f, Math.Min(292f, 56f + Math.Min(num4, TextW(g, text6, F(12f)))), 50f);
		}
		float num5 = 24f;
		float num6 = 153f;
		string s2 = ((days < 0) ? "历史天气" : "天气预报");
		RectangleF r = RF(num5, num6 + 2f, 64f, 18f);
		Fill(g, r, (days < 0) ? Color.FromArgb(140, 120, 120, 120) : Color.FromArgb(47, 158, 92), 9f);
		DrawH(g, s2, F(10.5f, FontStyle.Bold), Color.White, r, StringAlignment.Center);
		num5 += 70f;
		string text7 = ((days > 0 && weatherDay.Rain >= 0.0) ? $"降水概率 {weatherDay.Rain:0}%" : "");
		if (text7.Length > 0)
		{
			DrawH(g, text7, F(11.5f), hSub, RF(num5, num6, 110f, 22f));
			num5 += TextW(g, text7, F(11.5f)) + 12f;
		}
		string s3 = "关闭面板自动回到今天";
		float num7 = TextW(g, s3, F(10.5f));
		if (358f - num7 >= num5)
		{
			DrawH(g, s3, F(10.5f), hSub, RF(358f - num7, num6 + 1f, num7, 20f), StringAlignment.Far);
		}
		_alertBadge = RectangleF.Empty;
	}

	private void PaintLeft(Graphics g, bool headerOnly = false)
	{
		DateTime now = DateTime.Now;
		CityWx cityWx = SelCity();
		UiPalette p = UiTheme.P;
		_sceneOn = S.PanelScene && Weather.Ok;
		WeatherDay weatherDay = ((_sel.Date != DateTime.Today && cityWx.Ok) ? cityWx.DayOf(_sel) : null);
		if (_sceneOn)
		{
			WxScene.Draw(g, RF(0f, 0f, 380f, SceneH), Weather.Kind(weatherDay?.Code ?? (cityWx.Ok ? cityWx.Code : Weather.Code)), weatherDay == null && (now.Hour < 6 || now.Hour >= 18), S.PanelSceneAnim ? _animSw.Elapsed.TotalSeconds : 20.0, T.Back, K);
		}
		else
		{
			UiPaint.FillGradientRound(g, RF(0f, 0f, 380f, SceneH), 0f, p.HeadA, p.HeadB, 160f);
		}
		Color color = (_sceneOn ? Color.White : T.Text);
		Color color2 = (_sceneOn ? Color.FromArgb(235, 255, 255, 255) : T.Sub);
		Color c = ((_sceneOn && S.PanelClock == 0) ? Color.White : ClockColor);
		Color color3 = (_sceneOn ? Color.White : T.Accent);
		Color c2 = (_sceneOn ? Color.FromArgb(T.Dark ? 80 : 64, 0, 0, 0) : T.Card);
		Lunar.InRange(now);
		if (S.Use12Hour)
		{
			DrawH(g, now.ToString("tt", new CultureInfo("zh-CN")), F(15f), color2, RF(14f, 24f, 40f, 24f));
			DrawH(g, now.ToString("h:mm:ss"), F(34f, FontStyle.Bold), c, RF(52f, 8f, 220f, 46f));
		}
		else
		{
			DrawH(g, now.ToString("HH:mm:ss"), F(34f, FontStyle.Bold), c, RF(14f, 8f, 220f, 46f));
		}
		DateTime dateTime = ((_sel.Date != DateTime.Today) ? _sel.Date : now);
		bool flag = Lunar.InRange(dateTime);
		DrawH(g, $"{dateTime:yyyy年M月d日} {Lunar.WeekNamesLong[(int)dateTime.DayOfWeek]}", F(13f), color2, RF(14f, 52f, 250f, 20f));
		if (S.WeekInfoOn)
		{
			List<string> list = new List<string>();
			if (S.WeekShowNum)
			{
				list.Add($"第{Life.WeekNo(S, dateTime)}周");
			}
			if (S.ShowDayOfYear)
			{
				list.Add($"第{dateTime.DayOfYear}天");
			}
			if (S.ShowYearPct)
			{
				list.Add($"{Life.YearPct((dateTime.Date == now.Date) ? now : dateTime.Date.AddDays(1.0)):0}%");
			}
			if (list.Count > 0)
			{
				DrawH(g, string.Join("·", list), F(11.5f), color2, RF(204f, 53f, 162f, 20f), StringAlignment.Far);
			}
		}
		if (flag)
		{
			DrawH(g, $"农历{Lunar.Get(dateTime)}  {Lunar.YearGanZhi(dateTime)}【{Lunar.ZodiacOf(dateTime)}】{Lunar.DayGanZhi(dateTime)}", F(13f), color2, RF(14f, 72f, 352f, 20f));
		}
		_settingsBtn = RF(338f, 12f, 28f, 28f);
		if (_sceneOn)
		{
			RectangleF settingsBtn = _settingsBtn;
			settingsBtn.Offset(K, K);
			Gear(g, settingsBtn, Color.FromArgb(90, 0, 0, 0));
			Gear(g, _settingsBtn, color2);
		}
		else
		{
			UiPaint.FillRound(g, _settingsBtn, 7f * K, p.HeadCard);
			RectangleF gearR = _settingsBtn;
			gearR.Inflate(-6f * K, -6f * K);
			UiPaint.DrawIcon(g, "gear", gearR, color2);
		}
		_exitBtn = RF(300f, 14f, 36f, 24f);
		if (!_sceneOn)
		{
			UiPaint.FillRound(g, _exitBtn, 6f * K, _exitBtn.Contains(PointToClient(Cursor.Position)) ? p.Fill : p.HeadCard);
		}
		DrawH(g, "退出", F(12f), color2, _exitBtn, StringAlignment.Center);
		RectangleF r = RF(14f, 98f, 352f, 80 + _ex);
		Fill(g, r, c2, 8f);
		_wxRefreshBtn = RF(340f, 100f, 24f, 22f);
		_wxSpeakBtn = RF(314f, 100f, 24f, 22f);
		Speaker(g, _wxSpeakBtn, color3);
		CityWx cityWx2 = SelCity();
		_cityPick = RectangleF.Empty;
		_cityTipRect = RectangleF.Empty;
		if (cityWx2.Ok && _sel.Date != DateTime.Today)
		{
			DrawSelDayWx(g, cityWx2, color, color2);
		}
		else if (cityWx2.Ok)
		{
			bool night = now.Hour < 6 || now.Hour >= 18;
			WxIcon.Draw(g, RF(20f, 104f, 46f, 46f), Weather.Kind(cityWx2.Code), night, WxIcon.T);
			DrawH(g, $"{Math.Round(cityWx2.Temp)}℃", F(22f, FontStyle.Bold), color, RF(70f, 101f, 80f, 30f));
			string s = ((cityWx2.Days.Count > 0) ? $"今天 {Math.Round(cityWx2.Days[0].Min)}~{Math.Round(cityWx2.Days[0].Max)}℃" : "");
			DrawH(g, s, F(12f), color2, RF(154f, 104f, 152f, 22f), StringAlignment.Far);
			string text = (cityWx2.IsMain ? Weather.City : cityWx2.Name);
			string text2 = Weather.Text(cityWx2.Code) + " · ";
			string text3 = ((S.Cities.Count > 0) ? " ▾" : "");
			string text4 = $"体感 {Math.Round(cityWx2.Feels)}℃";
			string text5 = $"湿度 {cityWx2.Humidity:0}%";
			string text6 = ((cityWx2.Wind >= 0.0) ? $"{Weather.DirText(cityWx2.WindDir)}{((cityWx2.WindDir < 0.0) ? "风" : "")} {Weather.WindLevel(cityWx2.Wind)}级" : "");
			float num = 70f;
			float num2 = 360f;
			List<string> list2 = new List<string>();
			if (text6.Length > 0)
			{
				list2.Add($"{text4}  {text5}  {text6}");
			}
			list2.Add(text4 + "  " + text5);
			list2.Add(text4);
			string text7 = null;
			string text8 = null;
			foreach (string item in list2)
			{
				string text9 = FitPlace(g, text2, text, text3, num2 - TextW(g, item, F(12f)) - 8f - num, F(12f));
				if (text9 != null)
				{
					text7 = item;
					text8 = text2 + text9 + text3;
					break;
				}
			}
			if (text7 == null)
			{
				text7 = ((list2.Count > 1) ? list2[list2.Count - 2] : list2[0]);
				List<string> list3 = PlaceVariants(text);
				text8 = text2 + list3[list3.Count - 1] + text3;
			}
			float num3 = TextW(g, text7, F(12f));
			DrawH(g, text7, F(12f), color2, RF(num2 - num3, 128f, num3, 22f), StringAlignment.Far);
			float num4 = Math.Max(40f, num2 - num3 - 8f - num);
			DrawH(g, text8, F(12f), color2, RF(num, 128f, num4, 22f));
			SetCityTip(text, text8, RF(num, 126f, num4, 26f));
			if (S.Cities.Count > 0)
			{
				_cityPick = RF(14f, 100f, Math.Min(292f, 56f + Math.Min(num4, TextW(g, text8, F(12f)))), 50f);
			}
			float num5 = 24f;
			float num6 = 153f;
			if (cityWx2.IsMain && Air.Ok)
			{
				string text10 = Air.Level(Air.Aqi);
				RectangleF r2 = RF(num5, num6 + 2f, text10.Length * 13 + 34, 18f);
				Fill(g, r2, Air.LevelColor(Air.Aqi), 9f);
				DrawH(g, $"{Air.Aqi} {text10}", F(11f, FontStyle.Bold), Color.White, r2, StringAlignment.Center);
				num5 += r2.Width / K + 6f;
				if (Air.Pm25 >= 0.0)
				{
					DrawH(g, $"PM2.5 {Air.Pm25:0}", F(11.5f), color2, RF(num5, num6, 70f, 22f));
					num5 += 72f;
				}
			}
			float num7 = num5;
			if (cityWx2.IsMain && Air.Uv >= 0.0)
			{
				string s2 = $"紫外线 {Air.UvLevel(Air.Uv)} {Air.Uv:0}";
				DrawH(g, s2, F(11.5f), color2, RF(num5, num6, 96f, 22f));
				num7 = num5 + TextW(g, s2, F(11.5f));
			}
			else if (!cityWx2.IsMain)
			{
				WeatherDay weatherDay2 = cityWx2.DayOf(DateTime.Today) ?? ((cityWx2.Days.Count > 0) ? cityWx2.Days[0] : null);
				string text11;
				if (weatherDay2 == null)
				{
					text11 = "";
				}
				else if (weatherDay2.RainMm > 0.05)
				{
					text11 = $"今天降水约 {weatherDay2.RainMm:0.#} 毫米";
				}
				else if (weatherDay2.RainMm >= 0.0 && weatherDay2.Rain < 30.0)
				{
					text11 = "今天无降水";
				}
				else
				{
					text11 = ((weatherDay2.Rain >= 0.0) ? $"降水概率 {weatherDay2.Rain:0}%" : "");
				}
				if (cityWx2.UvMax >= 0.0)
				{
					text11 = text11 + ((text11.Length > 0) ? "   " : "") + "紫外线 " + Air.UvLevel(cityWx2.UvMax);
				}
				DrawH(g, text11, F(11.5f), color2, RF(num5, num6, 332f, 22f));
				num7 = num5 + TextW(g, text11, F(11.5f));
			}
			float num8 = ((cityWx2.IsMain && Alerts.Active.Count > 0) ? 252f : 358f);
			string text12 = ((cityWx2.Updated.Date == now.Date) ? cityWx2.Updated.ToString("HH:mm") : cityWx2.Updated.ToString("M/d HH:mm"));
			string s3 = text12 + " 更新";
			if (num8 - TextW(g, s3, F(10.5f)) < num7 + 8f)
			{
				s3 = text12;
			}
			float num9 = TextW(g, s3, F(10.5f));
			if (cityWx2.Updated > DateTime.MinValue && num8 - num9 >= num7 + 8f)
			{
				DrawH(g, s3, F(10.5f), color2, RF(num8 - num9, num6 + 1f, num9, 20f), StringAlignment.Far);
			}
			_alertBadge = RectangleF.Empty;
			if (cityWx2.IsMain && Alerts.Active.Count > 0)
			{
				AlertItem alertItem = Alerts.Active[0];
				string s4 = ((Alerts.Active.Count > 1) ? $"⚠ {Alerts.Active.Count}条预警" : ("⚠ " + alertItem.Short));
				_alertBadge = RF(256f, num6 + 1f, 104f, 20f);
				Fill(g, _alertBadge, alertItem.Color, 10f);
				DrawH(g, s4, F(11f, FontStyle.Bold), Color.White, _alertBadge, StringAlignment.Center);
			}
		}
		else if (!cityWx2.IsMain)
		{
			DrawH(g, cityWx2.Name + ((S.Cities.Count > 0) ? " ▾" : ""), F(14f, FontStyle.Bold), color, RF(26f, 104f, 200f, 26f));
			DrawH(g, (!string.IsNullOrEmpty(cityWx2.Error) && !cityWx2.Loading) ? ("天气获取失败：" + cityWx2.Error) : "天气加载中…", F(12f), color2, RF(26f, 130f, 328f, 22f));
			_cityPick = RF(14f, 100f, 220f, 50f);
		}
		else
		{
			DrawH(g, string.IsNullOrEmpty(Weather.LastError) ? "天气加载中…" : ("天气获取失败：" + Weather.LastError + "（可在设置里指定城市）"), F(13f), color2, RF(24f, 98f, 332f, 80f));
		}
		if (Weather.Refreshing)
		{
			DrawH(g, "…", F(14f), color2, _wxRefreshBtn, StringAlignment.Center);
		}
		else
		{
			float num10 = _wxRefreshBtn.X + _wxRefreshBtn.Width / 2f;
			float num11 = _wxRefreshBtn.Y + _wxRefreshBtn.Height / 2f;
			float num12 = 6f * K;
			using Pen pen = new Pen(color3, 1.8f * K);
			g.DrawArc(pen, num10 - num12, num11 - num12, 2f * num12, 2f * num12, -60f, 300f);
			float num13 = num10 + num12 * 0.5f;
			float num14 = num11 - num12 * 0.866f;
			using SolidBrush brush = new SolidBrush(color3);
			g.FillPolygon(brush, new PointF[3]
			{
				new PointF(num13 + 3.5f * K, num14 - 3f * K),
				new PointF(num13 + 3f * K, num14 + 3.5f * K),
				new PointF(num13 - 3f * K, num14 - 0.5f * K)
			});
		}
		if (headerOnly)
		{
			return;
		}
		_prevBtn = RF(266f, NavY, 30f, 28f);
		_todayBtn = RF(298f, NavY, 36f, 28f);
		_nextBtn = RF(336f, NavY, 30f, 28f);
		DrawT(g, "‹", F(16f), T.Text, _prevBtn, StringAlignment.Center);
		DrawT(g, "›", F(16f), T.Text, _nextBtn, StringAlignment.Center);
		DrawT(g, "今", F(13f), T.Accent, _todayBtn, StringAlignment.Center);
		if (Lunar.InRange(_month.AddDays(14.0)))
		{
			DrawT(g, Lunar.YearGanZhi(_month.AddDays(14.0)) + "·" + Lunar.ZodiacOf(_month.AddDays(14.0)), F(12f), T.Sub, RF(174f, NavY, 100f, 28f));
		}
		float num15 = 50.285713f;
		string[] array = (S.WeekStartsMonday ? HeadMon : HeadSun);
		for (int i = 0; i < 7; i++)
		{
			bool flag2 = (S.WeekStartsMonday ? (i >= 5) : (i == 0 || i == 6));
			DrawT(g, array[i], F(12f), flag2 ? T.Weekend : T.Sub, RF(14f + (float)i * num15, GridTop - 6f, num15, 16f), StringAlignment.Center);
		}
		_gridRect = RF(14f, GridTop + 12f, 352f, 288f);
		DateTime dateTime2 = GridStart();
		Font font = F(16f);
		Font font2 = F(16f, FontStyle.Bold);
		Font f = F(10.5f);
		Font f2 = F(9.5f, FontStyle.Bold);
		for (int j = 0; j < 42; j++)
		{
			DateTime dateTime3 = dateTime2.AddDays(j);
			RectangleF rect = RF(14f + (float)(j % 7) * num15, GridTop + 12f + (float)(j / 7) * 48f, num15, 48f);
			RectangleF r3 = RectangleF.Inflate(rect, -2f * K, -2f * K);
			bool flag3 = dateTime3.Month != _month.Month;
			bool flag4 = dateTime3 == DateTime.Today;
			bool flag5 = dateTime3 == _sel;
			Holidays.Info info = Holidays.Get(dateTime3);
			if (flag4)
			{
				Fill(g, r3, T.Accent, 10f);
				// 今日焦点：实心蓝胶囊 + 底部短刻度（关闭彩色也仍可识别）
				Fill(g, new RectangleF(rect.X + rect.Width / 2f - 7f * K, rect.Bottom - 5f * K, 14f * K, 2.5f * K), T.AccentText, 1.2f);
			}
			else if (flag5)
			{
				using GraphicsPath path = Round(r3, 10f * K);
				using Pen pen2 = new Pen(T.Accent, 1.5f * K);
				g.DrawPath(pen2, path);
			}
			else if (j == _hoverCell)
			{
				Fill(g, r3, T.Hover, 10f);
			}
			DayOfWeek dayOfWeek = dateTime3.DayOfWeek;
			bool flag6 = ((dayOfWeek == DayOfWeek.Sunday || dayOfWeek == DayOfWeek.Saturday) ? true : false);
			bool flag7 = flag6;
			bool flag8 = ((info != null) ? info.OffDay : flag7);
			Color color4;
			if (flag4)
			{
				color4 = T.AccentText;
			}
			else
			{
				color4 = (flag8 ? T.Weekend : T.Text);
			}
			if (flag3 && !flag4)
			{
				color4 = Color.FromArgb(110, color4);
			}
			DrawT(g, dateTime3.Day.ToString(), flag4 ? font2 : font, color4, new RectangleF(rect.X, rect.Y + 3f * K, rect.Width, 23f * K), StringAlignment.Center);
			string s5 = Lunar.CellText(dateTime3, out var isSpecial);
			Color color5;
			if (flag4)
			{
				color5 = T.AccentText;
			}
			else
			{
				color5 = (isSpecial ? T.Festival : T.Sub);
			}
			if (flag3 && !flag4)
			{
				color5 = Color.FromArgb(110, color5);
			}
			DrawT(g, s5, f, color5, new RectangleF(rect.X, rect.Y + 25f * K, rect.Width, 17f * K), StringAlignment.Center);
			if (info != null)
			{
				RectangleF r4 = new RectangleF(rect.Right - 15f * K, rect.Y + 3f * K, 13f * K, 13f * K);
				Color color6;
				if (flag4)
				{
					color6 = T.AccentText;
				}
				else
				{
					color6 = (info.OffDay ? T.Off : T.Work);
				}
				DrawT(g, info.OffDay ? "休" : "班", f2, flag3 ? Color.FromArgb(120, color6) : color6, r4, StringAlignment.Center);
			}
			string text13 = (S.ShiftOnPanel ? Plus.ShiftLabel(S, dateTime3) : null);
			if (!string.IsNullOrEmpty(text13))
			{
				Color color7;
				if (flag4)
				{
					color7 = T.AccentText;
				}
				else
				{
					color7 = ((text13 == "休") ? T.Off : T.Accent);
				}
				DrawT(g, text13, f2, flag3 ? Color.FromArgb(120, color7) : color7, new RectangleF(rect.X + 2f * K, rect.Y + 3f * K, 15f * K, 13f * K), StringAlignment.Center);
			}
			if (EventStore.Any(dateTime3))
			{
				using SolidBrush brush2 = new SolidBrush(flag4 ? T.AccentText : T.Accent);
				float dotY = flag4 ? rect.Bottom - 10f * K : rect.Bottom - 6f * K;
				g.FillEllipse(brush2, rect.X + rect.Width / 2f - 2f * K, dotY, 4f * K, 4f * K);
			}
		}
		float num16 = GridTop + 12f + 288f + 6f;
		// 底部 5 入口改为分段控件视觉：弱化边框，强化选中
		Fill(g, RF(10f, num16, 360f, 36f), p.Fill, 9f);
		float[] array2 = new float[5] { 44f, 44f, 104f, 76f, 44f };
		float num17 = (352f - array2.Sum()) / (float)(TabNames.Length - 1);
		float num18 = 14f;
		Point point = CurLog();
		for (int k = 0; k < TabNames.Length; k++)
		{
			_tabRects[k] = RF(num18, num16 + 2f, array2[k], 30f);
			bool flag9 = _expanded && k == _tab;
			bool tabHover = _tabRects[k].Contains(point) && !flag9;
			if (flag9)
			{
				UiPaint.DrawShadow(g, _tabRects[k], 7f * K, 4f * K);
				Fill(g, _tabRects[k], p.Elev, 7f);
				Fill(g, _tabRects[k], p.AccentSoft, 7f);
			}
			else if (tabHover)
			{
				Fill(g, _tabRects[k], p.Fill2, 7f);
			}
			DrawT(g, TabNames[k], F(12.5f, flag9 ? FontStyle.Bold : FontStyle.Regular), flag9 ? p.Accent : (tabHover ? p.Label : p.Label2), _tabRects[k], StringAlignment.Center);
			num18 += array2[k] + num17;
		}
		if (!_expanded)
		{
			return;
		}
		using Pen pen4 = new Pen(T.Line, 1f);
		g.DrawLine(pen4, 380f * K, 12f * K, 380f * K, (float)(H - 12) * K);
	}

	private void PaintRight(Graphics g)
	{
		if (!_expanded)
		{
			_closeRight = RectangleF.Empty;
			return;
		}
		float x = 394f;
		DrawT(g, TabNames[_tab], F(15f, FontStyle.Bold), T.Text, RF(x, 12f, 200f, 30f));
		Fill(g, RF(x, 42f, 20f, 3f), T.Accent, 1.5f);
		_closeRight = RF(736f, 12f, 30f, 30f);
		Cross(g, ((float)CurLog().X >= _closeRight.X && _closeRight.Contains(CurLog())) ? T.Text : T.Sub, _closeRight, 13f);
		if (_tab == 0)
		{
			PaintEvents(g);
		}
		else if (_tab == 1)
		{
			PaintHuangLi(g);
		}
		else if (_tab == 2)
		{
			PaintForecast(g);
		}
		else if (_tab == 3)
		{
			PaintSubs(g);
		}
		else
		{
			PaintMore(g);
		}
	}

	private void PaintSubs(Graphics g)
	{
		_subRects.Clear();
		float x = 394f;
		float num = 372f;
		float num2 = 54f;
		Point mp = CurLog();
		List<IcsSub> icsSubs = S.IcsSubs;
		DrawT(g, "订阅的日程只读，显示在“日程”里；点一项可修改", F(11.5f), T.Sub, RF(x, num2, num, 20f));
		num2 += 26f;
		float num3 = H - 56;
		if (icsSubs.Count == 0)
		{
			DrawT(g, "还没有订阅。点下方“添加订阅”，填入 ICS 订阅地址（https:// 或 webcal:// 开头），如 Outlook、Google、飞书、钉钉日历的订阅地址，或节假日、课程表日历。", F(12f), T.Dim, RF(x, num2, num, 90f), StringAlignment.Near, StringAlignment.Near, wrap: true);
		}
		int num4 = (int)((num3 - num2) / 50f);
		for (int i = 0; i < Math.Min(num4, icsSubs.Count); i++)
		{
			IcsSub icsSub = icsSubs[i];
			RectangleF rectangleF = RF(x, num2 + (float)(i * 50), num, 44f);
			bool flag = rectangleF.Contains(mp);
			Fill(g, rectangleF, flag ? Color.FromArgb(40, T.Accent) : T.Card, 6f);
			using (SolidBrush brush = new SolidBrush(icsSub.Enabled ? T.Accent : T.Dim))
			{
				g.FillRectangle(brush, rectangleF.X + 4f * K, rectangleF.Y + 8f * K, 3f * K, rectangleF.Height - 16f * K);
			}
			DrawT(g, (icsSub.Enabled ? "" : "［停用］") + icsSub.Name + (icsSub.Remind ? "  \ud83d\udd14" : ""), F(13f, FontStyle.Bold), icsSub.Enabled ? T.Text : T.Dim, new RectangleF(rectangleF.X + 14f * K, rectangleF.Y + 2f * K, rectangleF.Width - 44f * K, 22f * K));
			string s;
			if (Ics.Busy && icsSub.Enabled)
			{
				s = "刷新中…";
			}
			else if (string.IsNullOrEmpty(icsSub.LastError))
			{
				s = ((icsSub.LastOk == default(DateTime)) ? "等待下载…" : $"{icsSub.Count} 项日程 · {icsSub.LastOk:M月d日 HH:mm} 更新");
			}
			else
			{
				s = "失败：" + icsSub.LastError;
			}
			DrawT(g, s, F(11f), (!string.IsNullOrEmpty(icsSub.LastError)) ? Color.IndianRed : T.Sub, new RectangleF(rectangleF.X + 14f * K, rectangleF.Y + 22f * K, rectangleF.Width - 44f * K, 20f * K));
			RectangleF rectangleF2 = new RectangleF(rectangleF.Right - 28f * K, rectangleF.Y, 26f * K, rectangleF.Height);
			Cross(g, T.Dim, rectangleF2, 12f);
			_subRects.Add((rectangleF2, "del", i));
			_subRects.Add((rectangleF, "edit", i));
		}
		if (icsSubs.Count > num4)
		{
			DrawT(g, $"还有 {icsSubs.Count - num4} 个订阅…", F(11.5f), T.Dim, RF(x, num2 + (float)(num4 * 50), num, 18f));
		}
		float by = H - 48;
		float bw = (num - 16f) / 3f;
		Btn("＋ 添加订阅", "add", 0);
		Btn(Ics.Busy ? "刷新中…" : "立即刷新", "refresh", 1);
		Btn($"每 {Math.Max(1, S.IcsHours)} 小时更新", "hours", 2);
		void Btn(string text, string key, int k)
		{
			RectangleF rectangleF3 = RF(x + (float)k * (bw + 8f), by, bw, 32f);
			Fill(g, rectangleF3, rectangleF3.Contains(mp) ? Color.FromArgb(60, T.Accent) : T.Card, 6f);
			DrawT(g, text, F(12f), T.Text, rectangleF3, StringAlignment.Center);
			_subRects.Add((rectangleF3, key, -1));
		}
	}

	private bool ClickSubs(Point p)
	{
		foreach (var (rectangleF, text, num) in _subRects)
		{
			if (!rectangleF.Contains(p))
			{
				continue;
			}
			switch (text)
			{
			case "add":
			{
				if (S.IcsSubs.Count >= 20)
				{
					ShowMsg("最多 20 个订阅。");
					break;
				}
				IcsSub icsSub = new IcsSub();
				if (EditSub(icsSub))
				{
					S.IcsSubs.Add(icsSub);
					SubsChanged(download: true);
				}
				break;
			}
			case "edit":
				if (num < S.IcsSubs.Count && EditSub(S.IcsSubs[num]))
				{
					SubsChanged(download: true);
				}
				break;
			case "del":
				if (num >= S.IcsSubs.Count)
				{
					break;
				}
				_dialogOpen = true;
				try
				{
					if (MessageBox.Show(this, "删除订阅「" + S.IcsSubs[num].Name + "」？", "任我行日历", MessageBoxButtons.OKCancel) != DialogResult.OK)
					{
						break;
					}
				}
				finally
				{
					_dialogOpen = false;
				}
				S.IcsSubs.RemoveAt(num);
				SubsChanged(download: false);
				break;
			case "refresh":
				if (S.IcsSubs.Count > 0 && !Ics.Busy)
				{
					RunRefresh(force: true);
				}
				break;
			case "hours":
			{
				int num2 = Array.IndexOf(SubHours, S.IcsHours);
				S.IcsHours = SubHours[(num2 + 1) % SubHours.Length];
				S.Save();
				break;
			}
			}
			Invalidate();
			return true;
		}
		return false;
	}

	private void ShowMsg(string m)
	{
		_dialogOpen = true;
		try
		{
			MessageBox.Show(this, m, "任我行日历");
		}
		finally
		{
			_dialogOpen = false;
		}
	}

	private bool EditSub(IcsSub sub)
	{
		_dialogOpen = true;
		try
		{
			using IcsDialog icsDialog = new IcsDialog(sub);
			return icsDialog.ShowDialog(this) == DialogResult.OK;
		}
		finally
		{
			_dialogOpen = false;
			try
			{
				Activate();
			}
			catch
			{
			}
		}
	}

	private void SubsChanged(bool download)
	{
		S.Save();
		Ics.Init(S);
		if (download)
		{
			RunRefresh(force: false);
		}
	}

	private void RunRefresh(bool force)
	{
		Task task = Ics.RefreshAsync(S, force);
		Invalidate();
		task.ContinueWith((Task _) =>
		{
			try
			{
				if (IsHandleCreated)
				{
					BeginInvoke((Action)Invalidate);
				}
			}
			catch
			{
			}
		});
	}

	private void PaintMore(Graphics g)
	{
		_moreRects.Clear();
		float num = 394f;
		float num2 = 372f;
		float num3 = 54f;
		float num4 = Math.Min(56f, (float)(H - 54 - 8) / (float)MoreItems.Length);
		Point point = CurLog();
		(string, string, string)[] moreItems = MoreItems;
		for (int i = 0; i < moreItems.Length; i++)
		{
			(string, string, string) tuple = moreItems[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			string item3 = tuple.Item3;
			RectangleF rectangleF = RF(num, num3, num2, num4 - 8f);
			if (rectangleF.Contains(point))
			{
				Fill(g, rectangleF, Color.FromArgb(40, T.Accent), 6f);
			}
			bool flag = item == "exit";
			DrawT(g, item2, F(13.5f, FontStyle.Bold), flag ? Color.IndianRed : T.Text, RF(num + 12f, num3 + 1f, num2 - 24f, 22f));
			DrawT(g, item3, F(11f), T.Sub, RF(num + 12f, num3 + 21f, num2 - 24f, 18f));
			_moreRects.Add((rectangleF, item));
			num3 += num4;
		}
	}

	private void PaintEvents(Graphics g)
	{
		_delRects.Clear();
		_evRects.Clear();
		float x = 394f;
		float w = 372f;
		float num = 54f;
		List<string> list = Lunar.Festivals(_sel);
		string text = Lunar.SolarTerm(_sel);
		if (text != null)
		{
			list.Add(text);
		}
		Holidays.Info info = Holidays.Get(_sel);
		if (info != null)
		{
			list.Add(info.OffDay ? (info.Name + "放假") : (info.Name + "调休上班"));
		}
		if (S.CourseOn)
		{
			int num2 = Plus.TeachWeek(_sel);
			if (num2 > 0)
			{
				List<Course> list2 = Plus.CoursesOn(_sel);
				list.Add($"第{num2}教学周" + ((list2.Count > 0) ? $"·{list2.Count}节课" : ""));
			}
		}
		if (S.BabyOn)
		{
			foreach (BabyItem item in Plus.D.Babies.Where((BabyItem babyItem) => babyItem.Show))
			{
				string text2 = Life.BabyLine(item, _sel);
				if (text2.Length > 0)
				{
					list.Add(text2);
				}
			}
		}
		DrawT(g, $"{_sel:M月d日}" + ((list.Count > 0) ? ("  " + string.Join(" ", list)) : ""), F(13f, FontStyle.Bold), (list.Count > 0) ? T.Festival : T.Text, RF(x, num, w, 24f));
		num += 30f;
		List<CalEvent> list3 = EventStore.On(_sel);
		int num3 = (int)(((float)(H - 56) - num) / 28f);
		if (list3.Count == 0)
		{
			DrawT(g, "这天没有日程，在下方添加", F(12.5f), T.Dim, RF(x, num, w, 24f));
		}
		for (int num4 = 0; num4 < Math.Min(num3, list3.Count); num4++)
		{
			CalEvent calEvent = list3[num4];
			RectangleF r = RF(x, num + (float)(num4 * 28), w, 26f);
			Fill(g, r, T.Card, 5f);
			using (SolidBrush brush = new SolidBrush(T.Accent))
			{
				g.FillRectangle(brush, r.X + 4f * K, r.Y + 6f * K, 3f * K, r.Height - 12f * K);
			}
			DrawT(g, string.IsNullOrEmpty(calEvent.Time) ? "全天" : calEvent.Time, F(11.5f), T.Sub, new RectangleF(r.X + 12f * K, r.Y, 42f * K, r.Height));
			if (calEvent.Source != null)
			{
				using (SolidBrush brush2 = new SolidBrush(T.Sub))
				{
					g.FillRectangle(brush2, r.X + 4f * K, r.Y + 6f * K, 3f * K, r.Height - 12f * K);
				}
				float num5 = Math.Min(90f * K, r.Width * 0.3f);
				DrawT(g, calEvent.Title, F(12.5f), T.Text, new RectangleF(r.X + 56f * K, r.Y, r.Width - 60f * K - num5, r.Height));
				DrawT(g, calEvent.Source, F(10.5f), T.Dim, new RectangleF(r.Right - num5 - 4f * K, r.Y, num5, r.Height), StringAlignment.Far);
			}
			else
			{
				string s = ((calEvent.Private && S.LockPrivate && Plus.Locked(S)) ? "\ud83d\udd12 私密日程（点击解锁）" : calEvent.Title);
				DrawT(g, Native.Glyph(s) + ((calEvent.Repeat != Repeat.None) ? ("（" + calEvent.RepeatText + "）") : ""), F(12.5f), T.Text, new RectangleF(r.X + 56f * K, r.Y, r.Width - 82f * K, r.Height));
				RectangleF rectangleF = new RectangleF(r.Right - 24f * K, r.Y, 22f * K, r.Height);
				Cross(g, T.Dim, rectangleF, 11.5f);
				_delRects.Add((rectangleF, calEvent));
				_evRects.Add((new RectangleF(r.X, r.Y, r.Width - 26f * K, r.Height), calEvent));
			}
		}
		if (list3.Count > num3)
		{
			DrawT(g, $"还有 {list3.Count - num3} 项…", F(11.5f), T.Dim, RF(x, num + (float)(num3 * 28), w, 18f));
		}
	}

	private void PaintHuangLi(Graphics g)
	{
		float x = 394f;
		float w = 372f;
		float y = 54f;
		if (!Lunar.InRange(_sel) || _sel.Year < 1902 || _sel.Year > 2099)
		{
			DrawT(g, "黄历支持 1902–2099 年", F(13f), T.Sub, RF(x, y, w, 24f));
			return;
		}
		Lunar.LunarDate lunarDate = Lunar.Get(_sel);
		HuangLi.Info info = HuangLi.Get(_sel);
		RectangleF r = RF(x, y, w, 96f);
		Fill(g, r, T.Card, 8f);
		DrawT(g, _sel.Day.ToString(), F(40f, FontStyle.Bold), T.Accent, RF(x + 8f, y + 6f, 72f, 56f), StringAlignment.Center);
		DrawT(g, $"{_sel:yyyy年M月}", F(10.5f), T.Sub, RF(x + 4f, y + 58f, 84f, 18f), StringAlignment.Center);
		DrawT(g, Lunar.WeekNamesLong[(int)_sel.DayOfWeek], F(10.5f), T.Sub, RF(x + 4f, y + 75f, 84f, 18f), StringAlignment.Center);
		Graphics g2 = g;
		Lunar.LunarDate lunarDate2 = lunarDate;
		DrawT(g2, "农历" + lunarDate2.ToString(), F(16f, FontStyle.Bold), T.Text, RF(x + 92f, y + 10f, w - 100f, 26f));
		DrawT(g, $"{info.YearGZ} {info.MonthGZ} {info.DayGZ}", F(12.5f), T.Sub, RF(x + 92f, y + 38f, w - 100f, 22f));
		DrawT(g, $"属{Lunar.ZodiacOf(_sel)}  {info.Constellation}  {info.Officer}", F(12.5f), T.Sub, RF(x + 92f, y + 60f, w - 100f, 22f));
		y += 106f;
		RectangleF r2 = RF(x, y, w, 70f);
		Fill(g, r2, Color.FromArgb(T.Dark ? 40 : 30, T.Off), 8f);
		DrawT(g, "宜", F(18f, FontStyle.Bold), T.Off, RF(x + 6f, y, 34f, 70f), StringAlignment.Center);
		DrawT(g, info.Yi, F(13f), T.Text, RF(x + 44f, y + 4f, w - 52f, 62f), StringAlignment.Near, StringAlignment.Center, wrap: true);
		y += 78f;
		RectangleF r3 = RF(x, y, w, 70f);
		Fill(g, r3, Color.FromArgb(T.Dark ? 40 : 30, T.Weekend), 8f);
		DrawT(g, "忌", F(18f, FontStyle.Bold), T.Weekend, RF(x + 6f, y, 34f, 70f), StringAlignment.Center);
		DrawT(g, info.Ji, F(13f), T.Text, RF(x + 44f, y + 4f, w - 52f, 62f), StringAlignment.Near, StringAlignment.Center, wrap: true);
		y += 82f;
		Row("冲煞", info.Chong + "  " + info.Sha);
		Row("彭祖", info.Peng);
		List<string> list = Lunar.Festivals(_sel);
		string text = Lunar.SolarTerm(_sel);
		if (text != null)
		{
			list.Insert(0, text);
		}
		if (list.Count > 0)
		{
			Row("节日", string.Join(" ", list));
		}
		string text2 = Almanac.TermText(S, _sel);
		if (info.NextTerm != null)
		{
			Row("节气", (text != null) ? $"今日{((text2.Length > 0) ? text2 : text)}，下一节气{info.NextTerm}（{info.NextTermDays}天后）" : $"距{info.NextTerm}还有 {info.NextTermDays} 天");
		}
		else if (text2.Length > 0)
		{
			Row("节气", "今日" + text2);
		}
		string text3 = Almanac.Line(S, _sel);
		if (text3.Length > 0)
		{
			DrawT(g, "历法", F(12f), T.Sub, RF(x + 4f, y, 54f, 22f));
			DrawT(g, text3, F(11.5f), T.Text, RF(x + 60f, y, w - 64f, 40f), StringAlignment.Near, StringAlignment.Near, wrap: true);
			y += 44f;
		}
		Holidays.Info info2 = Holidays.Get(_sel);
		if (info2 != null)
		{
			Row("安排", info2.OffDay ? (info2.Name + "放假") : (info2.Name + "调休上班"));
		}
		string text4 = HuangLiEx.DayGod(_sel, info.MonthGZ, out var isGood);
		if (text4.Length > 0 && y + 26f < (float)(H - 30))
		{
			DrawT(g, "值神", F(12f), T.Sub, RF(x + 4f, y, 54f, 22f));
			DrawT(g, text4, F(12.5f), isGood ? T.Off : T.Weekend, RF(x + 60f, y, w - 64f, 22f));
			y += 26f;
		}
		if (y + 26f < (float)(H - 30))
		{
			Row("星宿", HuangLiEx.XiuOf(_sel) + "  " + HuangLiEx.Gods(_sel));
		}
		if (y + 82f < (float)(H - 30))
		{
			List<(string, string, string, bool)> list2 = HuangLiEx.Hours(_sel);
			int num = ((_sel.Date == DateTime.Today) ? HuangLiEx.HourIdx(DateTime.Now) : (-1));
			float num2 = w / 6f;
			for (int i = 0; i < 12; i++)
			{
				(string, string, string, bool) tuple = list2[i];
				string item = tuple.Item1;
				string item2 = tuple.Item2;
				bool item3 = tuple.Item4;
				float num3 = x + num2 * (float)(i % 6);
				float num4 = y + 4f + (float)(38 * (i / 6));
				if (i == num)
				{
					Fill(g, RF(num3 + 1f, num4, num2 - 2f, 36f), Color.FromArgb(T.Dark ? 60 : 36, T.Accent), 5f);
				}
				DrawT(g, item + (item3 ? "吉" : "凶"), F(11.5f, FontStyle.Bold), item3 ? T.Off : T.Weekend, RF(num3, num4 + 1f, num2, 18f), StringAlignment.Center);
				DrawT(g, item2, F(10f), T.Sub, RF(num3, num4 + 18f, num2, 16f), StringAlignment.Center);
			}
			y += 84f;
		}
		DrawT(g, "宜忌按建除十二值星简化推算，仅供参考", F(10.5f), T.Dim, RF(x, H - 28, w, 18f));
		void Row(string k, string v)
		{
			DrawT(g, k, F(12f), T.Sub, RF(x + 4f, y, 54f, 22f));
			DrawT(g, v, F(12.5f), T.Text, RF(x + 60f, y, w - 64f, 22f));
			y += 26f;
		}
	}

	private float TextW(Graphics g, string s, Font f)
	{
		using StringFormat stringFormat = new StringFormat
		{
			FormatFlags = StringFormatFlags.NoWrap
		};
		return g.MeasureString(s, f, PointF.Empty, stringFormat).Width / K + 3f;
	}

	private void PaintCityRows(Graphics g, Color hMain, Color hSub, Color hCard)
	{
		_leftCityRects.Clear();
		int num = Math.Min(S.Cities.Count, 3);
		if (num == 0)
		{
			return;
		}
		bool night = DateTime.Now.Hour < 6 || DateTime.Now.Hour >= 18;
		using (Pen pen = new Pen(Color.FromArgb(_sceneOn ? 70 : 40, hSub), 1f))
		{
			g.DrawLine(pen, 24f * K, 178f * K, 356f * K, 178f * K);
		}
		for (int i = 0; i < num; i++)
		{
			SavedCity savedCity = S.Cities[i];
			float num2 = 178 + i * 24;
			Weather.Others.TryGetValue(savedCity.Name, out CityWx value);
			DrawH(g, savedCity.Name, F(12f, FontStyle.Bold), hMain, RF(48f, num2, 110f, 24f));
			if (value != null && value.Ok)
			{
				WxIcon.Draw(g, RF(24f, num2 + 3f, 18f, 18f), Weather.Kind(value.Code), night);
				string s = ((value.Days.Count > 0) ? $"{Math.Round(value.Days[0].Min)}~{Math.Round(value.Days[0].Max)}℃" : "");
				DrawH(g, Weather.Text(value.Code), F(12f), hSub, RF(160f, num2, 90f, 24f));
				DrawH(g, $"{Math.Round(value.Temp)}℃", F(12f, FontStyle.Bold), hMain, RF(226f, num2, 50f, 24f), StringAlignment.Far);
				DrawH(g, s, F(12f), hSub, RF(278f, num2, 78f, 24f), StringAlignment.Far);
			}
			else
			{
				DrawH(g, (value != null && !string.IsNullOrEmpty(value.Error) && !value.Loading) ? "获取失败" : "加载中…", F(12f), hSub, RF(160f, num2, 160f, 24f));
			}
			_leftCityRects.Add((RF(14f, num2, 352f, 24f), i + 1));
		}
	}

	private void PaintForecast(Graphics g)
	{
		float num = 394f;
		float num2 = 372f;
		float num3 = 52f;
		_alertRects.Clear();
		_alertItems.Clear();
		_alertManage = RectangleF.Empty;
		_speakBtns.Clear();
		_dayRects.Clear();
		_cityRects.Clear();
		_mapLink = RectangleF.Empty;
		_detLink = RectangleF.Empty;
		CityWx cityWx = SelCity();
		float num4 = num;
		List<string> list = new List<string> { "本地 · " + (string.IsNullOrEmpty(Weather.City) ? "定位中" : Weather.City) };
		list.AddRange(S.Cities.Select((SavedCity sc) => sc.Name));
		for (int num5 = 0; num5 < list.Count; num5++)
		{
			float num6 = Math.Min(130f, g.MeasureString(list[num5], F(11.5f)).Width / K + 18f);
			if (num4 + num6 > num + num2 - 30f)
			{
				break;
			}
			RectangleF rectangleF = RF(num4, num3, num6, 22f);
			bool flag = num5 == _cityIdx;
			Fill(g, rectangleF, flag ? T.Accent : T.Card, 11f);
			DrawT(g, list[num5], F(11.5f, flag ? FontStyle.Bold : FontStyle.Regular), flag ? Color.White : T.Text, rectangleF, StringAlignment.Center);
			_cityRects.Add((rectangleF, num5));
			num4 += num6 + 6f;
		}
		RectangleF rectangleF2 = RF(num4, num3, 24f, 22f);
		Fill(g, rectangleF2, T.Card, 11f);
		DrawT(g, "＋", F(12f), T.Sub, rectangleF2, StringAlignment.Center);
		_cityRects.Add((rectangleF2, -1));
		num3 += 28f;
		foreach (AlertItem item3 in (cityWx.IsMain ? Alerts.Active : new List<AlertItem>()).Take(4))
		{
			RectangleF rectangleF3 = RF(num, num3, num2, 24f);
			Fill(g, rectangleF3, Color.FromArgb(T.Dark ? 60 : 36, item3.Color), 6f);
			Fill(g, RF(num, num3, 4f, 24f), item3.Color, 2f);
			DrawT(g, item3.Title, F(11.5f, FontStyle.Bold), item3.Color, RF(num + 10f, num3, num2 - 60f, 24f));
			string time = item3.Time;
			DrawT(g, (time != null && time.Length >= 16) ? item3.Time.Substring(11, 5) : "", F(10.5f), T.Sub, RF(num + num2 - 48f, num3, 44f, 24f), StringAlignment.Far);
			_alertRects.Add((rectangleF3, item3.Url));
			_alertItems.Add((rectangleF3, item3));
			num3 += 28f;
		}
		if (cityWx.IsMain && S.AlertEnabled && Alerts.All.Count > 0)
		{
			int num7 = Alerts.All.Count - Alerts.Active.Count;
			int num8 = Alerts.Active.Count - Math.Min(4, Alerts.Active.Count);
			string s = ((Alerts.Active.Count > 0) ? $"共 {Alerts.Active.Count} 条预警" : "预警已全部隐藏") + ((num8 > 0) ? $"，还有 {num8} 条未列出" : "") + ((num7 > 0) ? $" · 已隐藏 {num7} 条" : "") + "  （右键单条可忽略）";
			DrawT(g, s, F(10.5f), T.Sub, RF(num + 2f, num3 - 2f, num2 - 96f, 20f));
			_alertManage = RF(num + num2 - 88f, num3 - 2f, 86f, 20f);
			Fill(g, _alertManage, T.Card, 10f);
			DrawT(g, "管理预警 ›", F(10.5f, FontStyle.Bold), T.Accent, _alertManage, StringAlignment.Center);
			num3 += 22f;
		}
		if (cityWx.IsMain && Alerts.Active.Count > 0)
		{
			num3 += 2f;
		}
		if (!cityWx.Ok || cityWx.Days.Count == 0)
		{
			DrawT(g, (string.IsNullOrEmpty(cityWx.Error) || cityWx.Loading) ? "天气加载中…" : ("加载失败：" + cityWx.Error), F(13f), T.Sub, RF(num, num3, num2, 24f));
			return;
		}
		if (!cityWx.IsMain)
		{
			string value = ((cityWx.Wind >= 0.0) ? $"  {Weather.DirText(cityWx.WindDir)}{Weather.WindLevel(cityWx.Wind)}级" : "");
			WxIcon.Draw(g, RF(num + 2f, num3, 26f, 26f), Weather.Kind(cityWx.Code), DateTime.Now.Hour < 6 || DateTime.Now.Hour >= 18);
			DrawT(g, $"{Math.Round(cityWx.Temp)}℃", F(15f, FontStyle.Bold), T.Text, RF(num + 32f, num3, 60f, 26f));
			DrawT(g, $"{Weather.Text(cityWx.Code)}  体感 {Math.Round(cityWx.Feels)}℃  湿度 {cityWx.Humidity:0}%{value}", F(11.5f), T.Sub, RF(num + 92f, num3, num2 - 92f, 26f));
			num3 += 30f;
		}
		Speaker(g, RF(num + 2f, num3 + 2f, 20f, 20f), T.Accent);
		float num9 = num + 26f;
		(string, int)[] array = new (string, int)[3]
		{
			("播报今天", 0),
			("未来3天", 3),
			("未来7天", 7)
		};
		for (int num10 = 0; num10 < array.Length; num10++)
		{
			(string, int) tuple = array[num10];
			string item = tuple.Item1;
			int item2 = tuple.Item2;
			RectangleF rectangleF4 = RF(num9, num3 + 1f, 66f, 22f);
			Fill(g, rectangleF4, T.Card, 11f);
			DrawT(g, item, F(11.5f), T.Text, rectangleF4, StringAlignment.Center);
			_speakBtns.Add((rectangleF4, item2));
			num9 += 72f;
		}
		DrawT(g, "点某一天可单独播报", F(10.5f), T.Dim, RF(num9, num3 + 1f, num + num2 - num9, 22f), StringAlignment.Far);
		num3 += 30f;
		List<WeatherDay> list2 = cityWx.Days.Where((WeatherDay d) => d.Date.Date > DateTime.Today).Take(15).ToList();
		if (list2.Count == 0)
		{
			list2 = cityWx.Days.Take(15).ToList();
		}
		double num11 = list2.Min((WeatherDay d) => d.Min);
		double num12 = list2.Max((WeatherDay d) => d.Max);
		if (num12 - num11 < 1.0)
		{
			num12 = num11 + 1.0;
		}
		float num13 = Math.Min(32f, ((float)H - num3 - 24f) / (float)list2.Count);
		float num14 = num + num2 - 34f;
		float num15 = num14 - 66f;
		float num16 = num15 - 36f;
		float num17 = num16 - 44f;
		float num18 = num17 - 62f;
		float num19 = num + 82f;
		float num20 = num19 + num13;
		float w = num18 - num20 - 2f;
		for (int num21 = 0; num21 < list2.Count; num21++)
		{
			WeatherDay weatherDay = list2[num21];
			float num22 = num3 + (float)num21 * num13;
			float num23 = num13 - 2f;
			bool flag2 = weatherDay.Date.Date == DateTime.Today;
			if (flag2)
			{
				Fill(g, RF(num, num22, num2, num23), T.Card, 6f);
			}
			_dayRects.Add((RF(num, num22, num2, num23), weatherDay));
			string s2;
			if (flag2)
			{
				s2 = "今天";
			}
			else
			{
				s2 = ((weatherDay.Date.Date == DateTime.Today.AddDays(1.0)) ? "明天" : Lunar.WeekNames[(int)weatherDay.Date.DayOfWeek]);
			}
			DrawT(g, s2, F(12.5f, flag2 ? FontStyle.Bold : FontStyle.Regular), T.Text, RF(num + 6f, num22, 38f, num23));
			DrawT(g, weatherDay.Date.ToString("M/d"), F(11f), T.Sub, RF(num + 44f, num22, 38f, num23));
			WxIcon.Draw(g, RF(num19, num22 + 2f, num13 - 6f, num13 - 6f), Weather.Kind(weatherDay.Code), night: false);
			DrawT(g, Weather.Text(weatherDay.Code), F(12f), T.Text, RF(num20, num22, w, num23));
			if (weatherDay.Wind >= 0.0)
			{
				int num24 = Weather.WindLevel(weatherDay.Wind);
				string s3 = ((weatherDay.WindDir >= 0.0) ? Weather.DirText(weatherDay.WindDir).TrimEnd('风') : "") + ((num24 <= 1) ? "微风" : $"风{num24}级");
				DrawT(g, s3, F(10.5f), (num24 >= 6) ? Color.FromArgb(230, 120, 40) : T.Sub, RF(num18, num22, 60f, num23), StringAlignment.Far);
			}
			if (weatherDay.Rain >= 0.0)
			{
				Color c = ((weatherDay.Rain >= 30.0) ? Color.FromArgb(50, 130, 230) : T.Dim);
				if (Weather.Kind(weatherDay.Code) == WxKind.Snow)
				{
					Snowflake(g, RF(num17 - 2f, num22 + num23 / 2f - 6f, 12f, 12f));
				}
				else
				{
					Drop(g, RF(num17, num22 + num23 / 2f - 6f, 9f, 12f));
				}
				DrawT(g, $"{weatherDay.Rain:0}%", F(10.5f), c, RF(num17 + 8f, num22, 32f, num23), StringAlignment.Far);
			}
			DrawT(g, $"{Math.Round(weatherDay.Min)}°", F(11.5f), T.Sub, RF(num16, num22, 32f, num23), StringAlignment.Far);
			float num25 = 60f;
			float num26 = num15 + 3f;
			Fill(g, RF(num26, num22 + num13 / 2f - 3f, num25, 5f), T.Line, 2.5f);
			float num27 = (float)((weatherDay.Min - num11) / (num12 - num11));
			float num28 = (float)((weatherDay.Max - num11) / (num12 - num11));
			RectangleF rect = RF(num26 + num25 * num27, num22 + num13 / 2f - 3f, Math.Max(4f, num25 * (num28 - num27)), 5f);
			using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(rect.X - 1f, rect.Y, rect.Width + 2f, rect.Height), Color.FromArgb(90, 170, 255), Color.FromArgb(255, 150, 60), 0f))
			{
				g.FillRectangle(brush, rect);
			}
			DrawT(g, $"{Math.Round(weatherDay.Max)}°", F(11.5f, FontStyle.Bold), T.Text, RF(num14 + 2f, num22, 32f, num23));
		}
		string s4 = "天气地图 ›";
		float num29 = TextW(g, s4, F(10.5f)) + 4f;
		_mapLink = RF(num + num2 - num29, H - 26, num29, 22f);
		DrawT(g, s4, F(10.5f), T.Accent, _mapLink, StringAlignment.Far);
		string s5 = "天气详情 ›";
		float num30 = TextW(g, s5, F(10.5f)) + 4f;
		_detLink = (cityWx.IsMain ? RF(num + num2 - num29 - num30 - 8f, H - 26, num30, 22f) : RectangleF.Empty);
		if (cityWx.IsMain)
		{
			DrawT(g, s5, F(10.5f), T.Accent, _detLink, StringAlignment.Far);
			num29 += num30 + 8f;
		}
		string text = (string.IsNullOrEmpty(cityWx.Source) ? "" : cityWx.Source.Split('+')[0].Trim().Replace(" · 实况：中国气象数据网", "+气象数据网"));
		string text2 = cityWx.Name + " · " + ((cityWx.Updated.Date == DateTime.Today) ? cityWx.Updated.ToString("HH:mm") : cityWx.Updated.ToString("M/d HH:mm")) + " 更新" + ((text.Length > 0) ? (" · " + text) : "") + " · 百分比为降水概率";
		if (cityWx.IsMain && Alerts.Active.Count == 0 && S.AlertEnabled)
		{
			text2 += " · 暂无预警";
		}
		DrawT(g, text2, F(10.5f), T.Dim, RF(num, H - 24, num2 - num29 - 4f, 18f));
	}

	private int CellAt(Point p)
	{
		if (!_gridRect.Contains(p))
		{
			return -1;
		}
		float num = _gridRect.Width / 7f;
		float num2 = _gridRect.Height / 6f;
		int num3 = Math.Min(6, (int)(((float)p.X - _gridRect.X) / num));
		return Math.Min(5, (int)(((float)p.Y - _gridRect.Y) / num2)) * 7 + num3;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		e = LogE(e);
		int num = CellAt(e.Location);
		if (num != _hoverCell)
		{
			_hoverCell = num;
			Inv(Rectangle.Ceiling(_gridRect));
		}
		DayTipArm(num, e.Location);
		int num2 = Array.FindIndex(_tabRects, (RectangleF r) => r.Contains(e.Location));
		if (num2 != _tabHot)
		{
			_tabHot = num2;
			Inv(Rectangle.Ceiling(RectangleF.Union(_tabRects[0], _tabRects[_tabRects.Length - 1])));
		}
		if (_tab == 4)
		{
			int num3 = _moreRects.FindIndex(((RectangleF rect, string key) m) => m.rect.Contains(e.Location));
			if (num3 != _moreHot)
			{
				_moreHot = num3;
				Invalidate();
			}
		}
		bool flag = _prevBtn.Contains(e.Location) || _nextBtn.Contains(e.Location) || _todayBtn.Contains(e.Location) || _settingsBtn.Contains(e.Location) || _wxRefreshBtn.Contains(e.Location) || _exitBtn.Contains(e.Location) || _wxSpeakBtn.Contains(e.Location) || (_tab == 2 && (_speakBtns.Any(((RectangleF rect, int days) a) => a.rect.Contains(e.Location)) || _cityRects.Any(((RectangleF rect, int idx) a) => a.rect.Contains(e.Location)) || _dayRects.Any(((RectangleF rect, WeatherDay day) a) => a.rect.Contains(e.Location)))) || _alertBadge.Contains(e.Location) || _cityPick.Contains(e.Location) || (_tab == 2 && (_alertRects.Any(((RectangleF rect, string url) a) => a.rect.Contains(e.Location)) || _mapLink.Contains(e.Location) || _detLink.Contains(e.Location) || _alertManage.Contains(e.Location))) || num >= 0 || _delRects.Any(((RectangleF rect, CalEvent ev) x) => x.rect.Contains(e.Location)) || (_tab == 0 && _evRects.Any(((RectangleF rect, CalEvent ev) x) => x.rect.Contains(e.Location))) || _tabRects.Any((RectangleF r) => r.Contains(e.Location)) || (_expanded && _closeRight.Contains(e.Location)) || (_tab == 4 && _moreRects.Any(((RectangleF rect, string key) a) => a.rect.Contains(e.Location))) || (_tab == 3 && _subRects.Any(((RectangleF rect, string key, int idx) a) => a.rect.Contains(e.Location)));
		Cursor = (flag ? Cursors.Hand : Cursors.Default);
		UpdateCityTip(e.Location);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		DayTipArm(-1, Point.Empty);
		UpdateCityTip(new Point(-1, -1));
		if (_hoverCell != -1)
		{
			_hoverCell = -1;
			Invalidate();
		}
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		e = LogE(e);
		if ((float)e.X < 380f * K)
		{
			ShiftMonth((e.Delta <= 0) ? 1 : (-1));
		}
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		e = LogE(e);
		Point location = e.Location;
		if (_tab == 2 && _alertManage.Contains(location))
		{
			HidePanel();
			AlertManagerForm.ShowOnce(S);
			return;
		}
		if (e.Button == MouseButtons.Right && _tab == 0)
		{
			int num0 = CellAt(location);
			if (num0 >= 0)
			{
				DayMenu(GridStart().AddDays(num0), location);
				return;
			}
		}
		if (e.Button == MouseButtons.Right && S.CopyOn)
		{
			int num = CellAt(location);
			if (num >= 0)
			{
				CopyMenu(GridStart().AddDays(num), location);
				return;
			}
		}
		if (e.Button == MouseButtons.Right && _tab == 2)
		{
			foreach (var (rectangleF, al) in _alertItems)
			{
				if (rectangleF.Contains(location))
				{
					AlertMenu(al, location);
					break;
				}
			}
			return;
		}
		for (int i = 0; i < TabNames.Length; i++)
		{
			if (_tabRects[i].Contains(location))
			{
				if (i == 0)
				{
					// 左下角「日程」入口：直接打开独立「日程」窗口，与右键“设置日程 / 查看当日日程”、主菜单“日程”功能、UI、窗口完全一致
					DateTime day = _sel.Date;
					HidePanel();
					SchedulePanel.ShowOnce(S, day);
					return;
				}
				OpenTab(i);
				return;
			}
		}
		if (_expanded && _closeRight.Contains(location))
		{
			SetExpanded(on: false);
		}
		else
		{
			if ((!_expanded && (float)location.X >= 380f * K) || (_tab == 3 && ClickSubs(location)))
			{
				return;
			}
			if (_tab == 4)
			{
				foreach (var (rectangleF2, text) in _moreRects)
				{
					if (rectangleF2.Contains(location))
					{
						if (text != "refresh" && text != "speak")
						{
							HidePanel();
						}
						MenuAction?.Invoke(text);
						if (text == "refresh")
						{
							Invalidate();
						}
						return;
					}
				}
			}
			if (_prevBtn.Contains(location))
			{
				ShiftMonth(-1);
				return;
			}
			if (_nextBtn.Contains(location))
			{
				ShiftMonth(1);
				return;
			}
			if (_todayBtn.Contains(location))
			{
				_month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
				_sel = DateTime.Today;
				SyncBoxes();
				Invalidate();
				return;
			}
			if (_wxRefreshBtn.Contains(location))
			{
				if (!Weather.Refreshing && RefreshWeather != null)
				{
					RefreshWeather();
					Invalidate();
				}
				return;
			}
			if (_wxSpeakBtn.Contains(location))
			{
				SpeakWeather?.Invoke(0);
				return;
			}
			if (_tab == 2)
			{
				foreach (var (rectangleF3, num2) in _cityRects)
				{
					if (rectangleF3.Contains(location))
					{
						if (num2 < 0)
						{
							HidePanel();
							OpenSettings?.Invoke();
						}
						else
						{
							_cityIdx = num2;
							Invalidate();
						}
						return;
					}
				}
				if (_mapLink.Contains(location))
				{
					HidePanel();
					MenuAction?.Invoke("nmcmap");
					return;
				}
				if (_detLink.Contains(location))
				{
					HidePanel();
					MenuAction?.Invoke("wxdetail");
					return;
				}
				foreach (var (rectangleF4, num3) in _speakBtns)
				{
					if (rectangleF4.Contains(location))
					{
						WeatherVoice.Speak(S, WeatherVoice.Script(SelCity(), (num3 != 0) ? (-num3) : 0));
						return;
					}
				}
				foreach (var (rectangleF5, d) in _dayRects)
				{
					if (rectangleF5.Contains(location))
					{
						WeatherVoice.Speak(S, WeatherVoice.OneDay(SelCity(), d));
						return;
					}
				}
			}
			if (_cityPick.Contains(location))
			{
				ShowCityMenu();
				return;
			}
			if (_exitBtn.Contains(location))
			{
				HidePanel();
				ExitRequested?.Invoke();
				return;
			}
			if (_alertBadge.Contains(location))
			{
				OpenTab(2, toggle: false);
				return;
			}
			if (_tab == 2)
			{
				foreach (var (rectangleF6, text2) in _alertRects)
				{
					if (rectangleF6.Contains(location) && !string.IsNullOrEmpty(text2))
					{
						try
						{
							Process.Start(new ProcessStartInfo(text2)
							{
								UseShellExecute = true
							})?.Dispose();
							return;
						}
						catch
						{
							return;
						}
					}
				}
			}
			if (_settingsBtn.Contains(location))
			{
				HidePanel();
				OpenSettings?.Invoke();
				return;
			}
			if (_tab == 0)
			{
				foreach (var (rectangleF7, calEvent) in _delRects)
				{
					if (rectangleF7.Contains(location))
					{
						_dialogOpen = true;
						DialogResult dialogResult;
						try
						{
							dialogResult = MessageBox.Show(this, "删除日程「" + calEvent.Title + "」？", "任我行日历", MessageBoxButtons.OKCancel);
						}
						finally
						{
							_dialogOpen = false;
						}
						if (dialogResult == DialogResult.OK)
						{
							EventStore.All.Remove(calEvent);
							Tomb.Add(S, "event", calEvent.Id);
							EventStore.Save();
						}
						Invalidate();
						return;
					}
				}
			}
			if (_tab == 0)
			{
				foreach (var (rectangleF8, calEvent2) in _evRects)
				{
					if (!rectangleF8.Contains(location))
					{
						continue;
					}
					_dialogOpen = true;
					try
					{
						if (calEvent2.Private && S.LockPrivate && !Plus.Unlock(S, this))
						{
							return;
						}
						using EventEditForm eventEditForm = new EventEditForm(S, calEvent2);
						if (eventEditForm.ShowDialog(this) == DialogResult.OK)
						{
							if (eventEditForm.Deleted)
							{
								EventStore.All.Remove(calEvent2);
								Tomb.Add(S, "event", calEvent2.Id);
							}
							EventStore.Save();
						}
					}
					finally
					{
						_dialogOpen = false;
					}
					Invalidate();
					return;
				}
			}
			int num4 = CellAt(location);
			if (num4 >= 0)
			{
				_sel = GridStart().AddDays(num4);
				if (_sel.Month != _month.Month)
				{
					_month = new DateTime(_sel.Year, _sel.Month, 1);
					SyncBoxes();
				}
				Invalidate();
			}
		}
	}

	private void AlertMenu(AlertItem al, Point p)
	{
		_alertMenu?.Dispose();
		_alertMenu = new ContextMenuStrip
		{
			ShowImageMargin = false,
			Font = F(13f)
		};
		string kind = Alerts.Kind(al);
		Item("查看详情", () =>
		{
			if (!string.IsNullOrEmpty(al.Url))
			{
				try
				{
					Process.Start(new ProcessStartInfo(al.Url)
					{
						UseShellExecute = true
					})?.Dispose();
				}
				catch
				{
				}
			}
		});
		Item("\ud83d\udd0a 播报这条预警", () =>
		{
			WeatherVoice.Speak(S, "请注意，" + al.Title.Replace("（距你约", "，距离约").Replace("公里）", "公里") + "。", music: false);
		});
		Item("忽略这条（不再显示）", () =>
		{
			Alerts.Ignore(S, al, on: true);
		});
		Item("屏蔽“" + kind + "”类预警", () =>
		{
			Alerts.Mute(S, kind, on: true);
		});
		_alertMenu.Items.Add(new ToolStripSeparator());
		Item("预警管理…", () =>
		{
			HidePanel();
			AlertManagerForm.ShowOnce(S);
		});
		_alertMenu.Show(this, ToPhys(p));
		void Item(string t, Action a)
		{
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(Native.Glyph(t));
			toolStripMenuItem.Click += (object? _, EventArgs _) =>
			{
				a();
				Invalidate();
			};
			_alertMenu.Items.Add(toolStripMenuItem);
		}
	}

	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		e = LogE(e);
		int num = CellAt(e.Location);
		if (num >= 0)
		{
			// 双击日期格：与左下角「日程」标签、右键“设置日程 / 查看当日日程”统一打开同一个独立「日程」窗口
			DateTime day = GridStart().AddDays(num);
			_sel = day;
			HidePanel();
			SchedulePanel.ShowOnce(S, day);
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			ClearFonts();
			_clock.Dispose();
			_anim.Dispose();
			_cityMenu?.Dispose();
			foreach (SolidBrush value in _brushes.Values)
			{
				value.Dispose();
			}
			_brushes.Clear();
			foreach (StringFormat value2 in _formats.Values)
			{
				value2.Dispose();
			}
			_formats.Clear();
		}
		base.Dispose(disposing);
	}
}
