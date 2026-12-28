using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Accessibility;

namespace YunCal;

internal static class TrayLocator
{
	private struct PT
	{
		public int x;

		public int y;
	}

	private static readonly Regex NotClockRx = new Regex("音量|声音|扬声器|网络|WLAN|Wi-?Fi|以太网|电池|快速设置|输入|语言|Volume|Speaker|Network|Battery|Quick ?settings|Input", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex TimeRx = new Regex("\\d{1,2}\\s*[:：]\\s*\\d{2}", RegexOptions.Compiled);

	private static volatile object _clock = Rectangle.Empty;

	private static DateTime _stamp = DateTime.MinValue;

	private static volatile bool _want;

	private static Thread? _thr;

	private static Rectangle _lastBar = Rectangle.Empty;

	private static DateTime _lastScan = DateTime.MinValue;

	public static volatile bool Precise;

	public static volatile bool Paused;

	private static Rectangle _lastLog;

	public static Rectangle Clock
	{
		get
		{
			_want = true;
			Start();
			if (!((DateTime.Now - _stamp).TotalSeconds < 30.0))
			{
				return Rectangle.Empty;
			}
			return (Rectangle)_clock;
		}
	}

	[DllImport("oleacc.dll")]
	private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object ppv);

	[DllImport("oleacc.dll")]
	private static extern int AccessibleChildren(IAccessible acc, int start, int count, [Out] object[] children, out int obtained);

	[DllImport("oleacc.dll")]
	private static extern int AccessibleObjectFromPoint(PT pt, [MarshalAs(UnmanagedType.Interface)] out IAccessible acc, out object child);

	private static void Start()
	{
		if (_thr == null)
		{
			_thr = new Thread(Loop)
			{
				IsBackground = true,
				Name = "YunCal.TrayLocator",
				Priority = ThreadPriority.BelowNormal
			};
			_thr.SetApartmentState(ApartmentState.MTA);
			_thr.Start();
		}
	}

	private static void Loop()
	{
		while (true)
		{
			try
			{
				if (_want)
				{
					_want = false;
					IntPtr intPtr = Native.FindWindow("Shell_TrayWnd", null);
					Rectangle rectangle = ((intPtr != IntPtr.Zero && Native.GetWindowRect(intPtr, out var r)) ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty);
					if (rectangle != _lastBar || (DateTime.Now - _lastScan).TotalSeconds >= 10.0 || (DateTime.Now - _stamp).TotalSeconds >= 20.0)
					{
						_lastBar = rectangle;
						_lastScan = DateTime.Now;
						Rectangle rectangle2 = Refine(Find(), rectangle);
						if (!rectangle2.IsEmpty)
						{
							_clock = rectangle2;
							_stamp = DateTime.Now;
						}
					}
					else
					{
						_stamp = DateTime.Now;
					}
				}
			}
			catch (Exception ex)
			{
				Paths.Log("TrayLocator " + ex.Message);
			}
			Thread.Sleep(1500);
		}
	}

	private static Rectangle Find()
	{
		IntPtr intPtr = Native.FindWindow("Shell_TrayWnd", null);
		if (intPtr == IntPtr.Zero || !Native.GetWindowRect(intPtr, out var r))
		{
			return Rectangle.Empty;
		}
		Rectangle bar = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
		if (bar.Width < bar.Height)
		{
			return Rectangle.Empty;
		}
		Rectangle best = Rectangle.Empty;
		List<IntPtr> list = new List<IntPtr>();
		IntPtr intPtr2 = IntPtr.Zero;
		while ((intPtr2 = Native.FindWindowEx(intPtr, intPtr2, "Windows.UI.Composition.DesktopWindowContentBridge", null)) != IntPtr.Zero)
		{
			list.Add(intPtr2);
		}
		list.Add(intPtr);
		Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
		foreach (IntPtr item in list)
		{
			if (AccessibleObjectFromWindow(item, 4294967292u, ref iid, out object ppv) != 0)
			{
				continue;
			}
			try
			{
				if (!(ppv is IAccessible acc))
				{
					continue;
				}
				int budget = 1500;
				Walk(acc, 0, bar, ref best, ref budget);
				goto IL_00fa;
			}
			finally
			{
				Release(ppv);
			}
			IL_00fa:
			if (!best.IsEmpty)
			{
				break;
			}
		}
		return best;
	}

