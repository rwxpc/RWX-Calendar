using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

public sealed class QuickAddForm : Form
{
	private static QuickAddForm _open;

	private readonly AppSettings S;

	private readonly TextBox _box = new TextBox
	{
		Dock = DockStyle.Top,
		BorderStyle = BorderStyle.FixedSingle
	};

	private readonly Label _prev = new Label
	{
		Dock = DockStyle.Top,
		AutoSize = false,
		Height = 44,
		Padding = new Padding(2, 6, 2, 0),
		ForeColor = Color.DimGray
	};

	private QuickResult _r;

	public static event Action Added;

	public static void ShowOnce(AppSettings s)
	{
		if (s.QuickAddOn)
		{
			if (_open != null && !_open.IsDisposed)
			{
				_open.Activate();
				_open._box.Focus();
				return;
			}
			_open = new QuickAddForm(s);
			_open.Show();
			Native.SetForegroundWindow(_open.Handle);
			_open._box.Focus();
		}
	}

	private QuickAddForm(AppSettings s)
	{
		S = s;
		Text = "快速添加日程";
		FormBorderStyle = FormBorderStyle.FixedToolWindow;
		TopMost = true;
		ShowInTaskbar = false;
		KeyPreview = true;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 11f);
		ClientSize = new Size(520, 128);
		StartPosition = FormStartPosition.Manual;
		Rectangle workingArea = Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
		Location = new Point(workingArea.Left + (workingArea.Width - Width) / 2, workingArea.Top + workingArea.Height / 4);
		try
		{
			typeof(TextBox).GetProperty("PlaceholderText")?.SetValue(_box, "例：明天下午3点开会 提前10分钟提醒");
		}
		catch
		{
		}
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(0, 2, 0, 2)
		};
		Button button = new Button
		{
			Text = "添加（回车）",
			AutoSize = true
		};
		Button ai = new Button
		{
			Text = "AI 识别",
			AutoSize = true,
			Visible = (s.AiOn && s.AiKey.Length > 0)
		};
		Button button2 = new Button
		{
			Text = "详细编辑…",
			AutoSize = true
		};
		flowLayoutPanel.Controls.AddRange(new Control[3] { button, button2, ai });
		Controls.Add(_prev);
		Controls.Add(_box);
		Controls.Add(flowLayoutPanel);
		Padding = new Padding(10, 8, 10, 4);
		_box.TextChanged += (object? _, EventArgs _) =>
		{
			Preview();
		};
		KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.KeyCode == Keys.Return)
			{
				e.SuppressKeyPress = true;
				Commit(detail: false);
			}
		};
		button.Click += (object? _, EventArgs _) =>
		{
			Commit(detail: false);
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			Commit(detail: true);
		};
		ai.Click += async (object? _, EventArgs _) =>
		{
			ai.Enabled = false;
			_prev.Text = "AI 识别中…";
			QuickResult quickResult = await QuickParse.ParseAi(S, _box.Text, DateTime.Now);
			ai.Enabled = true;
			if (quickResult == null)
			{
				_prev.Text = "AI 识别失败，已用本地规则：" + QuickParse.Parse(_box.Text, DateTime.Now).Describe();
			}
			else
			{
				_r = quickResult;
				_prev.Text = "AI：" + quickResult.Describe();
			}
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_open = null;
		};
		Deactivate += (object? _, EventArgs _) =>
		{
			if (_box.Text.Trim().Length == 0)
			{
				Close();
			}
		};
		Preview();
	}

	private void Preview()
	{
		if (_box.Text.Trim().Length == 0)
		{
			_r = null;
			_prev.Text = "支持：今天/明天/后天、下周三、12月25日、3天后；上午9点、下午3点半、19:30；每天/每周/每月/每年/工作日；提前10分钟/1小时/1天";
		}
		else
		{
			_r = QuickParse.Parse(_box.Text, DateTime.Now);
			_prev.Text = _r.Describe();
		}
	}

	private void Commit(bool detail)
	{
		QuickResult quickResult = _r ?? QuickParse.Parse(_box.Text, DateTime.Now);
		if (quickResult.Title.Trim().Length == 0)
		{
			_box.Focus();
			return;
		}
		CalEvent calEvent = new CalEvent
		{
			Title = quickResult.Title.Trim(),
			Date = quickResult.Date,
			Time = quickResult.Time,
			Repeat = ((quickResult.Repeat != Repeat.Workday || S.EvWorkday) ? quickResult.Repeat : Repeat.None)
		};
		if (calEvent.Repeat == Repeat.LunarYearly && Lunar.InRange(calEvent.Date))
		{
			Lunar.LunarDate lunarDate = Lunar.Get(calEvent.Date);
			calEvent.LunarMonth = lunarDate.Month;
			calEvent.LunarDay = lunarDate.Day;
		}
		if (S.EvMulti)
		{
			object reminders;
			if (quickResult.Reminders.Count <= 0)
			{
				List<int> evDefaultReminders = S.EvDefaultReminders;
				reminders = ((evDefaultReminders != null && evDefaultReminders.Count > 0 && (S.EvDefaultReminders.Count != 1 || S.EvDefaultReminders[0] != 0)) ? S.EvDefaultReminders.ToList() : null);
			}
			else
			{
				reminders = quickResult.Reminders.ToList();
			}
			calEvent.Reminders = (List<int>)reminders;
		}
		if (detail)
		{
			Hide();
			using EventEditForm eventEditForm = new EventEditForm(S, calEvent);
			if (eventEditForm.ShowDialog() != DialogResult.OK || eventEditForm.Deleted)
			{
				Close();
				return;
			}
		}
		EventStore.All.Add(calEvent);
		EventStore.Save();
		try
		{
			Added?.Invoke();
		}
		catch
		{
		}
		new ReminderToast("✓ 已添加日程", $"{calEvent.Date:M月d日} {((calEvent.Time == "") ? "全天" : calEvent.Time)}  {calEvent.Title}", null, Color.Empty).AutoClose(4).Show();
		Close();
	}
}
