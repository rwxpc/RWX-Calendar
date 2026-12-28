using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

public sealed class TaskbarClock : NativeWindow, IDisposable
{
	private readonly AppSettings S;

	private nint _tray;

	private nint _bar;

	private nint _min;

	private nint _notify;

	private int _mode = -1;

	private int _w;

	private int _h;

	private string _lastText = "";

	private bool _tracking;

	private bool _shiftedNotify;

	private bool _disposed;

	private bool _popup;

	private bool _hidden;

	private int _px = int.MinValue;

	private int _py;

	private int _pw;

	private int _ph;

	private DateTime _lastTop;

	private DateTime _lastCoverCheck = DateTime.MinValue;

	private DateTime _lastCoverRelocate = DateTime.MinValue;

	private readonly LayeredSurface _surf = new LayeredSurface();

	private Font _font1;

	private Font _font2;

	private string _fontKey;

	private static readonly StringFormat CenterFmt = MakeCenterFmt();

	private Bitmap _measureBmp;

	private Graphics _measureG;

	private string _measureKey;

	private int _measureVal;

	private bool _cover;

	private Color _back;

	private DateTime _backAt;

	private int _hFit;

	private Font? _fit1;

	private Font? _fit2;

	private string _fitKey = "";

	private string _rl1 = "";

	private string _rl2 = "";

	private float _rs = 1f;

	private Timer? _wxAnim;

	private int _animSkip;

	public Rectangle ScreenBounds { get; private set; }

	public string Status { get; private set; } = "";

	private Color BaseColor => S.TextColorMode switch
	{
		1 => Color.White, 
		2 => Color.Black, 
		_ => AppSettings.SystemDark ? Color.White : Color.Black, 
	};

	private Color Color1
	{
		get
		{
			if (S.Color1 == 0)
			{
				return BaseColor;
			}
			return Color.FromArgb(255, Color.FromArgb(S.Color1));
		}
	}

	private Color Color2
	{
		get
		{
			if (S.Color2 == 0)
			{
				return BaseColor;
			}
			return Color.FromArgb(255, Color.FromArgb(S.Color2));
		}
	}

	public event Action LeftClick;

	public event Action RightClick;

	public event Action HoverEnter;

	public event Action HoverLeave;

	public TaskbarClock(AppSettings s)
	{
		S = s;
	}

	public void Reset()
	{
		_w = 0;
		_lastText = "";
		Detach();
	}

	private void Detach()
	{
		RestoreTaskList();
		if (Handle != IntPtr.Zero)
		{
			DestroyHandle();
		}
		_tray = IntPtr.Zero;
	}

	private void RestoreTaskList()
	{
		if (_mode == 0 && Native.IsWindow(_min) && Native.IsWindow(_notify) && Native.IsWindow(_bar) && Native.IsWindow(_tray))
		{
			Native.GetWindowRect(_tray, out var r);
			Native.GetWindowRect(_notify, out var r2);
			if (_shiftedNotify && r2.Right < r.Right)
			{
				Native.POINT p = new Native.POINT(r.Right - r2.Width, r2.Top);
				Native.ScreenToClient(_tray, ref p);
				Native.MoveWindow(_notify, p.X, p.Y, r2.Width, r2.Height, repaint: true);
				Native.GetWindowRect(_notify, out r2);
			}
			Native.GetWindowRect(_min, out var r3);
			Native.GetWindowRect(_bar, out var r4);
			Native.POINT p2 = new Native.POINT(r3.Left, r3.Top);
			Native.ScreenToClient(_bar, ref p2);
			int w = Math.Max(r3.Width, Math.Min(r4.Right, r2.Left) - r3.Left);
			Native.MoveWindow(_min, p2.X, p2.Y, w, r3.Height, repaint: true);
		}
		_shiftedNotify = false;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			try
			{
				Detach();
			}
			catch
			{
			}
			SysClock.Restore(S, exiting: true);
			_measureG?.Dispose();
			_measureBmp?.Dispose();
			_font1?.Dispose();
			_font2?.Dispose();
			_surf.Dispose();
			_measureG = null;
			_measureBmp = null;
			_font1 = null;
			_font2 = null;
		}
	}

	public void Tick(DateTime now, bool force)
	{
		if (_disposed)
		{
			return;
		}
		nint num = Native.FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero)
		{
			Status = "未找到任务栏";
			if (Handle != IntPtr.Zero)
			{
				DestroyHandle();
			}
			return;
		}
		WxIcon.Animate = S.AnimWeatherIcon;
