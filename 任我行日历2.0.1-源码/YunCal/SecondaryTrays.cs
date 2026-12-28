using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace YunCal;

public static class SecondaryTrays
{
	private delegate bool EnumProc(IntPtr h, IntPtr l);

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumProc f, IntPtr l);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(IntPtr h, StringBuilder s, int n);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(IntPtr h);

	public static List<IntPtr> All()
	{
		List<IntPtr> l = new List<IntPtr>();
		StringBuilder sb = new StringBuilder(64);
		EnumWindows((IntPtr h, IntPtr _) =>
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
