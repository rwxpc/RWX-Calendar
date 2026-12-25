using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace YunCal;

public sealed class PlusForm : Form
{
	private static PlusForm _open;

	private readonly AppSettings S;

	private readonly TabControl _tabs = new TabControl
	{
		Dock = DockStyle.Fill
	};

	public static readonly string[] PageKeys = new string[12]
	{
		"almanac", "lucky", "datecalc", "leave", "ticket", "habit", "shift", "course", "export", "docs",
		"pay", "baby"
	};

	public static bool AnyOn(AppSettings s)
	{
		if (!s.AlmanacOn && !s.LuckyOn && !s.DateCalcOn && !s.LeaveOn && !s.TicketOn && !s.HabitOn && !s.ShiftOn && !s.CourseOn && !s.ExportOn && !s.DocOn && !s.PayOn)
		{
			return s.BabyOn;
		}
		return true;
	}

	public static void ShowOnce(AppSettings s, string page = null)
	{
		if (!AnyOn(s))
		{
			return;
		}
		if (_open == null || _open.IsDisposed)
		{
			_open = new PlusForm(s);
			_open.Show();
		}
		if (_open.WindowState == FormWindowState.Minimized)
		{
			_open.WindowState = FormWindowState.Normal;
		}
		if (page != null)
		{
			foreach (TabPage tabPage in _open._tabs.TabPages)
			{
				if ((string)tabPage.Tag == page)
				{
					_open._tabs.SelectedTab = tabPage;
				}
			}
		}
		_open.Activate();
	}

