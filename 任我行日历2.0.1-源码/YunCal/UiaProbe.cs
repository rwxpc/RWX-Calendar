using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace YunCal;

internal static class UiaProbe
{
	public struct PT
	{
		public int x;

		public int y;
	}

	[ComImport]
	[Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IUIAutomation
	{
		void _0();

		void _1();

		void _2();

		void _3();

		[PreserveSig]
		int ElementFromPoint(PT pt, out IUIAutomationElement? el);

		void _5();

		void _6();

		void _7();

		void _8();

		void _9();

		void _10();

		[PreserveSig]
		int get_ControlViewWalker(out IUIAutomationTreeWalker? w);
	}

	[ComImport]
	[Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IUIAutomationElement
	{
		void _0();

		void _1();

		void _2();

		void _3();

		void _4();

		void _5();

		void _6();

		[PreserveSig]
		int GetCurrentPropertyValue(int id, [MarshalAs(UnmanagedType.Struct)] out object? v);
	}

	[ComImport]
	[Guid("4042c624-389c-4afc-a630-9df854a541fc")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IUIAutomationTreeWalker
	{
		[PreserveSig]
		int GetParentElement(IUIAutomationElement el, out IUIAutomationElement? parent);
	}

	private const int UIA_BoundingRectangle = 30001;

	private const int UIA_Name = 30005;

	private const int UIA_AutomationId = 30011;

	private const int UIA_ClassName = 30012;

	private static readonly Regex TimeRx = new Regex("\\d{1,2}\\s*[:：]\\s*\\d{2}", RegexOptions.Compiled);

	private static readonly Regex NotClockRx = new Regex("音量|声音|扬声器|网络|WLAN|Wi-?Fi|以太网|电池|快速设置|输入指示|语言|Volume|Speaker|Network|Battery|Quick ?settings", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static IUIAutomation? _uia;

	private static IUIAutomationTreeWalker? _walker;

	private static bool _failed;

	private static DateTime _lastDiag = DateTime.MinValue;

	private static int _diagCount;

	private static bool Init()
	{
		if (_uia != null)
		{
			return true;
		}
		if (_failed)
		{
			return false;
		}
		try
		{
			Type typeFromCLSID = Type.GetTypeFromCLSID(new Guid("ff48dba4-60ef-4201-aa87-54103eef594e"));
			_uia = ((typeFromCLSID == null) ? null : (Activator.CreateInstance(typeFromCLSID) as IUIAutomation));
			if (_uia == null || _uia.get_ControlViewWalker(out _walker) != 0 || _walker == null)
			{
				_uia = null;
				_failed = true;
				Paths.Log("UIA 不可用");
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			_failed = true;
			Paths.Log("UIA 初始化失败：" + ex.Message);
			return false;
		}
	}

	private static string Str(IUIAutomationElement e, int id)
	{
		try
		{
			object v;
			return (e.GetCurrentPropertyValue(id, out v) == 0 && v is string text) ? text : "";
		}
		catch
		{
			return "";
		}
	}

	private static Rectangle Box(IUIAutomationElement e)
	{
		try
		{
			if (e.GetCurrentPropertyValue(30001, out object v) == 0 && v is double[] array && array.Length == 4)
			{
				return new Rectangle((int)array[0], (int)array[1], (int)array[2], (int)array[3]);
			}
		}
		catch
		{
		}
		return Rectangle.Empty;
	}

	private static void Rel(object? o)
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

	private static int At(int x, int y, Rectangle bar, out Rectangle clock, List<string>? diag)
	{
		clock = Rectangle.Empty;
		if (_uia.ElementFromPoint(new PT
		{
			x = x,
			y = y
		}, out IUIAutomationElement el) != 0 || el == null)
		{
			return 0;
		}
		List<IUIAutomationElement> list = new List<IUIAutomationElement> { el };
		try
		{
			IUIAutomationElement iUIAutomationElement = el;
			for (int i = 0; i < 7; i++)
			{
				string text = Str(iUIAutomationElement, 30005);
				string text2 = Str(iUIAutomationElement, 30012);
				string text3 = Str(iUIAutomationElement, 30011);
				diag?.Add(text2 + "/" + text3 + "/" + text);
				Rectangle rectangle = Box(iUIAutomationElement);
				if (rectangle.Width > bar.Width / 2)
				{
					break;
				}
				if (NotClockRx.IsMatch(text))
				{
					return -1;
				}
				if (TimeRx.IsMatch(text) && rectangle.Width > 0 && rectangle.Width < bar.Width / 3 && rectangle.Height <= bar.Height + 4)
				{
					clock = rectangle;
					if (_walker.GetParentElement(iUIAutomationElement, out IUIAutomationElement parent) == 0 && parent != null)
					{
						list.Add(parent);
						Rectangle rectangle2 = Box(parent);
						string input = Str(parent, 30005);
						if (TimeRx.IsMatch(input) && !NotClockRx.IsMatch(input) && rectangle2.Width < bar.Width / 3 && rectangle2.Contains(rectangle))
						{
							clock = rectangle2;
						}
					}
					return 1;
				}
				if (_walker.GetParentElement(iUIAutomationElement, out IUIAutomationElement parent2) != 0 || parent2 == null)
				{
					break;
				}
				list.Add(parent2);
				iUIAutomationElement = parent2;
			}
			return 0;
		}
		finally
		{
			foreach (IUIAutomationElement item in list)
			{
				Rel(item);
			}
		}
	}

	public static Rectangle FindClock(Rectangle bar)
	{
		if (bar.IsEmpty || bar.Width < bar.Height || !Init())
		{
			return Rectangle.Empty;
		}
		try
		{
			int y = bar.Top + bar.Height / 2;
			int num = Math.Max(6, bar.Height / 6);
			bool flag = _diagCount < 5 && (DateTime.Now - _lastDiag).TotalSeconds > 60.0;
			List<string> list = (flag ? new List<string>() : null);
			int num2 = bar.Right - 3;
			int num3 = 0;
			while (num2 > bar.Left + bar.Width / 2 && num3 < 60)
			{
				list?.Add($"@{num2}:");
				if (At(num2, y, bar, out var clock, list) == 1)
				{
					return clock;
				}
				num2 -= num;
				num3++;
			}
			if (flag)
			{
				_diagCount++;
				_lastDiag = DateTime.Now;
				Paths.Log("UIA 未找到时钟：" + string.Join(" | ", list.Take(80)));
			}
		}
		catch (Exception ex)
		{
			Paths.Log("UIA 查询失败：" + ex.Message);
		}
		return Rectangle.Empty;
	}
}
