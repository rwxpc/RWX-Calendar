using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YunCal;

public sealed class SecondaryClock : Form
{
	private struct RECT
	{
		public int L;

		public int T;

		public int R;

		public int B;
	}

	private static readonly List<SecondaryClock> _all = new List<SecondaryClock>();

	private static Timer _t;

	public static Action OpenPanel;

	private readonly AppSettings S;

	private readonly IntPtr _tray;

	private static bool _dark = true;

	private static DateTime _darkAt;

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

	public static void Sync(AppSettings s)
	{
		List<IntPtr> list = ((s.SecClockOn && s.ClockKind == 0) ? SecondaryTrays.All() : new List<IntPtr>());
		foreach (SecondaryClock item in _all.ToList())
		{
			if (!list.Contains(item._tray))
			{
				_all.Remove(item);
				try
				{
					item.Close();
				}
				catch
				{
				}
			}
		}
		foreach (IntPtr t in list)
		{
			if (!_all.Any((SecondaryClock c) => c._tray == t))
			{
				SecondaryClock secondaryClock = new SecondaryClock(s, t);
				_all.Add(secondaryClock);
				secondaryClock.Show();
			}
		}
		foreach (SecondaryClock item2 in _all)
		{
			item2.Place();
		}
		if (_t != null)
		{
			return;
		}
		_t = new Timer
		{
			Interval = 1000
		};
		_t.Tick += (object _, EventArgs _) =>
		{
			foreach (SecondaryClock item3 in _all)
			{
				item3.Invalidate();
			}
		};
		_t.Start();
	}

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(IntPtr h, out RECT r);

	private SecondaryClock(AppSettings s, IntPtr tray)
	{
		S = s;
		_tray = tray;
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		TopMost = true;
		StartPosition = FormStartPosition.Manual;
		AutoScaleMode = AutoScaleMode.None;
		DoubleBuffered = true;
		BackColor = Color.FromArgb(32, 32, 32);
		Click += (object _, EventArgs _) =>
		{
			OpenPanel?.Invoke();
		};
	}

	private void Place()
	{
		if (!GetWindowRect(_tray, out var r))
		{
			return;
		}
		int num = r.B - r.T;
		int num2 = (int)((double)num * 2.4);
		if (num <= r.R - r.L)
		{
			Rectangle rectangle = new Rectangle(r.R - num2 - (int)((double)num * 0.6), r.T, num2, num);
			if (Bounds != rectangle)
			{
				Bounds = rectangle;
			}
		}
	}

	private static bool Dark()
	{
		if ((DateTime.Now - _darkAt).TotalSeconds < 60.0)
		{
			return _dark;
		}
		_darkAt = DateTime.Now;
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
			_dark = !(registryKey?.GetValue("SystemUsesLightTheme") is int num) || num != 1;
		}
		catch
		{
		}
		return _dark;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		DateTime now = DateTime.Now;
		string s = Fmt.Line(S.Line1, now);
		string text = Fmt.Line(S.Line2, now);
		bool flag = Dark();
		BackColor = (flag ? Color.FromArgb(32, 32, 32) : Color.FromArgb(238, 238, 238));
		using Font font = new Font(UiFont.Name, (float)Height * 0.26f, GraphicsUnit.Pixel);
		using Font font2 = new Font(UiFont.Name, (float)Height * 0.22f, GraphicsUnit.Pixel);
		using SolidBrush brush = new SolidBrush(flag ? Color.White : Color.Black);
		StringFormat format = new StringFormat
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Center
		};
		if (string.IsNullOrEmpty(text))
		{
			graphics.DrawString(s, font, brush, ClientRectangle, format);
			return;
		}
		graphics.DrawString(s, font, brush, new RectangleF(0f, 0f, Width, (float)Height * 0.52f), format);
		graphics.DrawString(text, font2, brush, new RectangleF(0f, (float)Height * 0.48f, Width, (float)Height * 0.5f), format);
	}
}