	private static void Walk(IAccessible acc, int depth, Rectangle bar, ref Rectangle best, ref int budget)
	{
		if (depth > 14 || --budget < 0)
		{
			return;
		}
		int accChildCount;
		try
		{
			accChildCount = acc.accChildCount;
		}
		catch
		{
			return;
		}
		if (accChildCount <= 0 || accChildCount > 300)
		{
			return;
		}
		object[] array = new object[accChildCount];
		if (AccessibleChildren(acc, 0, accChildCount, array, out var obtained) != 0)
		{
			object[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				Release(array2[i]);
			}
			return;
		}
		try
		{
			for (int j = 0; j < obtained; j++)
			{
				if (!(array[j] is IAccessible accessible))
				{
					continue;
				}
				Rectangle rectangle;
				try
				{
					accessible.accLocation(out var pxLeft, out var pyTop, out var pcxWidth, out var pcyHeight, 0);
					rectangle = new Rectangle(pxLeft, pyTop, pcxWidth, pcyHeight);
				}
				catch
				{
					continue;
				}
				if (rectangle.Width <= 0 || rectangle.Height <= 0 || rectangle.Right < bar.Left + bar.Width / 2 || !rectangle.IntersectsWith(bar))
				{
					continue;
				}
				string input = "";
				try
				{
					input = accessible.get_accName((object)0) ?? "";
				}
				catch
				{
				}
				if (rectangle.Width < bar.Width / 3 && rectangle.Height <= bar.Height + 2 && TimeRx.IsMatch(input))
				{
					Rectangle best2 = Rectangle.Empty;
					Walk(accessible, depth + 1, bar, ref best2, ref budget);
					Rectangle rectangle2 = ((!best2.IsEmpty && rectangle.Contains(best2)) ? best2 : rectangle);
					if (best.IsEmpty || (rectangle2.Width < best.Width - 4 && rectangle2.IntersectsWith(best)) || (!rectangle2.IntersectsWith(best) && rectangle2.Right > best.Right))
					{
						best = rectangle2;
					}
				}
				else
				{
					Walk(accessible, depth + 1, bar, ref best, ref budget);
				}
			}
		}
		finally
		{
			object[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				Release(array2[i]);
			}
		}
	}

	private static int Classify(int x, int y, Rectangle bar)
	{
		IAccessible acc = null;
		object child = null;
		try
		{
			if (AccessibleObjectFromPoint(new PT
			{
				x = x,
				y = y
			}, out acc, out child) != 0 || acc == null)
			{
				return 0;
			}
			object obj = acc;
			object obj2 = child ?? ((object)0);
			for (int i = 0; i < 6; i++)
			{
				if (!(obj is IAccessible accessible))
				{
					break;
				}
				string input = "";
				try
				{
					input = accessible.get_accName(obj2) ?? "";
				}
				catch
				{
				}
				if (NotClockRx.IsMatch(input))
				{
					return -1;
				}
				if (TimeRx.IsMatch(input))
				{
					try
					{
						accessible.accLocation(out var _, out var _, out var pcxWidth, out var _, obj2);
						if (pcxWidth > bar.Width / 3)
						{
							return 0;
						}
					}
					catch
					{
					}
					return 1;
				}
				if (obj2 is int && (int)obj2 != 0)
				{
					obj2 = 0;
					continue;
				}
				object obj5 = null;
				try
				{
					obj5 = accessible.accParent;
				}
				catch
				{
				}
				if (obj != acc)
				{
					Release(obj);
				}
				if (obj5 == null)
				{
					return 0;
				}
				obj = obj5;
				obj2 = 0;
			}
			if (obj != acc)
			{
				Release(obj);
			}
			return 0;
		}
		catch
		{
			return 0;
		}
		finally
		{
			if (acc != null)
			{
				Release(acc);
			}
			if (child != null)
			{
				Release(child);
			}
		}
	}