	private static Button B(string t)
	{
		return new Button
		{
			Text = t,
			AutoSize = true,
			Margin = new Padding(3, 2, 3, 2)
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

	private static DateTimePicker Date(DateTime v)
	{
		return new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd",
			Width = 120,
			Value = v
		};
	}

	private static ListView List(params (string t, int w)[] cols)
	{
		ListView listView = new ListView
		{
			View = View.Details,
			FullRowSelect = true,
			Dock = DockStyle.Fill,
			HideSelection = false,
			MultiSelect = false
		};
		for (int i = 0; i < cols.Length; i++)
		{
			var (text, width) = cols[i];
			listView.Columns.Add(text, width);
		}
		return listView;
	}

	private static Label Info(string t = "")
	{
		return new Label
		{
			Dock = DockStyle.Bottom,
			AutoSize = false,
			Height = 40,
			ForeColor = Color.DimGray,
			Padding = new Padding(6, 4, 6, 0),
			Text = t
		};
	}

	private PlusForm(AppSettings s)
	{
		S = s;
		Text = "任我行日历 百宝箱";
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9.5f);
		ClientSize = new Size(900, 640);
		StartPosition = FormStartPosition.CenterScreen;
		KeyPreview = true;
		try
		{
			Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
		}
		catch
		{
		}
		KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
		};
		Add(s.AlmanacOn, "almanac", BuildAlmanac);
		Add(s.LuckyOn, "lucky", BuildLucky);
		Add(s.DateCalcOn, "datecalc", BuildDateCalc);
		Add(s.LeaveOn, "leave", BuildLeave);
		Add(s.TicketOn, "ticket", BuildTicket);
		Add(s.HabitOn, "habit", BuildHabit);
		Add(s.ShiftOn, "shift", BuildShift);
		Add(s.CourseOn, "course", BuildCourse);
		Add(s.ExportOn, "export", BuildExport);
		Add(s.DocOn, "docs", BuildDocs);
		Add(s.PayOn, "pay", BuildPay);
		Add(s.BabyOn, "baby", BuildBaby);
		Controls.Add(_tabs);
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_open = null;
		};
		void Add(bool on, string key, Func<TabPage> f)
		{
			if (on)
			{
				TabPage tabPage = f();
				tabPage.Tag = key;
				_tabs.TabPages.Add(tabPage);
			}
		}
	}

	private TabPage BuildAlmanac()
	{
		TabPage tabPage = new TabPage("历法");
		FlowLayoutPanel flowLayoutPanel = Bar();
		DateTimePicker d = Date(DateTime.Today);
		flowLayoutPanel.Controls.AddRange(new Control[2]
		{
			L("日期"),
			d
		});
		Label day = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = false,
			Height = 64,
			Padding = new Padding(8, 6, 8, 0),
			Font = new Font(Font.FontFamily, 10.5f)
		};
		ListView lv = List(("节气", 80), ("交节时刻（北京时间）", 200), ("七十二候", 420));
		ListView mv = List(("月相", 120), ("时刻（北京时间）", 200));
		SplitContainer splitContainer = new SplitContainer
		{
			Dock = DockStyle.Fill,
			Orientation = Orientation.Vertical,
			SplitterDistance = 560
		};
		splitContainer.Panel1.Controls.Add(lv);
		splitContainer.Panel2.Controls.Add(mv);
		d.ValueChanged += (object? _, EventArgs _) =>
		{
			Fill();
		};
		Fill();
		tabPage.Controls.Add(splitContainer);
		tabPage.Controls.Add(day);
		tabPage.Controls.Add(flowLayoutPanel);
		tabPage.Controls.Add(Info("节气、月相时刻为天文计算值（1900–2100 年），与紫金山天文台公布的时刻一般相差不到 1 分钟。"));
		return tabPage;
		void Fill()
		{
			DateTime date = d.Value.Date;
			List<string> list = new List<string>();
			(string, DateTime)? tuple = Almanac.TermOn(date);
			if (tuple.HasValue)
			{
				list.Add($"今日{tuple.Value.Item1}，交节 {tuple.Value.Item2:HH:mm}");
			}
			list.Add(Almanac.HouOf(date));
			list.Add(Almanac.ShuJiu(date));
			list.Add(Almanac.SanFu(date));
			list.Add("月相：" + Almanac.Moon(date));
			day.Text = $"{date:yyyy年M月d日}\u3000" + string.Join("\u3000", list.Where((string z) => z.Length > 0));
			lv.BeginUpdate();
			lv.Items.Clear();
			for (int num = 0; num < 24; num++)
			{
				DateTime? dateTime = Almanac.TermTime(date.Year, num);
				if (dateTime.HasValue)
				{
					lv.Items.Add(new ListViewItem(new string[3]
					{
						Lunar.TermNames[num],
						dateTime.Value.ToString("M月d日 HH:mm"),
						string.Join("、", Almanac.Hou.Skip(num * 3).Take(3))
					}));
				}
			}
			lv.EndUpdate();
			mv.BeginUpdate();
			mv.Items.Clear();
			DateTime dateTime2 = new DateTime(date.Year, date.Month, 1);
			while (dateTime2 < new DateTime(date.Year, date.Month, 1).AddMonths(2))
			{
				string text = Almanac.Moon(dateTime2);
				if (text.Contains(":"))
				{
					string[] array = text.Split(' ');
					mv.Items.Add(new ListViewItem(new string[2]
					{
						array[0],
						dateTime2.ToString("M月d日 ") + array[1]
					}));
				}
				dateTime2 = dateTime2.AddDays(1.0);
			}
			mv.EndUpdate();
		}
	}

	private TabPage BuildLucky()
	{
		TabPage tabPage = new TabPage("吉日查询");
		FlowLayoutPanel flowLayoutPanel = Bar();
		ComboBox pur = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 140
		};
		(string, string[])[] purposes = Plus.Purposes;
		for (int i = 0; i < purposes.Length; i++)
		{
			(string, string[]) tuple = purposes[i];
			pur.Items.Add(tuple.Item1);
		}
		pur.SelectedIndex = 0;
		DateTimePicker from = Date(DateTime.Today);
		NumericUpDown days = new NumericUpDown
		{
			Minimum = 7m,
			Maximum = 730m,
			Value = 90m,
			Width = 70
		};
		CheckBox we = new CheckBox
		{
			Text = "只看周末/节假日",
			AutoSize = true,
			Margin = new Padding(8, 6, 3, 0)
		};
		Button button = B("查询");
		Button button2 = B("加入日程");
		flowLayoutPanel.Controls.AddRange(new Control[10]
		{
			L("用途"),
			pur,
			L("从"),
			from,
			L("往后"),
			days,
			L("天"),
			we,
			button,
			button2
		});
		ListView lv = List(("日期", 160), ("农历", 110), ("干支", 90), ("宜", 260), ("忌", 200));
		Label info = Info("按传统黄历“建除十二值星”的宜忌筛选，仅供参考。");
		button.Click += (object? _, EventArgs _) =>
		{
			lv.BeginUpdate();
			lv.Items.Clear();
			foreach (DateTime item in Plus.LuckyDays(pur.SelectedIndex, from.Value, (int)days.Value, we.Checked))
			{
				HuangLi.Info info2 = HuangLi.Get(item);
				Lunar.LunarDate lunarDate = Lunar.Get(item);
				lv.Items.Add(new ListViewItem(new string[5]
				{
					$"{item:yyyy-MM-dd} {Lunar.WeekNames[(int)item.DayOfWeek]}",
					lunarDate.MonthText + lunarDate.DayText,
					info2.DayGZ,
					info2.Yi,
					info2.Ji
				})
				{
					Tag = item
				});
			}
			lv.EndUpdate();
			info.Text = $"找到 {lv.Items.Count} 天。选中一天点“加入日程”。按传统黄历宜忌筛选，仅供参考。";
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count == 0 || !(lv.SelectedItems[0].Tag is DateTime dateTime))
			{
				return;
			}
			CalEvent calEvent = new CalEvent
			{
				Title = pur.Text.Split('/')[0].Trim() + "（吉日）",
				Date = dateTime
			};
			using EventEditForm eventEditForm = new EventEditForm(S, calEvent);
			if (eventEditForm.ShowDialog(this) == DialogResult.OK && !eventEditForm.Deleted)
			{
				EventStore.All.Add(calEvent);
				EventStore.Save();
				info.Text = $"已加入日程：{dateTime:M月d日} {calEvent.Title}";
			}
		};
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(info);
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
	}

	private TabPage BuildDateCalc()
	{
		TabPage tabPage = new TabPage("日期计算");
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			ColumnCount = 1,
			Padding = new Padding(10)
		};
		DateTimePicker a = Date(DateTime.Today);
		DateTimePicker b = Date(DateTime.Today.AddDays(30.0));
		Label r1 = new Label
		{
			AutoSize = true,
			Font = new Font(Font.FontFamily, 11f, FontStyle.Bold),
			Margin = new Padding(3, 6, 3, 14)
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true
		};
		flowLayoutPanel.Controls.AddRange(new Control[4]
		{
			L("从"),
			a,
			L("到"),
			b
		});
		DateTimePicker c = Date(DateTime.Today);
		NumericUpDown n = new NumericUpDown
		{
			Minimum = -3650m,
			Maximum = 3650m,
			Value = 10m,
			Width = 80
		};
		ComboBox kind = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 140
		};
		kind.Items.AddRange(new object[4] { "天（自然日）", "个工作日", "周", "个月" });
		kind.SelectedIndex = 1;
		Label r2 = new Label
		{
			AutoSize = true,
			Font = new Font(Font.FontFamily, 11f, FontStyle.Bold),
			Margin = new Padding(3, 6, 3, 6)
		};
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true
		};
		flowLayoutPanel2.Controls.AddRange(new Control[5]
		{
			L("从"),
			c,
			L("往后"),
			n,
			kind
		});
		tableLayoutPanel.Controls.Add(new Label
		{
			Text = "两个日期相差几天",
			AutoSize = true,
			ForeColor = Color.FromArgb(0, 95, 184)
		});
		tableLayoutPanel.Controls.Add(flowLayoutPanel);
		tableLayoutPanel.Controls.Add(r1);
		tableLayoutPanel.Controls.Add(new Label
		{
			Text = "某天往后 N 天 / N 个工作日是哪天（负数 = 往前）",
			AutoSize = true,
			ForeColor = Color.FromArgb(0, 95, 184)
		});
		tableLayoutPanel.Controls.Add(flowLayoutPanel2);
		tableLayoutPanel.Controls.Add(r2);
		Control[] array = new Control[3] { a, b, c };
		for (int i = 0; i < array.Length; i++)
		{
			((DateTimePicker)array[i]).ValueChanged += (object? _, EventArgs _) =>
			{
				Calc();
			};
		}
		n.ValueChanged += (object? _, EventArgs _) =>
		{
			Calc();
		};
		kind.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			Calc();
		};
		Calc();
		tabPage.Controls.Add(tableLayoutPanel);
		tabPage.Controls.Add(Info("工作日按法定节假日和调休安排计算（含调休上班的周末）。"));
		return tabPage;
		void Calc()
		{
			DateTime date = a.Value.Date;
			DateTime date2 = b.Value.Date;
			int days = (date2 - date).Days;
			r1.Text = $"相差 {Math.Abs(days)} 天（{Math.Abs(days) / 7} 周 {Math.Abs(days) % 7} 天），含首尾共 {Math.Abs(days) + 1} 天，其中工作日 {Plus.Workdays(date, date2)} 天、休息日 {Math.Abs(days) + 1 - Plus.Workdays(date, date2)} 天";
			int num = (int)n.Value;
			DateTime date3 = c.Value.Date;
			DateTime dateTime = kind.SelectedIndex switch
			{
				0 => date3.AddDays(num), 
				1 => Plus.AddWorkdays(date3, num), 
				2 => date3.AddDays(7 * num), 
				_ => date3.AddMonths(num), 
			};
			r2.Text = $"{dateTime:yyyy年M月d日} {Lunar.WeekNamesLong[(int)dateTime.DayOfWeek]}" + (Lunar.InRange(dateTime) ? ("（农历" + Lunar.Get(dateTime).MonthText + Lunar.Get(dateTime).DayText + "）") : "");
		}
	}

	private TabPage BuildLeave()
	{
		TabPage tabPage = new TabPage("拼假攻略");
		ListView lv = List(("假期", 90), ("请假", 60), ("连休", 70), ("连休日期", 220), ("需要请假的日期", 360));
		FlowLayoutPanel flowLayoutPanel = Bar();
		Button button = B("重新计算");
		flowLayoutPanel.Controls.AddRange(new Control[2]
		{
			L($"未来一年的法定假期，最多请 {S.LeaveMax} 天（在设置里改）"),
			button
		});
		button.Click += (object? _, EventArgs _) =>
		{
			Fill();
		};
		Fill();
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(Info("按国务院放假安排和调休自动计算；只有今年、明年的节假日数据发布后才会出现。"));
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Fill()
		{
			lv.BeginUpdate();
			lv.Items.Clear();
			foreach (Plus.LeavePlan item in Plus.LeavePlans(Math.Clamp(S.LeaveMax, 1, 10)))
			{
				lv.Items.Add(new ListViewItem(new string[5]
				{
					item.Holiday,
					$"{item.Leave} 天",
					$"{item.Days} 天",
					$"{item.From:M月d日}–{item.To:M月d日}",
					string.Join("、", item.LeaveDays.Select((DateTime d) => d.ToString("M/d") + Lunar.WeekNames[(int)d.DayOfWeek].Substring(1)))
				}));
			}
			lv.EndUpdate();
		}
	}

	private TabPage BuildTicket()
	{
		TabPage tabPage = new TabPage("抢票提醒");
		FlowLayoutPanel flowLayoutPanel = Bar();
		TextBox name = new TextBox
		{
			Width = 180
		};
		DateTimePicker travel = Date(DateTime.Today.AddDays(20.0));
		ComboBox time = new ComboBox
		{
			Width = 70
		};
		string[] array = new string[19]
		{
			"08:00", "08:30", "09:00", "09:30", "10:00", "10:30", "11:00", "11:30", "12:00", "12:30",
			"12:45", "13:00", "13:30", "14:00", "14:30", "15:00", "15:30", "16:00", "17:00"
		};
		foreach (string item in array)
		{
			time.Items.Add(item);
		}
		time.Text = "08:00";
		Button button = B("添加");
		Button button2 = B("删除");
		Button button3 = B("查起售时间");
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(name, "如：回家 北京西→武汉");
		}
		catch
		{
		}
		flowLayoutPanel.Controls.AddRange(new Control[8]
		{
			name,
			L("乘车日"),
			travel,
			L("起售时刻"),
			time,
			button,
			button2,
			button3
		});
		ListView lv = List(("行程", 200), ("乘车日", 110), ("起售日（提前 15 天，含当天）", 210), ("起售时刻", 80), ("状态", 120));
		button.Click += (object? _, EventArgs _) =>
		{
			Plus.D.Tickets.Add(new TicketPlan
			{
				Name = ((name.Text.Trim().Length > 0) ? name.Text.Trim() : "火车票"),
				Travel = travel.Value.ToString("yyyy-MM-dd"),
				SaleTime = (TimeSpan.TryParse(time.Text, out var result) ? $"{result.Hours:00}:{result.Minutes:00}" : "08:00")
			});
			Plus.Save();
			name.Text = "";
			Fill();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is TicketPlan item2)
			{
				Plus.D.Tickets.Remove(item2);
				Plus.Save();
				Fill();
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			try
			{
				Process.Start(new ProcessStartInfo("https://hzfw.12306.cn/zgzfw/resources/h5/qssjcx-h5.html")
				{
					UseShellExecute = true
				})?.Dispose();
			}
			catch
			{
			}
		};
		Fill();
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(Info($"12306 预售期 15 天（含乘车当天），各车站起售时刻不同（如北京西 8:00、北京南 12:45），请在 12306“起售时间”里查出发站。到起售前 {S.TicketAhead} 分钟提醒" + (S.TicketDayBefore ? "，前一天晚上 8 点也会提醒。" : "。")));
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Fill()
		{
			lv.Items.Clear();
			foreach (TicketPlan item3 in Plus.D.Tickets.OrderBy((TicketPlan x) => x.Travel))
			{
				DateTime saleDay = item3.SaleDay;
				string text;
				if (saleDay > DateTime.Today)
				{
					text = $"还有 {(saleDay - DateTime.Today).Days} 天开售";
				}
				else
				{
					text = ((saleDay == DateTime.Today) ? "今天开售" : "已开售");
				}
				lv.Items.Add(new ListViewItem(new string[5]
				{
					item3.Name,
					item3.Travel,
					$"{saleDay:yyyy-MM-dd} {Lunar.WeekNames[(int)saleDay.DayOfWeek]}",
					item3.SaleTime,
					text
				})
				{
					Tag = item3
				});
			}
		}
	}

	private TabPage BuildHabit()
	{
		TabPage tabPage = new TabPage("习惯打卡");
		FlowLayoutPanel flowLayoutPanel = Bar();
		TextBox name = new TextBox
		{
			Width = 160
		};
		Button button = B("添加习惯");
		Button chk = B("✓ 今天打卡 / 取消");
		Button button2 = B("删除");
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(name, "如：早起、跑步、背单词");
		}
		catch
		{
		}
		flowLayoutPanel.Controls.AddRange(new Control[4] { name, button, chk, button2 });
		ListView lv = List(("习惯", 200), ("今天", 60), ("连续", 70), ("最长", 70), ("累计", 70));
		lv.Dock = DockStyle.Top;
		lv.Height = 200;
		Panel heat = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Color.White
		};
		heat.GetType().GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(heat, true);
		button.Click += (object? _, EventArgs _) =>
		{
			if (name.Text.Trim().Length != 0)
			{
				Plus.D.Habits.Add(new Habit
				{
					Name = name.Text.Trim()
				});
				Plus.Save();
				name.Text = "";
				Fill();
			}
		};
		chk.Click += (object? _, EventArgs _) =>
		{
			Habit habit = Sel();
			if (habit != null)
			{
				string item = DateTime.Today.ToString("yyyy-MM-dd");
				if (!habit.Checks.Remove(item))
				{
					habit.Checks.Add(item);
				}
				Plus.Save();
				Fill();
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			Habit habit = Sel();
			if (habit != null && MessageBox.Show(this, "删除习惯「" + habit.Name + "」和它的打卡记录？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				Plus.D.Habits.Remove(habit);
				Plus.Save();
				Fill();
			}
		};
		lv.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			heat.Invalidate();
		};
		lv.DoubleClick += (object? _, EventArgs _) =>
		{
			chk.PerformClick();
		};
		heat.Paint += (object? _, PaintEventArgs e) =>
		{
			Habit habit = Sel();
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (habit == null)
			{
				graphics.DrawString("添加一个习惯，每天点“今天打卡”。", Font, Brushes.Gray, 12f, 12f);
			}
			else
			{
				graphics.DrawString("「" + habit.Name + "」最近 26 周（点格子可补打卡）", Font, Brushes.DimGray, 12f, 8f);
				float num = Math.Min(18f, (float)(heat.Width - 60) / 27f);
				DateTime dateTime = DateTime.Today.AddDays(-((int)(DateTime.Today.DayOfWeek + 6) % 7) - 175);
				for (int i = 0; i < 26; i++)
				{
					for (int j = 0; j < 7; j++)
					{
						DateTime dateTime2 = dateTime.AddDays(i * 7 + j);
						if (!(dateTime2 > DateTime.Today))
						{
							using SolidBrush brush = new SolidBrush(habit.Done(dateTime2) ? Color.FromArgb(46, 160, 67) : Color.FromArgb(235, 237, 240));
							graphics.FillRectangle(brush, 40f + (float)i * (num + 3f), 32f + (float)j * (num + 3f), num, num);
						}
					}
				}
				for (int k = 0; k < 7; k += 2)
				{
					graphics.DrawString("一二三四五六日"[k].ToString(), Font, Brushes.Gray, 14f, 32f + (float)k * (num + 3f));
				}
			}
		};
		heat.MouseClick += (object? _, MouseEventArgs e) =>
		{
			Habit habit = Sel();
			if (habit != null)
			{
				float num = Math.Min(18f, (float)(heat.Width - 60) / 27f);
				int num2 = (int)((float)(e.X - 40) / (num + 3f));
				int num3 = (int)((float)(e.Y - 32) / (num + 3f));
				if (num2 >= 0 && num2 <= 25 && num3 >= 0 && num3 <= 6)
				{
					DateTime dateTime = DateTime.Today.AddDays(-((int)(DateTime.Today.DayOfWeek + 6) % 7) - 175).AddDays(num2 * 7 + num3);
					if (!(dateTime > DateTime.Today))
					{
						string item = dateTime.ToString("yyyy-MM-dd");
						if (!habit.Checks.Remove(item))
						{
							habit.Checks.Add(item);
						}
						Plus.Save();
						Fill();
					}
				}
			}
		};
		Fill();
		tabPage.Controls.Add(heat);
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Fill()
		{
			string text = Sel()?.Id;
			lv.BeginUpdate();
			lv.Items.Clear();
			foreach (Habit habit2 in Plus.D.Habits)
			{
				ListViewItem listViewItem = new ListViewItem(new string[5]
				{
					habit2.Name,
					habit2.Done(DateTime.Today) ? "✓" : "",
					$"{habit2.Streak()} 天",
					$"{habit2.Best()} 天",
					$"{habit2.Checks.Count} 天"
				})
				{
					Tag = habit2
				};
				lv.Items.Add(listViewItem);
				if (habit2.Id == text)
				{
					listViewItem.Selected = true;
				}
			}
			lv.EndUpdate();
			heat.Invalidate();
		}
		Habit Sel()
		{
			if (lv.SelectedItems.Count <= 0)
			{
				return Plus.D.Habits.FirstOrDefault();
			}
			return lv.SelectedItems[0].Tag as Habit;
		}
	}

	private TabPage BuildShift()
	{
		TabPage tabPage = new TabPage("排班");
		FlowLayoutPanel flowLayoutPanel = Bar();
		Button button = B("新建排班");
		Button edit = B("编辑");
		Button button2 = B("删除");
		flowLayoutPanel.Controls.AddRange(new Control[3] { button, edit, button2 });
		ListView lv = List(("名称", 180), ("周期", 300), ("从", 100), ("在日历上显示", 100), ("未来 14 天", 420));
		button.Click += (object? _, EventArgs _) =>
		{
			Edit(null);
		};
		edit.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0)
			{
				Edit(lv.SelectedItems[0].Tag as ShiftRule);
			}
		};
		lv.DoubleClick += (object? _, EventArgs _) =>
		{
			edit.PerformClick();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is ShiftRule item)
			{
				Plus.D.Shifts.Remove(item);
				Plus.Save();
				Fill();
			}
		};
		Fill();
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(Info("常用：做一休一、做二休一、做二休二、大小周、四班三倒、三班倒、两班倒，也可以自己写周期。显示在日历格子左上角。"));
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Edit(ShiftRule r0)
		{
			ShiftRule shiftRule = r0 ?? new ShiftRule();
			TableLayoutPanel tl;
			using (Form form = new Form
			{
				Text = ((r0 == null) ? "新建排班" : "编辑排班"),
				FormBorderStyle = FormBorderStyle.FixedDialog,
				MaximizeBox = false,
				MinimizeBox = false,
				StartPosition = FormStartPosition.CenterParent,
				AutoScaleMode = AutoScaleMode.Dpi,
				Font = Font,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ShowInTaskbar = false
			})
			{
				tl = new TableLayoutPanel
				{
					AutoSize = true,
					ColumnCount = 2,
					Padding = new Padding(10),
					Dock = DockStyle.Fill
				};
				TextBox nm = new TextBox
				{
					Text = shiftRule.Name,
					Width = 300
				};
				ComboBox pre = new ComboBox
				{
					DropDownStyle = ComboBoxStyle.DropDownList,
					Width = 300
				};
				pre.Items.Add("（自定义）");
				(string, string[])[] presets = ShiftRule.Presets;
				for (int i = 0; i < presets.Length; i++)
				{
					(string, string[]) tuple = presets[i];
					pre.Items.Add(tuple.Item1);
				}
				pre.SelectedIndex = 0;
				TextBox pat = new TextBox
				{
					Text = string.Join(",", shiftRule.Pattern),
					Width = 300
				};
				DateTimePicker dateTimePicker = Date(DateTime.TryParse(shiftRule.Start, out var result) ? result : DateTime.Today);
				CheckBox checkBox = new CheckBox
				{
					Text = "在日历格子上显示（只显示一个排班）",
					Checked = shiftRule.Show,
					AutoSize = true
				};
				CheckBox checkBox2 = new CheckBox
				{
					Text = "法定节假日一律显示“休”",
					Checked = shiftRule.SkipHoliday,
					AutoSize = true
				};
				pre.SelectedIndexChanged += (object? _, EventArgs _) =>
				{
					if (pre.SelectedIndex > 0)
					{
						(string, string[]) tuple2 = ShiftRule.Presets[pre.SelectedIndex - 1];
						pat.Text = string.Join(",", tuple2.Item2);
						if (nm.Text == "我的排班" || nm.Text.Length == 0)
						{
							nm.Text = tuple2.Item1.Split('（')[0];
						}
					}
				};
				Row("名称", nm);
				Row("常用规则", pre);
				Row("周期（逗号分隔）", pat);
				Row("周期第 1 天", dateTimePicker);
				Row("", checkBox);
				Row("", checkBox2);
				tl.Controls.Add(new Label());
				tl.Controls.Add(new Label
				{
					AutoSize = true,
					ForeColor = Color.DimGray,
					MaximumSize = new Size(320, 0),
					Text = "周期里每一天写一个字，如“早,早,中,中,夜,夜,休,休”；“周期第 1 天”选这个周期开始的那天。"
				});
				Button button3 = new Button
				{
					Text = "保存",
					DialogResult = DialogResult.OK,
					AutoSize = true
				};
				tl.Controls.Add(new Label());
				tl.Controls.Add(button3);
				form.Controls.Add(tl);
				form.AcceptButton = button3;
				if (form.ShowDialog(this) == DialogResult.OK)
				{
					List<string> list = (from x in pat.Text.Replace("，", ",").Split(',')
						select x.Trim() into x
						where x.Length > 0
						select (x.Length <= 2) ? x : x.Substring(0, 2)).ToList();
					if (list.Count != 0)
					{
						shiftRule.Name = nm.Text.Trim();
						shiftRule.Pattern = list;
						shiftRule.Start = dateTimePicker.Value.ToString("yyyy-MM-dd");
						shiftRule.Show = checkBox.Checked;
						shiftRule.SkipHoliday = checkBox2.Checked;
						if (shiftRule.Show)
						{
							foreach (ShiftRule shift in Plus.D.Shifts)
							{
								if (shift != shiftRule)
								{
									shift.Show = false;
								}
							}
						}
						if (r0 == null)
						{
							Plus.D.Shifts.Add(shiftRule);
						}
						Plus.Save();
						Fill();
					}
				}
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
		void Fill()
		{
			lv.Items.Clear();
			foreach (ShiftRule r in Plus.D.Shifts)
			{
				lv.Items.Add(new ListViewItem(new string[5]
				{
					r.Name,
					string.Join(" ", r.Pattern),
					r.Start,
					r.Show ? "显示" : "",
					string.Join(" ", from i in Enumerable.Range(0, 14)
						select DateTime.Today.AddDays(i) into d
						select $"{d.Day}{r.LabelOn(d)}")
				})
				{
					Tag = r
				});
			}
		}
	}

	private TabPage BuildCourse()
	{
		TabPage tabPage = new TabPage("课程表");
		FlowLayoutPanel flowLayoutPanel = Bar();
		DateTimePicker start = Date(DateTime.TryParse(Plus.D.TermStart, out var result) ? result : DateTime.Today);
		NumericUpDown weeks = new NumericUpDown
		{
			Minimum = 1m,
			Maximum = 30m,
			Value = Math.Clamp(Plus.D.TermWeeks, 1, 30),
			Width = 60
		};
		NumericUpDown wk = new NumericUpDown
		{
			Minimum = 1m,
			Maximum = 30m,
			Width = 60
		};
		Button button = B("添加课程");
		Button button2 = B("上课时间…");
		Button button3 = B("删除");
		flowLayoutPanel.Controls.AddRange(new Control[11]
		{
			L("第 1 周的周一"),
			start,
			L("共"),
			weeks,
			L("周"),
			L("查看第"),
			wk,
			L("周"),
			button,
			button3,
			button2
		});
		ListView grid = new ListView
		{
			View = View.Details,
			FullRowSelect = true,
			GridLines = true,
			Dock = DockStyle.Fill,
			MultiSelect = false
		};
		grid.Columns.Add("节次", 90);
		string[] array = new string[7] { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
		foreach (string text in array)
		{
			grid.Columns.Add(text, 105);
		}
		Course selCourse = null;
		start.ValueChanged += (object? _, EventArgs _) =>
		{
			Save();
			wk.Value = Math.Max(1, Plus.TeachWeek(DateTime.Today));
			Fill();
		};
		weeks.ValueChanged += (object? _, EventArgs _) =>
		{
			Save();
		};
		wk.ValueChanged += (object? _, EventArgs _) =>
		{
			Fill();
		};
		grid.MouseClick += (object? _, MouseEventArgs e) =>
		{
			ListViewHitTestInfo listViewHitTestInfo = grid.HitTest(e.Location);
			if (listViewHitTestInfo.Item != null && listViewHitTestInfo.SubItem != null)
			{
				int col = listViewHitTestInfo.Item.SubItems.IndexOf(listViewHitTestInfo.SubItem);
				int per = listViewHitTestInfo.Item.Index + 1;
				selCourse = ((col >= 1) ? Plus.D.Courses.FirstOrDefault((Course x) => x.Weekday == col && x.From <= per && x.To >= per && x.InWeek((int)wk.Value)) : null);
			}
		};
		grid.DoubleClick += (object? _, EventArgs _) =>
		{
			Point point = grid.PointToClient(System.Windows.Forms.Cursor.Position);
			ListViewHitTestInfo listViewHitTestInfo = grid.HitTest(point);
			if (listViewHitTestInfo.Item != null && listViewHitTestInfo.SubItem != null)
			{
				int num = listViewHitTestInfo.Item.SubItems.IndexOf(listViewHitTestInfo.SubItem);
				if (num >= 1)
				{
					EditC(selCourse, num, listViewHitTestInfo.Item.Index + 1);
				}
			}
		};
		button.Click += (object? _, EventArgs _) =>
		{
			EditC(null, 1, 1);
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			if (selCourse != null && MessageBox.Show(this, "删除课程「" + selCourse.Name + "」？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				Plus.D.Courses.Remove(selCourse);
				selCourse = null;
				Plus.Save();
				Fill();
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			string text2 = Prompt("上课时间", "每节课的上课时间，用逗号分隔（节数 = 时间个数）：", string.Join(",", Plus.D.Periods));
			if (text2.Trim().Length != 0)
			{
				List<string> list = (from x in text2.Replace("，", ",").Split(',')
					select x.Trim() into x
					where TimeSpan.TryParse(x, out var _)
					select x).ToList();
				if (list.Count != 0)
				{
					Plus.D.Periods = list;
					Plus.Save();
					Fill();
				}
			}
		};
		wk.Value = Math.Max(1, Math.Min(30, (Plus.TeachWeek(DateTime.Today) == 0) ? 1 : Plus.TeachWeek(DateTime.Today)));
		Fill();
		tabPage.Controls.Add(grid);
		tabPage.Controls.Add(Info("双击格子添加或编辑课程；单击选中后可删除。" + (S.CourseRemind ? $"上课前 {S.CourseAhead} 分钟提醒。" : "") + "日历面板标题旁显示“第 N 教学周”。"));
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void EditC(Course c0, int wd, int per)
		{
			Course course = c0 ?? new Course
			{
				Weekday = Math.Max(1, wd),
				From = Math.Max(1, per),
				To = Math.Max(1, per) + 1
			};
			using Form form = new Form
			{
				Text = ((c0 == null) ? "添加课程" : "编辑课程"),
				FormBorderStyle = FormBorderStyle.FixedDialog,
				MaximizeBox = false,
				MinimizeBox = false,
				StartPosition = FormStartPosition.CenterParent,
				AutoScaleMode = AutoScaleMode.Dpi,
				Font = Font,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ShowInTaskbar = false
			};
			TableLayoutPanel tl = new TableLayoutPanel
			{
				AutoSize = true,
				ColumnCount = 2,
				Padding = new Padding(10),
				Dock = DockStyle.Fill
			};
			TextBox textBox = new TextBox
			{
				Text = course.Name,
				Width = 240
			};
			TextBox textBox2 = new TextBox
			{
				Text = course.Place,
				Width = 240
			};
			TextBox textBox3 = new TextBox
			{
				Text = course.Teacher,
				Width = 240
			};
			ComboBox comboBox = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = 80
			};
			comboBox.Items.AddRange(new object[7] { "周一", "周二", "周三", "周四", "周五", "周六", "周日" });
			comboBox.SelectedIndex = course.Weekday - 1;
			NumericUpDown numericUpDown = new NumericUpDown
			{
				Minimum = 1m,
				Maximum = 20m,
				Value = Math.Clamp(course.From, 1, 20),
				Width = 60
			};
			NumericUpDown numericUpDown2 = new NumericUpDown
			{
				Minimum = 1m,
				Maximum = 20m,
				Value = Math.Clamp(course.To, 1, 20),
				Width = 60
			};
			TextBox textBox4 = new TextBox
			{
				Text = course.Weeks,
				Width = 240
			};
			FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
			{
				AutoSize = true
			};
			flowLayoutPanel2.Controls.AddRange(new Control[6]
			{
				comboBox,
				new Label
				{
					Text = "第",
					AutoSize = true,
					Margin = new Padding(6, 7, 2, 0)
				},
				numericUpDown,
				new Label
				{
					Text = "到",
					AutoSize = true,
					Margin = new Padding(2, 7, 2, 0)
				},
				numericUpDown2,
				new Label
				{
					Text = "节",
					AutoSize = true,
					Margin = new Padding(2, 7, 2, 0)
				}
			});
			Row("课程", textBox);
			Row("教室", textBox2);
			Row("老师", textBox3);
			Row("时间", flowLayoutPanel2);
			Row("上课周", textBox4);
			tl.Controls.Add(new Label());
			tl.Controls.Add(new Label
			{
				AutoSize = true,
				ForeColor = Color.DimGray,
				Text = "如 1-16、1-8,10-16、1-16单、2-16双"
			});
			Button button4 = new Button
			{
				Text = "保存",
				DialogResult = DialogResult.OK,
				AutoSize = true
			};
			tl.Controls.Add(new Label());
			tl.Controls.Add(button4);
			form.Controls.Add(tl);
			form.AcceptButton = button4;
			if (form.ShowDialog(this) == DialogResult.OK && textBox.Text.Trim().Length != 0)
			{
				course.Name = textBox.Text.Trim();
				course.Place = textBox2.Text.Trim();
				course.Teacher = textBox3.Text.Trim();
				course.Weekday = comboBox.SelectedIndex + 1;
				course.From = Math.Min((int)numericUpDown.Value, (int)numericUpDown2.Value);
				course.To = Math.Max((int)numericUpDown.Value, (int)numericUpDown2.Value);
				course.Weeks = textBox4.Text.Trim();
				if (c0 == null)
				{
					Plus.D.Courses.Add(course);
				}
				Plus.Save();
				Fill();
			}
			void Row(string l, Control x)
			{
				tl.Controls.Add(new Label
				{
					Text = l,
					AutoSize = true,
					Margin = new Padding(3, 7, 8, 3)
				});
				tl.Controls.Add(x);
			}
		}
		void Fill()
		{
			grid.BeginUpdate();
			grid.Items.Clear();
			int w = (int)wk.Value;
			for (int j = 1; j <= Plus.D.Periods.Count; j++)
			{
				ListViewItem listViewItem = new ListViewItem($"第{j}节 {Plus.D.Periods[j - 1]}");
				int d;
				for (d = 1; d <= 7; d++)
				{
					Course course = Plus.D.Courses.FirstOrDefault((Course x) => x.Weekday == d && x.From <= j && x.To >= j && x.InWeek(w));
					ListViewItem.ListViewSubItemCollection subItems = listViewItem.SubItems;
					string? text2;
					if (course == null)
					{
						text2 = "";
					}
					else
					{
						text2 = ((course.From == j) ? (course.Name + ((course.Place.Length > 0) ? ("@" + course.Place) : "")) : "〃");
					}
					subItems.Add(text2);
				}
				grid.Items.Add(listViewItem);
			}
			grid.EndUpdate();
		}
		void Save()
		{
			Plus.D.TermStart = start.Value.ToString("yyyy-MM-dd");
			Plus.D.TermWeeks = (int)weeks.Value;
			Plus.Save();
		}
	}

	private TabPage BuildExport()
	{
		TabPage tabPage = new TabPage("打印导出");
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			ColumnCount = 1,
			Padding = new Padding(10)
		};
		DateTimePicker month = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy年M月",
			ShowUpDown = true,
			Width = 110
		};
		Button button = B("打印月历…");
		CheckBox lunar = new CheckBox
		{
			Text = "带农历",
			Checked = true,
			AutoSize = true,
			Margin = new Padding(8, 6, 3, 0)
		};
		CheckBox evs = new CheckBox
		{
			Text = "带日程",
			Checked = true,
			AutoSize = true,
			Margin = new Padding(8, 6, 3, 0)
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true
		};
		flowLayoutPanel.Controls.AddRange(new Control[4] { month, lunar, evs, button });
		DateTimePicker a = Date(DateTime.Today);
		DateTimePicker b = Date(DateTime.Today.AddMonths(3));
		Button button2 = B("导出 Excel…");
		Button button3 = B("导出 CSV…");
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true
		};
		flowLayoutPanel2.Controls.AddRange(new Control[6]
		{
			L("从"),
			a,
			L("到"),
			b,
			button2,
			button3
		});
		Button button4 = B("导出 ICS 文件…");
		CheckBox priv = new CheckBox
		{
			Text = "包含私密日程",
			AutoSize = true,
			Margin = new Padding(8, 6, 3, 0)
		};
		FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel
		{
			AutoSize = true
		};
		flowLayoutPanel3.Controls.AddRange(new Control[2] { button4, priv });
		tableLayoutPanel.Controls.Add(H("打印月历（选“Microsoft Print to PDF”即可存成 PDF）"));
		tableLayoutPanel.Controls.Add(flowLayoutPanel);
		tableLayoutPanel.Controls.Add(H("导出日程到 Excel（按天展开，含节假日）"));
		tableLayoutPanel.Controls.Add(flowLayoutPanel2);
		tableLayoutPanel.Controls.Add(H("发布成 ICS（其他日历软件订阅 / 导入）"));
		tableLayoutPanel.Controls.Add(flowLayoutPanel3);
		tableLayoutPanel.Controls.Add(new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray,
			MaximumSize = new Size(760, 0),
			Text = "在设置 → 百宝箱 里打开“自动发布 ICS”后，日程变化时会自动更新到指定文件；开了 WebDAV 同步时还会上传到网盘的 longrili.ics，用网盘的分享链接就能让手机日历、Outlook 等订阅。"
		});
		button.Click += (object? _, EventArgs _) =>
		{
			PrintMonth(month.Value, lunar.Checked, evs.Checked);
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			Export(a.Value, b.Value, excel: true);
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			Export(a.Value, b.Value, excel: false);
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Filter = "iCalendar (*.ics)|*.ics",
				FileName = "任我行日历.ics"
			};
			if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				File.WriteAllText(saveFileDialog.FileName, BuildIcs(priv.Checked), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				MessageBox.Show(this, "已导出。", "任我行日历");
			}
		};
		tabPage.Controls.Add(tableLayoutPanel);
		return tabPage;
		static Label H(string x)
		{
			return new Label
			{
				Text = x,
				AutoSize = true,
				ForeColor = Color.FromArgb(0, 95, 184),
				Margin = new Padding(3, 12, 3, 4)
			};
		}
	}

	public static string Prompt(string title, string text, string def)
	{
		using Form form = new Form
		{
			Text = title,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			StartPosition = FormStartPosition.CenterScreen,
			AutoScaleMode = AutoScaleMode.Dpi,
			Font = new Font(UiFont.Name, 9.5f),
			ClientSize = new Size(520, 110),
			ShowInTaskbar = false,
			TopMost = true
		};
		Label label = new Label
		{
			Text = text,
			AutoSize = true,
			Location = new Point(10, 10)
		};
		TextBox textBox = new TextBox
		{
			Text = def,
			Bounds = new Rectangle(12, 36, 494, 26)
		};
		Button button = new Button
		{
			Text = "确定",
			DialogResult = DialogResult.OK,
			Bounds = new Rectangle(340, 72, 80, 28)
		};
		Button button2 = new Button
		{
			Text = "取消",
			DialogResult = DialogResult.Cancel,
			Bounds = new Rectangle(426, 72, 80, 28)
		};
		form.Controls.AddRange(new Control[4] { label, textBox, button, button2 });
		form.AcceptButton = button;
		form.CancelButton = button2;
		return (form.ShowDialog() == DialogResult.OK) ? textBox.Text : "";
	}

	public static string BuildIcs(bool includePrivate)
	{
		StringBuilder stringBuilder = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Longrili//CN\r\nCALSCALE:GREGORIAN\r\nX-WR-CALNAME:任我行日历\r\n");
		foreach (CalEvent item in EventStore.All)
		{
			if (includePrivate || !item.Private)
			{
				stringBuilder.Append(Dav.VEvent(item, wrap: false));
			}
		}
		return stringBuilder.Append("END:VCALENDAR\r\n").ToString();
	}

	private void PrintMonth(DateTime m, bool lunar, bool evs)
	{
		using PrintDocument printDocument = new PrintDocument
		{
			DocumentName = $"任我行日历 {m:yyyy年M月}"
		};
		printDocument.DefaultPageSettings.Landscape = true;
		printDocument.PrintPage += (object _, PrintPageEventArgs e) =>
		{
			Theme t = new Theme
			{
				Back = Color.White,
				Card = Color.White,
				Text = Color.Black,
				Sub = Color.DimGray,
				Dim = Color.Gray,
				Accent = Color.FromArgb(30, 120, 70),
				AccentText = Color.White,
				Festival = Color.FromArgb(200, 70, 20),
				Weekend = Color.FromArgb(200, 40, 40),
				Off = Color.FromArgb(40, 140, 70),
				Work = Color.FromArgb(200, 100, 30),
				Line = Color.LightGray,
				Hover = Color.WhiteSmoke
			};
			Rectangle marginBounds = e.MarginBounds;
			MonthPainter.Draw(e.Graphics, new RectangleF(marginBounds.X, marginBounds.Y, marginBounds.Width, (float)marginBounds.Height * (evs ? 0.78f : 1f)), m.Year, m.Month, t, small: false, S.WeekStartsMonday, lunar);
			if (evs)
			{
				List<string> list = new List<string>();
				DateTime d = new DateTime(m.Year, m.Month, 1);
				while (d.Month == m.Month)
				{
					foreach (CalEvent item in EventStore.On(d))
					{
						list.Add($"{d.Day}日 {(string.IsNullOrEmpty(item.Time) ? "" : (item.Time + " "))}{(item.Private ? "私密日程" : item.Title)}");
					}
					d = d.AddDays(1.0);
				}
				using Font font = new Font(UiFont.Name, 8.5f);
				e.Graphics.DrawString(string.Join("    ", list), font, Brushes.Black, new RectangleF(marginBounds.X, (float)marginBounds.Y + (float)marginBounds.Height * 0.8f, marginBounds.Width, (float)marginBounds.Height * 0.2f));
			}
		};
		using PrintDialog printDialog = new PrintDialog
		{
			Document = printDocument,
			UseEXDialog = true
		};
		if (printDialog.ShowDialog(this) == DialogResult.OK)
		{
			try
			{
				printDocument.Print();
				return;
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, "打印失败：" + ex.Message, "任我行日历");
				return;
			}
		}
	}

	private void Export(DateTime a, DateTime b, bool excel)
	{
		if (b < a)
		{
			DateTime dateTime = b;
			b = a;
			a = dateTime;
		}
		List<string[]> list = new List<string[]>();
		list.Add(new string[7] { "日期", "星期", "农历", "节假日", "时间", "日程", "重复" });
		List<string[]> list2 = list;
		DateTime dateTime2 = a.Date;
		while (dateTime2 <= b.Date)
		{
			Holidays.Info info = Holidays.Get(dateTime2);
			string text;
			if (info == null)
			{
				text = "";
			}
			else
			{
				text = (info.OffDay ? (info.Name + "放假") : (info.Name + "调休上班"));
			}
			string text2 = (Lunar.InRange(dateTime2) ? (Lunar.Get(dateTime2).MonthText + Lunar.Get(dateTime2).DayText) : "");
			List<CalEvent> list3 = EventStore.On(dateTime2);
			if (list3.Count == 0 && text.Length > 0)
			{
				list2.Add(new string[7]
				{
					dateTime2.ToString("yyyy-MM-dd"),
					Lunar.WeekNames[(int)dateTime2.DayOfWeek],
					text2,
					text,
					"",
					"",
					""
				});
			}
			foreach (CalEvent item in list3)
			{
				list2.Add(new string[7]
				{
					dateTime2.ToString("yyyy-MM-dd"),
					Lunar.WeekNames[(int)dateTime2.DayOfWeek],
					text2,
					text,
					string.IsNullOrEmpty(item.Time) ? "全天" : item.Time,
					item.Private ? "私密日程" : item.Title,
					item.RepeatText
				});
			}
			dateTime2 = dateTime2.AddDays(1.0);
		}
		using SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = (excel ? "Excel 工作簿 (*.xlsx)|*.xlsx" : "CSV (*.csv)|*.csv"),
			FileName = $"任我行日历日程_{a:yyyyMMdd}-{b:yyyyMMdd}" + (excel ? ".xlsx" : ".csv")
		};
		if (saveFileDialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		try
		{
			if (excel)
			{
				Xlsx.Write(saveFileDialog.FileName, "日程", list2);
			}
			else
			{
				File.WriteAllText(saveFileDialog.FileName, string.Join("\r\n", list2.Select((string[] r) => string.Join(",", r.Select((string c) => "\"" + c.Replace("\"", "\"\"") + "\"")))), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			}
			MessageBox.Show(this, $"已导出 {list2.Count - 1} 行。", "任我行日历");
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "导出失败：" + ex.Message, "任我行日历");
		}
	}

	private static ComboBox Combo(IEnumerable<string> items, int w, int sel = 0)
	{
		ComboBox comboBox = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = w
		};
		foreach (string item in items)
		{
			comboBox.Items.Add(item);
		}
		comboBox.SelectedIndex = Math.Clamp(sel, 0, comboBox.Items.Count - 1);
		return comboBox;
	}

	private TabPage BuildDocs()
	{
		TabPage tabPage = new TabPage("证件到期");
		FlowLayoutPanel flowLayoutPanel = Bar();
		ComboBox kind = new ComboBox
		{
			Width = 110
		};
		string[] kinds = DocItem.Kinds;
		foreach (string item in kinds)
		{
			kind.Items.Add(item);
		}
		kind.Text = DocItem.Kinds[0];
		TextBox name = new TextBox
		{
			Width = 150
		};
		DateTimePicker exp = Date(DateTime.Today.AddYears(1));
		TextBox ah = new TextBox
		{
			Width = 70
		};
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(name, "名称（如：我的护照）");
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(ah, S.DocAheads);
		}
		catch
		{
		}
		Button button = B("添加");
		Button button2 = B("保存修改");
		Button button3 = B("删除");
		flowLayoutPanel.Controls.AddRange(new Control[9]
		{
			kind,
			name,
			L("到期日"),
			exp,
			L("提前(天)"),
			ah,
			button,
			button2,
			button3
		});
		ListView lv = List(("名称", 180), ("类型", 100), ("到期日", 110), ("剩余", 110), ("提前提醒（天）", 110));
		button.Click += (object? _, EventArgs _) =>
		{
			Plus.D.Docs.Add(Read(new DocItem()));
			Plus.Save();
			name.Text = "";
			Fill();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is DocItem d)
			{
				Read(d);
				Plus.Save();
				Fill();
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is DocItem docItem)
			{
				Plus.D.Docs.Remove(docItem);
				Tomb.Add(S, "doc", docItem.Id);
				Plus.Save();
				Fill();
			}
		};
		lv.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count != 0 && lv.SelectedItems[0].Tag is DocItem docItem)
			{
				kind.Text = docItem.Kind;
				name.Text = docItem.Name;
				ah.Text = docItem.Aheads;
				DateTime? expireDate = docItem.ExpireDate;
				if (expireDate.HasValue)
				{
					DateTime valueOrDefault = expireDate.GetValueOrDefault();
					try
					{
						exp.Value = valueOrDefault;
					}
					catch
					{
					}
				}
			}
		};
		Fill();
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(Info($"到期前 {S.DocAheads} 天和当天的 {S.DocTime} 提醒（弹窗 + 语音）。某一项想换提前天数，就在“提前(天)”里填，如“60,30,7”。只保存名称和到期日，不保存证件号码。"));
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Fill()
		{
			lv.Items.Clear();
			foreach (DocItem item2 in Plus.D.Docs.OrderBy((DocItem x) => x.Expire))
			{
				DateTime? expireDate = item2.ExpireDate;
				int num;
				if (expireDate.HasValue)
				{
					DateTime valueOrDefault = expireDate.GetValueOrDefault();
					num = (valueOrDefault - DateTime.Today).Days;
				}
				else
				{
					num = 0;
				}
				int num2 = num;
				ListViewItem listViewItem = new ListViewItem(new string[5]
				{
					(item2.Name.Length > 0) ? item2.Name : item2.Kind,
					item2.Kind,
					item2.Expire,
					(num2 > 0) ? $"还有 {num2} 天" : ((num2 == 0) ? "今天到期" : $"已过期 {-num2} 天"),
					string.IsNullOrWhiteSpace(item2.Aheads) ? (S.DocAheads + "（默认）") : item2.Aheads
				})
				{
					Tag = item2
				};
				if (num2 <= 30)
				{
					listViewItem.ForeColor = Color.Firebrick;
				}
				lv.Items.Add(listViewItem);
			}
		}
		DocItem Read(DocItem d)
		{
			d.Kind = ((kind.Text.Trim().Length > 0) ? kind.Text.Trim() : "其他");
			d.Name = name.Text.Trim();
			d.Expire = exp.Value.ToString("yyyy-MM-dd");
			d.Aheads = string.Join(",", Life.Aheads(ah.Text));
			return d;
		}
	}

	private TabPage BuildPay()
	{
		TabPage tabPage = new TabPage("发薪还款");
		FlowLayoutPanel flowLayoutPanel = Bar();
		ComboBox kind = Combo(PayItem.KindNames, 70);
		TextBox name = new TextBox
		{
			Width = 130
		};
		ComboBox rule = Combo(PayItem.RuleNames, 150);
		NumericUpDown day = new NumericUpDown
		{
			Minimum = 1m,
			Maximum = 31m,
			Value = 10m,
			Width = 50
		};
		ComboBox adj = Combo(PayItem.AdjustNames, 200);
		NumericUpDown ah = new NumericUpDown
		{
			Minimum = -1m,
			Maximum = 30m,
			Value = -1m,
			Width = 50
		};
		TextBox note = new TextBox
		{
			Width = 120
		};
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(name, "如：工资、房贷、信用卡");
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(note, "备注（如金额）");
		}
		catch
		{
		}
		Button button = B("添加");
		Button button2 = B("保存修改");
		Button button3 = B("删除");
		flowLayoutPanel.Controls.AddRange(new Control[12]
		{
			kind,
			name,
			rule,
			L("N ="),
			day,
			adj,
			L("提前(天，-1=默认)"),
			ah,
			note,
			button,
			button2,
			button3
		});
		rule.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			Sync();
		};
		Sync();
		ListView lv = List(("名称", 140), ("类型", 60), ("规则", 220), ("下一次", 150), ("剩余", 90), ("备注", 140));
		button.Click += (object? _, EventArgs _) =>
		{
			Plus.D.Pays.Add(Read(new PayItem()));
			Plus.Save();
			name.Text = "";
			note.Text = "";
			Fill();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is PayItem x)
			{
				Read(x);
				Plus.Save();
				Fill();
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is PayItem payItem)
			{
				Plus.D.Pays.Remove(payItem);
				Tomb.Add(S, "pay", payItem.Id);
				Plus.Save();
				Fill();
			}
		};
		lv.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count != 0 && lv.SelectedItems[0].Tag is PayItem payItem)
			{
				kind.SelectedIndex = Math.Clamp(payItem.Kind, 0, 2);
				name.Text = payItem.Name;
				rule.SelectedIndex = Math.Clamp(payItem.Rule, 0, 2);
				day.Value = Math.Clamp(payItem.Day, 1, 31);
				adj.SelectedIndex = Math.Clamp(payItem.Adjust, 0, 2);
				ah.Value = Math.Clamp(payItem.Ahead, -1, 30);
				note.Text = payItem.Note;
				Sync();
			}
		};
		Fill();
		tabPage.Controls.Add(lv);
		tabPage.Controls.Add(Info($"按法定节假日和调休算工作日（没有的月份按 31 号算到月底）。默认提前 {S.PayAhead} 天和当天的 {S.PayTime} 提醒。"));
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Fill()
		{
			lv.Items.Clear();
			foreach (PayItem pay in Plus.D.Pays)
			{
				DateTime dateTime = pay.Next(DateTime.Today);
				int days = (dateTime - DateTime.Today).Days;
				lv.Items.Add(new ListViewItem(new string[6]
				{
					pay.Name,
					PayItem.KindNames[Math.Clamp(pay.Kind, 0, 2)],
					pay.RuleText,
					$"{dateTime:yyyy-MM-dd} {Lunar.WeekNames[(int)dateTime.DayOfWeek]}",
					(days == 0) ? "今天" : $"{days} 天后",
					pay.Note
				})
				{
					Tag = pay
				});
			}
		}
		PayItem Read(PayItem x)
		{
			x.Kind = kind.SelectedIndex;
			x.Name = ((name.Text.Trim().Length > 0) ? name.Text.Trim() : (PayItem.KindNames[kind.SelectedIndex] + "日"));
			x.Rule = rule.SelectedIndex;
			x.Day = (int)day.Value;
			x.Adjust = adj.SelectedIndex;
			x.Ahead = (int)ah.Value;
			x.Note = note.Text.Trim();
			return x;
		}
		void Sync()
		{
			day.Enabled = rule.SelectedIndex == 0;
			adj.Enabled = rule.SelectedIndex != 1;
		}
	}

	private TabPage BuildBaby()
	{
		TabPage tabPage = new TabPage("宝宝孕期");
		FlowLayoutPanel flowLayoutPanel = Bar();
		ComboBox kind = Combo(new string[2] { "宝宝（出生日）", "孕期（末次月经第一天）" }, 170);
		TextBox name = new TextBox
		{
			Width = 100,
			Text = "宝宝"
		};
		DateTimePicker d0 = Date(DateTime.Today);
		CheckBox vac = new CheckBox
		{
			Text = "疫苗/产检提醒",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(6, 6, 3, 0)
		};
		CheckBox show = new CheckBox
		{
			Text = "日历上显示",
			AutoSize = true,
			Checked = true,
			Margin = new Padding(6, 6, 3, 0)
		};
		Button button = B("添加");
		Button button2 = B("保存修改");
		Button button3 = B("删除");
		flowLayoutPanel.Controls.AddRange(new Control[9]
		{
			kind,
			name,
			L("日期"),
			d0,
			vac,
			show,
			button,
			button2,
			button3
		});
		ListView lv = List(("名称", 110), ("现在", 260), ("接下来（常规时间表）", 470));
		button.Click += (object? _, EventArgs _) =>
		{
			Plus.D.Babies.Add(Read(new BabyItem()));
			Plus.Save();
			Fill();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is BabyItem b)
			{
				Read(b);
				Plus.Save();
				Fill();
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count > 0 && lv.SelectedItems[0].Tag is BabyItem babyItem)
			{
				Plus.D.Babies.Remove(babyItem);
				Tomb.Add(S, "baby", babyItem.Id);
				Plus.Save();
				Fill();
			}
		};
		lv.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			if (lv.SelectedItems.Count != 0 && lv.SelectedItems[0].Tag is BabyItem babyItem)
			{
				kind.SelectedIndex = Math.Clamp(babyItem.Kind, 0, 1);
				name.Text = babyItem.Name;
				vac.Checked = ((babyItem.Kind == 0) ? babyItem.Vaccine : babyItem.Checkup);
				show.Checked = babyItem.Show;
				DateTime? day = babyItem.Day0;
				if (day.HasValue)
				{
					DateTime valueOrDefault = day.GetValueOrDefault();
					try
					{
						d0.Value = valueOrDefault;
					}
					catch
					{
					}
				}
			}
		};
		Fill();
		tabPage.Controls.Add(lv);
		string text = ((S.BabyVaccine || S.BabyCheckup) ? ($"提醒：提前 {S.BabyAhead} 天和当天 {S.BabyTime}" + (S.BabyVaccine ? "" : "（疫苗提醒在设置里关着）") + (S.BabyCheckup ? "" : "（产检提醒在设置里关着）") + "。") : "疫苗和产检提醒默认关闭，可在 设置 → 生活助手 里打开。");
		tabPage.Controls.Add(new Label
		{
			Dock = DockStyle.Bottom,
			AutoSize = false,
			Height = 58,
			ForeColor = Color.DimGray,
			Padding = new Padding(6, 4, 6, 0),
			Text = text + "\n疫苗：国家免疫规划疫苗儿童免疫程序（2026 年版）。各地可能另有安排（如乙脑、甲肝选灭活疫苗时剂次不同），仅供参考，以接种门诊安排为准。\n产检：常规时间表参考中华医学会《孕前和孕期保健指南》，仅供参考，以医生安排为准。"
		});
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
		void Fill()
		{
			lv.Items.Clear();
			foreach (BabyItem baby in Plus.D.Babies)
			{
				ListView.ListViewItemCollection items = lv.Items;
				string[] array = new string[3] { baby.Name, null, null };
				DateTime? day = baby.Day0;
				object obj;
				if (day.HasValue)
				{
					DateTime valueOrDefault = day.GetValueOrDefault();
					obj = ((baby.Kind == 0) ? Life.AgeText(valueOrDefault, DateTime.Today) : Life.PregText(valueOrDefault, DateTime.Today));
				}
				else
				{
					obj = "";
				}
				array[1] = (string)obj;
				array[2] = NextPlan(baby);
				items.Add(new ListViewItem(array)
				{
					Tag = baby
				});
			}
		}
		static string NextPlan(BabyItem b)
		{
			DateTime? day = b.Day0;
			if (!day.HasValue)
			{
				return "";
			}
			DateTime valueOrDefault = day.GetValueOrDefault();
			DateTime today = DateTime.Today;
			if (b.Kind != 0)
			{
				(int, int, string)[] checkups = Life.Checkups;
				for (int i = 0; i < checkups.Length; i++)
				{
					(int, int, string) tuple = checkups[i];
					int item = tuple.Item1;
					int item2 = tuple.Item2;
					string item3 = tuple.Item3;
					DateTime dateTime = valueOrDefault.AddDays(item * 7);
					if (dateTime >= today || valueOrDefault.AddDays(item2 * 7 + 6) >= today)
					{
						return $"孕 {item}～{item2} 周（{dateTime:M月d日}起）：{item3}";
					}
				}
				return $"预产期 {valueOrDefault.AddDays(280.0):yyyy-MM-dd}";
			}
			(int, string)[] vaccines = Life.Vaccines;
			for (int i = 0; i < vaccines.Length; i++)
			{
				(int, string) tuple2 = vaccines[i];
				int item4 = tuple2.Item1;
				string item5 = tuple2.Item2;
				DateTime dateTime2 = valueOrDefault.AddMonths(item4);
				if (dateTime2 >= today)
				{
					return $"{dateTime2:yyyy-MM-dd}（{((item4 < 24) ? (item4 + " 月龄") : (item4 / 12 + " 周岁"))}）{item5}";
				}
			}
			return "国家免疫规划程序已完成";
		}
		BabyItem Read(BabyItem b)
		{
			b.Kind = kind.SelectedIndex;
			b.Name = ((name.Text.Trim().Length > 0) ? name.Text.Trim() : "宝宝");
			b.Date = d0.Value.ToString("yyyy-MM-dd");
			bool vaccine = (b.Checkup = vac.Checked);
			b.Vaccine = vaccine;
			b.Show = show.Checked;
			return b;
		}
	}
}
