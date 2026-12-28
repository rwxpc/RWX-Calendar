using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;

namespace YunCal;

internal static class Native
{
	public struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;

		public int Width => Right - Left;

		public int Height => Bottom - Top;
	}

	public struct POINT(int x, int y)
	{
		public int X = x;

		public int Y = y;
	}

	public struct SIZE(int x, int y)
	{
		public int cx = x;

		public int cy = y;
	}

	[StructLayout(LayoutKind.Sequential, Pack = 1)]
	public struct BLENDFUNCTION
	{
		public byte BlendOp;

		public byte BlendFlags;

		public byte SourceConstantAlpha;

		public byte AlphaFormat;
	}

	public struct TRACKMOUSEEVENT
	{
		public int cbSize;

		public uint dwFlags;

		public nint hwndTrack;

		public uint dwHoverTime;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct MONITORINFO
	{
		public int cbSize;

		public RECT rcMonitor;

		public RECT rcWork;

		public uint dwFlags;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct OSVI
	{
		public int Size;

		public int Major;

		public int Minor;

		public int Build;

		public int Platform;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string Sp;
	}

	public const int WS_CHILD = 1073741824;

	public const int WS_VISIBLE = 268435456;

	public const int WS_POPUP = int.MinValue;

	public const int WS_CLIPSIBLINGS = 67108864;

	public const int WS_EX_LAYERED = 524288;

	public const int WS_EX_TOOLWINDOW = 128;

	public const int WS_EX_TOPMOST = 8;

	public const int WS_EX_NOACTIVATE = 134217728;

	public const uint SWP_NOSIZE = 1u;

	public const uint SWP_NOMOVE = 2u;

	public const uint SWP_NOZORDER = 4u;

	public const uint SWP_NOACTIVATE = 16u;

	public const uint SWP_SHOWWINDOW = 64u;

	public const uint SWP_NOOWNERZORDER = 512u;

	public static readonly nint HWND_TOP = IntPtr.Zero;

	public static readonly nint HWND_TOPMOST = new IntPtr(-1);

	public const int ULW_ALPHA = 2;

	public const uint TME_LEAVE = 2u;

	public const int WM_MOUSEMOVE = 512;

	public const int WM_LBUTTONUP = 514;

	public const int WM_RBUTTONUP = 517;

	public const int WM_MOUSELEAVE = 675;

	public const int WM_MOUSEACTIVATE = 33;

	public const int MA_NOACTIVATE = 3;

	private static bool _noDpiApi;

	private static nint _arrow;

	private static Version _os;

	public static Version OsVersion
	{
		get
		{
			if (_os != null)
			{
				return _os;
			}
			try
			{
				OSVI v = new OSVI
				{
					Size = Marshal.SizeOf<OSVI>()
				};
				if (RtlGetVersion(ref v) == 0)
				{
					return _os = new Version(v.Major, v.Minor, v.Build);
				}
			}
			catch
			{
			}
			return _os = Environment.OSVersion.Version;
		}
	}

	public static bool ChildLayeredOk
	{
		get
		{
			if (OsVersion.Major <= 6)
			{
				if (OsVersion.Major == 6)
				{
					return OsVersion.Minor >= 2;
				}
				return false;
			}
			return true;
		}
	}

	public static bool IsWin7OrOlder => !ChildLayeredOk;

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint FindWindow(string cls, string name);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint FindWindowEx(nint parent, nint after, string cls, string name);

	[DllImport("user32.dll")]
	public static extern bool GetWindowRect(nint h, out RECT r);

	[DllImport("user32.dll")]
	public static extern bool IsWindow(nint h);

	[DllImport("user32.dll")]
	public static extern bool IsWindowVisible(nint h);

	[DllImport("user32.dll")]
	public static extern bool MoveWindow(nint h, int x, int y, int w, int hgt, bool repaint);

	[DllImport("user32.dll")]
	public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hgt, uint flags);

	[DllImport("user32.dll")]
	public static extern bool ScreenToClient(nint h, ref POINT p);

	[DllImport("user32.dll")]
	public static extern bool ShowWindow(nint h, int cmd);

	[DllImport("user32.dll", EntryPoint = "GetDpiForWindow")]
	private static extern uint _GetDpiForWindow(nint h);

	public static uint GetDpiForWindow(nint h)
	{
		if (!_noDpiApi)
		{
			try
			{
				return _GetDpiForWindow(h);
			}
			catch (EntryPointNotFoundException)
			{
				_noDpiApi = true;
			}
		}
		try
		{
			using Graphics graphics = Graphics.FromHwnd(IntPtr.Zero);
			return (uint)graphics.DpiX;
		}
		catch
		{
			return 96u;
		}
	}

	[DllImport("user32.dll")]
	public static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	public static extern nint GetShellWindow();

	[DllImport("user32.dll")]
	public static extern nint GetDesktopWindow();

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetClassName(nint h, StringBuilder sb, int max);

	[DllImport("user32.dll")]
	public static extern nint MonitorFromWindow(nint h, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool GetMonitorInfo(nint hMon, ref MONITORINFO mi);

	[DllImport("user32.dll")]
	public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT t);

	[DllImport("user32.dll")]
	public static extern bool SetForegroundWindow(nint h);

	[DllImport("user32.dll", SetLastError = true)]
	public static extern bool UpdateLayeredWindow(nint hwnd, nint hdcDst, nint pptDst, ref SIZE psize, nint hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

	[DllImport("user32.dll")]
	public static extern nint GetDC(nint h);

	[DllImport("gdi32.dll")]
	public static extern uint GetPixel(nint hdc, int x, int y);

	[DllImport("user32.dll")]
	public static extern int ReleaseDC(nint h, nint dc);

	[DllImport("gdi32.dll")]
	public static extern nint CreateCompatibleDC(nint dc);

	[DllImport("gdi32.dll")]
	public static extern bool DeleteDC(nint dc);

	[DllImport("gdi32.dll")]
	public static extern nint SelectObject(nint dc, nint obj);

	[DllImport("gdi32.dll")]
	public static extern bool DeleteObject(nint obj);

	[DllImport("dwmapi.dll")]
	public static extern int DwmSetWindowAttribute(nint h, int attr, ref int val, int size);

	[DllImport("psapi.dll")]
	private static extern bool EmptyWorkingSet(nint hProcess);

	[DllImport("user32.dll")]
	private static extern nint LoadCursor(nint inst, nint id);

	[DllImport("user32.dll")]
	private static extern nint SetCursor(nint c);

	public static void ArrowCursor()
	{
		if (_arrow == IntPtr.Zero)
		{
			_arrow = LoadCursor(IntPtr.Zero, 32512);
		}
		SetCursor(_arrow);
	}

	[DllImport("kernel32.dll")]
	private static extern bool TerminateProcess(nint h, uint code);

	public static void HardExit(int code = 0)
	{
		try
		{
			TerminateProcess(GetCurrentProcess(), (uint)code);
		}
		catch
		{
		}
		Environment.Exit(code);
	}

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	public static void CollectGarbage()
	{
		try
		{
			GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
			GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: true);
		}
		catch
		{
		}
	}

	[DllImport("user32.dll")]
	private static extern int GetGuiResources(nint hProcess, int flags);

	public static string MemoryReport()
	{
		try
		{
			using Process process = Process.GetCurrentProcess();
			nint currentProcess = GetCurrentProcess();
			return $"工作集 {process.WorkingSet64 >> 20} MB，专用 {process.PrivateMemorySize64 >> 20} MB，托管堆 {GC.GetTotalMemory(forceFullCollection: false) >> 20} MB，GDI {GetGuiResources(currentProcess, 0)}，USER {GetGuiResources(currentProcess, 1)}，句柄 {process.HandleCount}，线程 {process.Threads.Count}";
		}
		catch (Exception ex)
		{
			return "读取失败：" + ex.Message;
		}
	}

	public static long PrivateMB()
	{
		try
		{
			using Process process = Process.GetCurrentProcess();
			return process.PrivateMemorySize64 >> 20;
		}
		catch
		{
			return 0L;
		}
	}

	public static void TrimMemory(bool emptyWorkingSet = true)
	{
		if (Chime.Busy)
		{
			return;
		}
		try
		{
			GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
			GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
			GC.WaitForPendingFinalizers();
			GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
			if (emptyWorkingSet)
			{
				EmptyWorkingSet(GetCurrentProcess());
			}
		}
		catch
		{
		}
	}

	public static string ClassOf(nint h)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		GetClassName(h, stringBuilder, 256);
		return stringBuilder.ToString();
	}

	public static void NoPeek(nint h)
	{
		try
		{
			int val = 1;
			DwmSetWindowAttribute(h, 12, ref val, 4);
			DwmSetWindowAttribute(h, 11, ref val, 4);
		}
		catch
		{
		}
	}

	public static void StyleWin11(nint h, bool dark)
	{
		try
		{
			int val = 2;
			DwmSetWindowAttribute(h, 33, ref val, 4);
			int val2 = (dark ? 1 : 0);
			DwmSetWindowAttribute(h, 20, ref val2, 4);
		}
		catch
		{
		}
	}

	[DllImport("ntdll.dll")]
	private static extern int RtlGetVersion(ref OSVI v);

	public static Rectangle TaskbarRectOrEmpty()
	{
		nint num = FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero || !GetWindowRect(num, out var r))
		{
			return Rectangle.Empty;
		}
		return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
	}

	public static string Glyph(string s)
	{
		if (!IsWin7OrOlder || string.IsNullOrEmpty(s))
		{
			return s;
		}
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		bool flag = false;
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i];
			if (char.IsHighSurrogate(c))
			{
				if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
				{
					i++;
				}
				flag = true;
			}
			else
			{
				if (char.IsLowSurrogate(c) || c == '\ufe0f' || c == '\u200d')
				{
					continue;
				}
				switch (c)
				{
				case '⚠':
					stringBuilder.Append('！');
					break;
				default:
					if (c != '⚙' && c != '⛅' && c != '⛈' && c != '☔' && c != '☕')
					{
						if (!flag || c != ' ' || (stringBuilder.Length != 0 && stringBuilder[stringBuilder.Length - 1] != ' '))
						{
							flag = false;
							stringBuilder.Append(c);
						}
						break;
					}
					goto case '⏩';
				case '⏩':
				case '⏪':
				case '⏫':
				case '⏬':
				case '⏭':
				case '⏮':
				case '⏯':
				case '⏰':
				case '⏱':
				case '⏲':
				case '⏳':
				case '⏴':
				case '⏵':
				case '⏶':
				case '⏷':
				case '⏸':
				case '⏹':
				case '⏺':
					flag = true;
					break;
				}
			}
		}
		return stringBuilder.ToString().TrimEnd();
	}

	public static bool ForegroundIsFullscreen()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == IntPtr.Zero || foregroundWindow == GetShellWindow() || foregroundWindow == GetDesktopWindow())
		{
			return false;
		}
		bool flag;
		switch (ClassOf(foregroundWindow))
		{
		case "WorkerW":
		case "Progman":
		case "Shell_TrayWnd":
		case "Shell_SecondaryTrayWnd":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return false;
		}
		if (!GetWindowRect(foregroundWindow, out var r))
		{
			return false;
		}
		MONITORINFO mi = new MONITORINFO
		{
			cbSize = Marshal.SizeOf<MONITORINFO>()
		};
		if (!GetMonitorInfo(MonitorFromWindow(foregroundWindow, 2u), ref mi))
		{
			return false;
		}
		if (r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top && r.Right >= mi.rcMonitor.Right)
		{
			return r.Bottom >= mi.rcMonitor.Bottom;
		}
		return false;
	}
}
