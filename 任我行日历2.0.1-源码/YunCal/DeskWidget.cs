using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

public sealed class DeskWidget : Form
{
	private struct WINDOWPOS
	{
		public nint hwnd;

		public nint hwndInsertAfter;

		public int x;

		public int y;

		public int cx;

		public int cy;

		public uint flags;
	}

	private static DeskWidget _w;

	private readonly AppSettings S;

	private readonly Timer _tick = new Timer
	{
		Interval = 30000
	};

	private Point _down;

	private bool _drag;

	private static readonly nint HWND_BOTTOM = new IntPtr(1);

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134217856;
			return createParams;
		}
	}

	protected override bool ShowWithoutActivation => true;

	private float K => (float)DeviceDpi / 96f;

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint f);

	public static void Apply(AppSettings s)
	{
		if (!s.DeskOn)
		{
			if (_w != null && !_w.IsDisposed)
			{
				_w.Close();
			}
			_w = null;
		}
		else if (_w == null || _w.IsDisposed)
		{
			_w = new DeskWidget(s);
			_w.Show();
		}
		else
		{
			_w.Relayout();
			_w.Invalidate();
		}
	}

	public new static void Refresh()
	{
		try
		{
			_w?.Invalidate();
		}
		catch
		{
		}
	}

	private DeskWidget(AppSettings s)
	{
		S = s;
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.Manual;
		DoubleBuffered = true;
		AutoScaleMode = AutoScaleMode.None;
		BackColor = Color.FromArgb(28, 30, 34);
		Text = "任我行日历挂件";
		Relayout();
		_tick.Tick += (object? _, EventArgs _) =>
		{
			Invalidate();
			Bottom();
		};
		_tick.Start();
		MouseDown += (object? _, MouseEventArgs e) =>
		{
			if (e.Button == MouseButtons.Left && !S.DeskLocked)
			{
				_drag = true;
				_down = e.Location;
			}
		};
		MouseMove += (object? _, MouseEventArgs e) =>
		{
			if (_drag)
			{
				Location = new Point(Left + e.X - _down.X, Top + e.Y - _down.Y);
			}
		};
		MouseUp += (object? _, MouseEventArgs _) =>
		{
			if (_drag)
			{
				_drag = false;
				S.DeskX = Left;
				S.DeskY = Top;
				S.Save();
			}
		};
		DoubleClick += (object? _, EventArgs _) =>
		{
			QuickNote();
		};
		ContextMenuStrip m = new ContextMenuStrip();
		m.Items.Add("记一笔…", null, (object? _, EventArgs _) =>
		{
			QuickNote();
		});
		m.Items.Add("锁定位置", null, (object? _, EventArgs _) =>
		{
			S.DeskLocked = !S.DeskLocked;
			S.Save();
		});
		m.Items.Add("关闭挂件", null, (object? _, EventArgs _) =>
		{
			S.DeskOn = false;
			S.Save();
			Apply(S);
		});
		m.Opening += (object? _, CancelEventArgs _) =>
		{
			((ToolStripMenuItem)m.Items[1]).Checked = S.DeskLocked;
		};
		ContextMenuStrip = m;
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_tick.Dispose();
		};
		Shown += (object? _, EventArgs _) =>
		{
			Bottom();
		};
	}

	private new void Bottom()
	{
		try
		{
			SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, 19u);
		}
		catch
		{
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 70)
		{
			WINDOWPOS structure = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
			structure.hwndInsertAfter = HWND_BOTTOM;
			Marshal.StructureToPtr(structure, m.LParam, fDeleteOld: false);
		}
		base.WndProc(ref m);
	}

	private void Relayout()
	{
		Opacity = (double)Math.Clamp(S.DeskOpacity, 30, 100) / 100.0;
		int val = 16 + (S.DeskMonth ? 250 : 0) + (S.DeskTodo ? 150 : 0) + (S.DeskCountdown ? 110 : 0);
		Size = new Size((int)(300f * K), (int)((float)Math.Max(60, val) * K));
		Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
		int num = ((S.DeskX >= 0) ? S.DeskX : (workingArea.Right - Width - (int)(24f * K)));
		int num2 = ((S.DeskY >= 0) ? S.DeskY : (workingArea.Top + (int)(24f * K)));
		if (!SystemInformation.VirtualScreen.Contains(new Point(num + 20, num2 + 20)))
		{
			num = workingArea.Right - Width - 24;
			num2 = workingArea.Top + 24;
		}
		Location = new Point(num, num2);
		using GraphicsPath graphicsPath = new GraphicsPath();
		int num3 = (int)(14f * K);
		graphicsPath.AddArc(0, 0, num3, num3, 180f, 90f);
		graphicsPath.AddArc(Width - num3, 0, num3, num3, 270f, 90f);
		graphicsPath.AddArc(Width - num3, Height - num3, num3, num3, 0f, 90f);
		graphicsPath.AddArc(0, Height - num3, num3, num3, 90f, 90f);
		graphicsPath.CloseFigure();
		Region? region = Region;
		Region = new Region(graphicsPath);
		region?.Dispose();
	}

	private void QuickNote()
	{
		string text = PlusForm.Prompt("记一笔", $"{DateTime.Now:M月d日 HH:mm}，写点什么（保存到记事本）：", "");
		if (text.Trim().Length != 0)
		{
			NoteStore.All.Add(new NoteItem
			{
				Title = ((text.Trim().Length > 20) ? text.Trim().Substring(0, 20) : text.Trim()),
				Text = text.Trim()
			});
			NoteStore.Save();
			new ReminderToast("\ud83d\udcdd 已记到记事本", text.Trim(), null, Color.Empty).AutoClose(3).Show();
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
		Theme theme = new Theme
		{
			Dark = true,
			Back = BackColor,
			Card = BackColor,
			Text = Color.FromArgb(240, 240, 240),
			Sub = Color.FromArgb(170, 170, 170),
			Dim = Color.Gray,
			Accent = Color.FromArgb(76, 175, 110),
			AccentText = Color.Black,
			Festival = Color.FromArgb(255, 150, 110),
			Weekend = Color.FromArgb(255, 120, 120),
			Off = Color.FromArgb(90, 200, 120),
			Work = Color.FromArgb(240, 150, 70),
			Line = Color.FromArgb(70, 70, 70),
			Hover = Color.FromArgb(50, 50, 50)
		};
		float num = 8f * K;
		float num2 = Width;
		using (Font font = new Font(UiFont.Name, 10.5f * K, FontStyle.Bold, GraphicsUnit.Point))
		{
			using Font font2 = new Font(UiFont.Name, 9.5f * K, GraphicsUnit.Point);
			using SolidBrush solidBrush = new SolidBrush(theme.Text);
			using SolidBrush brush = new SolidBrush(theme.Sub);
			using SolidBrush brush2 = new SolidBrush(theme.Accent);
			using SolidBrush solidBrush2 = new SolidBrush(theme.Weekend);
			if (S.DeskMonth)
			{
				MonthPainter.Draw(graphics, new RectangleF(8f * K, num, num2 - 16f * K, 240f * K), DateTime.Today.Year, DateTime.Today.Month, theme, small: false, S.WeekStartsMonday);
				num += 250f * K;
			}
			if (S.DeskTodo)
			{
				graphics.DrawString("待办", font, brush2, 12f * K, num);
				num += 22f * K;
				List<TodoItem> obj = (S.TodoOn ? TodoStore.Sorted(TodoStore.All.Where((TodoItem t) => !t.Done && string.IsNullOrEmpty(t.ParentId))).Take(5).ToList() : new List<TodoItem>());
				if (obj.Count == 0)
				{
					graphics.DrawString(S.TodoOn ? "没有未完成的待办" : "待办清单已关闭", font2, brush, 14f * K, num);
					num += 20f * K;
				}
				foreach (TodoItem item3 in obj)
				{
					string title = item3.Title;
					DateTime? dueDate = item3.DueDate;
					string text;
					if (dueDate.HasValue)
					{
						DateTime valueOrDefault = dueDate.GetValueOrDefault();
						text = "  " + ((valueOrDefault == DateTime.Today) ? "今天" : valueOrDefault.ToString("M/d"));
					}
					else
					{
						text = "";
					}
					graphics.DrawString("☐ " + title + text, font2, d(item3) ? solidBrush2 : solidBrush, new RectangleF(14f * K, num, num2 - 24f * K, 20f * K));
					num += 20f * K;
				}
				num += 6f * K;
			}
			if (!S.DeskCountdown)
			{
				return;
			}
			graphics.DrawString("倒计时", font, brush2, 12f * K, num);
			num += 22f * K;
			List<(CountdownItem c, DateTime n)> list = (from c in S.Countdowns
				select (c: c, n: c.Next(DateTime.Now)) into x
				where x.n >= DateTime.Today
				orderby x.n
				select x).Take(4).ToList();
			if (list.Count == 0)
			{
				graphics.DrawString("还没有倒计时", font2, brush, 14f * K, num);
			}
			foreach (var item4 in list)
			{
				CountdownItem item = item4.c;
				DateTime item2 = item4.n;
				int days = (item2.Date - DateTime.Today).Days;
				graphics.DrawString(item.Name + "  " + ((days == 0) ? "就是今天" : $"还有 {days} 天"), font2, solidBrush, new RectangleF(14f * K, num, num2 - 24f * K, 20f * K));
				num += 20f * K;
			}
		}
		static bool d(TodoItem t)
		{
			DateTime? dueDate2 = t.DueDate;
			if (dueDate2.HasValue)
			{
				DateTime valueOrDefault2 = dueDate2.GetValueOrDefault();
				return valueOrDefault2 < DateTime.Today;
			}
			return false;
		}
	}
}
