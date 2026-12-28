using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

internal static class Environment
{
	public enum SpecialFolder
	{
		Desktop = 0,
		Programs = 2,
		MyDocuments = 5,
		Personal = MyDocuments,
		Startup = 7,
		StartMenu = 11,
		DesktopDirectory = 16,
		Fonts = 20,
		ApplicationData = 26,
		LocalApplicationData = 28,
		Windows = 36,
		System = 37,
		ProgramFiles = 38,
		UserProfile = 40,
		CommonApplicationData = 35
	}

	public static string ProcessPath => Application.ExecutablePath;

	private static Icon _appIcon;

	/// <summary>
	/// 安全获取程序图标。.NET Framework 4.8 的 Icon.ExtractAssociatedIcon 在 UNC 网络路径下
	/// 会抛 ArgumentException（“filePath 无效”），导致 SettingsForm 等窗口构造失败、点击设置无响应。
	/// 依次尝试：直接提取 → Shell SHGetFileInfo → 本地临时副本 → 系统默认图标。
	/// 注意：每次返回 _appIcon 的独立克隆。若返回共享实例，任一窗口关闭时 Dispose 图标
	/// 会让后续窗口 Show() 在 Form.UpdateWindowIcon → Icon.get_Handle() 抛
	/// ObjectDisposedException，表现为「设置日程 / 查看当日日程」点击无反应（重启进程才恢复）。
	/// </summary>
	public static Icon AppIcon
	{
		get
		{
			EnsureIcon();
			try
			{
				return (Icon)_appIcon.Clone();
			}
			catch
			{
				return _appIcon;
			}
		}
	}

	private static void EnsureIcon()
	{
		if (_appIcon != null)
		{
			return;
		}
		string path = ProcessPath;
		if (!string.IsNullOrEmpty(path))
		{
			try
			{
				_appIcon = System.Drawing.Icon.ExtractAssociatedIcon(path);
				if (_appIcon != null)
				{
					return;
				}
			}
			catch (Exception e)
			{
				Program.Log(new Exception("提取程序图标失败（可能是网络路径），改用 Shell 图标：" + e.Message));
			}
			try
			{
				_appIcon = ExtractShellIcon(path);
				if (_appIcon != null)
				{
					return;
				}
			}
			catch (Exception e)
			{
				Program.Log(new Exception("Shell 提取程序图标失败，改用本地临时副本：" + e.Message));
			}
			try
			{
				string temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rwxcal_icon_" + ProcessId + ".exe");
				System.IO.File.Copy(path, temp, true);
				try
				{
					_appIcon = System.Drawing.Icon.ExtractAssociatedIcon(temp);
				}
				finally
				{
					try
					{
						System.IO.File.Delete(temp);
					}
					catch
					{
					}
				}
				if (_appIcon != null)
				{
					return;
				}
			}
			catch
			{
			}
		}
		_appIcon = SystemIcons.Application;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct ShFileInfo
	{
		public IntPtr hIcon;
		public int iIcon;
		public uint dwAttributes;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfo")]
	private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref ShFileInfo psfi, uint cbFileInfo, uint uFlags);

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(IntPtr hIcon);

	private static Icon ExtractShellIcon(string path)
	{
		ShFileInfo info = new ShFileInfo();
		IntPtr result = SHGetFileInfo(path, 0u, ref info, (uint)Marshal.SizeOf(typeof(ShFileInfo)), 0x100u);
		if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
		{
			return null;
		}
		try
		{
			return (Icon)Icon.FromHandle(info.hIcon).Clone();
		}
		finally
		{
			DestroyIcon(info.hIcon);
		}
	}

	public static long TickCount64 => (long)GetTickCount64();

	public static int TickCount => System.Environment.TickCount;

	public static string CurrentDirectory
	{
		get
		{
			return System.Environment.CurrentDirectory;
		}
		set
		{
			System.Environment.CurrentDirectory = value;
		}
	}

	public static bool Is64BitOperatingSystem => System.Environment.Is64BitOperatingSystem;

	public static bool Is64BitProcess => System.Environment.Is64BitProcess;

	public static OperatingSystem OSVersion => System.Environment.OSVersion;

	public static string NewLine => System.Environment.NewLine;

	public static string MachineName => System.Environment.MachineName;

	public static int ProcessorCount => System.Environment.ProcessorCount;

	public static int ProcessId => Process.GetCurrentProcess().Id;

	public static string UserName => System.Environment.UserName;

	[DllImport("kernel32.dll")]
	private static extern ulong GetTickCount64();

	public static void Exit(int c)
	{
		System.Environment.Exit(c);
	}

	public static string ExpandEnvironmentVariables(string s)
	{
		return System.Environment.ExpandEnvironmentVariables(s);
	}

	public static string GetEnvironmentVariable(string s)
	{
		return System.Environment.GetEnvironmentVariable(s);
	}

	public static string GetFolderPath(SpecialFolder f)
	{
		return System.Environment.GetFolderPath((System.Environment.SpecialFolder)f);
	}

	public static string GetFolderPath(System.Environment.SpecialFolder f)
	{
		return System.Environment.GetFolderPath(f);
	}

	public static string[] GetCommandLineArgs()
	{
		return System.Environment.GetCommandLineArgs();
	}
}