#if WIN7_EDITION
		// Win7 专用版：始终用覆盖窗自绘完整时钟（不注入 explorer、不写系统区域格式、不叠加独立图标窗）
		_cover = S.ClockKind == 1 && S.SysCustom;
#else
		// Win10/11 统一通过 longrl32/longrl64.dll 钩子 + 共享内存真正接管系统时钟；
		// 仅当系统时钟确实未显示自定义内容（Notify）时才回退覆盖模式（SysAutoCover）。
		_cover = S.ClockKind == 1 && S.SysCustom && S.SysAutoCover && SysClock.NotShown;
		if (S.ClockKind == 1 && !_cover && (DateTime.Now - _lastCoverCheck).TotalSeconds >= 30.0)
		{
			_lastCoverCheck = DateTime.Now;
			SysClock.CheckShown(S, now);
			_cover = S.SysCustom && S.SysAutoCover && SysClock.NotShown;
		}
#endif
		if (S.ClockKind == 1 && !_cover)
		{
			if (Handle != IntPtr.Zero)
			{
				try
				{
					DestroyHandle();
				}
				catch
				{
				}
				Detach();
			}
			Fmt.Use12 = S.Use12Hour;
			SysClock.Apply(S, now);
			SysClock.CheckShown(S, now);
			// 本次 Tick 内刚判定为「没显示自定义内容」→ 立刻转入覆盖模式（不再多等一轮，避免闪烁）
			if (S.SysCustom && S.SysAutoCover && SysClock.NotShown)
			{
				_cover = true;
			}
			else
			{
				Rectangle hitRect = (ScreenBounds = SysClock.ClockRect(S, now));
				SysClock.HitRect = hitRect;
				SysClock.SwallowClick = S.SysClickPanel;
				SysClock.OwnMenu = S.ClockMenu;
				SysClock.StartHook(() =>
				{
					LeftClick?.Invoke();
				}, () =>
				{
					HoverEnter?.Invoke();
				}, () =>
				{
					HoverLeave?.Invoke();
				}, () =>
				{
					RightClick?.Invoke();
				});
				SysClock.UpdateIcon(S, now, S.HideInFullscreen && Native.ForegroundIsFullscreen());
				Status = ((S.SysCustom && ClockHook.LastError != "") ? ("系统时钟（自定义样式未生效：" + ClockHook.LastError + "）") : ((S.SysCustom && SysClock.NotShown) ? "系统时钟（这个 Windows 版本的任务栏时钟没有显示自定义内容，已停止叠加图标；可改用“独立时钟”）" : "系统时钟"));
				return;
			}
		}
		if (!SysClock.Active)
		{
			Dictionary<string, string> sysBackup = S.SysBackup;
			if ((sysBackup == null || sysBackup.Count <= 0) && !SysClock.HasFileBackup)
			{
				goto IL_0209;
			}
			SysClock.Restore(S);
		}
		IL_0209:
		int num2 = (_cover ? 1 : S.Mode);
		nint num3 = Native.FindWindowEx(num, IntPtr.Zero, "TrayNotifyWnd", null);
		nint num4 = Native.FindWindowEx(num, IntPtr.Zero, "ReBarWindow32", null);
		nint num5 = ((num4 != IntPtr.Zero) ? Native.FindWindowEx(num4, IntPtr.Zero, "MSTaskSwWClass", null) : IntPtr.Zero);
		if (num2 == 0 && (num3 == IntPtr.Zero || num5 == IntPtr.Zero))
		{
			num2 = 1;
			Status = "当前任务栏不支持嵌入（Win11 新任务栏），已自动改为覆盖系统时钟";
		}
		else
		{
			Status = ((num2 == 0) ? "嵌入任务栏" : "覆盖系统时钟");
		}
		if (_cover)
		{
#if WIN7_EDITION
			Status = "系统时钟（Win7 专用版：覆盖窗接管，不注入 explorer，不修改系统区域格式）";
#else
			Status = "系统时钟（这个 Windows 版本的任务栏时钟不显示自定义内容，已自动改为覆盖在系统时钟上显示）";
#endif
		}
		if (Handle == IntPtr.Zero || num != _tray || num2 != _mode || !Native.IsWindow(Handle))
		{
			if (Handle != IntPtr.Zero)
			{
				try
				{
					DestroyHandle();
				}
				catch
				{
				}
			}
			_tray = num;
			_mode = num2;
			_bar = num4;
			_min = num5;
			_notify = num3;
			_w = 0;
			_lastText = "";
			_px = int.MinValue;
			_hidden = false;
			Create();
			force = true;
		}
		_bar = num4;
		_min = num5;
		_notify = num3;
		Fmt.Use12 = S.Use12Hour;
		string text = Fmt.Line(S.Line1, now);
		string text2 = Fmt.Line(S.Line2, now);
		string text3 = text + "\n" + text2 + ((S.ShowWeatherIcon && Weather.Shown) ? ("|" + Weather.Code) : "");
		Native.GetWindowRect(num, out var r);
		int num6 = (int)Native.GetDpiForWindow(num);
		if (num6 <= 0)
		{
			num6 = 96;
		}
		float num7 = (float)num6 / 96f;
		int num8;
		if (_mode == 0)
		{
			Native.GetWindowRect(num3, out var r2);
			num8 = ((r2.Height > 0) ? r2.Height : r.Height);
		}
		else
		{
			num8 = r.Height;
		}
		if (r.Width < r.Height)
		{
			num8 = (int)(40f * num7);
		}
		bool hide = _mode == 1 && S.HideInFullscreen && Native.ForegroundIsFullscreen();
		if (!force && text3 == _lastText && num8 == _h)
		{
			Layout(r, num7, hide);
			return;
		}
		int num9 = Measure(text, text2, num8, num7);
		bool flag = num9 > _w || num9 < _w - (int)(6f * num7) || num8 != _h;
		if (flag)
		{
			_w = num9;
			_h = num8;
		}
		Layout(r, num7, hide);
		if ((force | flag) || text3 != _lastText)
		{
			Render(text, text2, num7);
			_lastText = text3;
		}
	}

	private void Create()
	{
		CreateParams createParams = new CreateParams
		{
			Caption = "YunCalClock",
			X = 0,
			Y = 0,
			Width = 10,
			Height = 10
		};
		_popup = _mode == 1 || !Native.ChildLayeredOk;
		if (_popup)
		{
			createParams.Parent = _tray;
			createParams.Style = -1879048192;
			createParams.ExStyle = 134742152;
		}
		else if (_mode == 0)
		{
			createParams.Parent = _tray;
			createParams.Style = 1409286144;
			createParams.ExStyle = 524288;
		}
		else
		{
			createParams.Style = -1879048192;
			createParams.ExStyle = 134742152;
		}
		CreateHandle(createParams);
		Native.NoPeek(Handle);
	}

	private void PlaceIfChanged(nint after, int x, int y)
	{
		bool flag = _popup && (DateTime.Now - _lastTop).TotalSeconds >= (double)(Native.IsWin7OrOlder ? 1 : 3);
		if (_hidden || x != _px || y != _py || _w != _pw || _h != _ph || flag)
		{
			Native.SetWindowPos(Handle, after, x, y, _w, _h, 80u);
			_px = x;
			_py = y;
			_pw = _w;
			_ph = _h;
			_hidden = false;
			_lastTop = DateTime.Now;
		}
	}

	private void Layout(Native.RECT rt, float scale, bool hide)
	{
		if (Handle == IntPtr.Zero)
		{
			return;
		}
		if (hide)
		{
			if (!_hidden)
			{
				Native.ShowWindow(Handle, 0);
				_hidden = true;
			}
			return;
		}
		int num = (int)((float)S.OffsetX * scale);
		if (_mode == 0)
		{
			Native.GetWindowRect(_notify, out var r);
			int num2;
			if (S.Position == 0 && rt.Width > rt.Height)
			{
				num2 = rt.Right + num - _w;
				if (r.Right > num2 || (_shiftedNotify && r.Right < num2 - 1))
				{
					Native.POINT p = new Native.POINT(num2 - r.Width, r.Top);
					Native.ScreenToClient(_tray, ref p);
					Native.MoveWindow(_notify, p.X, p.Y, r.Width, r.Height, repaint: true);
					_shiftedNotify = true;
					Native.GetWindowRect(_notify, out r);
				}
			}
			else
			{
				num2 = r.Left - (int)(2f * scale) + num - _w;
			}
			Native.GetWindowRect(_min, out var r2);
			int num3 = Math.Min(num2, r.Left);
			if (r2.Right > num3 - 1)
			{
				Native.POINT p2 = new Native.POINT(r2.Left, r2.Top);
				Native.ScreenToClient(_bar, ref p2);
				Native.MoveWindow(_min, p2.X, p2.Y, Math.Max(0, num3 - 1 - r2.Left), r2.Height, repaint: true);
			}
			if (_popup)
			{
				PlaceIfChanged(Native.HWND_TOPMOST, num2, r.Top + (r.Height - _h) / 2);
			}
			else
			{
				Native.POINT p3 = new Native.POINT(num2, r.Top + (r.Height - _h) / 2);
				Native.ScreenToClient(_tray, ref p3);
				PlaceIfChanged(Native.HWND_TOP, p3.X, p3.Y);
			}
			ScreenBounds = new Rectangle(num2, r.Top + (r.Height - _h) / 2, _w, _h);
			return;
		}
		nint num4 = ((_notify != IntPtr.Zero) ? Native.FindWindowEx(_notify, IntPtr.Zero, "TrayClockWClass", null) : IntPtr.Zero);
		int num5;
		if (num4 != IntPtr.Zero && Native.IsWindowVisible(num4))
		{
			Native.GetWindowRect(num4, out var r3);
			num5 = r3.Right;
		}
		else
		{
			if (rt.Width > rt.Height)
			{
				Rectangle clock;
				Rectangle rectangle = (clock = TrayLocator.Clock);
				if (!rectangle.IsEmpty)
				{
					num5 = clock.Right;
					goto IL_02ef;
				}
			}
			num5 = rt.Right - (int)((float)((Environment.OSVersion.Version.Build >= 26100) ? 48 : 12) * scale);
		}
		goto IL_02ef;
		IL_02ef:
		num5 += num;
		int y = rt.Top + (rt.Height - _h) / 2;
		if (rt.Width < rt.Height)
		{
			num5 = rt.Right;
			y = rt.Bottom - _h - (int)(4f * scale);
		}
		Rectangle clock2 = TrayLocator.Clock;
		if (_cover && rt.Width > rt.Height && !clock2.IsEmpty)
		{
			// 覆盖模式：必须完整盖住系统时钟所在区域（含 Win11 新任务栏里居中的时钟），
			// 否则右下角会同时露出系统时钟和本程序时钟 —— 用户看到的「没完全替换」。
			int num6 = Math.Max(_w, clock2.Width);
			if (num6 != _w)
			{
				_w = num6;
				Render((_rl1 == "") ? Fmt.Line(S.Line1, DateTime.Now) : _rl1, _rl2, scale);
			}
			num5 = clock2.Right + num;
#if WIN7_EDITION
			// Win7 经典任务栏：取任务栏垂直中部、覆盖窗左侧 12px 的背景色，避开圆角/边角透明区
			SampleBack(num5 - _w - 12, rt.Top + rt.Height / 2);
#else
			SampleBack(num5 - _w - 3, rt.Top + Math.Max(2, (int)(3f * scale)));
#endif
			// 系统偶尔会把覆盖窗口压到下面，每 1.5 秒重新置顶并重定位一次
			if ((DateTime.Now - _lastCoverRelocate).TotalSeconds >= 1.5)
			{
				_lastCoverRelocate = DateTime.Now;
				_px = int.MinValue;
			}
			PlaceIfChanged(Native.HWND_TOPMOST, num5 - _w, y);
			ScreenBounds = new Rectangle(num5 - _w, y, _w, _h);
			return;
		}
		PlaceIfChanged(Native.HWND_TOPMOST, num5 - _w, y);
		ScreenBounds = new Rectangle(num5 - _w, y, _w, _h);
	}

	private static StringFormat MakeCenterFmt()
	{
		StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic)
		{
			Alignment = StringAlignment.Center
		};
		stringFormat.FormatFlags |= StringFormatFlags.NoWrap;
		return stringFormat;
	}

	private void MakeFonts(float scale)
	{
		float val = ((S.FontSize2 > 0f) ? S.FontSize2 : S.FontSize);
		string text = S.FontName + "|" + S.FontSize + "|" + val + "|" + S.Bold1 + S.Bold2 + "|" + scale;
		if (_font1 == null || text != _fontKey)
		{
			_font1?.Dispose();
			_font2?.Dispose();
			_font1 = new Font(FontUtil.Ok(S.FontName), Math.Max(6f, S.FontSize) * scale * 96f / 72f, S.Bold1 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
			_font2 = new Font(FontUtil.Ok(S.FontName), Math.Max(6f, val) * scale * 96f / 72f, S.Bold2 ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
			_fontKey = text;
		}
	}

	private int Measure(string l1, string l2, int h, float scale)
	{
		if (_measureG == null)
		{
			_measureBmp = new Bitmap(1, 1);
			_measureG = Graphics.FromImage(_measureBmp);
			_measureG.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
		}
		Graphics measureG = _measureG;
		MakeFonts(scale);
		string text = Digits8(l1);
		string text2 = Digits8(l2);
		string text3 = text + "\n" + text2 + "|" + _fontKey + "|" + h + "|" + (S.ShowWeatherIcon && Weather.Shown);
		if (text3 == _measureKey)
		{
			return _measureVal;
		}
		_measureKey = text3;
		_hFit = h;
		(Font, Font) tuple = FitFonts(measureG, !string.IsNullOrEmpty(l2), scale);
		Font item = tuple.Item1;
		Font item2 = tuple.Item2;
		float num = Math.Max(measureG.MeasureString(text, item, 2000, StringFormat.GenericTypographic).Width, measureG.MeasureString(text2, item2, 2000, StringFormat.GenericTypographic).Width);
		float num2 = ((S.ShowWeatherIcon && Weather.Shown) ? ((float)h * 0.62f + 6f * scale) : 0f);
		return _measureVal = (int)Math.Ceiling(num + num2 + 14f * scale);
	}

	private (Font, Font) FitFonts(Graphics g, bool two, float scale)
	{
		MakeFonts(scale);
		int num = ((_h > 0) ? _h : _hFit);
		if (num <= 0)
		{
			return (_font1, _font2);
		}
		float num2 = (float)num - 4f * scale;
		float num3 = _font1.GetHeight(g) + (two ? _font2.GetHeight(g) : 0f);
		if (num3 <= num2)
		{
			return (_font1, _font2);
		}
		float num4 = Math.Max(0.55f, num2 / num3);
		string text = _fontKey + "|" + num + "|" + two + "|" + num4.ToString("0.000");
		if (_fit1 == null || text != _fitKey)
		{
			_fit1?.Dispose();
			_fit2?.Dispose();
			_fit1 = new Font(_font1.FontFamily, _font1.Size * num4, _font1.Style, GraphicsUnit.Pixel);
			_fit2 = new Font(_font2.FontFamily, _font2.Size * num4, _font2.Style, GraphicsUnit.Pixel);
			_fitKey = text;
		}
		return (_fit1, _fit2);
	}

	private void SampleBack(int x, int y)
	{
		if ((DateTime.Now - _backAt).TotalSeconds < 2.0 && _back.A != 0)
		{
			return;
		}
		_backAt = DateTime.Now;
		nint dC = Native.GetDC(IntPtr.Zero);
		try
		{
			uint pixel = Native.GetPixel(dC, x, y);
			if (pixel == uint.MaxValue)
			{
#if WIN7_EDITION
				// 采样失败时回退为 Win7 默认深色任务栏，保证覆盖窗完全不透明
				_back = Color.FromArgb(255, 30, 30, 30);
#endif
				return;
			}
			Color color = Color.FromArgb(255, (int)(pixel & 0xFF), (int)((pixel >> 8) & 0xFF), (int)((pixel >> 16) & 0xFF));
			if (color != _back)
			{
				_back = color;
				if (_rl1 != "")
				{
					Render(_rl1, _rl2, _rs);
				}
			}
		}
		finally
		{
			Native.ReleaseDC(IntPtr.Zero, dC);
		}
	}

	private static string Digits8(string s)
	{
		char[] array = s.ToCharArray();
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] >= '0' && array[i] <= '9')
			{
				array[i] = '8';
			}
		}
		return new string(array);
	}

	private void AnimTick()
	{
		if (S.ClockKind == 0 && WxIcon.Animate && S.ShowWeatherIcon && Weather.Shown && Handle != IntPtr.Zero && !_hidden && (S.Mode != 0 || ++_animSkip % 3 == 0))
		{
			Render(_rl1, _rl2, _rs);
		}
	}

	private void Render(string l1, string l2, float scale)
	{
		if (Handle == IntPtr.Zero || _w <= 0 || _h <= 0)
		{
			return;
		}
		_rl1 = l1;
		_rl2 = l2;
		_rs = scale;
		if (_wxAnim == null)
		{
			_wxAnim = new Timer
			{
				Interval = 80
			};
			_wxAnim.Tick += (object? _, EventArgs _) =>
			{
				AnimTick();
			};
			_wxAnim.Start();
		}
		using (Graphics graphics = _surf.Begin(_w, _h))
		{
#if WIN7_EDITION
			// Win7 版：覆盖窗必须不透明，彻底遮住系统时钟，杜绝双层文字重影
			graphics.Clear(_cover ? ((_back.A == 0) ? Color.FromArgb(255, 30, 30, 30) : _back) : Color.FromArgb(1, 0, 0, 0));
#else
			graphics.Clear((_cover && _back.A != 0) ? _back : Color.FromArgb(1, 0, 0, 0));
#endif
			graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			MakeFonts(scale);
			using SolidBrush brush = new SolidBrush(Color1);
			using SolidBrush brush2 = new SolidBrush(Color2);
			float num = ((S.ShowWeatherIcon && Weather.Shown) ? ((float)_h * 0.62f) : 0f);
			float num2 = (float)_w - num - ((num > 0f) ? (6f * scale) : 0f) - 14f * scale;
			bool flag = !string.IsNullOrEmpty(l2);
			(Font, Font) tuple = FitFonts(graphics, flag, scale);
			Font item = tuple.Item1;
			Font item2 = tuple.Item2;
			float height = item.GetHeight(graphics);
			float height2 = item2.GetHeight(graphics);
			if (num > 0f && Math.Max(graphics.MeasureString(l1, item, 2000, StringFormat.GenericTypographic).Width, flag ? graphics.MeasureString(l2, item2, 2000, StringFormat.GenericTypographic).Width : 0f) > num2 + 1f)
			{
				num = 0f;
				num2 = (float)_w - 14f * scale;
			}
			float num3 = (flag ? (height + height2) : height);
			float num4 = ((float)_h - num3) / 2f;
			StringFormat centerFmt = CenterFmt;
			float x = 7f * scale;
			graphics.DrawString(l1, item, brush, new RectangleF(x, num4, num2, height + 2f), centerFmt);
			if (flag)
			{
				graphics.DrawString(l2, item2, brush2, new RectangleF(x, num4 + height, num2, height2 + 2f), centerFmt);
			}
			if (num > 0f)
			{
				RectangleF r = new RectangleF((float)_w - 7f * scale - num, ((float)_h - num) / 2f, num, num);
				int hour = DateTime.Now.Hour;
				WxIcon.Draw(graphics, r, Weather.Kind(Weather.Code), hour < 6 || hour >= 18, WxIcon.T);
			}
		}
		_surf.Push(Handle);
	}

	private void Push(Bitmap bmp)
	{
		nint dC = Native.GetDC(IntPtr.Zero);
		nint num = Native.CreateCompatibleDC(dC);
		nint num2 = IntPtr.Zero;
		nint num3 = IntPtr.Zero;
		try
		{
			num2 = bmp.GetHbitmap(Color.FromArgb(0));
			num3 = Native.SelectObject(num, num2);
			Native.SIZE psize = new Native.SIZE(bmp.Width, bmp.Height);
			Native.POINT pptSrc = new Native.POINT(0, 0);
			Native.BLENDFUNCTION pblend = new Native.BLENDFUNCTION
			{
				BlendOp = 0,
				SourceConstantAlpha = byte.MaxValue,
				AlphaFormat = 1
			};
			Native.UpdateLayeredWindow(Handle, dC, IntPtr.Zero, ref psize, num, ref pptSrc, 0, ref pblend, 2);
		}
		finally
		{
			if (num3 != IntPtr.Zero)
			{
				Native.SelectObject(num, num3);
			}
			if (num2 != IntPtr.Zero)
			{
				Native.DeleteObject(num2);
			}
			Native.DeleteDC(num);
			Native.ReleaseDC(IntPtr.Zero, dC);
		}
	}

	protected override void WndProc(ref Message m)
	{
		switch (m.Msg)
		{
		case 33:
			m.Result = 3;
			return;
		case 32:
			Native.ArrowCursor();
			m.Result = 1;
			return;
		case 514:
			LeftClick?.Invoke();
			break;
		case 516:
			if (S.ClockMenu)
			{
				return;
			}
			break;
		case 517:
			if (S.ClockMenu)
			{
				RightClick?.Invoke();
				return;
			}
			break;
		case 123:
			if (S.ClockMenu)
			{
				return;
			}
			break;
		case 512:
			if (!_tracking)
			{
				Native.TRACKMOUSEEVENT t = new Native.TRACKMOUSEEVENT
				{
					cbSize = Marshal.SizeOf<Native.TRACKMOUSEEVENT>(),
					dwFlags = 2u,
					hwndTrack = Handle
				};
				Native.TrackMouseEvent(ref t);
				_tracking = true;
				HoverEnter?.Invoke();
			}
			break;
		case 675:
			_tracking = false;
			HoverLeave?.Invoke();
			break;
		}
		base.WndProc(ref m);
	}
}
