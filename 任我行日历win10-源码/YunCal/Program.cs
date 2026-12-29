using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace YunCal;

internal static class Program
{
	public static readonly DateTime Started = DateTime.Now;

	private static int _fatal;

	public static SynchronizationContext Ui;

	[STAThread]
	private static int Main(string[] args)
	{
		if (args.Length >= 2 && args[0] == "--synctime")
		{
			return TimeSync.ElevatedMain(args[1]);
		}
		if (Enumerable.Contains(args, "--restore-clock"))
		{
			try
			{
				SysClock.RestoreStandalone(AppSettings.Load());
			}
			catch
			{
				SysClock.RestoreStandalone();
			}
			return 0;
		}
		try
		{
			File.Delete(Environment.ProcessPath + ":Zone.Identifier");
		}
		catch
		{
		}
		if (GcTuning.RelaunchIfNeeded(args))
		{
			return 0;
		}
		bool createdNew;
		using Mutex mutex = new Mutex(initiallyOwned: true, "RWXCalendarWin10_Local_SingleInstance", out createdNew);
		if (!createdNew)
		{
			if (!Enumerable.Contains(args, "--restart"))
			{
				bool flag = false;
				try
				{
					using EventWaitHandle eventWaitHandle = EventWaitHandle.OpenExisting("RWXCalendarWin10_Local_ShowPanel");
					eventWaitHandle.Set();
					flag = true;
				}
				catch
				{
				}
				if (!flag && !Enumerable.Contains(args, "--autostart"))
				{
					try
					{
						MessageBox.Show("任我行日历已经在运行了（可能是另一个版本）。\n\n要换用这个版本，请先在任务栏时间上右键 → 退出，再重新打开。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
					}
					catch
					{
					}
				}
				return 0;
			}
			try
			{
				if (!mutex.WaitOne(15000))
				{
					return 0;
				}
			}
			catch (AbandonedMutexException)
			{
			}
		}
		try
		{
			File.Delete(Environment.ProcessPath + ":Zone.Identifier");
		}
		catch
		{
		}
		if (Enumerable.Contains(args, "--autostart"))
		{
			WaitForShell();
		}
		Stage("启动 v" + Application.ProductVersion);
		AppDomain.CurrentDomain.UnhandledException += (object _, UnhandledExceptionEventArgs e3) =>
		{
			Log(e3.ExceptionObject as Exception);
			if (e3.IsTerminating)
			{
				try
				{
					SysClock.RestoreStandalone(AppCore.Settings);
				}
				catch
				{
				}
				Fatal(e3.ExceptionObject as Exception);
			}
		};
		try
		{
			ApplicationConfiguration.Initialize();
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
			UiTheme.Start();
			ToolStripManager.Renderer = new UiMenuRenderer();
			Application.ThreadException += (object _, ThreadExceptionEventArgs e3) =>
			{
				Log(e3.Exception);
			};
			try
			{
				AppSettings.FixAutoStartPath();
			}
			catch (Exception e)
			{
				Log(e);
			}
			Stage("创建界面");
			AppCore context = new AppCore();
			Stage("进入消息循环");
			Application.Run(context);
			Stage("正常退出");
		}
		catch (Exception e2)
		{
			Log(e2);
			try
			{
				SysClock.RestoreStandalone(AppCore.Settings);
			}
			catch
			{
			}
			Fatal(e2);
		}
		SysClock.WaitBroadcast();
		try
		{
			mutex.ReleaseMutex();
		}
		catch
		{
		}
		Native.HardExit();
		return 0;
	}

	public static void Stage(string what)
	{
		try
		{
			string path = Path.Combine(Paths.DefaultDir, "startup.log");
			Directory.CreateDirectory(Paths.DefaultDir);
			string contents = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {what}\r\n";
			if (what.StartsWith("启动"))
			{
				File.WriteAllText(path, contents);
			}
			else
			{
				File.AppendAllText(path, contents);
			}
		}
		catch
		{
		}
	}

	private static void Fatal(Exception? e)
	{
		if (Interlocked.Exchange(ref _fatal, 1) != 0)
		{
			Native.HardExit(1);
		}
		Stage("出错退出：" + e?.GetType().Name + " " + e?.Message);
		try
		{
			MessageBox.Show("任我行日历遇到错误需要关闭，系统时钟格式已还原。\n\n" + e?.GetType().Name + "：" + e?.Message + "\n\n详细信息已记录在：" + Paths.File("error.log") + "\n把这个文件发给开发者可以帮助修复。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
		catch
		{
		}
		Native.HardExit(1);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindow(string cls, string title);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint h);

	private static void WaitForShell()
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (stopwatch.Elapsed.TotalSeconds < 120.0)
		{
			nint num = FindWindow("Shell_TrayWnd", null);
			if (num != IntPtr.Zero && IsWindowVisible(num))
			{
				break;
			}
			Thread.Sleep(1000);
		}
		Thread.Sleep(6000);
		try
		{
			File.AppendAllText(Paths.File("error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 开机自启：等待任务栏 {stopwatch.Elapsed.TotalSeconds:F0} 秒\r\n");
		}
		catch
		{
		}
	}

	public static void Log(Exception e)
	{
		try
		{
			File.AppendAllText(Paths.File("error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e}\r\n");
		}
		catch
		{
		}
	}
}
