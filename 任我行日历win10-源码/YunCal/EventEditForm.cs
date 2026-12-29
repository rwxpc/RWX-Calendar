using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

public sealed class EventEditForm : Form, IThemeAware
{
	private sealed class Opt
	{
		public readonly int M;

		public Opt(int m)
		{
			M = m;
		}

		public override string ToString()
		{
			return ChoiceText(M);
		}
	}

	public static readonly int[] Choices = new int[10] { 0, 5, 10, 15, 30, 60, 120, 1440, 2880, 10080 };

	/// <summary>提醒选项中的特殊标记：仅在法定工作日提醒（含调休上班，周末与法定节假日不提醒）。
	/// 与提前分钟数并存于 CalEvent.Reminders 列表；不填任何提前量时按“到点提醒”处理。</summary>
	public const int WorkdayOnly = -3;

	public bool Deleted { get; private set; }

	/// <summary>提醒列表里是否勾选了「法定工作日」。</summary>
	public static bool IsWorkdayOnly(System.Collections.Generic.List<int> reminders)
	{
		return reminders != null && reminders.Contains(WorkdayOnly);
	}

	public static string ChoiceText(int m)
	{
		if (m == WorkdayOnly)
		{
			return "法定工作日";
		}
		if (m != 0)
		{
			return "提前 " + AppCore.AheadText(m);
		}
		return "到点提醒";
	}

