using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

public sealed class ViewsForm : Form
{
	private sealed class Canvas : Panel
	{
		public Canvas()
		{
			DoubleBuffered = true;
			ResizeRedraw = true;
		}
	}

	private static ViewsForm _open;

	private readonly AppSettings S;

	private readonly Theme T = Theme.Current();

	private readonly TabControl _tabs = new TabControl
	{
		Dock = DockStyle.Fill
	};

	private DateTime _week = DateTime.Today;

	private DateTime _year = DateTime.Today;

	private ListView _list;

	private Canvas _weekC;

	private Canvas _yearC;

	private Canvas _monthsC;

	// —— 日程悬停完整内容预览（2026-12-25 新增）——
	private sealed class PreviewTip : Form
	{
		public PreviewTip()
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			TopMost = true;
			StartPosition = FormStartPosition.Manual;
			DoubleBuffered = true;
			AutoScaleMode = AutoScaleMode.None;
			Padding = new Padding(12, 10, 12, 10);
		}

		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams cp = base.CreateParams;
				cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE，不抢焦点
				return cp;
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			using Pen p = new Pen(Color.FromArgb(180, 190, 205));
			e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
		}
	}

	private PreviewTip _tip;
	private string _tipKey = "";
	private readonly Timer _tipTimer = new Timer { Interval = 300 };
	private Timer _hoverTimer;
	private Point _hoverLast;
	private DateTime _hoverLastAt = DateTime.MinValue;

	/// <summary>悬停预览数据：标题/时间/重复/颜色/备注/来源。</summary>
	private sealed class HoverInfo
	{
		public string Title = "";
		public string TimeText = "";
		public string RepeatText = "";
		public string Note = "";
		public string Source = "";
		public Color Color = Color.FromArgb(47, 107, 255);
	}

	private HoverInfo _hov;
	private Point _hovAt;
	private DateTime _hovSince;

	/// <summary>周视图里每个日程块的屏幕区域（重绘时重建，用于悬停命中）。</summary>
	private readonly Dictionary<RectangleF, HoverInfo> _weekHits = new Dictionary<RectangleF, HoverInfo>();

	/// <summary>鼠标在周视图上移动：命中日程块则延时 300ms 弹出完整内容预览。</summary>
	private void WeekMouseMove(MouseEventArgs e)
	{
		HoverInfo hit = null;
		foreach (KeyValuePair<RectangleF, HoverInfo> kv in _weekHits)
		{
			if (kv.Key.Contains(e.X, e.Y))
			{
				hit = kv.Value;
				break;
			}
		}
		if (hit == null)
		{
			if (_hov != null)
			{
				_hov = null;
				HideTip();
			}
			_tipTimer.Stop();
			return;
		}
		string key = hit.Title + "|" + hit.TimeText;
		if (_hov != null && key == _tipKey)
		{
			_hovAt = e.Location;
			return; // 同一块内移动，保持预览
		}
		_hov = hit;
		_tipKey = key;
		_hovAt = e.Location;
		_hovSince = DateTime.Now;
		HideTip();
		_tipTimer.Stop();
		_tipTimer.Start();
	}

	/// <summary>兜底：用鼠标位置轮询周视图是否悬停在日程块上（解决 MouseMove 不触发/被遮挡的问题）。</summary>
	private void PollWeekHover()
	{
		try
		{
			if (IsDisposed || !Visible || _weekC == null || _weekC.IsDisposed || !_weekC.Visible)
			{
				return;
			}
			if (_weekHits.Count == 0)
			{
				return;
			}
			Point pt = _weekC.PointToClient(Cursor.Position);
			if (pt.X < 0 || pt.Y < 0 || pt.X >= _weekC.ClientSize.Width || pt.Y >= _weekC.ClientSize.Height)
			{
				if (_hov != null)
				{
					_hov = null;
					HideTip();
					_tipTimer.Stop();
				}
				return;
			}
			HoverInfo hit = null;
			foreach (KeyValuePair<RectangleF, HoverInfo> kv in _weekHits)
			{
				if (kv.Key.Contains(pt.X, pt.Y))
				{
					hit = kv.Value;
					break;
				}
			}
			if (hit == null)
			{
				if (_hov != null)
				{
					_hov = null;
					HideTip();
					_tipTimer.Stop();
				}
				return;
			}
			string key = hit.Title + "|" + hit.TimeText;
			Point screen = Cursor.Position;
			if (_hov != null && key == _tipKey && _tipKey.Length > 0)
			{
				if (_tip != null && _tip.Visible)
				{
					// 已在显示：跟随鼠标（不刷新）
					return;
				}
				if (screen != _hoverLast)
				{
					_hoverLast = screen;
					_hoverLastAt = DateTime.Now;
					return;
				}
				// 鼠标停在同一日程块上超过 500ms 且还没弹出预览 → 立即弹
				if ((DateTime.Now - _hoverLastAt).TotalMilliseconds >= 450)
				{
					ShowTip(hit, pt);
				}
				return;
			}
			_hov = hit;
			_tipKey = key;
			_hovAt = pt;
			_hoverLast = screen;
			_hoverLastAt = DateTime.Now;
			HideTip();
			_tipTimer.Stop();
			_tipTimer.Start();
		}
		catch { }
	}

	/// <summary>在鼠标旁弹出「日程完整内容」悬浮预览（不会超出工作区）。</summary>
	private void ShowTip(HoverInfo h, Point at)
	{
		try
		{
			Theme th = Theme.Current();
			if (_tip == null || _tip.IsDisposed)
			{
				_tip = new PreviewTip();
				_tip.BackColor = th.Card;
			}
			_tip.BackColor = th.Card;
			using (Graphics g = _tip.CreateGraphics())
			{
				Font fTitle = new Font(UiFont.Name, 11f, FontStyle.Bold);
				Font fSub = new Font(UiFont.Name, 9f);
				try
				{
					// 标题（完整，自动换行）、时间、重复、来源、备注
					int maxW = 340;
					SizeF ts = g.MeasureString(h.Title, fTitle, maxW - 24);
					float w = Math.Max(160, Math.Min(maxW, ts.Width + 24));
					string timeLine = h.TimeText + (h.RepeatText.Length > 0 ? "  ·  " + h.RepeatText : "");
					float body = 0;
					int lineH = 20;
					if (!string.IsNullOrEmpty(h.Source)) body += lineH;
					if (!string.IsNullOrEmpty(timeLine)) body += lineH;
					string note = h.Note ?? "";
					float noteH = 0;
					if (note.Length > 0)
					{
						noteH = g.MeasureString(note, fSub, (int)(w - 24)).Height + 4;
					}
					int headH = (int)Math.Ceiling(ts.Height);
					int total = 20 + headH + (int)body + (int)noteH + 10;
					_tip.Size = new Size((int)w, total);
					// 定位：优先鼠标右下方，超出工作区则翻到左上方
					Point p = PointToScreen(at);
					Screen scr = Screen.FromPoint(p);
					Rectangle wa = scr.WorkingArea;
					int x = p.X + 16, y = p.Y + 16;
					if (x + _tip.Width > wa.Right - 8) x = p.X - _tip.Width - 8;
					if (y + _tip.Height > wa.Bottom - 8) y = p.Y - _tip.Height - 8;
					x = Math.Max(wa.Left + 8, x);
					y = Math.Max(wa.Top + 8, y);
					_tip.Location = new Point(x, y);
					_tip.Tag = new object[] { h, fTitle, fSub };
					_tip.Paint -= TipPaint;
					_tip.Paint += TipPaint;
					if (!_tip.Visible) _tip.Show();
					_tip.TopMost = true;
					_tip.BringToFront();
					_tip.Invalidate();
				}
				finally
				{
					fSub.Dispose();
					fTitle.Dispose();
				}
			}
		}
		catch { }
	}

	private void TipPaint(object? sender, PaintEventArgs e)
	{
		PreviewTip tip = (PreviewTip)sender;
		if (tip.Tag is object[] arr && arr[0] is HoverInfo h)
		{
			Theme th = Theme.Current();
			Graphics g = e.Graphics;
			g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
			int pad = 12;
			int y = 10;
			// 左侧色条 + 标题
			using (SolidBrush sb = new SolidBrush(h.Color)) g.FillRectangle(sb, 0, 0, 4, tip.Height);
			using (Font fTitle = new Font(UiFont.Name, 11f, FontStyle.Bold))
			using (SolidBrush bTitle = new SolidBrush(th.Text))
			{
				SizeF ts = g.MeasureString(h.Title, fTitle, tip.Width - pad - 12);
				g.DrawString(h.Title, fTitle, bTitle, new RectangleF(pad + 2, y, tip.Width - pad - 12, ts.Height));
				y += (int)Math.Ceiling(ts.Height) + 4;
			}
			using (Font fSub = new Font(UiFont.Name, 9f))
			using (SolidBrush bSub = new SolidBrush(th.Sub))
			{
				if (!string.IsNullOrEmpty(h.Source))
				{
					g.DrawString(h.Source, fSub, bSub, pad + 2, y);
					y += 20;
				}
				if (!string.IsNullOrEmpty(h.TimeText))
				{
					g.DrawString(h.TimeText + (string.IsNullOrEmpty(h.RepeatText) ? "" : "  ·  " + h.RepeatText), fSub, bSub, pad + 2, y);
					y += 20;
				}
				if (!string.IsNullOrEmpty(h.Note))
				{
					g.DrawString(h.Note, fSub, bSub, new RectangleF(pad + 2, y, tip.Width - pad - 12, tip.Height - y));
				}
			}
		}
	}

	private void HideTip()
	{
		if (_tip != null && !_tip.IsDisposed && _tip.Visible)
		{
			_tip.Hide();
		}
	}

	public static string? FullPreviewFor(CalEvent ev)
	{
		if (ev == null) return null;
		string s = $"{ev.Title}\n{(string.IsNullOrEmpty(ev.Time) ? "全天" : ev.Time)}{(ev.RepeatText.Length > 0 ? "  ·  " + ev.RepeatText : "")}";
		if (!string.IsNullOrEmpty(ev.Source)) s += "\n" + ev.Source;
		return s;
	}

	public static void ShowOnce(AppSettings s, int tab = 0)
	{
		if (s.ViewsOn)
		{
			if (_open == null || _open.IsDisposed)
			{
				_open = new ViewsForm(s);
				_open.Show();
			}
			if (_open.WindowState == FormWindowState.Minimized)
			{
				_open.WindowState = FormWindowState.Normal;
			}
			_open._tabs.SelectedIndex = Math.Clamp(tab, 0, _open._tabs.TabCount - 1);
			_open.Activate();
		}
	}

	private ViewsForm(AppSettings s)
	{
		S = s;
		Text = "任我行日历 日程视图";
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9.5f);
		ClientSize = new Size(980, 680);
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
		if (s.ViewWeek)
		{
			_tabs.TabPages.Add(BuildWeek());
		}
		if (s.ViewList)
		{
			_tabs.TabPages.Add(BuildList());
		}
		if (s.ViewYear)
		{
			_tabs.TabPages.Add(BuildYear());
		}
		if (s.ViewMonths)
		{
			_tabs.TabPages.Add(BuildMonths());
		}
		if (_tabs.TabCount == 0)
		{
			_tabs.TabPages.Add(new TabPage("（所有视图都在设置里关闭了）"));
		}
		Controls.Add(_tabs);
		_tabs.SelectedIndexChanged += (object? _, EventArgs _) => { HideTip(); _tipTimer.Stop(); };
		_tipTimer.Tick += (object? _, EventArgs _) =>
		{
			_tipTimer.Stop();
			if (_hov != null && !IsDisposed && Visible)
			{
				ShowTip(_hov, _hovAt);
			}
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_tipTimer.Stop();
			_hoverTimer?.Stop();
			HideTip();
			_open = null;
		};
		Activated += (object? _, EventArgs _) =>
		{
			FillList();
			_weekC?.Invalidate();
			_yearC?.Invalidate();
			_monthsC?.Invalidate();
		};
	}

	private static Button NavB(string t)
	{
		return new Button
		{
			Text = t,
			AutoSize = true,
			Margin = new Padding(3, 2, 3, 2)
		};
	}

	private TabPage BuildWeek()
	{
		_weekHits.Clear();
		TabPage tabPage = new TabPage("周视图");
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			Padding = new Padding(4)
		};
		Button button = NavB("‹ 上一周");
		Button button2 = NavB("本周");
		Button button3 = NavB("下一周 ›");
		Label lbl = new Label
		{
			AutoSize = true,
			Margin = new Padding(10, 8, 0, 0),
			Font = new Font(Font, FontStyle.Bold)
		};
		flowLayoutPanel.Controls.AddRange(new Control[4] { button, button2, button3, lbl });
		_weekC = new Canvas
		{
			Dock = DockStyle.Fill,
			BackColor = T.Back
		};
		_weekC.MouseMove += (object? _, MouseEventArgs e) => WeekMouseMove(e);
		_weekC.MouseLeave += (object? _, EventArgs _) => { _hov = null; _tipTimer.Stop(); HideTip(); };
		// 全局轮询兜底：Canvas 被子控件/叠加层遮挡时 MouseMove 不触发，用鼠标位置 + 时间判断悬停
		_hoverTimer = new Timer { Interval = 160 };
		_hoverTimer.Tick += (object? _, EventArgs _) => PollWeekHover();
		_hoverTimer.Start();
		button.Click += (object? _, EventArgs _) =>
		{
			_week = _week.AddDays(-7.0);
			_weekC.Invalidate();
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			_week = _week.AddDays(7.0);
			_weekC.Invalidate();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			_week = DateTime.Today;
			_weekC.Invalidate();
		};
		_weekC.Paint += (object? _, PaintEventArgs e) =>
		{
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			DateTime dateTime = WeekStart(_week);
			lbl.Text = $"{dateTime:yyyy年M月d日} – {dateTime.AddDays(6.0):M月d日}";
			int num = Math.Clamp(S.WeekFromHour, 0, 23);
			int num2 = Math.Clamp(S.WeekToHour, num + 1, 24);
			float num3 = 52f;
			float num4 = 64f;
			float num5 = (float)_weekC.ClientSize.Width - num3 - 8f;
			float num6 = (float)_weekC.ClientSize.Height - num4 - 8f;
			float num7 = num5 / 7f;
			float num8 = num6 / (float)(num2 - num);
			using Font font = new Font(UiFont.Name, 9f);
			using Font font2 = new Font(UiFont.Name, 10f, FontStyle.Bold);
			using Font font3 = new Font(UiFont.Name, 8.5f);
			using SolidBrush brush = new SolidBrush(T.Text);
			using SolidBrush solidBrush = new SolidBrush(T.Sub);
			using Pen pen = new Pen(T.Line);
			using SolidBrush brush2 = new SolidBrush(T.Accent);
			using SolidBrush brush3 = new SolidBrush(Color.FromArgb(T.Dark ? 90 : 60, T.Accent));
			using SolidBrush solidBrush2 = new SolidBrush(T.Off);
			StringFormat format = new StringFormat
			{
				Alignment = StringAlignment.Center
			};
			for (int i = 0; i < 7; i++)
			{
				DateTime dateTime2 = dateTime.AddDays(i);
				float num9 = num3 + (float)i * num7;
				if (dateTime2 == DateTime.Today)
				{
					using SolidBrush brush4 = new SolidBrush(Color.FromArgb(35, T.Accent));
					graphics.FillRectangle(brush4, num9, 4f, num7, num6 + num4 - 4f);
				}
				graphics.DrawString($"{Lunar.WeekNames[(int)dateTime2.DayOfWeek]} {dateTime2:M/d}", font2, brush, new RectangleF(num9, 6f, num7, 18f), format);
				Holidays.Info info = Holidays.Get(dateTime2);
				string s = ((!(info != null)) ? (Lunar.InRange(dateTime2) ? Lunar.CellText(dateTime2, out var _) : "") : (info.OffDay ? (info.Name + "休") : "调休上班"));
				graphics.DrawString(s, font3, (info != null && info.OffDay) ? solidBrush2 : solidBrush, new RectangleF(num9, 24f, num7, 16f), format);
				float num10 = 42f;
				foreach (CalEvent item in (from z in EventStore.On(dateTime2)
					where string.IsNullOrEmpty(z.Time)
					select z).Take(1))
				{
					graphics.FillRectangle(brush3, num9 + 2f, num10, num7 - 4f, 18f);
					graphics.DrawString(item.Title, font3, brush, new RectangleF(num9 + 4f, num10 + 2f, num7 - 8f, 16f));
					_weekHits[new RectangleF(num9 + 2f, num10, num7 - 4f, 18f)] = new HoverInfo
					{
						Title = item.Title,
						TimeText = "全天",
						RepeatText = item.RepeatText ?? "",
						Note = "",
						Source = item.Source ?? "日程",
						Color = SchedulePanel.ColorOf(item.Color)
					};
				}
				graphics.DrawLine(pen, num9, num4, num9, num4 + num6);
				foreach (CalEvent item2 in from z in EventStore.On(dateTime2)
					where !string.IsNullOrEmpty(z.Time)
					select z)
				{
					if (TimeSpan.TryParse(item2.Time, out var result))
					{
						float num11 = (float)result.TotalHours;
						if (num11 < (float)num)
						{
							num11 = num;
						}
						if (num11 >= (float)num2)
						{
							num11 = (float)num2 - 0.5f;
						}
						RectangleF rect = new RectangleF(num9 + 2f, num4 + (num11 - (float)num) * num8, num7 - 4f, Math.Max(18f, num8 - 2f));
						graphics.FillRectangle(brush3, rect);
						graphics.FillRectangle(brush2, rect.X, rect.Y, 3f, rect.Height);
						graphics.DrawString(item2.Time + " " + item2.Title, font3, brush, new RectangleF(rect.X + 5f, rect.Y + 1f, rect.Width - 6f, rect.Height - 2f));
						_weekHits[rect] = new HoverInfo
						{
							Title = item2.Title,
							TimeText = item2.Time,
							RepeatText = item2.RepeatText ?? "",
							Note = "",
							Source = item2.Source ?? "日程",
							Color = SchedulePanel.ColorOf(item2.Color)
						};
					}
				}
			}
			for (int num12 = num; num12 <= num2; num12++)
			{
				float num13 = num4 + (float)(num12 - num) * num8;
				graphics.DrawLine(pen, num3, num13, num3 + num5, num13);
				if (num12 < num2)
				{
					graphics.DrawString($"{num12:00}:00", font, solidBrush, 6f, num13 + 1f);
				}
			}
			if (_week.Date <= DateTime.Today && DateTime.Today < dateTime.AddDays(7.0) && DateTime.Now.Hour >= num && DateTime.Now.Hour < num2)
			{
				float num14 = num4 + (float)(DateTime.Now.TimeOfDay.TotalHours - (double)num) * num8;
				using Pen pen2 = new Pen(Color.IndianRed, 2f);
				int days = (DateTime.Today - dateTime).Days;
				graphics.DrawLine(pen2, num3 + (float)days * num7, num14, num3 + (float)(days + 1) * num7, num14);
				return;
			}
		};
		tabPage.Controls.Add(_weekC);
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
	}

	private DateTime WeekStart(DateTime d)
	{
		if (!S.WeekStartsMonday)
		{
			return d.Date.AddDays(0 - d.DayOfWeek);
		}
		return d.Date.AddDays(-((int)(d.DayOfWeek + 6) % 7));
	}

	private TabPage BuildList()
	{
		TabPage tabPage = new TabPage("日程列表");
		_list = new ListView
		{
			View = View.Details,
			FullRowSelect = true,
			Dock = DockStyle.Fill,
			HideSelection = false
		};
		_list.Columns.Add("日期", 150);
		_list.Columns.Add("时间", 70);
		_list.Columns.Add("内容", 420);
		_list.Columns.Add("类型", 120);
		ColMem.Attach(_list, "viewList", S);
		Label value = new Label
		{
			Dock = DockStyle.Top,
			AutoSize = false,
			Height = 26,
			Padding = new Padding(6, 6, 0, 0),
			ForeColor = Color.DimGray,
			Text = $"今天起 {S.ListDays} 天内的日程、节假日、待办截止（天数在设置里改）。双击日程可编辑。"
		};
		_list.MouseMove += (object? _, MouseEventArgs e) => ListHover(e);
		_list.MouseLeave += (object? _, EventArgs _) => { _hov = null; _tipTimer.Stop(); HideTip(); };
		_list.DoubleClick += (object? _, EventArgs _) =>
		{
			if (_list.SelectedItems.Count == 0 || !(_list.SelectedItems[0].Tag is CalEvent { Source: null } calEvent))
			{
				return;
			}
			using EventEditForm eventEditForm = new EventEditForm(S, calEvent);
			if (eventEditForm.ShowDialog(this) == DialogResult.OK)
			{
				if (eventEditForm.Deleted)
				{
					EventStore.All.Remove(calEvent);
					Tomb.Add(S, "event", calEvent.Id);
				}
				EventStore.Save();
				FillList();
			}
		};
		tabPage.Controls.Add(_list);
		tabPage.Controls.Add(value);
		FillList();
		return tabPage;
	}

	/// <summary>日程列表悬停：命中日程行时弹出该日程的完整内容预览（内容列过长被截断也能看全）。</summary>
	private void ListHover(MouseEventArgs e)
	{
		ListViewItem lvi = _list.GetItemAt(e.X, e.Y);
		if (lvi == null || lvi.Tag is not CalEvent ev)
		{
			if (_hov != null)
			{
				_hov = null;
				HideTip();
				_tipTimer.Stop();
			}
			return;
		}
		string key = "list|" + ev.Id + "|" + (lvi.SubItems.Count > 2 ? lvi.SubItems[2].Text : ev.Title);
		if (_hov != null && key == _tipKey)
		{
			_hovAt = e.Location;
			return;
		}
		_hov = new HoverInfo
		{
			Title = ev.Title,
			TimeText = (string.IsNullOrEmpty(ev.Time) ? "全天" : ev.Time) + "  ·  " + ev.Date.ToString("yyyy年M月d日") + " " + Lunar.WeekNames[(int)ev.Date.DayOfWeek],
			RepeatText = ev.RepeatText ?? "",
			Note = "",
			Source = (ev.Source ?? "日程") + (lvi.SubItems.Count > 0 ? "  ·  " + lvi.SubItems[0].Text : ""),
			Color = SchedulePanel.ColorOf(ev.Color)
		};
		_tipKey = key;
		_hovAt = e.Location;
		_hovSince = DateTime.Now;
		HideTip();
		_tipTimer.Stop();
		_tipTimer.Start();
	}

	private void FillList()
	{
		if (_list == null)
		{
			return;
		}
		_list.BeginUpdate();
		_list.Items.Clear();
		for (int i = 0; i < Math.Clamp(S.ListDays, 1, 366); i++)
		{
			DateTime d = DateTime.Today.AddDays(i);
			string text = $"{d:M月d日} {Lunar.WeekNames[(int)d.DayOfWeek]}" + i switch
			{
				1 => "（明天）", 
				0 => "（今天）", 
				_ => "", 
			};
			Holidays.Info info = Holidays.Get(d);
			if (info != null)
			{
				_list.Items.Add(new ListViewItem(new string[4]
				{
					text,
					"",
					info.OffDay ? (info.Name + "放假") : (info.Name + "调休上班"),
					"节假日"
				})
				{
					ForeColor = (info.OffDay ? Color.SeaGreen : Color.Chocolate)
				});
			}
			foreach (CalEvent item in EventStore.On(d))
			{
				_list.Items.Add(new ListViewItem(new string[4]
				{
					text,
					string.IsNullOrEmpty(item.Time) ? "全天" : item.Time,
					item.Title + ((item.Repeat != Repeat.None) ? ("（" + item.RepeatText + "）") : ""),
					item.Source ?? "日程"
				})
				{
					Tag = item
				});
			}
			if (!S.TodoOn)
			{
				continue;
			}
			foreach (TodoItem item2 in TodoStore.All.Where((TodoItem x) => !x.Done && x.Due == d.ToString("yyyy-MM-dd")))
			{
				_list.Items.Add(new ListViewItem(new string[4]
				{
					text,
					"",
					"☐ " + item2.Title,
					"待办截止"
				}));
			}
		}
		_list.EndUpdate();
	}

	private TabPage BuildYear()
	{
		TabPage tabPage = new TabPage("年视图");
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Top,
			AutoSize = true,
			Padding = new Padding(4)
		};
		Button button = NavB("‹ 上一年");
		Button button2 = NavB("今年");
		Button button3 = NavB("下一年 ›");
		flowLayoutPanel.Controls.AddRange(new Control[4]
		{
			button,
			button2,
			button3,
			new Label
			{
				AutoSize = true,
				Margin = new Padding(10, 8, 0, 0),
				ForeColor = Color.DimGray,
				Text = "绿色“休”= 放假，橙色“班”= 调休上班。"
			}
		});
		_yearC = new Canvas
		{
			Dock = DockStyle.Fill,
			BackColor = T.Back
		};
		button.Click += (object? _, EventArgs _) =>
		{
			_year = _year.AddYears(-1);
			_yearC.Invalidate();
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			_year = _year.AddYears(1);
			_yearC.Invalidate();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			_year = DateTime.Today;
			_yearC.Invalidate();
		};
		_yearC.Paint += (object? _, PaintEventArgs e) =>
		{
			Graphics graphics = e.Graphics;
			float num = _yearC.ClientSize.Width;
			float num2 = _yearC.ClientSize.Height;
			int num3 = (((double)num > (double)num2 * 1.6) ? 4 : 3);
			int num4 = 12 / num3;
			float num5 = num / (float)num3;
			float num6 = num2 / (float)num4;
			for (int i = 1; i <= 12; i++)
			{
				MonthPainter.Draw(graphics, new RectangleF((float)((i - 1) % num3) * num5 + 8f, (float)((i - 1) / num3) * num6 + 4f, num5 - 16f, num6 - 8f), _year.Year, i, T, small: true, S.WeekStartsMonday);
			}
		};
		tabPage.Controls.Add(_yearC);
		tabPage.Controls.Add(flowLayoutPanel);
		return tabPage;
	}

	private TabPage BuildMonths()
	{
		TabPage tabPage = new TabPage("多月");
		Panel host = new Panel
		{
			Dock = DockStyle.Fill,
			AutoScroll = true,
			BackColor = T.Back
		};
		_monthsC = new Canvas
		{
			BackColor = T.Back,
			Location = Point.Empty
		};
		int n = Math.Clamp(S.MonthsCount, 2, 36);
		host.Resize += (object? _, EventArgs _) =>
		{
			Size();
			_monthsC.Invalidate();
		};
		_monthsC.Paint += (object? _, PaintEventArgs e) =>
		{
			int width = _monthsC.Width;
			int num = ((width <= 900) ? 1 : 2);
			float num2 = (float)width / (float)num;
			float num3 = num2 * 0.62f * (float)((num == 2) ? 1 : 1);
			DateTime dateTime = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
			for (int i = 0; i < n; i++)
			{
				DateTime dateTime2 = dateTime.AddMonths(i);
				RectangleF rectangleF = new RectangleF((float)(i % num) * num2 + 10f, (float)(i / num) * num3 + 6f, num2 - 20f, num3 - 12f);
				if (e.ClipRectangle.IntersectsWith(Rectangle.Round(rectangleF)))
				{
					MonthPainter.Draw(e.Graphics, rectangleF, dateTime2.Year, dateTime2.Month, T, small: false, S.WeekStartsMonday);
				}
			}
		};
		host.Controls.Add(_monthsC);
		tabPage.Controls.Add(host);
		tabPage.Layout += (object? _, LayoutEventArgs _) =>
		{
			Size();
		};
		return tabPage;
		void Size()
		{
			int num = Math.Max(300, host.ClientSize.Width - 4);
			_monthsC.Size = new Size(num, (int)((double)num * 0.62) * n / ((num <= 900) ? 1 : 2) + 10);
		}
	}
}
