using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

public sealed class ToolsForm : Form, IThemeAware
{
	private readonly AppSettings S;

	private readonly UiUnderlineTabControl _tabs = new UiUnderlineTabControl
	{
		Dock = DockStyle.Fill
	};

	private readonly Timer _tick = new Timer
	{
		Interval = 1000
	};

	public bool KeepAlive;

	private bool _closeForReal;

	private DateTimePicker _hDate;

	private ComboBox _hFilter;

	private ListView _hList;

	private Label _hDesc;

	private LinkLabel _hLink;

	private Label _hStatus;

	private List<HistItem> _hItems = new List<HistItem>();

	private int _hReq;

	private ListView _wList;

	private ComboBox _wPick;

	private CheckBox _wConv;

	private DateTimePicker _wAt;

	private Label _wLocal;

	private NumericUpDown _fYear;

	private ComboBox _fCat;

	private TextBox _fSearch;

	private CheckBox _fUpcoming;

	private ListView _fList;

	private Label _fNext;

	private Font _fBold;

	private ListView _cList;

	private TextBox _cName;

	private TextBox _cNote;

	private RadioButton _cSolar;

	private RadioButton _cLunar;

	private ComboBox _cMonth;

	private ComboBox _cDay;

	private ComboBox _cRemind;

	private NumericUpDown _cYear;

	private ListView _aList;

	private Label _aNext;

	private DateTimePicker _aTime;

	private TextBox _aLabel;

	private TextBox _aDetail;

	private ComboBox _aRepeat;

	private ComboBox _aSound;

	private CheckBox[] _aDays;

	private CheckBox _aVoice;

	private CheckBox _aWx;

	private CheckBox _aMaster;

	private CheckBox _aMasterVoice;

	private Label _aFile;

	private string _aFilePath = "";

	private bool _aFilling;

	private static readonly string[] RepeatNames = new string[7] { "仅一次", "每天", "法定工作日（含调休上班）", "法定节假日（含周末）", "周一至周五", "周末", "自定义…" };

	private TextBox _nSearch;

	private TextBox _nTitle;

	private TextBox _nText;

	private ListBox _nList;

	private Label _nStatus;

	private Timer _nSaveTimer;

	private NoteItem _nCur;

	private bool _nLoading;

	private bool _nDirty;

	private List<NoteItem> _nShown = new List<NoteItem>();

	private Button _cdPause;

	private Button _cdStop;

	private Label _tBig;

	private Label _tInfo;

	private NumericUpDown _tH;

	private NumericUpDown _tM;

	private NumericUpDown _tS;

	private TextBox _tLabel;

	private Button _tStart;

	private Button _tPause;

	private Button _tStop;

	private Button _tReset;

	private Button _tPlus;

	private ListView _cdList;

	private ToolTip _cdTip;

	private ImageList _cdRowImg;

	private string _cdTipText = "";

	private TextBox _cdName;

	private TextBox _cdNote;

	private DateTimePicker _cdDate;

	private DateTimePicker _cdTime;

	private CheckBox _cdHasTime;

	private CheckBox _cdYearly;

	private CheckBox _cdBar;

	private CheckBox _cdRemind;

	private RadioButton _cdSolar;

	private RadioButton _cdLunar;

	private ComboBox _cdLm;

	private ComboBox _cdLd;

	private CheckBox _cdLeap;

	private ListView _dList;

	private TableLayoutPanel _dQuad;

	private ListBox[] _dQ;

	private TextBox _dTitle;

	private DateTimePicker _dDue;

	private ComboBox _dPri;

	private CheckBox _dImp;

	private CheckBox _dShowDone;

	private Button _dView;

	private Label _dInfo;

	private bool _dFilling;

	private bool _dQuadMode;

	// 双击编辑辅助：记录第一次点击前的完成状态、对应事项、是否点在勾选框上
	private bool _dBeforeClickDone;
	private TodoItem _dBeforeClickItem;
	private bool _dLastClickCheck;

	/// <summary>
	/// 判断鼠标位置是否落在 ListView 行的「勾选框」上。
	/// WinForms 的 ListViewItem 没有暴露 StateIcon 矩形（ItemBoundsPortion.StateIcon 在 .NET 里公开枚举值不含它），
	/// 用行左边界 + 行高推算：勾选框图标约 16px，位于行左侧约 4px 处，命中区间取 [左, 左+行高-4]。
	/// </summary>
	private static bool IsOnCheckBox(ListViewItem item, Point pt)
	{
		try
		{
			Rectangle b = item.Bounds;
			if (b.Width > 0 && b.Height > 0)
			{
				return pt.Y >= b.Top && pt.Y < b.Bottom && pt.X >= b.Left && pt.X < b.Left + Math.Max(18, b.Height - 2);
			}
		}
		catch
		{
		}
		return pt.X >= 0 && pt.X < 24;
	}

	public event Action FestChanged;

	public event Action CountdownChanged;