	public EventEditForm(AppSettings S, CalEvent ev)
	{
		EventEditForm eventEditForm = this;
		Text = "编辑日程";
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = (MinimizeBox = false);
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9.5f);
		UiTheme.Apply(this);
		TopMost = true;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		TableLayoutPanel tl = new TableLayoutPanel
		{
			AutoSize = true,
			ColumnCount = 2,
			Padding = new Padding(12),
			Dock = DockStyle.Fill
		};
		tl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		tl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		TextBox title = new TextBox
		{
			Text = ev.Title,
			Width = 300
		};
		DateTimePicker date = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "yyyy-MM-dd",
			Width = 130,
			Value = ((ev.Date == default(DateTime)) ? DateTime.Today : ev.Date)
		};
		CheckBox allDay = new CheckBox
		{
			Text = "全天",
			AutoSize = true,
			Checked = string.IsNullOrEmpty(ev.Time),
			Margin = new Padding(8, 5, 3, 0)
		};
		DateTimePicker time = new DateTimePicker
		{
			Format = DateTimePickerFormat.Custom,
			CustomFormat = "HH:mm",
			ShowUpDown = true,
			Width = 80
		};
		time.Value = DateTime.Today + (TimeSpan.TryParse(ev.Time, out var result) ? result : new TimeSpan(9, 0, 0));
		time.Enabled = !allDay.Checked;
		allDay.CheckedChanged += (object? _, EventArgs _) =>
		{
			time.Enabled = !allDay.Checked;
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			Margin = new Padding(0)
		};
		flowLayoutPanel.Controls.AddRange(new Control[3] { date, time, allDay });
		ComboBox rep = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 140
		};
		rep.Items.AddRange(new object[6] { "不重复", "每天", "每周", "每月", "每年", "每年(农历)" });
		if (S.EvWorkday || ev.Repeat == Repeat.Workday)
		{
			rep.Items.Add("法定工作日（含调休上班）");
		}
		rep.SelectedIndex = Math.Min((int)ev.Repeat, rep.Items.Count - 1);
		Row("标题", title);
		Row("时间", flowLayoutPanel);
		Row("重复", rep);
		CheckedListBox rem = null;
		CheckBox persist = null;
		if (S.EvMulti)
		{
			rem = new CheckedListBox
			{
				CheckOnClick = true,
				Width = 300,
				Height = 120,
				MultiColumn = true,
				ColumnWidth = 145,
				IntegralHeight = false
			};
			List<int> list = ((ev.Reminders != null && ev.Reminders.Count > 0) ? ev.Reminders : ((S.EventAhead > 0) ? new List<int> { 0, S.EventAhead } : new List<int> { 0 }));
			List<int> options = (from x in Choices.Union(list)
				where x >= 0
				orderby x
				select x).ToList();
			// 提醒选项统一追加「法定工作日」（仅工作日提醒，含调休上班）
			options.Add(WorkdayOnly);
			foreach (int item in options)
			{
				rem.Items.Add(new Opt(item), list.Contains(item));
			}
			Row("提醒（可多选）", rem);
			tl.Controls.Add(new Label());
			tl.Controls.Add(new Label
			{
				AutoSize = true,
				ForeColor = Color.DimGray,
				MaximumSize = new Size(320, 0),
				Text = "全天日程在设置里的“节日提醒时间”提醒。一条都不勾 = 不提醒。勾选“法定工作日”= 只在法定工作日（含调休上班）提醒。"
			});
			if (S.EvPersist)
			{
				persist = new CheckBox
				{
					Text = $"持续提醒，直到点“知道了”（每 {S.PersistEvery} 分钟一次，最长 {S.PersistMax} 分钟）",
					AutoSize = true,
					Checked = ev.Persist
				};
				tl.Controls.Add(new Label());
				tl.Controls.Add(persist);
			}
		}
		CheckBox priv = null;
		if (S.LockOn && S.LockPrivate)
		{
			priv = new CheckBox
			{
				Text = "私密日程（锁定时只显示“私密日程”）",
				AutoSize = true,
				Checked = ev.Private
			};
			tl.Controls.Add(new Label());
			tl.Controls.Add(priv);
		}
		Button button = new Button
		{
			Text = "保存",
			AutoSize = true,
			DialogResult = DialogResult.OK
		};
		Button button2 = new Button
		{
			Text = "取消",
			AutoSize = true,
			DialogResult = DialogResult.Cancel
		};
		Button button3 = new Button
		{
			Text = "删除",
			AutoSize = true,
			ForeColor = Color.Firebrick
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			if (MessageBox.Show(eventEditForm, "删除日程「" + ev.Title + "」？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				eventEditForm.Deleted = true;
				eventEditForm.DialogResult = DialogResult.OK;
			}
		};
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true,
			Dock = DockStyle.Bottom,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(8)
		};
		flowLayoutPanel2.Controls.AddRange(new Control[3] { button2, button, button3 });
		Controls.Add(tl);
		Controls.Add(flowLayoutPanel2);
		AcceptButton = button;
		CancelButton = button2;
		FormClosing += (object? _, FormClosingEventArgs e) =>
		{
			if (eventEditForm.DialogResult == DialogResult.OK && !eventEditForm.Deleted)
			{
				if (title.Text.Trim().Length == 0)
				{
					e.Cancel = true;
					title.Focus();
				}
				else
				{
					ev.Title = title.Text.Trim();
					ev.Date = date.Value.Date;
					ev.Time = (allDay.Checked ? "" : time.Value.ToString("HH:mm"));
					ev.Repeat = (Repeat)rep.SelectedIndex;
					if (ev.Repeat == Repeat.LunarYearly && Lunar.InRange(ev.Date))
					{
						Lunar.LunarDate lunarDate = Lunar.Get(ev.Date);
						ev.LunarMonth = lunarDate.Month;
						ev.LunarDay = lunarDate.Day;
					}
					if (rem != null)
					{
						ev.Reminders = (from Opt o in rem.CheckedItems
							select o.M into x
							orderby x
							select x).ToList();
					}
					if (rem != null && ev.Reminders.Count == 0)
					{
						ev.Reminders = new List<int> { -1 };
					}
					if (persist != null)
					{
						ev.Persist = persist.Checked;
					}
					if (priv != null)
					{
						ev.Private = priv.Checked;
					}
					ev.Fired?.Clear();
				}
			}
		};
		void Row(string l, Control c)
		{
			tl.Controls.Add(new Label
			{
				Text = l,
				AutoSize = true,
				Margin = new Padding(3, 7, 10, 3)
			});
			tl.Controls.Add(c);
		}
	}
	public void ApplyUiTheme()
	{
		UiTheme.Apply(this);
		UiPaint.RefreshStyledButtons(this);
		Invalidate(true);
	}
}