	public static string ReadClockName(Rectangle clock)
	{
		if (clock.IsEmpty || Paused)
		{
			return null;
		}
		IAccessible acc = null;
		object child = null;
		try
		{
			if (AccessibleObjectFromPoint(new PT
			{
				x = clock.X + clock.Width / 2,
				y = clock.Y + clock.Height / 2
			}, out acc, out child) != 0 || acc == null)
			{
				return null;
			}
			object obj = acc;
			object obj2 = child ?? ((object)0);
			for (int i = 0; i < 6; i++)
			{
				if (!(obj is IAccessible accessible))
				{
					break;
				}
				string text = "";
				try
				{
					text = accessible.get_accName(obj2) ?? "";
				}
				catch
				{
				}
				if (TimeRx.IsMatch(text))
				{
					if (obj != acc)
					{
						Release(obj);
					}
					return text;
				}
				if (obj2 is int && (int)obj2 != 0)
				{
					obj2 = 0;
					continue;
				}
				object obj4 = null;
				try
				{
					obj4 = accessible.accParent;
				}
				catch
				{
				}
				if (obj != acc)
				{
					Release(obj);
				}
				if (obj4 == null)
				{
					return null;
				}
				obj = obj4;
				obj2 = 0;
			}
			if (obj != acc)
			{
				Release(obj);
			}
			return null;
		}
		catch
		{
			return null;
		}
		finally
		{
			if (acc != null)
			{
				Release(acc);
			}
			if (child != null)
			{
				Release(child);
			}
		}
	}

	private static Rectangle Refine(Rectangle cand, Rectangle bar)
	{
		if (Paused)
		{
			if (!Precise)
			{
				return cand;
			}
			return (Rectangle)_clock;
		}
		Precise = false;
		if (bar.IsEmpty || bar.Width < bar.Height)
		{
			return cand;
		}
		Rectangle rectangle = UiaProbe.FindClock(bar);
		if (!rectangle.IsEmpty)
		{
			Precise = true;
			if (rectangle != _lastLog)
			{
				_lastLog = rectangle;
				Paths.Log($"时钟区域（逐点确认，UIA）：{rectangle}，粗定位：{cand}");
			}
			return rectangle;
		}
		try
		{
			int y = bar.Top + bar.Height / 2;
			float num = Math.Max(1f, (float)bar.Height / 48f);
			int num2 = Math.Max(4, (int)(8f * num));
			int num3 = int.MinValue;
			if (!cand.IsEmpty)
			{
				int num4 = cand.Right - num2;
				while (num4 > cand.Left && num3 == int.MinValue)
				{
					if (Classify(num4, y, bar) == 1)
					{
						num3 = num4;
					}
					num4 -= num2 * 2;
				}
			}
			if (num3 == int.MinValue)
			{
				int num5 = bar.Right - num2;
				int num6 = 0;
				while (num5 > bar.Left + bar.Width * 2 / 3 && num6 < 40 && num3 == int.MinValue)
				{
					if (Classify(num5, y, bar) == 1)
					{
						num3 = num5;
					}
					num5 -= num2;
					num6++;
				}
			}
			if (num3 == int.MinValue)
			{
				return cand;
			}
			int num7 = Math.Max(bar.Left + bar.Width / 2, (cand.IsEmpty ? num3 : cand.Left) - (int)(200f * num));
			int num8 = num3;
			int num9;
			if (Classify(num7, y, bar) == 1)
			{
				num9 = num7;
			}
			else
			{
				while (num8 - num7 > 2)
				{
					int num10 = (num7 + num8) / 2;
					if (Classify(num10, y, bar) == 1)
					{
						num8 = num10;
					}
					else
					{
						num7 = num10;
					}
				}
				num9 = num8;
			}
			int num11 = num3;
			int num12 = bar.Right - 1;
			if (Classify(num12, y, bar) == 1)
			{
				num11 = num12;
			}
			else
			{
				while (num12 - num11 > 2)
				{
					int num13 = (num11 + num12) / 2;
					if (Classify(num13, y, bar) == 1)
					{
						num11 = num13;
					}
					else
					{
						num12 = num13;
					}
				}
			}
			int num14 = num11 + 1;
			if (num14 - num9 < 20)
			{
				return cand;
			}
			Rectangle rectangle2 = Rectangle.FromLTRB(num9, cand.IsEmpty ? bar.Top : cand.Top, num14, cand.IsEmpty ? bar.Bottom : cand.Bottom);
			Precise = true;
			if (rectangle2 != _lastLog)
			{
				_lastLog = rectangle2;
				Paths.Log($"时钟区域（逐点确认）：{rectangle2}，粗定位：{cand}");
			}
			return rectangle2;
		}
		catch
		{
			return cand;
		}
	}

	private static void Release(object o)
	{
		try
		{
			if (o != null && Marshal.IsComObject(o))
			{
				Marshal.ReleaseComObject(o);
			}
		}
		catch
		{
		}
	}
}
