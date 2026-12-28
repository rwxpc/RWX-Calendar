using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

internal sealed class SysWxIcon : NativeWindow
{
	private const int WS_EX_TRANSPARENT = 32;

	private Rectangle _r;

	private bool _shown;

	private DateTime _lastTop;

	private IntPtr _owner;

	private readonly LayeredSurface _surf = new LayeredSurface();

	private readonly Timer _anim = new Timer
	{
		Interval = 100
	};

	private bool _child;

	private DateTime _lastStatic;

	private bool _opaque;

	private Bitmap? _bg;

	private Bitmap? _buf;

	private DateTime _bgAt;

	private Rectangle _pending;

	private Rectangle _bgRect;

	public SysWxIcon()
	{
		_anim.Tick += (object _, EventArgs _) =>
		{
			Render();
		};
	}

	public void Place(Rectangle r)
	{
		if (r.IsEmpty || !Weather.Shown)
		{
			Hide();
			return;
		}
		IntPtr intPtr = Native.FindWindow("Shell_TrayWnd", null);
		if (intPtr == IntPtr.Zero)
		{
			Hide();
			return;
		}
		IntPtr intPtr2 = Native.FindWindowEx(intPtr, IntPtr.Zero, "TrayNotifyWnd", null);
		bool flag = Native.ChildLayeredOk && intPtr2 != IntPtr.Zero && Native.FindWindowEx(intPtr2, IntPtr.Zero, "TrayClockWClass", null) != IntPtr.Zero && !SysClock.Win11Native();
		if (Handle != IntPtr.Zero && (intPtr != _owner || flag != _child || !Native.IsWindow(Handle)))
		{
			_anim.Stop();
			DestroyHandle();
			_shown = false;
		}
		if (Handle == IntPtr.Zero)
		{
			_owner = intPtr;
			_child = flag;
			_r = Rectangle.Empty;
			_opaque = !flag && Native.IsWin7OrOlder;
			CreateParams createParams = new CreateParams
			{
				Caption = "YunCalSysIcon",
				Parent = (_opaque ? IntPtr.Zero : intPtr)
			};
			if (_opaque)
			{
				createParams.Style = int.MinValue;
				createParams.ExStyle = 134217896;
			}
			else if (flag)
			{
				createParams.Style = 1140850688;
				createParams.ExStyle = 134742048;
			}
			else
			{
				createParams.Style = int.MinValue;
				createParams.ExStyle = 134742184;
			}
			CreateHandle(createParams);
			Native.NoPeek(Handle);
		}
		bool flag2 = r != _r;
		if (_opaque)
		{
			if (_bgRect != r || _bg == null || (DateTime.Now - _bgAt).TotalMinutes >= 10.0)
			{
				if (_shown || _pending != r)
				{
					if (_shown)
					{
						Native.ShowWindow(Handle, 0);
					}
					_shown = false;
					_pending = r;
					_r = r;
					return;
				}
				CaptureBg(r);
			}
			Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, 80u);
			bool flag3 = !_shown;
			_r = r;
			_shown = true;
			_pending = Rectangle.Empty;
			if (WxIcon.Animate)
			{
				if (!_anim.Enabled)
				{
					_anim.Start();
				}
			}
			else
			{
				_anim.Stop();
			}
			if (flag3 || !WxIcon.Animate)
			{
				Render();
			}
			return;
		}
		if (_child)
		{
			if (flag2 || !_shown)
			{
				Native.POINT p = new Native.POINT(r.X, r.Y);
				Native.ScreenToClient(intPtr, ref p);
				Native.SetWindowPos(Handle, IntPtr.Zero, p.X, p.Y, r.Width, r.Height, 80u);
				_lastTop = DateTime.Now;
			}
		}
		else if (flag2 || !_shown || Native.IsWin7OrOlder || (DateTime.Now - _lastTop).TotalMilliseconds > 450.0)
		{
			Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, 80u);
			_lastTop = DateTime.Now;
		}
		_r = r;
		_shown = true;
		if (WxIcon.Animate && !_child)
		{
			if (!_anim.Enabled)
			{
				_anim.Start();
			}
		}
		else
		{
			if (_anim.Enabled)
			{
				_anim.Stop();
				flag2 = true;
			}
			if ((DateTime.Now - _lastStatic).TotalSeconds >= 60.0)
			{
				flag2 = true;
			}
		}
		if (flag2)
		{
			Render();
			_lastStatic = DateTime.Now;
		}
	}

	private void CaptureBg(Rectangle r)
	{
		try
		{
			_bg?.Dispose();
			_bg = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
			using (Graphics graphics = Graphics.FromImage(_bg))
			{
				graphics.CopyFromScreen(r.Location, Point.Empty, r.Size);
			}
			_bgAt = DateTime.Now;
			_bgRect = r;
		}
		catch (Exception ex)
		{
			_bg = null;
			_bgAt = DateTime.Now;
			_bgRect = r;
			Paths.Log("系统时钟图标截取背景失败：" + ex.Message);
		}
	}

	private void RenderOpaque()
	{
		if (_buf == null || _buf.Width != _r.Width || _buf.Height != _r.Height)
		{
			_buf?.Dispose();
			_buf = new Bitmap(_r.Width, _r.Height, PixelFormat.Format32bppRgb);
		}
		using (Graphics graphics = Graphics.FromImage(_buf))
		{
			if (_bg != null && _bg.Size == _buf.Size)
			{
				graphics.DrawImageUnscaled(_bg, 0, 0);
			}
			else
			{
				graphics.Clear(SystemColors.Control);
			}
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			int hour = DateTime.Now.Hour;
			WxIcon.Draw(graphics, new RectangleF(0f, 0f, _r.Width, _r.Height), Weather.Kind(Weather.Code), hour < 6 || hour >= 18, WxIcon.T);
		}
		try
		{
			using Graphics graphics2 = Graphics.FromHwnd(Handle);
			graphics2.DrawImageUnscaled(_buf, 0, 0);
		}
		catch
		{
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 132)
		{
			m.Result = (IntPtr)(-1);
		}
		else if (_opaque && m.Msg == 20)
		{
			m.Result = (IntPtr)1;
		}
		else if (_opaque && m.Msg == 15)
		{
			base.WndProc(ref m);
			ValidateRect(Handle, IntPtr.Zero);
			if (_shown)
			{
				RenderOpaque();
			}
		}
		else
		{
			base.WndProc(ref m);
		}
	}

	public void Hide()
	{
		_anim.Stop();
		if (Handle != IntPtr.Zero && _shown)
		{
			Native.ShowWindow(Handle, 0);
		}
		_shown = false;
	}

	[DllImport("user32.dll")]
	private static extern bool ValidateRect(IntPtr h, IntPtr r);

	public void Dispose()
	{
		Hide();
		_surf.Dispose();
		_bg?.Dispose();
		_buf?.Dispose();
		if (Handle != IntPtr.Zero)
		{
			DestroyHandle();
		}
	}

	private void Render()
	{
		if (Handle == IntPtr.Zero || !_shown || _r.Width <= 0)
		{
			return;
		}
		if (_opaque)
		{
			RenderOpaque();
			return;
		}
		using (Graphics graphics = _surf.Begin(_r.Width, _r.Height))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			int hour = DateTime.Now.Hour;
			WxIcon.Draw(graphics, new RectangleF(0f, 0f, _r.Width, _r.Height), Weather.Kind(Weather.Code), hour < 6 || hour >= 18, WxIcon.T);
		}
		if (_child)
		{
			_surf.Push(Handle);
		}
		else
		{
			_surf.Push(Handle, _r.Location);
		}
	}
}