	public ToolsForm(AppSettings s, int tab)
	{
		S = s;
		Text = "任我行日历 工具";
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9.5f);
		UiTheme.Apply(this);
		ClientSize = new Size(860, 680);
		MinimumSize = new Size(560, 420);
		try
		{
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			float num = Math.Max(1f, (float)DeviceDpi / 96f);
			ClientSize = new Size((int)Math.Min(860.0, (double)((float)workingArea.Width / num) * 0.9), (int)Math.Min(680.0, (double)((float)workingArea.Height / num) * 0.88));
		}
		catch
		{
		}
		try
		{
			Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
		}
		catch
		{
		}
		KeyPreview = true;
		KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
		};
		_tabs.TabPages.Add(BuildHistory());
		_tabs.TabPages.Add(BuildWorld());
		_tabs.TabPages.Add(BuildFest());
		_tabs.TabPages.Add(BuildCustom());
		_tabs.TabPages.Add(BuildNotes());
		_tabs.TabPages.Add(BuildCountdown());
		_tabs.TabPages.Add(BuildAlarm());
		if (S.TodoOn)
		{
			_tabs.TabPages.Add(BuildTodo());
		}
		Controls.Add(_tabs);
		_tabs.Selecting += (object? _, TabControlCancelEventArgs e) =>
		{
			if (e.TabPage?.Text == "记事本" && S.LockNotes && Plus.Locked(S) && !Plus.Unlock(S, this))
			{
				e.Cancel = true;
			}
		};
		ShowTab(tab);
		_tick.Tick += (object? _, EventArgs _) =>
		{
			if (_tabs.SelectedIndex == 1)
			{
				UpdateWorld();
			}
			else if (_tabs.SelectedIndex == 5)
			{
				UpdateCountdown();
			}
			else if (_tabs.SelectedIndex == 6 && DateTime.Now.Second % 5 == 0)
			{
				UpdateAlarms();
			}
		};
		_tick.Start();
		FormClosing += (object? _, FormClosingEventArgs e) =>
		{
			CloseNotes();
			if (KeepAlive && !_closeForReal && e.CloseReason == CloseReason.UserClosing)
			{
				e.Cancel = true;
				Hide();
			}
		};
		VisibleChanged += (object? _, EventArgs _) =>
		{
			if (base.Visible && _tabs.SelectedTab?.Text == "记事本" && S.LockNotes && Plus.Locked(S) && !Plus.Unlock(S, this))
			{
				_tabs.SelectedIndex = 0;
			}
			if (base.Visible)
			{
				_tick.Start();
				try
				{
					FillCustom();
					FillNotes(null);
					FillCountdowns();
					FillAlarms();
					FillTodos();
					return;
				}
				catch (Exception e)
				{
					Program.Log(e);
					return;
				}
			}
			_tick.Stop();
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_tick.Dispose();
			_nSaveTimer?.Dispose();
			_fBold?.Dispose();
			_fBold = null;
		};
	}

	public void CloseForReal()
	{
		_closeForReal = true;
		Close();
	}

	public void ShowTab(int i)
	{
		_tabs.SelectedIndex = Math.Clamp(i, 0, _tabs.TabCount - 1);
		if (WindowState == FormWindowState.Minimized)
		{
			WindowState = FormWindowState.Normal;
		}
	}

	private static ListView MakeList(params (string text, int width)[] cols)
	{
		ListView listView = new ListView
		{
			View = View.Details,
			FullRowSelect = true,
			HideSelection = false,
			Dock = DockStyle.Fill,
			GridLines = false,
			MultiSelect = false
		};
		for (int i = 0; i < cols.Length; i++)
		{
			var (text, width) = cols[i];
			listView.Columns.Add(text, width);
		}
		return listView;
	}

	private static FlowLayoutPanel Bar()
	{
		return new FlowLayoutPanel
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			WrapContents = true,
			Padding = new Padding(4, 6, 4, 2)
		};
	}

	private static Label L(string t)
	{
		return new Label
		{
			Text = t,
			AutoSize = true,
			Margin = new Padding(6, 7, 2, 0)
		};
	}

	private static Button B(string t)
	{
		return new Button
		{
			Text = Native.Glyph(t),
			AutoSize = true,
			Margin = new Padding(3, 2, 3, 2)
		};
	}

	private static void Fill(ListView lv)
	{
		if (lv.Columns.Count > 0)
		{
			ListView.ColumnHeaderCollection columns = lv.Columns;
			columns[columns.Count - 1].Width = -2;
		}
	}

	private TabPage BuildHistory()
	{
		TabPage tabPage = new TabPage("历史上的今天");
		FlowLayoutPanel flowLayoutPanel = Bar();
		_hDate = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "M月d日",
			Width = 100,
			Value = DateTime.Today
		};
		Button button = B("◀ 前一天");
		Button button2 = B("后一天 ▶");
		Button button3 = B("今天");
		_hFilter = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 80
		};
		_hFilter.Items.AddRange(new object[4] { "全部", "大事", "出生", "逝世" });
		_hFilter.SelectedIndex = 0;
		Button button4 = B("\ud83d\udd0a 播报");
		_hStatus = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(8, 7, 0, 0)
		};
		flowLayoutPanel.Controls.AddRange(new Control[9]
		{
			L("日期"),
			_hDate,
			button,
			button2,
			button3,
			L("分类"),
			_hFilter,
			button4,
			_hStatus
		});
		_hList = MakeList(("年份", 80), ("类型", 56), ("事件", 560));
		ColMem.Attach(_hList, "history", S);
		Panel panel = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 96,
			Padding = new Padding(8, 4, 8, 4)
		};
		_hDesc = new Label
		{
			Dock = DockStyle.Fill,
			ForeColor = Color.FromArgb(70, 70, 70)
		};
		_hLink = new LinkLabel
		{
			Dock = DockStyle.Bottom,
			Height = 22,
			Text = "",
			Visible = false
		};
		panel.Controls.Add(_hDesc);
		panel.Controls.Add(_hLink);
		tabPage.Controls.Add(_hList);
		tabPage.Controls.Add(panel);
		tabPage.Controls.Add(flowLayoutPanel);
		_hList.Resize += (object? _, EventArgs _) =>
		{
			Fill(_hList);
		};
		_hDate.ValueChanged += (object? _, EventArgs _) =>
		{
			LoadHistory();
		};
		button.Click += (object? _, EventArgs _) =>
		{
			_hDate.Value = _hDate.Value.AddDays(-1.0);
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			_hDate.Value = _hDate.Value.AddDays(1.0);
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			_hDate.Value = DateTime.Today;
		};
		_hFilter.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			FillHistory();
		};
		_hList.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			HistItem histItem = ((_hList.SelectedItems.Count > 0) ? (_hList.SelectedItems[0].Tag as HistItem) : null);
			_hDesc.Text = ((histItem == null) ? "" : (string.IsNullOrEmpty(histItem.Desc) ? histItem.Title : histItem.Desc));
			_hLink.Visible = histItem != null && !string.IsNullOrEmpty(histItem.Link);
			_hLink.Text = "查看详细介绍";
			_hLink.Tag = histItem?.Link;
		};
		_hList.DoubleClick += (object? _, EventArgs _) =>
		{
			OpenLink(_hLink.Tag as string);
		};
		_hLink.LinkClicked += (object? _, LinkLabelLinkClickedEventArgs _) =>
		{
			OpenLink(_hLink.Tag as string);
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			List<HistItem> list = Visible(_hItems).ToList();
			if (list.Count != 0)
			{
				HistItem histItem = ((_hList.SelectedItems.Count > 0) ? (_hList.SelectedItems[0].Tag as HistItem) : null);
				List<HistItem> source = ((histItem != null) ? new List<HistItem> { histItem } : list.Take(6).ToList());
				string text = $"历史上的{_hDate.Value:M月d日}。" + string.Join("", source.Select((HistItem x) => YearText(x.Year) + "，" + x.Title + "。"));
				WeatherVoice.Speak(S, text, music: false);
			}
		};
		Load += (object? _, EventArgs _) =>
		{
			LoadHistory();
		};
		return tabPage;
	}

	private static string YearText(int y)
	{
		if (y < 0)
		{
			return $"公元前{-y}年";
		}
		return $"{y}年";
	}

	private new IEnumerable<HistItem> Visible(IEnumerable<HistItem> all)
	{
		return _hFilter.SelectedIndex switch
		{
			1 => all.Where((HistItem x) => x.Type != "birth" && x.Type != "death"), 
			2 => all.Where((HistItem x) => x.Type == "birth"), 
			3 => all.Where((HistItem x) => x.Type == "death"), 
			_ => all, 
		};
	}

	private async Task LoadHistory()
	{
		int req = ++_hReq;
		DateTime value = _hDate.Value;
		_hStatus.Text = "加载中…";
		_hList.Items.Clear();
		_hDesc.Text = "";
		_hLink.Visible = false;
		List<HistItem> list = await History.GetAsync(value.Month, value.Day);
		if (req == _hReq && !IsDisposed)
		{
			_hItems = list;
			_hStatus.Text = ((list.Count == 0) ? "获取失败，请检查网络后再试" : $"共 {list.Count} 条");
			FillHistory();
		}
	}

	private void FillHistory()
	{
		_hList.BeginUpdate();
		_hList.Items.Clear();
		foreach (HistItem item in Visible(_hItems))
		{
			ListViewItem listViewItem = new ListViewItem(new string[3]
			{
				YearText(item.Year),
				History.TypeName(item.Type),
				item.Title
			})
			{
				Tag = item
			};
			if (item.Type == "birth")
			{
				listViewItem.ForeColor = Color.FromArgb(30, 120, 60);
			}
			else if (item.Type == "death")
			{
				listViewItem.ForeColor = Color.DimGray;
			}
			_hList.Items.Add(listViewItem);
		}
		_hList.EndUpdate();
		Fill(_hList);
	}

	private static void OpenLink(string url)
	{
		if (string.IsNullOrEmpty(url))
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo(url)
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	private TabPage BuildWorld()
	{
		TabPage tabPage = new TabPage("世界时间");
		FlowLayoutPanel flowLayoutPanel = Bar();
		_wPick = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 150,
			MaxDropDownItems = 20
		};
		(string, string)[] cities = WorldTime.Cities;
		for (int i = 0; i < cities.Length; i++)
		{
			(string, string) tuple = cities[i];
			_wPick.Items.Add(tuple.Item1);
		}
		_wPick.SelectedIndex = 0;
		Button button = B("添加");
		Button del = B("删除");
		Button button2 = B("上移");
		Button button3 = B("下移");
		flowLayoutPanel.Controls.AddRange(new Control[6]
		{
			L("城市"),
			_wPick,
			button,
			del,
			button2,
			button3
		});
		FlowLayoutPanel flowLayoutPanel2 = Bar();
		_wConv = new CheckBox
		{
			Text = "时间换算：本地时间为",
			AutoSize = true,
			Margin = new Padding(6, 6, 2, 0)
		};
		_wAt = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd HH:mm",
			Width = 150,
			Value = DateTime.Now,
			Enabled = false
		};
		_wLocal = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(10, 7, 0, 0)
		};
		flowLayoutPanel2.Controls.AddRange(new Control[3] { _wConv, _wAt, _wLocal });
		_wList = MakeList(("城市", 140), ("时间", 110), ("日期", 170), ("与本地时差", 120), ("说明", 120));
		ColMem.Attach(_wList, "world", S);
		_wList.Font = new Font(UiFont.Name, 11f);
		tabPage.Controls.Add(_wList);
		tabPage.Controls.Add(flowLayoutPanel2);
		tabPage.Controls.Add(flowLayoutPanel);
		_wList.Resize += (object? _, EventArgs _) =>
		{
			Fill(_wList);
		};
		button.Click += (object? _, EventArgs _) =>
		{
			if (_wPick.SelectedItem is string item && !S.WorldCities.Contains(item))
			{
				S.WorldCities.Add(item);
				S.Save();
				FillWorld();
			}
		};
		del.Click += (object? _, EventArgs _) =>
		{
			string text = SelCity();
			if (text != null)
			{
				S.WorldCities.Remove(text);
				S.Save();
				FillWorld();
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			Move(-1);
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			Move(1);
		};
		_wList.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Delete)
			{
				del.PerformClick();
			}
		};
		_wConv.CheckedChanged += (object? _, EventArgs _) =>
		{
			_wAt.Enabled = _wConv.Checked;
			if (_wConv.Checked)
			{
				_wAt.Value = DateTime.Now;
			}
			UpdateWorld();
		};
		_wAt.ValueChanged += (object? _, EventArgs _) =>
		{
			UpdateWorld();
		};
		FillWorld();
		return tabPage;
	}

	private string SelCity()
	{
		if (_wList.SelectedItems.Count <= 0)
		{
			return null;
		}
		return _wList.SelectedItems[0].Text;
	}

	private new void Move(int dir)
	{
		string text = SelCity();
		if (text != null)
		{
			int num = S.WorldCities.IndexOf(text);
			int num2 = num + dir;
			if (num >= 0 && num2 >= 0 && num2 < S.WorldCities.Count)
			{
				List<string> worldCities = S.WorldCities;
				int index = num;
				List<string> worldCities2 = S.WorldCities;
				int index2 = num2;
				string value = S.WorldCities[num2];
				string value2 = S.WorldCities[num];
				worldCities[index] = value;
				worldCities2[index2] = value2;
				S.Save();
				FillWorld();
				_wList.Items[num2].Selected = true;
			}
		}
	}

	private void FillWorld()
	{
		_wList.BeginUpdate();
		_wList.Items.Clear();
		foreach (string worldCity in S.WorldCities)
		{
			_wList.Items.Add(new ListViewItem(new string[5] { worldCity, "", "", "", "" }));
		}
		_wList.EndUpdate();
		UpdateWorld();
		Fill(_wList);
	}

	private void UpdateWorld()
	{
		DateTime dateTime = (_wConv.Checked ? DateTime.SpecifyKind(_wAt.Value, DateTimeKind.Local) : DateTime.Now);
		DateTime dateTime2 = dateTime.ToUniversalTime();
		TimeSpan utcOffset = TimeZoneInfo.Local.GetUtcOffset(dateTime);
		_wLocal.Text = (_wConv.Checked ? "" : $"本地：{dateTime:HH:mm:ss}（UTC{Off(utcOffset)}）");
		foreach (ListViewItem item in _wList.Items)
		{
			TimeZoneInfo timeZoneInfo = WorldTime.Zone(item.Text);
			if (timeZoneInfo == null)
			{
				item.SubItems[1].Text = "不支持";
				continue;
			}
			DateTime dateTime3 = TimeZoneInfo.ConvertTimeFromUtc(dateTime2, timeZoneInfo);
			int days = (dateTime3.Date - dateTime.Date).Days;
			string value;
			if (days != 0)
			{
				if (days == 1)
				{
					value = "明天";
				}
				else if (days == -1)
				{
					value = "昨天";
				}
				else
				{
					value = ((days > 0) ? $"{days}天后" : $"{-days}天前");
				}
			}
			else
			{
				value = "今天";
			}
			TimeSpan utcOffset2 = timeZoneInfo.GetUtcOffset(dateTime2);
			item.SubItems[1].Text = (_wConv.Checked ? dateTime3.ToString("HH:mm") : dateTime3.ToString("HH:mm:ss"));
			item.SubItems[2].Text = $"{value}  {dateTime3:M月d日} {Lunar.WeekNames[(int)dateTime3.DayOfWeek]}";
			item.SubItems[3].Text = WorldTime.Diff(utcOffset2 - utcOffset);
			string text = "UTC" + Off(utcOffset2) + (timeZoneInfo.IsDaylightSavingTime(dateTime3) ? " 夏令时" : "");
			int hour = dateTime3.Hour;
			string text2 = text;
			string text3;
			if (hour < 6)
			{
				text3 = " \ud83c\udf19";
			}
			else
			{
				text3 = ((hour < 18) ? " ☀" : " \ud83c\udf19");
			}
			text = text2 + text3;
			item.SubItems[4].Text = text;
		}
	}

	private static string Off(TimeSpan o)
	{
		return ((o < TimeSpan.Zero) ? "-" : "+") + o.Duration().ToString((o.Minutes == 0) ? "%h" : "h\\:mm");
	}

	private TabPage BuildFest()
	{
		TabPage tabPage = new TabPage("节日查询");
		FlowLayoutPanel flowLayoutPanel = Bar();
		_fYear = new NumericUpDown
		{
			Minimum = 1902m,
			Maximum = 2099m,
			Value = DateTime.Today.Year,
			Width = 70
		};
		_fCat = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 110
		};
		_fCat.Items.AddRange(new object[7] { "全部", "中国节日", "世界节日", "公历节日", "农历节日", "二十四节气", "自定义节日" });
		_fCat.SelectedIndex = 0;
		_fSearch = new TextBox
		{
			Width = 130,
			PlaceholderText = "搜索节日名称"
		};
		_fUpcoming = new CheckBox
		{
			Text = "只看未到的",
			AutoSize = true,
			Margin = new Padding(8, 6, 2, 0)
		};
		flowLayoutPanel.Controls.AddRange(new Control[6]
		{
			L("年份"),
			_fYear,
			L("类别"),
			_fCat,
			_fSearch,
			_fUpcoming
		});
		_fNext = new Label
		{
			Dock = DockStyle.Bottom,
			Height = 28,
			Padding = new Padding(8, 6, 8, 0),
			ForeColor = Color.FromArgb(200, 60, 40)
		};
		_fList = MakeList(("公历日期", 110), ("星期", 56), ("农历", 110), ("节日", 180), ("类别", 64), ("类型", 56), ("距今", 120));
		ColMem.Attach(_fList, "fest", S);
		tabPage.Controls.Add(_fList);
		tabPage.Controls.Add(_fNext);
		tabPage.Controls.Add(flowLayoutPanel);
		_fYear.ValueChanged += (object? _, EventArgs _) =>
		{
			FillFest();
		};
		_fCat.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			FillFest();
		};
		_fSearch.TextChanged += (object? _, EventArgs _) =>
		{
			FillFest();
		};
		_fUpcoming.CheckedChanged += (object? _, EventArgs _) =>
		{
			FillFest();
		};
		FillFest();
		return tabPage;
	}

	private static string Until(DateTime d)
	{
		int days = (d.Date - DateTime.Today).Days;
		if (days != 0)
		{
			if (days > 0)
			{
				return $"还有 {days} 天";
			}
			return $"已过 {-days} 天";
		}
		return "就是今天";
	}

	private void FillFest()
	{
		if (_fList == null)
		{
			return;
		}
		List<FestHit> list = FestDb.InYear((int)_fYear.Value);
		string q = _fSearch.Text.Trim();
		IEnumerable<FestHit> enumerable = list;
		enumerable = _fCat.SelectedIndex switch
		{
			1 => enumerable.Where((FestHit x) => x.Cat == "中国" && x.Type != "节气"), 
			2 => enumerable.Where((FestHit x) => x.Cat == "世界"), 
			3 => enumerable.Where((FestHit x) => x.Type == "公历"), 
			4 => enumerable.Where((FestHit x) => x.Type == "农历"), 
			5 => enumerable.Where((FestHit x) => x.Type == "节气"), 
			6 => enumerable.Where((FestHit x) => x.Cat == "自定义"), 
			_ => enumerable, 
		};
		if (q.Length > 0)
		{
			enumerable = enumerable.Where((FestHit x) => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
		}
		if (_fUpcoming.Checked)
		{
			enumerable = enumerable.Where((FestHit x) => x.Date >= DateTime.Today);
		}
		_fList.BeginUpdate();
		_fList.Items.Clear();
		ListViewItem listViewItem = null;
		foreach (FestHit item in enumerable)
		{
			string text = (Lunar.InRange(item.Date) ? Lunar.Get(item.Date).ToString() : "");
			ListViewItem listViewItem2 = new ListViewItem(new string[7]
			{
				item.Date.ToString("yyyy-MM-dd"),
				Lunar.WeekNames[(int)item.Date.DayOfWeek],
				text,
				item.Name,
				item.Cat,
				item.Type,
				Until(item.Date)
			});
			if (item.Date < DateTime.Today)
			{
				listViewItem2.ForeColor = Color.Gray;
			}
			else if (item.Date == DateTime.Today)
			{
				listViewItem2.ForeColor = Color.FromArgb(200, 60, 40);
				listViewItem2.Font = _fBold ?? (_fBold = new Font(_fList.Font, FontStyle.Bold));
			}
			else if (item.Cat == "自定义")
			{
				listViewItem2.ForeColor = Color.FromArgb(150, 60, 170);
			}
			if (listViewItem == null && item.Date >= DateTime.Today)
			{
				listViewItem = listViewItem2;
			}
			_fList.Items.Add(listViewItem2);
		}
		_fList.EndUpdate();
		Fill(_fList);
		listViewItem?.EnsureVisible();
		FestHit festHit = (from x in FestDb.InYear(DateTime.Today.Year).Concat(FestDb.InYear(DateTime.Today.Year + 1))
			where x.Date > DateTime.Today && x.Type != "节气" && ((x.Cat == "中国" && x.Type == "农历") || x.Cat == "自定义" || IsMajor(x.Name))
			select x).FirstOrDefault();
		List<string> list2 = Lunar.Festivals(DateTime.Today);
		_fNext.Text = ((list2.Count > 0) ? ("今天：" + string.Join("、", list2) + "    ") : "") + ((festHit != null) ? $"下一个节日：{festHit.Name}（{festHit.Date:yyyy-MM-dd} {Lunar.WeekNames[(int)festHit.Date.DayOfWeek]}），{Until(festHit.Date)}" : "");
	}

	private static bool IsMajor(string n)
	{
		if (n != null)
		{
			int length = n.Length;
			if (length != 2)
			{
				if (length == 3)
				{
					char c = n[0];
					if ((uint)c <= 22919u)
					{
						if ((uint)c <= 21171u)
						{
							if (c != '万')
							{
								if (c != '儿')
								{
									if (c == '劳' && n == "劳动节")
									{
										goto IL_022d;
									}
								}
								else if (n == "儿童节")
								{
									goto IL_022d;
								}
							}
							else if (n == "万圣节")
							{
								goto IL_022d;
							}
						}
						else if ((uint)c <= 22307u)
						{
							if (c != '国')
							{
								if (c == '圣' && n == "圣诞节")
								{
									goto IL_022d;
								}
							}
							else if (n == "国庆节")
							{
								goto IL_022d;
							}
						}
						else if (c != '复')
						{
							if (c == '妇' && n == "妇女节")
							{
								goto IL_022d;
							}
						}
						else if (n == "复活节")
						{
							goto IL_022d;
						}
					}
					else if ((uint)c <= 24863u)
					{
						if ((uint)c <= 24773u)
						{
							if (c != '平')
							{
								if (c == '情' && n == "情人节")
								{
									goto IL_022d;
								}
							}
							else if (n == "平安夜")
							{
								goto IL_022d;
							}
						}
						else if (c != '愚')
						{
							if (c == '感' && n == "感恩节")
							{
								goto IL_022d;
							}
						}
						else if (n == "愚人节")
						{
							goto IL_022d;
						}
					}
					else if ((uint)c <= 27597u)
					{
						if (c != '教')
						{
							if (c == '母' && n == "母亲节")
							{
								goto IL_022d;
							}
						}
						else if (n == "教师节")
						{
							goto IL_022d;
						}
					}
					else if (c != '父')
					{
						if (c == '青' && n == "青年节")
						{
							goto IL_022d;
						}
					}
					else if (n == "父亲节")
					{
						goto IL_022d;
					}
				}
			}
			else if (n == "元旦")
			{
				goto IL_022d;
			}
		}
		return false;
		IL_022d:
		return true;
	}

	private TabPage BuildCustom()
	{
		TabPage tabPage = new TabPage("自定义节日");
		_cList = MakeList(("名称", 150), ("日期", 120), ("下一次", 160), ("距今", 90), ("周年", 70), ("提醒", 80), ("备注", 140));
		ColMem.Attach(_cList, "customFest", S);
		TableLayoutPanel edit = new TableLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			ColumnCount = 2,
			Padding = new Padding(6)
		};
		edit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70f));
		edit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		_cName = new TextBox
		{
			Width = 220,
			PlaceholderText = "如：妈妈生日、结婚纪念日"
		};
		Row("名称", _cName);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_cSolar = new RadioButton
		{
			Text = "公历",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(3, 6, 3, 0)
		};
		_cLunar = new RadioButton
		{
			Text = "农历",
			AutoSize = true,
			Margin = new Padding(3, 6, 8, 0)
		};
		_cMonth = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 70
		};
		_cDay = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 70
		};
		flowLayoutPanel.Controls.AddRange(new Control[4] { _cSolar, _cLunar, _cMonth, _cDay });
		Row("日期", flowLayoutPanel);
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_cYear = new NumericUpDown
		{
			Minimum = 0m,
			Maximum = 2099m,
			Width = 70
		};
		flowLayoutPanel2.Controls.AddRange(new Control[2]
		{
			_cYear,
			new Label
			{
				Text = "（选填，填了会显示“第几周年”，0 = 不填）",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(4, 7, 0, 0)
			}
		});
		Row("起始年份", flowLayoutPanel2);
		_cNote = new TextBox
		{
			Width = 300
		};
		Row("备注", _cNote);
		FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_cRemind = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 100
		};
		int[] remindValues = CustomFest.RemindValues;
		foreach (int r in remindValues)
		{
			_cRemind.Items.Add(CustomFest.RemindText(r));
		}
		_cRemind.SelectedIndex = 1;
		ComboBox rTime = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 70
		};
		for (int j = 6; j <= 22; j++)
		{
			rTime.Items.Add($"{j:00}:00");
			rTime.Items.Add($"{j:00}:30");
		}
		rTime.SelectedItem = S.FestRemindTime;
		if (rTime.SelectedIndex < 0)
		{
			rTime.SelectedItem = "09:00";
		}
		rTime.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			S.FestRemindTime = (string)rTime.SelectedItem;
			S.Save();
		};
		flowLayoutPanel3.Controls.AddRange(new Control[4]
		{
			_cRemind,
			new Label
			{
				Text = "所有节日的提醒时间",
				AutoSize = true,
				Margin = new Padding(14, 7, 4, 0)
			},
			rTime,
			new Label
			{
				Text = "（弹窗 + 语音；提前提醒的，当天还会再提醒一次）",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(4, 7, 0, 0)
			}
		});
		Row("提醒", flowLayoutPanel3);
		FlowLayoutPanel flowLayoutPanel4 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button button = B("添加");
		Button button2 = B("保存修改");
		Button del = B("删除");
		Button button3 = B("清空");
		flowLayoutPanel4.Controls.AddRange(new Control[5]
		{
			button,
			button2,
			del,
			button3,
			new Label
			{
				Text = "自定义节日会显示在日历格子和节日查询里，天气播报也会提到。",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(8, 8, 0, 0)
			}
		});
		Row("", flowLayoutPanel4);
		tabPage.Controls.Add(_cList);
		tabPage.Controls.Add(edit);
		_cList.Resize += (object? _, EventArgs _) =>
		{
			Fill(_cList);
		};
		FillDays();
		_cLunar.CheckedChanged += (object? _, EventArgs _) =>
		{
			FillMonthKeep();
		};
		button.Click += (object? _, EventArgs _) =>
		{
			CustomFest customFest = FromUi();
			if (customFest != null)
			{
				S.CustomFestivals.Add(customFest);
				Changed();
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			int num = SelIndex();
			if (num < 0)
			{
				MessageBox.Show(this, "先在列表里选中要修改的节日", "任我行日历");
			}
			else
			{
				CustomFest customFest = FromUi();
				if (customFest != null)
				{
					CustomFest customFest2 = S.CustomFestivals[num];
					if (customFest2.Lunar == customFest.Lunar && customFest2.Month == customFest.Month && customFest2.Day == customFest.Day && customFest2.Remind == customFest.Remind)
					{
						customFest.LastFired = customFest2.LastFired;
					}
					S.CustomFestivals[num] = customFest;
					Changed();
					if (num < _cList.Items.Count)
					{
						_cList.Items[num].Selected = true;
					}
				}
			}
		};
		del.Click += (object? _, EventArgs _) =>
		{
			int num = SelIndex();
			if (num >= 0 && MessageBox.Show(this, "删除“" + S.CustomFestivals[num].Name + "”？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				S.CustomFestivals.RemoveAt(num);
				Changed();
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			_cName.Text = "";
			_cNote.Text = "";
			_cYear.Value = 0m;
			_cRemind.SelectedIndex = 1;
			_cSolar.Checked = true;
			_cList.SelectedItems.Clear();
		};
		_cList.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Delete)
			{
				del.PerformClick();
			}
		};
		_cList.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			int num = SelIndex();
			if (num >= 0 && num < S.CustomFestivals.Count)
			{
				CustomFest customFest = S.CustomFestivals[num];
				_cName.Text = customFest.Name;
				_cNote.Text = customFest.Note;
				_cYear.Value = Math.Clamp(customFest.Year, 0, 2099);
				int num2 = Array.IndexOf(CustomFest.RemindValues, customFest.Remind);
				_cRemind.SelectedIndex = ((num2 < 0) ? 1 : num2);
				_cLunar.Checked = customFest.Lunar;
				_cSolar.Checked = !customFest.Lunar;
				FillDays();
				_cMonth.SelectedIndex = Math.Clamp(customFest.Month, 1, 12) - 1;
				_cDay.SelectedIndex = Math.Clamp(customFest.Day - 1, 0, _cDay.Items.Count - 1);
			}
		};
		FillCustom();
		return tabPage;
		void Changed()
		{
			S.CustomFestivals = S.CustomFestivals;
			S.Save();
			FillCustom();
			FillFest();
			FestChanged?.Invoke();
		}
		void FillDays()
		{
			int val = Math.Max(0, _cDay.SelectedIndex);
			_cMonth.Items.Clear();
			_cDay.Items.Clear();
			for (int k = 1; k <= 12; k++)
			{
				_cMonth.Items.Add(_cLunar.Checked ? (Lunar.MonthNames[k - 1] + "月") : (k + "月"));
			}
			for (int l = 1; l <= (_cLunar.Checked ? 30 : 31); l++)
			{
				_cDay.Items.Add(_cLunar.Checked ? CustomFest.DayName(l) : (l + "日"));
			}
			_cMonth.SelectedIndex = 0;
			_cDay.SelectedIndex = Math.Min(val, _cDay.Items.Count - 1);
		}
		void FillMonthKeep()
		{
			int selectedIndex = Math.Max(0, _cMonth.SelectedIndex);
			int val = Math.Max(0, _cDay.SelectedIndex);
			FillDays();
			_cMonth.SelectedIndex = selectedIndex;
			_cDay.SelectedIndex = Math.Min(val, _cDay.Items.Count - 1);
		}
		CustomFest FromUi()
		{
			string text = _cName.Text.Trim();
			if (text.Length == 0)
			{
				MessageBox.Show(this, "请填写节日名称", "任我行日历");
				return null;
			}
			int num = _cMonth.SelectedIndex + 1;
			int num2 = _cDay.SelectedIndex + 1;
			if (!_cLunar.Checked && num2 > DateTime.DaysInMonth(2024, num))
			{
				MessageBox.Show(this, $"{num}月没有{num2}日", "任我行日历");
				return null;
			}
			return new CustomFest
			{
				Name = text,
				Lunar = _cLunar.Checked,
				Month = num,
				Day = num2,
				Year = (int)_cYear.Value,
				Note = _cNote.Text.Trim(),
				Remind = CustomFest.RemindValues[Math.Max(0, _cRemind.SelectedIndex)]
			};
		}
		void Row(string label, Control c)
		{
			edit.Controls.Add(new Label
			{
				Text = label,
				AutoSize = true,
				Margin = new Padding(3, 8, 3, 3)
			});
			edit.Controls.Add(c);
		}
		int SelIndex()
		{
			if (_cList.SelectedIndices.Count <= 0)
			{
				return -1;
			}
			return _cList.SelectedIndices[0];
		}
	}

	private void FillCustom()
	{
		_cList.BeginUpdate();
		_cList.Items.Clear();
		foreach (CustomFest customFestival in S.CustomFestivals)
		{
			DateTime? dateTime = NextOf(customFestival);
			string text = ((dateTime.HasValue && customFestival.Year > 0 && dateTime.Value.Year > customFestival.Year) ? $"{dateTime.Value.Year - customFestival.Year} 周年" : "");
			_cList.Items.Add(new ListViewItem(new string[7]
			{
				customFestival.Name,
				customFestival.DateText,
				dateTime?.ToString("yyyy-MM-dd ") + (dateTime.HasValue ? Lunar.WeekNames[(int)dateTime.Value.DayOfWeek] : ""),
				dateTime.HasValue ? Until(dateTime.Value) : "",
				text,
				CustomFest.RemindText(customFestival.Remind),
				customFestival.Note
			}));
		}
		_cList.EndUpdate();
		Fill(_cList);
	}

	private static DateTime? NextOf(CustomFest c)
	{
		for (int i = DateTime.Today.Year; i <= DateTime.Today.Year + 1; i++)
		{
			FestHit festHit = FestDb.InYear(i).FirstOrDefault((FestHit x) => x.Cat == "自定义" && x.Name == c.Name && x.Date >= DateTime.Today);
			if (festHit != null)
			{
				return festHit.Date;
			}
		}
		return null;
	}

	private TabPage BuildAlarm()
	{
		TabPage tabPage = new TabPage("闹钟");
		FlowLayoutPanel flowLayoutPanel = Bar();
		_aMaster = new CheckBox
		{
			Text = "启用闹钟",
			AutoSize = true,
			Checked = S.AlarmEnabled,
			Margin = new Padding(6, 6, 8, 0)
		};
		_aMasterVoice = new CheckBox
		{
			Text = "中文语音播报闹钟详情",
			AutoSize = true,
			Checked = S.AlarmVoice,
			Margin = new Padding(6, 6, 8, 0)
		};
		_aNext = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(10, 7, 0, 0)
		};
		flowLayoutPanel.Controls.AddRange(new Control[3] { _aMaster, _aMasterVoice, _aNext });
		_aMaster.CheckedChanged += (object? _, EventArgs _) =>
		{
			S.AlarmEnabled = _aMaster.Checked;
			S.Save();
			UpdateAlarms();
		};
		_aMasterVoice.CheckedChanged += (object? _, EventArgs _) =>
		{
			S.AlarmVoice = _aMasterVoice.Checked;
			S.Save();
		};
		_aList = MakeList(("时间", 70), ("重复", 150), ("名称", 130), ("详情", 200), ("铃声", 80), ("下次响铃", 200));
		ColMem.Attach(_aList, "alarm", S);
		_aList.CheckBoxes = true;
		_aList.Font = new Font(UiFont.Name, 10.5f);
		_aList.Resize += (object? _, EventArgs _) =>
		{
			Fill(_aList);
		};
		TableLayoutPanel edit = new TableLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			ColumnCount = 2,
			Padding = new Padding(2, 6, 2, 2)
		};
		edit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64f));
		edit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_aTime = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "HH:mm",
			ShowUpDown = true,
			Width = 80,
			Value = DateTime.Today.AddHours(7.0),
			Font = new Font(UiFont.Name, 12f, FontStyle.Bold)
		};
		_aLabel = new TextBox
		{
			Width = 160,
			PlaceholderText = "名称，如：起床、吃药"
		};
		flowLayoutPanel2.Controls.AddRange(new Control[2] { _aTime, _aLabel });
		Row("时间", flowLayoutPanel2);
		_aDetail = new TextBox
		{
			Width = 460,
			PlaceholderText = "详情（响铃后用中文语音读出来），如：记得带工牌，8点半前到公司"
		};
		Row("详情", _aDetail);
		FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_aRepeat = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 180
		};
		ComboBox.ObjectCollection items = _aRepeat.Items;
		object[] repeatNames = RepeatNames;
		items.AddRange(repeatNames);
		_aRepeat.SelectedIndex = 2;
		flowLayoutPanel3.Controls.Add(_aRepeat);
		_aDays = new CheckBox[7];
		for (int num = 0; num < 7; num++)
		{
			_aDays[num] = new CheckBox
			{
				Text = AlarmItem.WeekNames[num],
				AutoSize = true,
				Margin = new Padding((num == 0) ? 8 : 0, 6, 0, 0),
				Visible = false
			};
			flowLayoutPanel3.Controls.Add(_aDays[num]);
		}
		Row("重复", flowLayoutPanel3);
		FlowLayoutPanel flowLayoutPanel4 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		_aSound = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 150
		};
		_aSound.Items.AddRange(new object[4] { "清脆铃声", "轻柔铃声", "不响铃，只播语音", "自定义音乐…" });
		_aSound.SelectedIndex = 0;
		_aFile = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(6, 7, 6, 0),
			MaximumSize = new Size(200, 0),
			AutoEllipsis = true
		};
		Button pick = B("选择文件…");
		pick.Visible = false;
		_aVoice = new CheckBox
		{
			Text = "中文语音播报详情",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(10, 6, 3, 0)
		};
		_aWx = new CheckBox
		{
			Text = "附带当前天气",
			AutoSize = true,
			Margin = new Padding(6, 6, 3, 0)
		};
		flowLayoutPanel4.Controls.AddRange(new Control[5] { _aSound, pick, _aFile, _aVoice, _aWx });
		Row("铃声", flowLayoutPanel4);
		FlowLayoutPanel flowLayoutPanel5 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button button = B("添加");
		Button button2 = B("保存修改");
		Button button3 = B("删除");
		Button button4 = B(Native.Glyph("\ud83d\udd14 试听"));
		flowLayoutPanel5.Controls.AddRange(new Control[5]
		{
			button,
			button2,
			button3,
			button4,
			new Label
			{
				Text = "勾选列表前的方框即可开关单个闹钟。",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(8, 8, 0, 0)
			}
		});
		Row("", flowLayoutPanel5);
		GroupBox groupBox = new GroupBox
		{
			Text = "闹钟（和整点报时同时到点时，先报时再响闹钟）",
			Dock = DockStyle.Fill,
			Padding = new Padding(6)
		};
		groupBox.Controls.Add(_aList);
		groupBox.Controls.Add(edit);
		tabPage.Controls.Add(groupBox);
		tabPage.Controls.Add(flowLayoutPanel);
		_aRepeat.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			SyncUi();
		};
		_aSound.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			if (_aSound.SelectedIndex == 3 && _aFilePath.Length == 0)
			{
				pick.PerformClick();
			}
			SyncUi();
		};
		pick.Click += (object? _, EventArgs _) =>
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = "音乐 (*.mp3;*.wav)|*.mp3;*.wav",
				Title = "选择闹钟铃声"
			};
			if (openFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				try
				{
					string text = Path.Combine(Paths.Dir, "alarm");
					Directory.CreateDirectory(text);
					string text2 = Path.Combine(text, Path.GetFileName(openFileDialog.FileName));
					if (!string.Equals(Path.GetFullPath(openFileDialog.FileName), Path.GetFullPath(text2), StringComparison.OrdinalIgnoreCase))
					{
						File.Copy(openFileDialog.FileName, text2, overwrite: true);
					}
					_aFilePath = text2;
				}
				catch (Exception e)
				{
					_aFilePath = openFileDialog.FileName;
					Program.Log(e);
				}
				SyncUi();
			}
		};
		button.Click += (object? _, EventArgs _) =>
		{
			AlarmItem item = FromUi();
			S.Alarms.Add(item);
			Changed(S.Alarms.Count - 1);
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			int num2 = Sel();
			if (num2 < 0)
			{
				MessageBox.Show(this, "先在列表里选中要修改的闹钟", "任我行日历");
			}
			else
			{
				AlarmItem alarmItem = FromUi();
				alarmItem.Id = S.Alarms[num2].Id;
				alarmItem.Enabled = true;
				S.Alarms[num2] = alarmItem;
				Changed(num2);
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			int num2 = Sel();
			if (num2 >= 0 && MessageBox.Show(this, $"删除闹钟「{S.Alarms[num2].TimeText} {S.Alarms[num2].Label}」？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				S.Alarms.RemoveAt(num2);
				Changed(Math.Min(num2, S.Alarms.Count - 1));
			}
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			AlarmItem alarmItem = FromUi();
			alarmItem.Hour = DateTime.Now.Hour;
			alarmItem.Minute = DateTime.Now.Minute;
			AlarmService.Ring(S, alarmItem, snoozed: false, test: true);
		};
		_aList.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			int num2 = Sel();
			if (num2 >= 0 && num2 < S.Alarms.Count)
			{
				ToUi(S.Alarms[num2]);
			}
		};
		_aList.ItemChecked += (object? _, ItemCheckedEventArgs e) =>
		{
			if (!_aFilling)
			{
				int index = e.Item.Index;
				if (index >= 0 && index < S.Alarms.Count)
				{
					AlarmItem alarmItem = S.Alarms[index];
					if (alarmItem.Enabled != e.Item.Checked)
					{
						alarmItem.Enabled = e.Item.Checked;
						alarmItem.SnoozeUntil = null;
						if (alarmItem.Enabled)
						{
							alarmItem.Created = DateTime.Now;
						}
						S.Save();
						AlarmService.NotifyChanged();
						UpdateAlarms();
					}
				}
			}
		};
		AlarmService.Changed += OnAlarmsChanged;
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			AlarmService.Changed -= OnAlarmsChanged;
		};
		SyncUi();
		FillAlarms();
		return tabPage;
		void Changed(int select = -1)
		{
			S.Save();
			FillAlarms();
			AlarmService.NotifyChanged();
			if (select >= 0 && select < _aList.Items.Count)
			{
				_aList.Items[select].Selected = true;
				_aList.Items[select].EnsureVisible();
			}
		}
		AlarmItem FromUi()
		{
			AlarmItem alarmItem = new AlarmItem
			{
				Hour = _aTime.Value.Hour,
				Minute = _aTime.Value.Minute,
				Label = ((_aLabel.Text.Trim().Length == 0) ? "闹钟" : _aLabel.Text.Trim()),
				Detail = _aDetail.Text.Trim(),
				Voice = _aVoice.Checked,
				Weather = _aWx.Checked,
				Sound = Math.Max(0, _aSound.SelectedIndex),
				SoundFile = _aFilePath
			};
			switch (_aRepeat.SelectedIndex)
			{
			case 1:
				alarmItem.Days = 127;
				break;
			case 2:
				alarmItem.Workday = true;
				break;
			case 3:
				alarmItem.Holiday = true;
				break;
			case 4:
				alarmItem.Days = 31;
				break;
			case 5:
				alarmItem.Days = 96;
				break;
			case 6:
			{
				for (int i = 0; i < 7; i++)
				{
					if (_aDays[i].Checked)
					{
						alarmItem.Days |= 1 << i;
					}
				}
				break;
			}
			}
			if (alarmItem.Sound == 3 && !File.Exists(alarmItem.SoundFile))
			{
				alarmItem.Sound = 0;
			}
			return alarmItem;
		}
		void Row(string label, Control c)
		{
			edit.Controls.Add(new Label
			{
				Text = label,
				AutoSize = true,
				Margin = new Padding(3, 8, 3, 3)
			});
			edit.Controls.Add(c);
		}
		int Sel()
		{
			if (_aList.SelectedIndices.Count <= 0)
			{
				return -1;
			}
			return _aList.SelectedIndices[0];
		}
		void SyncUi()
		{
			bool visible = _aRepeat.SelectedIndex == RepeatNames.Length - 1;
			CheckBox[] aDays = _aDays;
			for (int i = 0; i < aDays.Length; i++)
			{
				aDays[i].Visible = visible;
			}
			pick.Visible = _aSound.SelectedIndex == 3;
			_aFile.Visible = _aSound.SelectedIndex == 3;
			_aFile.Text = ((_aFilePath.Length > 0) ? Path.GetFileName(_aFilePath) : "未选择");
		}
		void ToUi(AlarmItem a)
		{
			_aTime.Value = DateTime.Today.AddHours(a.Hour).AddMinutes(a.Minute);
			_aLabel.Text = a.Label;
			_aDetail.Text = a.Detail;
			_aVoice.Checked = a.Voice;
			_aWx.Checked = a.Weather;
			_aFilePath = a.SoundFile ?? "";
			_aSound.SelectedIndex = Math.Clamp(a.Sound, 0, 3);
			int selectedIndex;
			if (a.Workday)
			{
				selectedIndex = 2;
			}
			else
			{
				selectedIndex = (a.Holiday ? 3 : ((a.Days != 0) ? ((a.Days == 127) ? 1 : ((a.Days == 31) ? 4 : ((a.Days == 96) ? 5 : 6))) : 0));
			}
			_aRepeat.SelectedIndex = selectedIndex;
			for (int i = 0; i < 7; i++)
			{
				_aDays[i].Checked = (a.Days & (1 << i)) != 0;
			}
			SyncUi();
		}
	}

	private void OnAlarmsChanged()
	{
		try
		{
			if (IsHandleCreated && !IsDisposed)
			{
				BeginInvoke(FillAlarms);
			}
		}
		catch
		{
		}
	}

	private static string SoundName(AlarmItem a)
	{
		return a.Sound switch
		{
			1 => "轻柔", 
			2 => "只播语音", 
			3 => File.Exists(a.SoundFile) ? Path.GetFileNameWithoutExtension(a.SoundFile) : "清脆", 
			_ => "清脆", 
		};
	}

	private void FillAlarms()
	{
		if (_aList == null)
		{
			return;
		}
		int num = ((_aList.SelectedIndices.Count > 0) ? _aList.SelectedIndices[0] : (-1));
		_aFilling = true;
		_aList.BeginUpdate();
		_aList.Items.Clear();
		DateTime now = DateTime.Now;
		foreach (AlarmItem alarm in S.Alarms)
		{
			ListViewItem listViewItem = new ListViewItem(new string[6]
			{
				alarm.TimeText,
				alarm.RepeatText,
				alarm.Label,
				alarm.Detail,
				SoundName(alarm) + (alarm.Voice ? " + 语音" : ""),
				alarm.NextText(now)
			})
			{
				Checked = alarm.Enabled,
				Tag = alarm
			};
			if (!alarm.Enabled)
			{
				listViewItem.ForeColor = Color.Gray;
			}
			_aList.Items.Add(listViewItem);
		}
		_aList.EndUpdate();
		if (num >= 0 && num < _aList.Items.Count)
		{
			_aList.Items[num].Selected = true;
		}
		_aFilling = false;
		UpdateAlarms();
	}

	private void UpdateAlarms()
	{
		if (_aList == null)
		{
			return;
		}
		DateTime now = DateTime.Now;
		for (int i = 0; i < _aList.Items.Count && i < S.Alarms.Count; i++)
		{
			string text = S.Alarms[i].NextText(now);
			if (_aList.Items[i].SubItems[5].Text != text)
			{
				_aList.Items[i].SubItems[5].Text = text;
			}
		}
		if (!S.AlarmEnabled)
		{
			_aNext.Text = "闹钟已全部关闭";
			return;
		}
		(AlarmItem, DateTime?) tuple = (from a in S.Alarms
			where a.Enabled
			select (a: a, at: (a.SnoozeUntil > now) ? a.SnoozeUntil : a.Next(now)) into x
			where x.at.HasValue
			orderby x.at
			select x).FirstOrDefault();
		_aNext.Text = ((tuple.Item1 == null) ? "没有待响的闹钟" : ("下一个：" + tuple.Item1.NextText(now) + "  " + tuple.Item1.Label));
	}

	private TabPage BuildNotes()
	{
		TabPage tabPage = new TabPage("记事本");
		SplitContainer split = new SplitContainer
		{
			Dock = DockStyle.Fill,
			FixedPanel = FixedPanel.Panel1,
			SplitterWidth = 5
		};
		tabPage.Controls.Add(split);
		tabPage.Layout += (object? _, LayoutEventArgs _) =>
		{
			try
			{
				if (split.Width > 400 && split.SplitterDistance != 240)
				{
					split.SplitterDistance = 240;
				}
			}
			catch
			{
			}
		};
		_nSearch = new TextBox
		{
			Dock = DockStyle.Top,
			PlaceholderText = "搜索笔记（Ctrl+F）"
		};
		_nList = new ListBox
		{
			Dock = DockStyle.Fill,
			IntegralHeight = false,
			DrawMode = DrawMode.OwnerDrawFixed,
			ItemHeight = 44
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			WrapContents = false,
			Padding = new Padding(0, 4, 0, 0)
		};
		Button button = B("新建");
		Button del = B("删除");
		Button button2 = B("置顶");
		flowLayoutPanel.Controls.AddRange(new Control[3] { button, del, button2 });
		split.Panel1.Controls.Add(_nList);
		split.Panel1.Controls.Add(flowLayoutPanel);
		split.Panel1.Controls.Add(_nSearch);
		_nTitle = new TextBox
		{
			Dock = DockStyle.Top,
			PlaceholderText = "标题（可不填，默认用第一行）",
			Font = new Font(UiFont.Name, 12f, FontStyle.Bold)
		};
		_nText = new TextBox
		{
			Dock = DockStyle.Fill,
			Multiline = true,
			ScrollBars = ScrollBars.Vertical,
			AcceptsTab = true,
			AcceptsReturn = true,
			WordWrap = true,
			Font = new Font(UiFont.Name, 11f)
		};
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			WrapContents = false,
			Padding = new Padding(0, 4, 0, 0)
		};
		Button button3 = B("插入时间");
		Button button4 = B("复制全文");
		Button button5 = B("导出 TXT…");
		_nStatus = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(10, 8, 0, 0)
		};
		flowLayoutPanel2.Controls.AddRange(new Control[4] { button3, button4, button5, _nStatus });
		split.Panel2.Controls.Add(_nText);
		split.Panel2.Controls.Add(flowLayoutPanel2);
		split.Panel2.Controls.Add(_nTitle);
		_nSaveTimer = new Timer
		{
			Interval = 800
		};
		_nSaveTimer.Tick += (object? _, EventArgs _) =>
		{
			_nSaveTimer.Stop();
			FlushNote();
		};
		_nList.DrawItem += (object? _, DrawItemEventArgs e) =>
		{
			if (e.Index < 0 || e.Index >= _nShown.Count)
			{
				return;
			}
			NoteItem noteItem = _nShown[e.Index];
			using SolidBrush brush = new SolidBrush(((e.State & DrawItemState.Selected) != 0) ? Color.FromArgb(220, 234, 252) : _nList.BackColor);
			e.Graphics.FillRectangle(brush, e.Bounds);
			using Font font = new Font(_nList.Font.FontFamily, 10f, FontStyle.Bold);
			using Font font2 = new Font(_nList.Font.FontFamily, 8.5f);
			Rectangle bounds = new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 4, e.Bounds.Width - 12, 20);
			Rectangle bounds2 = new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 24, e.Bounds.Width - 12, 18);
			TextRenderer.DrawText(e.Graphics, ((!noteItem.Pinned) ? "" : (Native.IsWin7OrOlder ? "[顶] " : "\ud83d\udccc ")) + noteItem.Display, font, bounds, Color.FromArgb(30, 30, 30), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			string text = (noteItem.Text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
			if (noteItem.Title.Trim().Length == 0 && text.Length > 0)
			{
				int num = text.IndexOf(' ');
				string text2;
				if (num <= 0)
				{
					text2 = "";
				}
				else
				{
					string text3 = text;
					int num2 = num + 1;
					text2 = text3.Substring(num2, text3.Length - num2).Trim();
				}
				text = text2;
			}
			string text4 = ((noteItem.Updated.Date == DateTime.Today) ? noteItem.Updated.ToString("HH:mm") : ((noteItem.Updated.Year == DateTime.Today.Year) ? noteItem.Updated.ToString("M月d日") : noteItem.Updated.ToString("yyyy/M/d")));
			TextRenderer.DrawText(e.Graphics, text4 + "  " + text, font2, bounds2, Color.Gray, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			using Pen pen = new Pen(Color.FromArgb(235, 235, 235));
			e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
		};
		_nList.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			if (!_nLoading)
			{
				NoteItem noteItem = ((_nList.SelectedIndex >= 0 && _nList.SelectedIndex < _nShown.Count) ? _nShown[_nList.SelectedIndex] : null);
				if (noteItem != _nCur)
				{
					FlushNote();
					LoadNote(noteItem);
				}
			}
		};
		_nSearch.TextChanged += (object? _, EventArgs _) =>
		{
			FlushNote();
			FillNotes(_nCur);
		};
		button.Click += (object? _, EventArgs _) =>
		{
			NewNote();
		};
		del.Click += (object? _, EventArgs _) =>
		{
			if (_nCur != null && ((_nCur.Text.Trim().Length == 0 && _nCur.Title.Trim().Length == 0) || MessageBox.Show(this, "删除笔记“" + _nCur.Display + "”？删除后无法恢复。", "任我行日历", MessageBoxButtons.OKCancel, MessageBoxIcon.Exclamation) == DialogResult.OK))
			{
				int selectedIndex = _nList.SelectedIndex;
				Tomb.Add(S, "note", _nCur.Id);
				NoteStore.All.Remove(_nCur);
				NoteStore.Save();
				_nCur = null;
				_nDirty = false;
				FillNotes(null);
				if (_nShown.Count > 0)
				{
					_nList.SelectedIndex = Math.Clamp(selectedIndex, 0, _nShown.Count - 1);
				}
				else
				{
					LoadNote(null);
				}
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (_nCur != null)
			{
				FlushNote();
				_nCur.Pinned = !_nCur.Pinned;
				NoteStore.Save();
				FillNotes(_nCur);
			}
		};
		_nTitle.TextChanged += (object? _, EventArgs _) =>
		{
			NoteEdited();
		};
		_nText.TextChanged += (object? _, EventArgs _) =>
		{
			NoteEdited();
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			EnsureNote();
			_nText.SelectedText = DateTime.Now.ToString("yyyy-MM-dd HH:mm ");
			_nText.Focus();
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			try
			{
				if (_nText.Text.Length > 0)
				{
					Clipboard.SetText(_nText.Text);
				}
				_nStatus.Text = "已复制到剪贴板";
			}
			catch
			{
			}
		};
		button5.Click += (object? _, EventArgs _) =>
		{
			if (_nCur == null)
			{
				return;
			}
			FlushNote();
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Filter = "文本文件|*.txt",
				FileName = MakeFileName(_nCur.Display) + ".txt"
			};
			if (saveFileDialog.ShowDialog(this) != DialogResult.OK)
			{
				return;
			}
			try
			{
				File.WriteAllText(saveFileDialog.FileName, ((_nCur.Title.Trim().Length > 0) ? (_nCur.Title.Trim() + "\r\n\r\n") : "") + _nCur.Text.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				_nStatus.Text = "已导出";
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "导出失败：" + ex.Message, "任我行日历");
			}
		};
		tabPage.KeyDown += NotesKeys;
		_nList.KeyDown += NotesKeys;
		_nText.KeyDown += NotesKeys;
		_nTitle.KeyDown += NotesKeys;
		_nSearch.KeyDown += NotesKeys;
		_nList.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Delete)
			{
				del.PerformClick();
				e.Handled = true;
			}
		};
		FillNotes(null);
		if (_nShown.Count > 0)
		{
			_nList.SelectedIndex = 0;
		}
		else
		{
			LoadNote(null);
		}
		return tabPage;
	}

	private static string MakeFileName(string s)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		foreach (char oldChar in invalidFileNameChars)
		{
			s = s.Replace(oldChar, '_');
		}
		s = s.Trim().TrimEnd('…');
		if (s.Length != 0)
		{
			if (s.Length <= 40)
			{
				return s;
			}
			return s.Substring(0, 40);
		}
		return "笔记";
	}

	private void NotesKeys(object sender, KeyEventArgs e)
	{
		if (e.Control && e.KeyCode == Keys.N)
		{
			NewNote();
			e.SuppressKeyPress = true;
		}
		else if (e.Control && e.KeyCode == Keys.F)
		{
			_nSearch.Focus();
			_nSearch.SelectAll();
			e.SuppressKeyPress = true;
		}
		else if (e.Control && e.KeyCode == Keys.S)
		{
			FlushNote();
			e.SuppressKeyPress = true;
		}
		else if (e.Control && e.KeyCode == Keys.A && sender is TextBox textBox)
		{
			textBox.SelectAll();
			e.SuppressKeyPress = true;
		}
	}

	private void NewNote()
	{
		FlushNote();
		_nSearch.Text = "";
		NoteItem noteItem = new NoteItem();
		NoteStore.All.Add(noteItem);
		NoteStore.Save();
		FillNotes(noteItem);
		LoadNote(noteItem);
		_nText.Focus();
	}

	private void EnsureNote()
	{
		if (_nCur == null)
		{
			NoteItem noteItem = new NoteItem();
			NoteStore.All.Add(noteItem);
			_nCur = noteItem;
		}
	}

	private void NoteEdited()
	{
		if (!_nLoading)
		{
			EnsureNote();
			_nDirty = true;
			_nStatus.Text = "正在输入…";
			_nSaveTimer.Stop();
			_nSaveTimer.Start();
		}
	}

	private void FlushNote()
	{
		if (_nCur == null || !_nDirty || _nText == null)
		{
			return;
		}
		_nSaveTimer?.Stop();
		_nCur.Title = _nTitle.Text;
		_nCur.Text = _nText.Text;
		_nCur.Updated = DateTime.Now;
		_nDirty = false;
		NoteStore.Save();
		if (!IsDisposed && _nStatus != null)
		{
			_nStatus.Text = $"已自动保存 {DateTime.Now:HH:mm:ss} · {_nCur.Text.Length} 字";
			int num = NoteStore.Sorted(_nSearch.Text.Trim()).ToList().IndexOf(_nCur);
			if (num < 0 || num != _nShown.IndexOf(_nCur))
			{
				FillNotes(_nCur);
			}
			else
			{
				_nList.Invalidate();
			}
		}
	}

	private void CloseNotes()
	{
		FlushNote();
		if (NoteStore.All.RemoveAll((NoteItem n) => n.Title.Trim().Length == 0 && (n.Text ?? "").Trim().Length == 0) > 0)
		{
			NoteStore.Save();
		}
	}

	private void FillNotes(NoteItem select)
	{
		_nLoading = true;
		try
		{
			_nShown = NoteStore.Sorted(_nSearch.Text.Trim()).ToList();
			if (select != null && !_nShown.Contains(select) && NoteStore.All.Contains(select))
			{
				_nShown.Insert(0, select);
			}
			_nList.BeginUpdate();
			_nList.Items.Clear();
			foreach (NoteItem item in _nShown)
			{
				_nList.Items.Add(item.Id);
			}
			_nList.EndUpdate();
			int num = ((select == null) ? (-1) : _nShown.IndexOf(select));
			if (num >= 0)
			{
				_nList.SelectedIndex = num;
			}
		}
		finally
		{
			_nLoading = false;
		}
	}

	private void LoadNote(NoteItem n)
	{
		_nLoading = true;
		try
		{
			_nCur = n;
			_nDirty = false;
			_nTitle.Text = n?.Title ?? "";
			_nText.Text = (n?.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
			_nText.SelectionStart = _nText.TextLength;
			Label nStatus = _nStatus;
			string text;
			if (n != null)
			{
				text = $"创建于 {n.Created:yyyy-MM-dd HH:mm} · 修改于 {n.Updated:yyyy-MM-dd HH:mm} · {n.Text.Length} 字";
			}
			else
			{
				text = ((NoteStore.All.Count == 0) ? "还没有笔记，直接在这里输入即可（自动保存）" : "");
			}
			nStatus.Text = text;
		}
		finally
		{
			_nLoading = false;
		}
	}

	private void SyncCdButtons()
	{
		if (_cdPause == null || _cdList == null)
		{
			return;
		}
		int num = ((_cdList.SelectedIndices.Count > 0) ? _cdList.SelectedIndices[0] : (-1));
		if (num < 0 || num >= S.Countdowns.Count)
		{
			Button cdPause = _cdPause;
			bool enabled = (_cdStop.Enabled = false);
			cdPause.Enabled = enabled;
			_cdPause.Text = "‖ 暂停";
			return;
		}
		CountdownItem countdownItem = S.Countdowns[num];
		_cdPause.Enabled = true;
		Button cdPause2 = _cdPause;
		string text;
		if (countdownItem.State != 0)
		{
			text = ((countdownItem.State == 1) ? "▶ 继续" : "▶ 开始");
		}
		else
		{
			text = "‖ 暂停";
		}
		cdPause2.Text = text;
		_cdStop.Enabled = countdownItem.State != 2;
	}

	private TabPage BuildCountdown()
	{
		TabPage p = new TabPage("倒计时");
		p.Padding = new Padding(6, 4, 6, 4);
		// ================= 计时器（上半区，按参考图重排为 5 行紧凑结构；不使用 AutoSize 防止祖先缩小后裁切） =================
		GroupBox timerBox = new GroupBox
		{
			Text = "计时器（关掉窗口也会继续计时，到点弹窗 + 提示音 + 语音提醒）",
			Dock = DockStyle.Top,
			Height = 238
		};
		_tBig = new Label
		{
			Text = "05:00",
			AutoSize = false,
			Size = new Size(150, 66),
			TextAlign = ContentAlignment.MiddleLeft,
			Font = new Font(UiFont.Name, 30f, FontStyle.Bold),
			Location = new Point(10, 18)
		};
		// 计时器状态行（「未开始 / 将在 15:40:34 结束 · 名称…」）：
		// 固定 320 宽（初始列宽内）自动换行，按实际文字重算高度；名称再长也只在本列内换行，绝不挤压右侧设置区。
		_cdTip = new ToolTip { ShowAlways = true, InitialDelay = 250, ReshowDelay = 100, AutoPopDelay = 8000 };
		_tInfo = new Label
		{
			AutoSize = false,
			ForeColor = Color.DimGray,
			Location = new Point(14, 88),
			Size = new Size(246, 20)
		};
		Panel left = new Panel
		{
			Location = new Point(8, 18),
			Size = new Size(352, 214)
		};
		left.Controls.AddRange(new Control[2] { _tBig, _tInfo });
		Panel right = new Panel
		{
			Location = new Point(362, 20),
			Size = new Size(416, 214)
		};
		FlowLayoutPanel row1 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0, 0, 0, 0),
			Location = new Point(0, 0)
		};
		_tH = new NumericUpDown { Minimum = 0m, Maximum = 99m, Width = 58 };
		_tM = new NumericUpDown { Minimum = 0m, Maximum = 59m, Width = 58, Value = 5m };
		_tS = new NumericUpDown { Minimum = 0m, Maximum = 59m, Width = 58 };
		_tLabel = new TextBox { Width = 200, PlaceholderText = "名称，如：煮面" };
		row1.Controls.AddRange(new Control[7]
		{
			_tH,
			L("时"),
			_tM,
			L("分"),
			_tS,
			L("秒"),
			_tLabel
		});
		FlowLayoutPanel row2 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Location = new Point(0, 34)
		};
		_tStart = B("▶ 开始");
		_tPause = B("‖ 暂停");
		_tStop = B("■ 停止");
		_tReset = B("↺ 复位");
		_tPlus = B("+1 分钟");
		foreach (Button b in new Button[] { _tStart, _tPause, _tStop, _tReset, _tPlus }) { b.AutoSize = false; b.Size = new Size(78, 30); }
		row2.Controls.AddRange(new Control[5] { _tStart, _tPause, _tStop, _tReset, _tPlus });
		FlowLayoutPanel rowA = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Location = new Point(0, 70)
		};
		int num = Math.Clamp(S.TimerAdjSec, 1, 359999);
		NumericUpDown aH = new NumericUpDown { Minimum = 0m, Maximum = 99m, Width = 50, Value = num / 3600 };
		NumericUpDown aM = new NumericUpDown { Minimum = 0m, Maximum = 59m, Width = 50, Value = num / 60 % 60 };
		NumericUpDown aS = new NumericUpDown { Minimum = 0m, Maximum = 59m, Width = 50, Value = num % 60 };
		Button button = B("＋ 加时");
		Button button2 = B("－ 减时");
		button.AutoSize = false; button.Size = new Size(70, 26);
		button2.AutoSize = false; button2.Size = new Size(70, 26);
		rowA.Controls.AddRange(new Control[9]
		{
			L("增减："),
			aH,
			L("时"),
			aM,
			L("分"),
			aS,
			L("秒"),
			button,
			button2
		});
		NumericUpDown[] array = new NumericUpDown[3] { aH, aM, aS };
		for (int i = 0; i < array.Length; i++)
		{
			array[i].ValueChanged += (object? _, EventArgs _) =>
			{
				int num4 = (int)AdjSpan().TotalSeconds;
				if (num4 > 0)
				{
					S.TimerAdjSec = num4;
					S.Save();
				}
			};
		}
		button.Click += (object? _, EventArgs _) => { Adjust(1); };
		button2.Click += (object? _, EventArgs _) => { Adjust(-1); };
		// 快捷按钮：参考图按「1分/3分/5分/10分/15分/番茄钟25分」+「30分/1小时」排布；
		// 按钮宽度按文字实际测量，容器宽度随页宽变化，自适应换行（不裁切、不压缩）。
		Label quickLbl = L("快捷：");
		Panel rowQ = new Panel { Size = new Size(404, 56) };
		rowQ.Controls.Add(quickLbl);
		(string, int)[] array2 = new (string, int)[8]
		{
			("1分", 1),
			("3分", 3),
			("5分", 5),
			("10分", 10),
			("15分", 15),
			("番茄钟25分", 25),
			("30分", 30),
			("1小时", 60)
		};
		for (int i = 0; i < array2.Length; i++)
		{
			(string, int) tuple = array2[i];
			string item = tuple.Item1;
			int min = tuple.Item2;
			Button button3 = B(item);
			button3.AutoSize = false;
			int tw = TextRenderer.MeasureText(item, button3.Font).Width;
			button3.Size = new Size(Math.Max(60, tw + 22), 26);
			button3.Margin = new Padding(3, 2, 3, 2);
			button3.Click += (object? _, EventArgs _) =>
			{
				_tH.Value = min / 60;
				_tM.Value = min % 60;
				_tS.Value = 0m;
				if (min == 25 && _tLabel.Text.Trim().Length == 0)
				{
					_tLabel.Text = "番茄钟";
				}
				StartTimer();
			};
			rowQ.Controls.Add(button3);
		}
		FlowLayoutPanel row4 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Location = new Point(0, 170)
		};
		CheckBox snd = new CheckBox
		{
			Text = "到点提示音",
			AutoSize = true,
			Checked = S.CdSound,
			Margin = new Padding(3, 6, 6, 0)
		};
		ComboBox kind = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 140
		};
		kind.Items.AddRange(new object[3]
		{
			"清脆（马林巴）",
			"轻柔（风铃）",
			CustomName()
		});
		kind.SelectedIndex = ((S.CdSoundKind != 2 || File.Exists(S.CdSoundFile)) ? Math.Clamp(S.CdSoundKind, 0, 2) : 0);
		Button pick = B("选择声音…");
		Button test = B("试听");
		pick.AutoSize = false; pick.Size = new Size(88, 26);
		test.AutoSize = false; test.Size = new Size(48, 26);
		CheckBox tick = new CheckBox
		{
			Text = "最后",
			AutoSize = true,
			Checked = S.CdTick,
			Margin = new Padding(8, 6, 2, 0)
		};
		NumericUpDown tickN = new NumericUpDown
		{
			Minimum = 1m,
			Maximum = 60m,
			Width = 48,
			Value = Math.Clamp(S.CdTickSec, 1, 60)
		};
		tick.CheckedChanged += (object? _, EventArgs _) =>
		{
			S.CdTick = tick.Checked;
			S.Save();
			tickN.Enabled = tick.Checked;
		};
		tickN.ValueChanged += (object? _, EventArgs _) =>
		{
			S.CdTickSec = (int)tickN.Value;
			S.Save();
		};
		tickN.Enabled = tick.Checked;
		Label tickLbl = L("秒嘀声倒数");
		tickLbl.Margin = new Padding(3, 7, 0, 0);
		row4.Controls.AddRange(new Control[7] { snd, kind, pick, test, tick, tickN, tickLbl });
		// 「最后 N 秒嘀声倒数」是一个整体语义：tick + tickN + 标签 放进独立小容器（整组放不下时整体换到下一行）
		FlowLayoutPanel tickGrp = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(6, 2, 0, 0) };
		tickGrp.Tag = "atomic";
		row4.Controls.Remove(tick); row4.Controls.Remove(tickN); row4.Controls.Remove(tickLbl);
		tick.Margin = new Padding(0, 6, 2, 0);
		tickN.Margin = new Padding(0, 4, 0, 0);
		tickLbl.Margin = new Padding(3, 7, 0, 0);
		tickGrp.Controls.AddRange(new Control[3] { tick, tickN, tickLbl });
		// 「最后 N 秒嘀声倒数」独立一行（row4b），不挤在声音设置行里，避免被窗口右缘截断
		FlowLayoutPanel row4b = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
		row4b.Controls.Add(tickGrp);
		snd.CheckedChanged += (object? _, EventArgs _) =>
		{
			S.CdSound = snd.Checked;
			S.Save();
			SyncSnd();
		};
		kind.SelectionChangeCommitted += (object? _, EventArgs _) =>
		{
			if (kind.SelectedIndex == 2 && !File.Exists(S.CdSoundFile) && !PickFile())
			{
				kind.SelectedIndex = Math.Clamp((S.CdSoundKind != 2) ? S.CdSoundKind : 0, 0, 1);
			}
			else
			{
				S.CdSoundKind = kind.SelectedIndex;
				S.Save();
			}
		};
		pick.Click += (object? _, EventArgs _) => { PickFile(); };
		test.Click += (object? _, EventArgs _) => { AlarmService.PlayCountdownSound(S); };
		SyncSnd();
		Label tip = new Label
		{
			AutoSize = false,
			ForeColor = Color.DimGray,
			Location = new Point(0, 200),
			Size = new Size(404, 16),
			Text = "停止：不再计时，时间停在当前；复位：回到设定时长。在任务栏格式里加入 {倒计时} 可以直接在任务栏看到剩余时间。"
		};
		right.Controls.AddRange(new Control[7] { row1, row2, rowA, rowQ, row4, row4b, tip });
		timerBox.Controls.Add(left);
		timerBox.Controls.Add(right);
		_tStart.Click += (object? _, EventArgs _) =>
		{
			if (TimerService.Running && TimerService.Paused)
			{
				TimerService.Resume();
			}
			else
			{
				StartTimer();
			}
			UpdateCountdown();
		};
		_tPause.Click += (object? _, EventArgs _) =>
		{
			if (TimerService.Paused)
			{
				TimerService.Resume();
			}
			else
			{
				TimerService.Pause();
			}
			UpdateCountdown();
			CountdownChanged?.Invoke();
		};
		_tStop.Click += (object? _, EventArgs _) =>
		{
			TimerService.Stop();
			UpdateCountdown();
			CountdownChanged?.Invoke();
		};
		_tReset.Click += (object? _, EventArgs _) =>
		{
			TimerService.Reset();
			UpdateCountdown();
			CountdownChanged?.Invoke();
		};
		_tPlus.Click += (object? _, EventArgs _) =>
		{
			TimerService.AddMinutes(1);
			UpdateCountdown();
		};
		array = new NumericUpDown[3] { _tH, _tM, _tS };
		for (int i = 0; i < array.Length; i++)
		{
			array[i].ValueChanged += (object? _, EventArgs _) =>
			{
				if (!TimerService.Running && !TimerService.Stopped)
				{
					UpdateCountdown();
				}
			};
		}
		GroupBox listBox = new GroupBox
		{
			Text = "目标日倒计时 / 纪念日（已过的显示“已过 N 天”）",
			Dock = DockStyle.Fill,
			Padding = new Padding(6)
		};
		_cdList = MakeList(("名称", 130), ("目标日期", 170), ("剩余", 200), ("状态", 64), ("任务栏", 56), ("提醒", 50), ("备注", 120));
		ColMem.Attach(_cdList, "countdown", S);
		_cdList.Font = new Font(UiFont.Name, 10f);
		// 长名称/备注自动换行 + 鼠标悬停预览完整内容（红框区域）
		_cdList.OwnerDraw = true;
		_cdList.DrawColumnHeader += (object? _, DrawListViewColumnHeaderEventArgs e) => { e.DrawDefault = true; };
		_cdList.DrawItem += (object? _, DrawListViewItemEventArgs e) =>
		{
			Color bg = e.Item.Selected ? SystemColors.Highlight : (e.Item.BackColor.IsEmpty ? _cdList.BackColor : e.Item.BackColor);
			using SolidBrush br = new SolidBrush(bg);
			e.Graphics.FillRectangle(br, e.Bounds);
		};
		_cdList.DrawSubItem += (object? _, DrawListViewSubItemEventArgs e) =>
		{
			Color fg = e.Item.Selected ? SystemColors.HighlightText : (e.Item.ForeColor.IsEmpty ? _cdList.ForeColor : e.Item.ForeColor);
			Font f = e.SubItem.Font ?? e.Item.Font ?? _cdList.Font;
			// 显式逐行绘制：GDI+ 的 WordBreak 对无空格长数字串会显示省略号，手动断行后才能完整换行
			int cw = Math.Max(24, e.Bounds.Width - 8);
			string wrapped = TextWrap.Break(e.SubItem.Text ?? "", f, cw);
			string[] lines = wrapped.Split('\n');
			int lineH = TextWrap.LineHeight(f);
			int totalH = lines.Length * lineH;
			int y = e.Bounds.Top + Math.Max(0, (e.Bounds.Height - totalH) / 2);
			System.Drawing.Region oldClip = e.Graphics.Clip;
			e.Graphics.SetClip(e.Bounds);
			try
			{
				for (int i = 0; i < lines.Length; i++)
				{
					Rectangle r = new Rectangle(e.Bounds.X + 3, y + i * lineH, cw, lineH);
					TextRenderer.DrawText(e.Graphics, lines[i], f, r, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
			}
			finally { e.Graphics.Clip = oldClip; }
		};
		_cdList.MouseMove += (object? _, MouseEventArgs e) =>
		{
			ListViewHitTestInfo hit = _cdList.HitTest(e.Location);
			string txt = (hit.Item != null && hit.SubItem != null) ? (hit.SubItem.Text ?? "") : "";
			if (txt != _cdTipText)
			{
				_cdTipText = txt;
				_cdTip.SetToolTip(_cdList, txt);
			}
		};
		_cdList.MouseLeave += (object? _, EventArgs _) =>
		{
			if (_cdTipText.Length > 0)
			{
				_cdTipText = "";
				_cdTip.SetToolTip(_cdList, "");
			}
		};
		_cdList.ColumnWidthChanged += (object? _, ColumnWidthChangedEventArgs _) => FitCountdownRows();
		// 中段列表：不依赖 AutoSize，由 FitList 按剩余高度精确设定（避免祖先缩小后列表被压扁/裁切）
		listBox.AutoSize = false;
		TableLayoutPanel edit = new TableLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			ColumnCount = 2,
			Padding = new Padding(2, 6, 2, 2)
		};
		edit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64f));
		edit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		FlowLayoutPanel r1 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true
		};
		_cdName = new TextBox
		{
			Width = 180,
			PlaceholderText = "如：高考、春节、在一起"
		};
		_cdNote = new TextBox
		{
			Width = 200,
			PlaceholderText = "备注（选填）"
		};
		r1.Controls.AddRange(new Control[2] { _cdName, _cdNote });
		Row("名称", r1);
		FlowLayoutPanel r2 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true
		};
		_cdSolar = new RadioButton
		{
			Text = "公历",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(3, 6, 3, 0)
		};
		_cdLunar = new RadioButton
		{
			Text = "农历",
			AutoSize = true,
			Margin = new Padding(3, 6, 8, 0)
		};
		_cdDate = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd ddd",
			Width = 140,
			Value = DateTime.Today.AddDays(30.0),
			MinDate = new DateTime(1902, 1, 1),
			MaxDate = new DateTime(2099, 12, 31)
		};
		_cdLm = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 64,
			Visible = false
		};
		_cdLd = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 64,
			Visible = false
		};
		for (int num2 = 1; num2 <= 12; num2++)
		{
			_cdLm.Items.Add(Lunar.MonthNames[num2 - 1] + "月");
		}
		for (int num3 = 1; num3 <= 30; num3++)
		{
			_cdLd.Items.Add(CustomFest.DayName(num3));
		}
		_cdLm.SelectedIndex = 0;
		_cdLd.SelectedIndex = 0;
		_cdHasTime = new CheckBox
		{
			Text = "具体时间",
			AutoSize = true,
			Margin = new Padding(10, 6, 3, 0)
		};
		_cdTime = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "HH:mm",
			ShowUpDown = true,
			Width = 70,
			Enabled = false,
			Value = DateTime.Today.AddHours(9.0)
		};
		_cdLeap = new CheckBox
		{
			Text = "闰月",
			AutoSize = true,
			Margin = new Padding(3, 6, 3, 0)
		};
		new ToolTip().SetToolTip(_cdLeap, "闰月出生的生日：在 设置 → 生活助手 → 农历生日 里选每年过平月还是闰月");
		r2.Controls.AddRange(new Control[8] { _cdSolar, _cdLunar, _cdDate, _cdLm, _cdLd, _cdLeap, _cdHasTime, _cdTime });
		Row("日期", r2);
		FlowLayoutPanel r3 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true
		};
		_cdYearly = new CheckBox
		{
			Text = "每年重复（生日、纪念日、节日）",
			AutoSize = true,
			Margin = new Padding(3, 6, 8, 0)
		};
		_cdBar = new CheckBox
		{
			Text = "在任务栏 / 悬停卡片显示",
			AutoSize = true,
			Margin = new Padding(3, 6, 8, 0)
		};
		_cdRemind = new CheckBox
		{
			Text = "到时提醒",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(3, 6, 8, 0)
		};
		r3.Controls.AddRange(new Control[3] { _cdYearly, _cdBar, _cdRemind });
		Row("选项", r3);
		Label hint4 = null;
		Label hint5 = null;
		FlowLayoutPanel r4 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true
		};
		Button button4 = B("添加");
		Button button5 = B("保存修改");
		Button del = B("删除");
		Button button6 = B("清空");
		Control.ControlCollection controls = r4.Controls;
		Control[] array3 = new Control[5] { button4, button5, del, button6, null };
		array3[4] = (hint4 = new Label
		{
			Text = "只看日期的在“节日提醒时间”提醒，带时间的到点提醒。",
			AutoSize = false,
			ForeColor = Color.DimGray,
			Margin = new Padding(8, 8, 0, 0),
			Size = new Size(380, 18)
		});
		hint4.AutoEllipsis = false;
		controls.AddRange(array3);
		Row("", r4);
		FlowLayoutPanel r5 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = true
		};
		_cdPause = B("‖ 暂停");
		_cdStop = B("■ 停止");
		_cdPause.AutoSize = false; _cdPause.Size = new Size(84, 30);
		_cdStop.AutoSize = false; _cdStop.Size = new Size(84, 30);
		_cdPause.Margin = new Padding(3, 2, 6, 2);
		_cdStop.Margin = new Padding(3, 2, 6, 2);
		Button cdPause = _cdPause;
		bool enabled = (_cdStop.Enabled = false);
		cdPause.Enabled = enabled;
		Control.ControlCollection controls2 = r5.Controls;
		Control[] array4 = new Control[3] { _cdPause, _cdStop, null };
		array4[2] = (hint5 = new Label
		{
			Text = "暂停：剩余时间停住、不提醒，继续后接着倒数；停止：复位到原来的目标、不提醒不显示，点“开始”重新计时。",
			AutoSize = true,
			ForeColor = Color.DimGray,
			Margin = new Padding(8, 8, 0, 0)
		});
		// 控制行提示较长：放入独立行（放在「控制」按钮行下方），由 FlowWrap 自动换行显示完整
		controls2.AddRange(array4);
		Row("控制", r5);
		FlowLayoutPanel r6 = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
		r6.Controls.Add(hint5);
		Row("", r6);
		// listBox 内只有列表（Dock=Fill）；编辑区不再放进 listBox —— 页面三段：
		// 顶部 计时器(Top) / 中间 列表(Fill) / 底部 编辑区容器(Bottom)。先加 Fill 后加 Bottom/Top。
		listBox.Controls.Add(_cdList);
		Panel bottom = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 220
		};
		edit.Dock = DockStyle.Fill;
		edit.AutoSize = false;
		bottom.Controls.Add(edit);
		p.Controls.Add(listBox);   // 中间 Fill（先加，先铺满剩余）
		p.Controls.Add(bottom);    // 底部 Bottom
		p.Controls.Add(timerBox);  // 顶部 Top
		_cdList.Resize += (object? _, EventArgs _) =>
		{
			Fill(_cdList);
		};
		p.AutoScroll = true;
		p.BackColor = UiTheme.P.Bg;
		// 三段按固定顺序手工摆放，禁用停靠布局（AutoScroll 与 Dock 混用时，WinForms 会把 Bottom 控件摆到视口之外）
		listBox.Dock = DockStyle.None;
		bottom.Dock = DockStyle.None;
		timerBox.Dock = DockStyle.None;
		timerBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		listBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		bottom.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		// 倒计时页布局：全部按控件实际测量尺寸动态计算（不依赖 AutoSize/Parent 的递归缩小，避免内容被裁切）
		//  · 右栏各行按字体实测宽度排布，超出右栏宽度自动换行；
		//  · 左栏（计时大字）固定宽 340，不被任何输入内容压缩；右栏占满剩余宽度；
		//  · 计时器区(Top)高度随内容，列表区(Fill)占满中间，编辑区(Bottom)贴底（窗口过矮时整体滚动）。
		bool fitOnLayout = false;
		void SafeFit()
		{
			if (fitOnLayout) return;
			fitOnLayout = true;
			try { Fit(); } finally { fitOnLayout = false; }
		}
		void Fit()
		{
			if (Minimized() || p.ClientSize.Width <= 0) return;
			int availW = Math.Max(320, p.ClientSize.Width - 12);
			// —— 计时器 GroupBox（Dock=Top）：宽 = 页宽，高按内容 ——
			timerBox.Width = availW;
			int leftW = 260;
			left.Location = new Point(8, 22);
			left.Size = new Size(leftW, 120);
			int rw = Math.Max(320, availW - leftW - 8 - 16);
			right.Location = new Point(8 + leftW + 6, 22);
			rw -= 2; // 留 2px 余量：避免最后一项（－ 减时/秒嘀声倒数）刚好卡在右缘被裁剪
			// 每行按 rw 流式换行（不再用 MaximumSize+AutoSize，避免高度算错导致内容被裁）
			right.SuspendLayout();
			FlowWrap(row1, rw);
			FlowWrap(row2, rw);
			FlowWrap(rowA, rw);
			LayoutQuick(rw);
			FlowWrap(row4, rw);
			FlowWrap(row4b, rw);
			int y = 0;
			void PlaceRow(Control c)
			{
				c.Location = new Point(0, y);
				y += Math.Max(c.Height, 24) + 2;
			}
			PlaceRow(row1);
			PlaceRow(row2);
			PlaceRow(rowA);
			rowQ.Location = new Point(0, y);
			y += rowQ.Height + 2;
			PlaceRow(row4);
			PlaceRow(row4b);
			right.ResumeLayout();
			tip.MaximumSize = new Size(rw, 0);
			tip.Width = rw;
			int tipH = Math.Max(16, TextRenderer.MeasureText(tip.Text, tip.Font, new Size(rw, 0), TextFormatFlags.WordBreak).Height);
			tip.Location = new Point(0, y);
			tip.Size = new Size(rw, tipH);
			y += tipH + 6;
			// 左栏：大字 + 状态行（状态行固定 326 宽自动换行，高度计入计时器区避免长名称溢出）
			_tBig.Location = new Point(4, 4);
			int infoW = Math.Max(120, leftW - 14);
			int infoH = Math.Max(18, TextWrap.LineCount(_tInfo.Text ?? "") * TextWrap.LineHeight(_tInfo.Font) + 2);
			_tInfo.Location = new Point(6, _tBig.Bottom + 8);
			_tInfo.Size = new Size(infoW, infoH);
			right.Size = new Size(rw, y);
			int needLeft = Math.Max(120, Math.Max(y, _tInfo.Bottom + 8));
			left.Height = needLeft;
			int timerH = 22 + needLeft + 12;
			if (timerBox.Height != timerH) timerBox.Height = timerH;
			// —— 编辑区（bottom 内 Dock=Fill）：每行按 en 流式换行（长提示自动换行到下一行，不被裁） ——
			int en = Math.Max(160, availW - 64 - 16);
			FlowWrap(r1, en);
			FlowWrap(r2, en);
			FlowWrap(r3, en);
			FlowWrap(r4, en);
			FlowWrap(r5, en);
			if (hint4 != null) { hint4.AutoSize = false; hint4.Size = new Size(en - 16, 18); hint4.AutoEllipsis = false; }
			if (hint5 != null) { hint5.AutoSize = false; hint5.Size = new Size(en - 16, 36); hint5.AutoEllipsis = false; }
			// —— bottom 高度 = 编辑区实际内容高度（edit 内各行已按 en 流式排布，AutoSize 可用）——
			edit.AutoSize = true;
			edit.PerformLayout();
			int editH = Math.Max(160, edit.PreferredSize.Height);
			// —— 三段手工摆放（坐标相对页签客户区，AutoScroll 会按滚动偏移自动平移）——
			int padTop = 4;
			timerBox.Location = new Point(0, padTop);
			timerBox.Size = new Size(availW, timerH);
			int listH = Math.Max(140, p.ClientSize.Height - timerH - editH - padTop - 8);
			listBox.Location = new Point(0, padTop + timerH + 4);
			listBox.Size = new Size(availW, listH);
			bottom.Location = new Point(0, padTop + timerH + 4 + listH + 4);
			bottom.Size = new Size(availW, editH);
			int total = padTop + timerH + 4 + listH + 4 + editH + 6;
			int needScroll = (total > p.ClientSize.Height) ? total : 0;
			Size sc = new Size(0, needScroll);
			if (p.AutoScrollMinSize != sc) p.AutoScrollMinSize = sc;
		}
		// 右栏各行流式排布：行内控件超出 rw 时换行（FlowLayoutPanel 在 AutoSize=false 时不会自动长高，
		// 导致「加时/减时」「秒嘀声倒数」等被裁到右栏之外或折到看不见的位置）。
		// 用绝对坐标逐个摆放，不依赖 FlowLayoutPanel 的自动布局（避免被子控件 Dock/Anchor 干扰）。
		void FlowWrap(FlowLayoutPanel fl, int rw)
		{
			fl.SuspendLayout();
			fl.AutoSize = false;
			fl.WrapContents = false;
			int x = 0, y = 0, lineH = 0;
			foreach (Control c in fl.Controls)
			{
				if (c == null) continue;
				int w, h;
				if (c is Button || c is NumericUpDown || c is ComboBox || c is TextBox || c is DateTimePicker)
				{
					w = c.Width; h = c.Height;
					// 单个控件比 rw 还宽（窗口很窄）→ 贴着 rw 收窄，避免溢出右栏
					if (w > rw) w = rw;
				}
				else if (c is FlowLayoutPanel fp)
				{
					fp.AutoSize = false;
					fp.WrapContents = false;
					// 先按子控件真实首选宽度横向摆好（AutoSize=true 一次量准），组宽 = 合计 + 间距
					int w2 = 0, h2 = 0;
					foreach (Control sub in fp.Controls)
					{
						if (sub is RadioButton || sub is CheckBox || sub is Label)
						{
							sub.AutoSize = true;
							Size ps = sub.PreferredSize;
							sub.AutoSize = false;
							sub.Size = ps;
						}
						w2 += sub.Width + 4; h2 = Math.Max(h2, sub.Height);
					}
					w2 = Math.Max(20, w2);
					if (w2 > rw) w2 = rw;
					fp.Size = new Size(w2 + 2, Math.Max(h2, 24));
					int sx = 1;
					foreach (Control sub in fp.Controls)
					{
						sub.Location = new Point(sx, Math.Max(0, (fp.Height - sub.Height) / 2));
						sx += sub.Width + 4;
					}
					w = fp.Width; h = fp.Height;
				}
				else if (c is RadioButton || c is CheckBox)
				{
					// 单选/复选：宽度按文字完整显示（不被截断），放不下则换行。
					// AutoSize=false 时 PreferredSize 不可靠 → 先临时打开 AutoSize 量一次再关掉。
					bool oldAs = c.AutoSize;
					c.AutoSize = true;
					Size ps = c.PreferredSize;
					c.AutoSize = oldAs;
					w = ps.Width + 4;
					h = Math.Max(ps.Height, 22);
					c.AutoSize = false;
					c.Size = new Size(w, h);
				}
				else
				{
					// 标签：先按实际文字宽度放（含左右 padding）；放不下则换行；长标签独占整行自动换行
					int need = TextRenderer.MeasureText(c.Text, c.Font, new Size(4000, 0), TextFormatFlags.NoPadding).Width + 3 * c.Padding.Horizontal + 10;
					if (x > 0 && need > rw - x)
					{
						x = 0; y += lineH + 3; lineH = 0;
					}
					if (need > rw)
					{
						w = rw;
						h = Math.Max(16, TextRenderer.MeasureText(c.Text, c.Font, new Size(rw, 0), TextFormatFlags.WordBreak).Height + 2);
					}
					else
					{
						w = need;
						h = Math.Max(16, TextRenderer.MeasureText(c.Text, c.Font).Height + 2);
					}
					c.AutoSize = false;
					c.Padding = Padding.Empty;
					c.Size = new Size(w, h);
				}
				// 原子组（如「最后 N 秒嘀声倒数」）：整组放不下时先整体换行再放，绝不拆散
				if (c.Tag as string == "atomic")
				{
					if (x > 0 && x + w + 6 > rw) { x = 0; y += lineH + 3; lineH = 0; }
					if (w > rw) { w = rw; }
				}
				if (x > 0 && x + w > rw)
				{
					x = 0; y += lineH + 3; lineH = 0;
				}
				c.Location = new Point(x, y);
				x += w + 6;
				lineH = Math.Max(lineH, h);
			}
			fl.Size = new Size(rw, Math.Max(y + lineH, 24));
			fl.ResumeLayout();
		}
		// 快捷按钮：按「每行不超过 rw」自动流式排布（按钮宽随文字）
		void LayoutQuick(int rw)
		{
			rowQ.Width = rw;
			int x = 0, y = 2, lineH = 0;
			foreach (Control c in rowQ.Controls)
			{
				int w = (c is Button) ? c.Width : c.PreferredSize.Width;
				int h = c is Button ? c.Height : c.PreferredSize.Height;
				if (x > 0 && x + w > rw) { x = 0; y += lineH + 2; lineH = 0; }
				c.Location = new Point(x + 3, y);
				x += w + 6;
				lineH = Math.Max(lineH, h);
			}
			int needH = y + lineH + 4;
			if (rowQ.Height != needH) rowQ.Height = needH;
		}
		timerBox.SizeChanged += (object? _, EventArgs _) => { SafeFit(); };
		edit.SizeChanged += (object? _, EventArgs _) => { SafeFit(); };
		p.Layout += (object? _, LayoutEventArgs e) =>
		{
			if (e.AffectedControl == p || e.AffectedControl == timerBox || e.AffectedControl == listBox)
			{
				SafeFit();
			}
		};
		p.Resize += (object? _, EventArgs _) => { SafeFit(); };
		p.HandleCreated += (object? _, EventArgs _) => { SafeFit(); };
		p.VisibleChanged += (object? _, EventArgs _) =>
		{
			if (p.Visible)
			{
				p.BeginInvoke(new Action(SafeFit));
			}
		};
		_cdLunar.CheckedChanged += (object? _, EventArgs _) =>
		{
			if (_cdLunar.Checked && Lunar.InRange(_cdDate.Value))
			{
				Lunar.LunarDate lunarDate = Lunar.Get(_cdDate.Value);
				_cdLm.SelectedIndex = lunarDate.Month - 1;
				_cdLd.SelectedIndex = lunarDate.Day - 1;
			}
			SyncLunar();
		};
		_cdYearly.CheckedChanged += (object? _, EventArgs _) =>
		{
			SyncLunar();
		};
		_cdHasTime.CheckedChanged += (object? _, EventArgs _) =>
		{
			_cdTime.Enabled = _cdHasTime.Checked;
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			CountdownItem countdownItem = FromUi();
			if (countdownItem != null)
			{
				S.Countdowns.Add(countdownItem);
				Changed(S.Countdowns.Count - 1);
			}
		};
		button5.Click += (object? _, EventArgs _) =>
		{
			int num4 = SelIndex();
			if (num4 < 0)
			{
				MessageBox.Show(this, "先在列表里选中要修改的倒计时", "任我行日历");
			}
			else
			{
				CountdownItem countdownItem = FromUi();
				if (countdownItem != null)
				{
					countdownItem.Id = S.Countdowns[num4].Id;
					countdownItem.State = S.Countdowns[num4].State;
					countdownItem.PausedAt = S.Countdowns[num4].PausedAt;
					if (countdownItem.Next(DateTime.Now) == S.Countdowns[num4].Next(DateTime.Now))
					{
						countdownItem.LastFired = S.Countdowns[num4].LastFired;
					}
					S.Countdowns[num4] = countdownItem;
					Changed(num4);
				}
			}
		};
		del.Click += (object? _, EventArgs _) =>
		{
			int num4 = SelIndex();
			if (num4 >= 0 && MessageBox.Show(this, "删除“" + S.Countdowns[num4].Name + "”？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				Tomb.Add(S, "countdown", S.Countdowns[num4].Id);
				S.Countdowns.RemoveAt(num4);
				Changed();
			}
		};
		button6.Click += (object? _, EventArgs _) =>
		{
			_cdName.Text = "";
			_cdNote.Text = "";
			_cdHasTime.Checked = false;
			_cdYearly.Checked = false;
			_cdBar.Checked = false;
			_cdRemind.Checked = true;
			_cdLeap.Checked = false;
			_cdSolar.Checked = true;
			_cdDate.Value = DateTime.Today.AddDays(30.0);
			_cdList.SelectedItems.Clear();
		};
		_cdList.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Delete)
			{
				del.PerformClick();
			}
		};
		_cdPause.Click += (object? _, EventArgs _) =>
		{
			PauseToggle();
		};
		_cdStop.Click += (object? _, EventArgs _) =>
		{
			StopIt();
		};
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
		ToolStripItem miPause = contextMenuStrip.Items.Add("暂停", null, (object? _, EventArgs _) =>
		{
			PauseToggle();
		});
		ToolStripItem miStop = contextMenuStrip.Items.Add("停止（复位）", null, (object? _, EventArgs _) =>
		{
			StopIt();
		});
		contextMenuStrip.Opening += (object? _, CancelEventArgs e) =>
		{
			int num4 = SelIndex();
			if (num4 < 0 || num4 >= S.Countdowns.Count)
			{
				e.Cancel = true;
			}
			else
			{
				CountdownItem countdownItem = S.Countdowns[num4];
				miPause.Text = ((countdownItem.State == 0) ? "‖ 暂停" : ((countdownItem.State == 1) ? "▶ 继续" : "▶ 开始"));
				miStop.Enabled = countdownItem.State != 2;
			}
		};
		_cdList.ContextMenuStrip = contextMenuStrip;
		_cdList.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			int num4 = SelIndex();
			if (num4 >= 0 && num4 < S.Countdowns.Count)
			{
				CountdownItem countdownItem = S.Countdowns[num4];
				_cdName.Text = countdownItem.Name;
				_cdNote.Text = countdownItem.Note;
				_cdHasTime.Checked = countdownItem.HasTime;
				_cdYearly.Checked = countdownItem.Yearly;
				_cdBar.Checked = countdownItem.OnTaskbar;
				_cdRemind.Checked = countdownItem.Remind;
				(countdownItem.Lunar ? _cdLunar : _cdSolar).Checked = true;
				try
				{
					_cdDate.Value = ((countdownItem.Target.Date < _cdDate.MinDate) ? _cdDate.MinDate : ((countdownItem.Target.Date > _cdDate.MaxDate) ? _cdDate.MaxDate : countdownItem.Target.Date));
				}
				catch
				{
				}
				if (countdownItem.HasTime)
				{
					_cdTime.Value = DateTime.Today + countdownItem.Target.TimeOfDay;
				}
				if (countdownItem.Lunar && countdownItem.LunarMonth > 0)
				{
					_cdLm.SelectedIndex = countdownItem.LunarMonth - 1;
					_cdLd.SelectedIndex = Math.Clamp(countdownItem.LunarDay, 1, 30) - 1;
				}
				_cdLeap.Checked = countdownItem.LunarLeap;
				SyncLunar();
			}
		};
		_cdList.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			SyncCdButtons();
		};
		FillCountdowns();
		UpdateCountdown();
		return p;
		TimeSpan AdjSpan()
		{
			return new TimeSpan((int)aH.Value, (int)aM.Value, (int)aS.Value);
		}
		void Adjust(int sign)
		{
			TimeSpan timeSpan = AdjSpan();
			if (!(timeSpan <= TimeSpan.Zero))
			{
				if (sign < 0)
				{
					timeSpan = -timeSpan;
				}
				if (TimerService.Running || TimerService.Stopped)
				{
					TimerService.Adjust(timeSpan);
				}
				else
				{
					TimeSpan timeSpan2 = new TimeSpan((int)_tH.Value, (int)_tM.Value, (int)_tS.Value) + timeSpan;
					if (timeSpan2 < TimeSpan.Zero)
					{
						timeSpan2 = TimeSpan.Zero;
					}
					if (timeSpan2.TotalHours >= 100.0)
					{
						timeSpan2 = new TimeSpan(99, 59, 59);
					}
					_tH.Value = (int)timeSpan2.TotalHours;
					_tM.Value = timeSpan2.Minutes;
					_tS.Value = timeSpan2.Seconds;
				}
				UpdateCountdown();
				CountdownChanged?.Invoke();
			}
		}
		void Changed(int select = -1)
		{
			S.Save();
			FillCountdowns();
			CountdownChanged?.Invoke();
			if (select >= 0 && select < _cdList.Items.Count)
			{
				_cdList.Items[select].Selected = true;
			}
		}
		string CustomName()
		{
			if (!File.Exists(S.CdSoundFile))
			{
				return "自定义声音…";
			}
			return "自定义：" + Path.GetFileName(S.CdSoundFile);
		}
		CountdownItem FromUi()
		{
			string text = _cdName.Text.Trim();
			if (text.Length == 0)
			{
				MessageBox.Show(this, "请填写名称", "任我行日历");
				return null;
			}
			CountdownItem countdownItem = new CountdownItem
			{
				Name = text,
				Note = _cdNote.Text.Trim(),
				HasTime = _cdHasTime.Checked,
				Yearly = _cdYearly.Checked,
				OnTaskbar = _cdBar.Checked,
				Remind = _cdRemind.Checked,
				Lunar = _cdLunar.Checked,
				LunarMonth = _cdLm.SelectedIndex + 1,
				LunarDay = _cdLd.SelectedIndex + 1,
				LunarLeap = (_cdLunar.Checked && _cdLeap.Checked)
			};
			TimeSpan timeSpan = (countdownItem.HasTime ? new TimeSpan(_cdTime.Value.Hour, _cdTime.Value.Minute, 0) : TimeSpan.Zero);
			countdownItem.Target = _cdDate.Value.Date + timeSpan;
			if (countdownItem.Lunar)
			{
				CountdownItem countdownItem2 = new CountdownItem
				{
					Lunar = true,
					Yearly = true,
					LunarMonth = countdownItem.LunarMonth,
					LunarDay = countdownItem.LunarDay,
					LunarLeap = countdownItem.LunarLeap,
					HasTime = countdownItem.HasTime,
					Target = DateTime.Today + timeSpan
				};
				countdownItem.Target = countdownItem2.Next(DateTime.Now).Date + timeSpan;
			}
			if (!countdownItem.Lunar)
			{
				countdownItem.LunarMonth = 0;
				countdownItem.LunarDay = 0;
			}
			return countdownItem;
		}
		bool Minimized()
		{
			Form form = FindForm();
			if ((form == null || form.WindowState != FormWindowState.Minimized) && p.ClientSize.Width >= 50)
			{
				return p.ClientSize.Height < 50;
			}
			return true;
		}
		void PauseToggle()
		{
			int num4 = SelIndex();
			if (num4 >= 0 && num4 < S.Countdowns.Count)
			{
				CountdownItem countdownItem = S.Countdowns[num4];
				DateTime now = DateTime.Now;
				if (countdownItem.State == 0)
				{
					countdownItem.Pause(now);
				}
				else
				{
					countdownItem.Resume(now);
				}
				Changed(num4);
				SyncCdButtons();
			}
		}
		bool PickFile()
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "选择提示音",
				Filter = "声音文件 (*.mp3;*.wav)|*.mp3;*.wav|所有文件|*.*"
			};
			if (openFileDialog.ShowDialog(this) != DialogResult.OK)
			{
				return false;
			}
			S.CdSoundFile = openFileDialog.FileName;
			S.CdSoundKind = 2;
			S.Save();
			kind.Items[2] = CustomName();
			kind.SelectedIndex = 2;
			return true;
		}
		void Row(string label, Control c)
		{
			edit.Controls.Add(new Label
			{
				Text = label,
				AutoSize = true,
				Margin = new Padding(3, 8, 3, 3)
			});
			edit.Controls.Add(c);
		}
		int SelIndex()
		{
			if (_cdList.SelectedIndices.Count <= 0)
			{
				return -1;
			}
			return _cdList.SelectedIndices[0];
		}
		void StopIt()
		{
			int num4 = SelIndex();
			if (num4 >= 0 && num4 < S.Countdowns.Count)
			{
				S.Countdowns[num4].StopReset();
				Changed(num4);
				SyncCdButtons();
			}
		}
		void SyncLunar()
		{
			bool flag2 = _cdLunar.Checked;
			_cdDate.Visible = !flag2;
			ComboBox cdLm = _cdLm;
			bool visible = (_cdLd.Visible = flag2);
			cdLm.Visible = visible;
			_cdLeap.Visible = flag2 && (Weather.Cfg?.LunarRuleOn ?? false);
		}
		void SyncSnd()
		{
			ComboBox comboBox = kind;
			Button button7 = pick;
			bool flag2 = (test.Enabled = snd.Checked);
			bool enabled2 = (button7.Enabled = flag2);
			comboBox.Enabled = enabled2;
		}
	}

	private void StartTimer()
	{
		TimeSpan timeSpan = new TimeSpan((int)_tH.Value, (int)_tM.Value, (int)_tS.Value);
		if (timeSpan <= TimeSpan.Zero)
		{
			MessageBox.Show(this, "请设置时长", "任我行日历");
			return;
		}
		TimerService.Start(timeSpan, _tLabel.Text.Trim());
		UpdateCountdown();
		CountdownChanged?.Invoke();
	}

	private void FillCountdowns()
	{
		if (_cdList == null)
		{
			return;
		}
		DateTime now = DateTime.Now;
		_cdList.BeginUpdate();
		_cdList.Items.Clear();
		foreach (CountdownItem countdown in S.Countdowns)
		{
			DateTime dateTime = countdown.Next(now);
			string text = countdown.DateText + ((countdown.Yearly || countdown.Lunar) ? $" → {dateTime:yyyy-MM-dd}" : "") + " " + Lunar.WeekNames[(int)dateTime.DayOfWeek];
			ListViewItem listViewItem = new ListViewItem(new string[7]
			{
				countdown.Name,
				text,
				countdown.Remaining(now),
				countdown.StateText,
				countdown.OnTaskbar ? "✓" : "",
				countdown.Remind ? "✓" : "",
				countdown.Note
			});
			if (countdown.Stopped)
			{
				listViewItem.ForeColor = Color.Gray;
			}
			else if (countdown.Paused)
			{
				listViewItem.ForeColor = Color.DarkOrange;
			}
			else if (countdown.HasTime ? (dateTime < now) : (dateTime.Date < now.Date))
			{
				listViewItem.ForeColor = Color.Gray;
			}
			else if (dateTime.Date == now.Date)
			{
				listViewItem.ForeColor = Color.FromArgb(200, 60, 40);
			}
			_cdList.Items.Add(listViewItem);
		}
		_cdList.EndUpdate();
		Fill(_cdList);
		FitCountdownRows();
	}

	/// <summary>按列宽实测换行行数，用透明行图标撑高列表行，使长名称/备注完整换行显示。</summary>
	private void FitCountdownRows()
	{
		if (_cdList == null || _cdList.IsDisposed)
		{
			return;
		}
		Font f = _cdList.Font;
		int lineH = TextWrap.LineHeight(f);
		int maxH = lineH + 4;
		int capH = lineH * 6 + 4; // 最多 6 行，避免超长文本把列表撑爆；完整内容由悬停预览提供
		foreach (ListViewItem it in _cdList.Items)
		{
			foreach (ColumnHeader col in _cdList.Columns)
			{
				int idx = col.Index;
				if (idx >= it.SubItems.Count) continue;
				string txt = it.SubItems[idx].Text ?? "";
				if (txt.Length == 0) continue;
				int w = Math.Max(24, col.Width - 8);
				int h = TextWrap.LineCount(TextWrap.Break(txt, f, w)) * lineH + 4;
				if (h > maxH) maxH = h;
			}
		}
		if (maxH > capH) maxH = capH;
		if (_cdRowImg != null && _cdRowImg.ImageSize.Height == maxH)
		{
			return;
		}
		_cdRowImg?.Dispose();
		_cdRowImg = new ImageList { ImageSize = new Size(2, maxH) };
		Bitmap bmp = new Bitmap(2, maxH, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
		using (Graphics bg = Graphics.FromImage(bmp)) bg.Clear(Color.Transparent);
		_cdRowImg.Images.Add(bmp);
		IntPtr imgHandle = _cdRowImg.Handle; // 先创建图像列表句柄，再释放临时位图
		bmp.Dispose();
		_cdList.SmallImageList = _cdRowImg;
		_cdList.Invalidate();
	}

	private void UpdateCountdown()
	{
		if (_tBig == null)
		{
			return;
		}
		TimeSpan t = ((TimerService.Running || TimerService.Stopped) ? TimerService.Remaining : new TimeSpan((int)_tH.Value, (int)_tM.Value, (int)_tS.Value));
		_tBig.Text = TimerService.Format(t);
		Label tBig = _tBig;
		UiPalette tp = UiTheme.P;
		Color foreColor;
		if (TimerService.Running)
		{
			foreColor = (TimerService.Paused ? tp.Orange : tp.Accent);
		}
		else
		{
			foreColor = (TimerService.Stopped ? tp.Label3 : tp.Label);
		}
		tBig.ForeColor = foreColor;
		Label tInfo = _tInfo;
		string text;
		if (TimerService.Running)
		{
			text = (TimerService.Paused ? "已暂停" : $"将在 {TimerService.EndAt:HH:mm:ss} 结束") + ((TimerService.Label.Length > 0) ? (" · " + TimerService.Label) : "");
		}
		else
		{
			text = (TimerService.Stopped ? "已停止（点“复位”回到设定时长）" : "未开始");
		}
		// 按状态行实际宽度手动断行：支持无空格长数字串，不越出左栏；悬停仍预览完整原文
		try
		{
			string wrapped = TextWrap.Break(text, tInfo.Font, Math.Max(120, tInfo.Width - 4));
			tInfo.Text = wrapped;
			int needH = TextWrap.LineCount(wrapped) * TextWrap.LineHeight(tInfo.Font) + 2;
			if (needH < 18) needH = 18;
			if (tInfo.Height != needH) tInfo.Height = needH;
		}
		catch
		{
			tInfo.Text = text;
		}
		if (_cdTip != null && _cdTip.GetToolTip(tInfo) != text)
		{
			_cdTip.SetToolTip(tInfo, text);
		}
		if (_cdTip != null && _tLabel != null)
		{
			string labelText = _tLabel.Text ?? "";
			if (_cdTip.GetToolTip(_tLabel) != labelText) _cdTip.SetToolTip(_tLabel, labelText);
		}
		Button tPause = _tPause;
		Button tStop = _tStop;
		bool flag = (_tPlus.Enabled = TimerService.Running);
		bool enabled = (tStop.Enabled = flag);
		tPause.Enabled = enabled;
		if (_tReset != null)
		{
			_tReset.Enabled = TimerService.Running || TimerService.Stopped;
		}
		_tPause.Text = (TimerService.Paused ? "▶ 继续" : "‖ 暂停");
		Button tStart = _tStart;
		string text2;
		if (TimerService.Running && !TimerService.Paused)
		{
			text2 = "↻ 重新开始";
		}
		else
		{
			text2 = (TimerService.Paused ? "▶ 继续" : "▶ 开始");
		}
		tStart.Text = text2;
		if (_cdList == null || _cdList.Items.Count != S.Countdowns.Count)
		{
			return;
		}
		DateTime now = DateTime.Now;
		for (int i = 0; i < S.Countdowns.Count; i++)
		{
			string text3 = S.Countdowns[i].Remaining(now);
			if (_cdList.Items[i].SubItems[2].Text != text3)
			{
				_cdList.Items[i].SubItems[2].Text = text3;
			}
		}
	}

	private TabPage BuildTodo()
	{
		TabPage tabPage = new TabPage("待办");
		FlowLayoutPanel flowLayoutPanel = Bar();
		_dTitle = new TextBox
		{
			Width = 220
		};
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(_dTitle, "新待办，回车添加");
		}
		catch
		{
		}
		_dDue = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd",
			Width = 120,
			ShowCheckBox = true,
			Checked = false
		};
		_dPri = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 70
		};
		string[] priNames = TodoItem.PriNames;
		foreach (string text in priNames)
		{
			_dPri.Items.Add("优先级" + text);
		}
		_dPri.SelectedIndex = 0;
		_dImp = new CheckBox
		{
			Text = "重要",
			AutoSize = true,
			Margin = new Padding(6, 6, 3, 0),
			Visible = S.TodoQuadrant
		};
		Button button = B("添加");
		Button button2 = B("添加子任务");
		Button button3 = B("编辑");
		Button button4 = B("删除");
		Button button5 = B($"\ud83c\udf45 番茄钟 {S.PomoMinutes} 分");
		button5.Visible = S.PomoLink;
		_dShowDone = new CheckBox
		{
			Text = "显示已完成",
			AutoSize = true,
			Margin = new Padding(8, 6, 3, 0)
		};
		_dView = B("四象限");
		_dView.Visible = S.TodoQuadrant;
		flowLayoutPanel.Controls.AddRange(new Control[12]
		{
			_dTitle,
			L("截止"),
			_dDue,
			_dPri,
			_dImp,
			button,
			button2,
			button3,
			button4,
			button5,
			_dShowDone,
			_dView
		});
		_dList = MakeList(("待办", 360), ("截止", 100), ("优先级", 70), ("番茄", 60));
		_dList.CheckBoxes = true;
		_dList.HideSelection = false;
		_dList.FullRowSelect = true;
		ColMem.Attach(_dList, "todo", S);
		_dQ = new ListBox[4];
		_dQuad = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 2,
			RowCount = 2,
			Visible = false
		};
		_dQuad.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		_dQuad.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		_dQuad.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
		_dQuad.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
		string[] array = new string[4] { "重要且紧急（马上做）", "重要不紧急（计划做）", "紧急不重要（尽快处理）", "不重要不紧急（有空再做）" };
		for (int j = 0; j < 4; j++)
		{
			GroupBox groupBox = new GroupBox
			{
				Text = array[j],
				Dock = DockStyle.Fill
			};
			ListBox lb = new ListBox
			{
				Dock = DockStyle.Fill,
				IntegralHeight = false,
				DisplayMember = "Title"
			};
			lb.DoubleClick += (object? _, EventArgs _) =>
			{
				if (lb.SelectedItem is TodoItem t)
				{
					EditTodo(t);
				}
			};
			groupBox.Controls.Add(lb);
			_dQ[j] = lb;
			_dQuad.Controls.Add(groupBox, j % 2, j / 2);
		}
		_dInfo = new Label
		{
			Dock = DockStyle.Bottom,
			AutoSize = false,
			Height = 24,
			ForeColor = Color.DimGray,
			Padding = new Padding(6, 4, 0, 0),
			Text = "勾选 = 完成；双击编辑；选中一条后点“添加子任务”。" + (S.TodoRollover ? "过了截止日期还没完成的会自动顺延到今天。" : "")
		};
		tabPage.Controls.Add(_dList);
		tabPage.Controls.Add(_dQuad);
		tabPage.Controls.Add(_dInfo);
		tabPage.Controls.Add(flowLayoutPanel);
		button.Click += (object? _, EventArgs _) =>
		{
			Add(null);
		};
		_dTitle.KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				Add(null);
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			TodoItem todoItem = Sel();
			if (todoItem == null)
			{
				MessageBox.Show(this, "先选中一条待办，再输入子任务名称点这里。", "任我行日历");
			}
			else
			{
				Add(string.IsNullOrEmpty(todoItem.ParentId) ? todoItem.Id : todoItem.ParentId);
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			TodoItem todoItem = Sel();
			if (todoItem != null)
			{
				EditTodo(todoItem);
			}
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			TodoItem todoItem = Sel();
			if (todoItem != null)
			{
				int num = TodoStore.Children(todoItem.Id).Count();
				if (MessageBox.Show(this, $"删除待办「{todoItem.Title}」{((num > 0) ? $"及其 {num} 个子任务" : "")}？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
				{
					TodoStore.Remove(todoItem);
					FillTodos();
				}
			}
		};
		button5.Click += (object? _, EventArgs _) =>
		{
			TodoItem todoItem = Sel();
			if (todoItem == null)
			{
				MessageBox.Show(this, "先选中要专注的待办。", "任我行日历");
			}
			else
			{
				TimerService.Start(TimeSpan.FromMinutes(Math.Clamp(S.PomoMinutes, 1, 180)), "番茄钟：" + todoItem.Title);
				TimerService.TodoId = todoItem.Id;
				ShowTab(5);
			}
		};
		_dShowDone.CheckedChanged += (object? _, EventArgs _) =>
		{
			FillTodos();
		};
		_dView.Click += (object? _, EventArgs _) =>
		{
			_dQuadMode = !_dQuadMode;
			_dView.Text = (_dQuadMode ? "列表" : "四象限");
			FillTodos();
		};
		// 双击编辑（2026-12-25 恢复）：ListView 的 CheckBoxes 模式下，点到勾选框附近会切换「已完成」，
		// 用户双击行内文字时第一下点击就可能被误勾选。这里：
		//  - 只有点在勾选框矩形内才算「切换完成」；
		//  - 双击（第二下 Clicks==2）非勾选区域 → 先把第一下误切换的状态还原，再弹「编辑待办」对话框。
		_dList.MouseDown += (object? _, MouseEventArgs e) =>
		{
			if (e.Button != MouseButtons.Left)
			{
				return;
			}
			ListViewHitTestInfo hit = _dList.HitTest(e.Location);
			if (hit.Item == null || hit.Item.Tag is not TodoItem t)
			{
				return;
			}
			bool onCheck = IsOnCheckBox(hit.Item, e.Location);
			if (e.Clicks == 1)
			{
				// 记录第一次点击之前的完成状态（供双击取消误勾选）
				_dBeforeClickDone = t.Done;
				_dBeforeClickItem = t;
				_dLastClickCheck = onCheck;
				return;
			}
			if (e.Clicks >= 2 && !onCheck && !_dLastClickCheck)
			{
				// 双击行内文字/空白：第一次点击若被系统改了 Done，还原
				if (t.Done != _dBeforeClickDone && !ReferenceEquals(_dBeforeClickItem, null))
				{
					t.Done = _dBeforeClickDone;
					t.DoneAt = t.Done ? DateTimeOffset.Now.ToUnixTimeMilliseconds() : 0;
					t.Touch();
					TodoStore.Save();
					BeginInvoke(FillTodos);
				}
				EditTodo(t);
			}
		};
		_dList.ItemChecked += (object? _, ItemCheckedEventArgs e) =>
		{
			if (!_dFilling && e.Item.Tag is TodoItem todoItem && todoItem.Done != e.Item.Checked)
			{
				todoItem.Done = e.Item.Checked;
				todoItem.DoneAt = (todoItem.Done ? DateTimeOffset.Now.ToUnixTimeMilliseconds() : 0);
				todoItem.Touch();
				TodoStore.Save();
				BeginInvoke(FillTodos);
			}
		};
		return tabPage;
		void Add(string parent)
		{
			string text2 = _dTitle.Text.Trim();
			if (text2.Length == 0)
			{
				_dTitle.Focus();
			}
			else
			{
				TodoItem item = new TodoItem
				{
					Title = text2,
					ParentId = (parent ?? ""),
					Priority = _dPri.SelectedIndex,
					Important = _dImp.Checked,
					Due = (_dDue.Checked ? _dDue.Value.ToString("yyyy-MM-dd") : "")
				};
				TodoStore.All.Add(item);
				TodoStore.Save();
				_dTitle.Text = "";
				FillTodos();
			}
		}
		TodoItem Sel()
		{
			if (_dQuadMode)
			{
				ListBox[] dQ = _dQ;
				foreach (ListBox listBox in dQ)
				{
					if (listBox.Focused && listBox.SelectedItem is TodoItem result)
					{
						return result;
					}
				}
				dQ = _dQ;
				for (int k = 0; k < dQ.Length; k++)
				{
					if (dQ[k].SelectedItem is TodoItem result2)
					{
						return result2;
					}
				}
				return null;
			}
			if (_dList.SelectedItems.Count <= 0)
			{
				return null;
			}
			return _dList.SelectedItems[0].Tag as TodoItem;
		}
	}

	private void FillTodos()
	{
		if (_dList == null)
		{
			return;
		}
		_dFilling = true;
		try
		{
			_dList.Visible = !_dQuadMode;
			_dQuad.Visible = _dQuadMode;
			bool showDone = _dShowDone.Checked;
			if (_dQuadMode)
			{
				ListBox[] dQ = _dQ;
				for (int i = 0; i < dQ.Length; i++)
				{
					dQ[i].Items.Clear();
				}
				{
					foreach (TodoItem item in TodoStore.Sorted(TodoStore.All.Where((TodoItem x) => string.IsNullOrEmpty(x.ParentId) && (showDone || !x.Done))))
					{
						_dQ[item.IsImportant ? ((!item.IsUrgent) ? 1 : 0) : (item.IsUrgent ? 2 : 3)].Items.Add(item);
					}
					return;
				}
			}
			_dList.BeginUpdate();
			_dList.Items.Clear();
			int num = 0;
			foreach (TodoItem item2 in TodoStore.Sorted(TodoStore.All.Where((TodoItem x) => string.IsNullOrEmpty(x.ParentId))))
			{
				if (!item2.Done)
				{
					num++;
				}
				List<TodoItem> list = TodoStore.Sorted(TodoStore.Children(item2.Id)).ToList();
				if (item2.Done && !showDone)
				{
					continue;
				}
				AddRow(item2, "", (list.Count > 0) ? $"（{Enumerable.Count(list, (TodoItem k) => k.Done)}/{list.Count}）" : "");
				foreach (TodoItem item3 in list)
				{
					if (showDone || !item3.Done)
					{
						AddRow(item3, "\u3000└ ", "");
					}
				}
			}
			_dList.EndUpdate();
			_dInfo.Text = $"未完成 {num} 项。勾选 = 完成；双击编辑；选中一条后点“添加子任务”。" + (S.TodoRollover ? "过期未完成的自动顺延到今天。" : "");
		}
		finally
		{
			_dFilling = false;
		}
	}

	private void AddRow(TodoItem t, string prefix, string suffix)
	{
		DateTime? dueDate = t.DueDate;
		string text;
		if (dueDate.HasValue)
		{
			if (dueDate.Value == DateTime.Today)
			{
				text = "今天";
			}
			else
			{
				text = ((dueDate.Value == DateTime.Today.AddDays(1.0)) ? "明天" : dueDate.Value.ToString("M月d日"));
			}
		}
		else
		{
			text = "";
		}
		ListViewItem listViewItem = new ListViewItem(prefix + t.Title + suffix)
		{
			Checked = t.Done,
			Tag = t
		};
		listViewItem.SubItems.Add(text);
		listViewItem.SubItems.Add((t.Priority > 0) ? TodoItem.PriNames[t.Priority] : "");
		listViewItem.SubItems.Add((t.Pomos > 0) ? ("\ud83c\udf45×" + t.Pomos) : "");
		if (t.Done)
		{
			listViewItem.ForeColor = Color.Gray;
		}
		else if (dueDate.HasValue && dueDate.Value < DateTime.Today)
		{
			listViewItem.ForeColor = Color.Firebrick;
		}
		else if (t.Priority == 3)
		{
			listViewItem.ForeColor = Color.FromArgb(200, 80, 0);
		}
		_dList.Items.Add(listViewItem);
	}

	private void EditTodo(TodoItem t)
	{
		using Form form = new Form
		{
			Text = "编辑待办",
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			StartPosition = FormStartPosition.CenterParent,
			AutoScaleMode = AutoScaleMode.Dpi,
			Font = Font,
			ClientSize = new Size(420, 260),
			ShowInTaskbar = false
		};
		TableLayoutPanel tl = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 2,
			Padding = new Padding(10)
		};
		tl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		tl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		TextBox textBox = new TextBox
		{
			Text = t.Title,
			Dock = DockStyle.Fill
		};
		TextBox textBox2 = new TextBox
		{
			Text = t.Note,
			Dock = DockStyle.Fill,
			Multiline = true,
			Height = 70,
			ScrollBars = ScrollBars.Vertical
		};
		DateTimePicker dateTimePicker = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd",
			ShowCheckBox = true,
			Width = 130
		};
		DateTime? dueDate = t.DueDate;
		if (dueDate.HasValue)
		{
			DateTime valueOrDefault = dueDate.GetValueOrDefault();
			dateTimePicker.Value = valueOrDefault;
			dateTimePicker.Checked = true;
		}
		else
		{
			dateTimePicker.Checked = false;
		}
		ComboBox comboBox = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 80
		};
		ComboBox.ObjectCollection items = comboBox.Items;
		object[] priNames = TodoItem.PriNames;
		items.AddRange(priNames);
		comboBox.SelectedIndex = Math.Clamp(t.Priority, 0, 3);
		CheckBox checkBox = new CheckBox
		{
			Text = "重要（四象限）",
			Checked = t.Important,
			AutoSize = true,
			Visible = S.TodoQuadrant
		};
		CheckBox checkBox2 = new CheckBox
		{
			Text = "已完成",
			Checked = t.Done,
			AutoSize = true
		};
		Row("标题", textBox);
		Row("备注", textBox2);
		Row("截止日期", dateTimePicker);
		Row("优先级", comboBox);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true
		};
		flowLayoutPanel.Controls.AddRange(new Control[2] { checkBox, checkBox2 });
		Row("", flowLayoutPanel);
		Button button = new Button
		{
			Text = "保存",
			DialogResult = DialogResult.OK,
			AutoSize = true
		};
		Button button2 = new Button
		{
			Text = "取消",
			DialogResult = DialogResult.Cancel,
			AutoSize = true
		};
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			FlowDirection = FlowDirection.RightToLeft,
			AutoSize = true,
			Padding = new Padding(6)
		};
		flowLayoutPanel2.Controls.AddRange(new Control[2] { button2, button });
		form.Controls.Add(tl);
		form.Controls.Add(flowLayoutPanel2);
		form.AcceptButton = button;
		form.CancelButton = button2;
		if (form.ShowDialog(this) == DialogResult.OK && textBox.Text.Trim().Length != 0)
		{
			t.Title = textBox.Text.Trim();
			t.Note = textBox2.Text;
			t.Due = (dateTimePicker.Checked ? dateTimePicker.Value.ToString("yyyy-MM-dd") : "");
			t.Priority = comboBox.SelectedIndex;
			t.Important = checkBox.Checked;
			if (t.Done != checkBox2.Checked)
			{
				t.Done = checkBox2.Checked;
				t.DoneAt = (t.Done ? DateTimeOffset.Now.ToUnixTimeMilliseconds() : 0);
			}
			t.Touch();
			TodoStore.Save();
			FillTodos();
		}
		void Row(string l, Control c)
		{
			tl.Controls.Add(new Label
			{
				Text = l,
				AutoSize = true,
				Margin = new Padding(3, 7, 8, 3)
			});
			tl.Controls.Add(c);
		}
	}

	public void ApplyUiTheme()
	{
		UiTheme.Apply(this);
		_tabs.ApplyUiTheme();
		UiPaint.RefreshStyledButtons(this);
		if (_cdList?.Parent != null) _cdList.Parent.BackColor = UiTheme.P.Bg;
		Invalidate(true);
	}
}
