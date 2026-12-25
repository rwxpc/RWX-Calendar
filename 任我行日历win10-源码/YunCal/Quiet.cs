using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace YunCal;

public static class Quiet
{
	private struct RECT
	{
		public int L;

		public int T;

		public int R;

		public int B;
	}

	private static readonly object Lk = new object();

	private static readonly List<Action> Pending = new List<Action>();

	private static bool _v;

	private static DateTime _at;

	private static DateTime _appsAt;

	private static string _why = "";

	private static string _app = "";

	public static string Why => _why;

	public static bool Active
	{
		get
		{
			AppSettings cfg = Weather.Cfg;
			if (cfg == null || !cfg.QuietOn)
			{
				return false;
			}
			lock (Lk)
			{
				if ((DateTime.Now - _at).TotalSeconds < 2.0)
				{
					return _v;
				}
				_at = DateTime.Now;
				_v = false;
				_why = "";
				if (cfg.QuietFullscreen)
				{
					try
					{
						if (SHQueryUserNotificationState(out var state) == 0 && (state == 2 || state == 3 || state == 4))
						{
							_v = true;
							_why = ((state == 4) ? "演示模式" : "全屏");
						}
					}
					catch
					{
					}
					if (!_v)
					{
						try
						{
							nint foregroundWindow = GetForegroundWindow();
							StringBuilder stringBuilder = new StringBuilder(64);
							GetClassName(foregroundWindow, stringBuilder, 64);
							string text = stringBuilder.ToString();
							if (foregroundWindow != IntPtr.Zero && text != "Progman" && text != "WorkerW" && text != "Shell_TrayWnd" && GetWindowRect(foregroundWindow, out var r))
							{
								Rectangle bounds = Screen.FromHandle(foregroundWindow).Bounds;
								if (r.L <= bounds.Left && r.T <= bounds.Top && r.R >= bounds.Right && r.B >= bounds.Bottom)
								{
									_v = true;
									_why = "全屏";
								}
							}
						}
						catch
						{
						}
					}
				}
				if (!_v && cfg.QuietAppsOn)
				{
					if ((DateTime.Now - _appsAt).TotalSeconds >= 15.0)
					{
						_appsAt = DateTime.Now;
						_app = "";
						foreach (string item in from x in (cfg.QuietApps ?? "").Replace("，", ",").Split(',')
							select x.Trim().Replace(".exe", "") into x
							where x.Length > 0
							select x)
						{
							try
							{
								Process[] processesByName = Process.GetProcessesByName(item);
								bool flag = processesByName.Length != 0;
								Process[] array = processesByName;
								for (int num = 0; num < array.Length; num++)
								{
									array[num].Dispose();
								}
								if (flag)
								{
									_app = item;
									break;
								}
							}
							catch
							{
							}
						}
					}
					if (_app.Length > 0)
					{
						_v = true;
						_why = _app;
					}
				}
				return _v;
			}
		}
	}

	[DllImport("shell32.dll")]
	private static extern int SHQueryUserNotificationState(out int state);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint h, out RECT r);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint h, StringBuilder sb, int n);

	public static bool Defer(Action a)
	{
		AppSettings cfg = Weather.Cfg;
		if (cfg == null || !cfg.QuietFlush)
		{
			return false;
		}
		lock (Lk)
		{
			if (Pending.Count >= 50)
			{
				return false;
			}
			Pending.Add(a);
			return true;
		}
	}

	public static void Flush()
	{
		lock (Lk)
		{
			if (Pending.Count == 0)
			{
				return;
			}
		}
		if (Active)
		{
			return;
		}
		List<Action> list;
		lock (Lk)
		{
			list = Pending.ToList();
			Pending.Clear();
		}
		foreach (Action item in list)
		{
			try
			{
				item();
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		}
	}
}
