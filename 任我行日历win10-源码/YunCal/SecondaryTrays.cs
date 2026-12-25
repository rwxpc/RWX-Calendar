using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace YunCal;

public static class SecondaryTrays
{
	private delegate bool EnumProc(nint h, nint l);

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc f, nint l);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint h, StringBuilder s, int n);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint h);

	public static List<nint> All()
	{
		List<nint> l = new List<nint>();
		StringBuilder sb = new StringBuilder(64);
		EnumWindows((nint h, nint _) =>
		{
			sb.Clear();
			GetClassName(h, sb, 64);
			if (sb.ToString() == "Shell_SecondaryTrayWnd" && IsWindowVisible(h))
			{
				l.Add(h);
			}
			return true;
		}, IntPtr.Zero);
		return l;
	}
}
