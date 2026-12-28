using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace YunCal;

public static class ClockHook
{
	// 与内嵌钩子 longrl32/longrl64.dll 内硬编码的共享内存名保持一致（Win7~Win11 通用接管通道）
	private const string MapName = "Local\\YunCalClockFmt_v1";

	private const int Slot = 128;

	private const int OffTime = 32;

	private const int OffShort = 288;

	private const int OffDate = 544;

	private const int Size = 4096;

	private const uint Magic = 1497582667u;

	private static MemoryMappedFile? _map;

	private static MemoryMappedViewAccessor? _view;

	private static uint _injectedPid;

	private static DateTime _lastTry = DateTime.MinValue;

	private static string _sig = "";

	private const string DllName = "longrl4.dll";

	private const string OldDllName = "yunclockhook_v1.dll";

	private static readonly string[] PrevDllNames = new string[3] { "longrl.dll", "longrl2.dll", "longrl3.dll" };

	private static bool _oldDone;

	public static bool Published { get; private set; }

	public static string LastError { get; private set; } = "";

	private static string DllPath => Path.Combine(Paths.DefaultDir, "longrl4.dll");

	[DllImport("kernel32.dll")]
	private static extern ulong GetTickCount64();

	private static bool Open()
	{
		if (_view != null)
		{
			return true;
		}
		try
		{
			_map = MemoryMappedFile.CreateOrOpen(MapName, 4096L, MemoryMappedFileAccess.ReadWrite);
			_view = _map.CreateViewAccessor(0L, 4096L, MemoryMappedFileAccess.ReadWrite);
			_view.Write(0L, 1497582667u);
			_view.Write(4L, 1u);
			return true;
		}
		catch (Exception ex)
		{
			LastError = "共享内存：" + ex.Message;
			Paths.Log("ClockHook.Open " + ex.Message);
			return false;
		}
	}

	private static void WriteStr(long off, string s)
	{
		if (s.Length > 127)
		{
			s = s.Substring(0, 127);
		}
		byte[] array = new byte[256];
		Encoding.Unicode.GetBytes(s, 0, s.Length, array, 0);
		_view.WriteArray(off, array, 0, array.Length);
	}

	public static bool Publish(string time, string shortTime, string date)
	{
#if WIN7_EDITION
		// Win7 版：完全不走钩子/共享内存通道，避免与龙日历等程序争抢 Local\YunCalClockFmt_v1
		return false;
#else
		if (!Open())
		{
			return false;
		}
		bool result = false;
		string text = time + "\u0001" + shortTime + "\u0001" + date;
		if (text != _sig || !Published)
		{
			int num = _view.ReadInt32(16L);
			_view.Write(16L, num | 1);
			WriteStr(32L, time);
			WriteStr(288L, shortTime);
			WriteStr(544L, date);
			_view.Write(16L, (num | 1) + 1);
			_sig = text;
			result = true;
			Published = true;
		}
		_view.Write(8L, GetTickCount64());
		return result;
#endif
	}

	public static bool Clear()
	{
#if WIN7_EDITION
		return false;
#else
		if (_view == null || !Published)
		{
			return false;
		}
		try
		{
			int num = _view.ReadInt32(16L);
			_view.Write(16L, num | 1);
			WriteStr(32L, "");
			WriteStr(288L, "");
			WriteStr(544L, "");
			_view.Write(16L, (num | 1) + 1);
			_view.Write(8L, 0uL);
		}
		catch
		{
		}
		Published = false;
		_sig = "";
		return true;
#endif
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindow(string c, string? t);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint h, out uint pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, uint pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint VirtualAllocEx(nint p, nint addr, nuint size, uint type, uint prot);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool VirtualFreeEx(nint p, nint addr, nuint size, uint type);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool WriteProcessMemory(nint p, nint addr, byte[] buf, nuint size, out nuint written);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint CreateRemoteThread(nint p, nint attr, nuint stack, nint start, nint param, uint flags, out uint tid);

	[DllImport("kernel32.dll")]
	private static extern uint WaitForSingleObject(nint h, uint ms);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string n);

	[DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
	private static extern nint GetProcAddress(nint m, string n);

	[DllImport("kernel32.dll")]
	private static extern bool IsWow64Process2(nint p, out ushort proc, out ushort native);

	private static bool ExtractDll()
	{
		try
		{
			using Stream stream = typeof(ClockHook).Assembly.GetManifestResourceStream(Environment.Is64BitProcess ? "YunCal.longrl64.dll" : "YunCal.longrl32.dll");
			if (stream == null)
			{
				LastError = "缺少钩子组件";
				return false;
			}
			byte[] array = new byte[stream.Length];
			stream.ReadExactly(array);
			Directory.CreateDirectory(Paths.DefaultDir);
			if (File.Exists(DllPath))
			{
				try
				{
					if (new FileInfo(DllPath).Length == array.Length && File.ReadAllBytes(DllPath).AsSpan().SequenceEqual(array))
					{
						return true;
					}
				}
				catch
				{
					return true;
				}
			}
			File.WriteAllBytes(DllPath, array);
			return true;
		}
		catch (Exception ex)
		{
			LastError = "释放钩子组件失败：" + ex.Message;
			return File.Exists(DllPath);
		}
	}

	private static bool LoadedIn(uint pid)
	{
		try
		{
			using Process process = Process.GetProcessById((int)pid);
			foreach (ProcessModule module in process.Modules)
			{
				if (string.Equals(module.ModuleName, "longrl4.dll", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	public static bool Ensure()
	{
#if WIN7_EDITION
		// Win7 版：禁止向 explorer 注入任何 DLL（Win7 经典任务栏注入 longrl4.dll 会导致系统死锁）
		LastError = "";
		return false;
#else
		nint num = FindWindow("Shell_TrayWnd", null);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		GetWindowThreadProcessId(num, out var pid);
		if (pid == 0)
		{
			return false;
		}
		if (pid == _injectedPid)
		{
			return true;
		}
		if ((DateTime.Now - _lastTry).TotalSeconds < 30.0)
		{
			return false;
		}
		_lastTry = DateTime.Now;
		if (Environment.Is64BitOperatingSystem != Environment.Is64BitProcess)
		{
			LastError = "请不要以 32 位兼容模式运行任我行日历";
			return false;
		}
		if (RuntimeInformation.OSArchitecture != Architecture.X64 && RuntimeInformation.OSArchitecture != Architecture.X86)
		{
			LastError = "只支持 x86 / x64 系统";
			return false;
		}
		CleanupOld();
		if (LoadedIn(pid))
		{
			_injectedPid = pid;
			LastError = "";
			return true;
		}
		if (!ExtractDll())
		{
			return false;
		}
		nint num2 = OpenProcess(1082u, inherit: false, pid);
		if (num2 == IntPtr.Zero)
		{
			LastError = "无法访问资源管理器进程（错误 " + Marshal.GetLastWin32Error() + "）";
			return false;
		}
		try
		{
			byte[] bytes = Encoding.Unicode.GetBytes(DllPath + "\0");
			nint num3 = VirtualAllocEx(num2, IntPtr.Zero, (nuint)bytes.Length, 12288u, 4u);
			if (num3 == IntPtr.Zero)
			{
				LastError = "分配内存失败";
				return false;
			}
			try
			{
				if (!WriteProcessMemory(num2, num3, bytes, (nuint)bytes.Length, out var _))
				{
					LastError = "写入失败";
					return false;
				}
				nint procAddress = GetProcAddress(GetModuleHandle("kernel32.dll"), "LoadLibraryW");
				nint num4 = CreateRemoteThread(num2, IntPtr.Zero, UIntPtr.Zero, procAddress, num3, 0u, out var _);
				if (num4 == IntPtr.Zero)
				{
					LastError = "加载钩子失败（错误 " + Marshal.GetLastWin32Error() + "，可能被安全软件拦截）";
					return false;
				}
				WaitForSingleObject(num4, 5000u);
				CloseHandle(num4);
			}
			finally
			{
				VirtualFreeEx(num2, num3, UIntPtr.Zero, 32768u);
			}
		}
		finally
		{
			CloseHandle(num2);
		}
		if (!LoadedIn(pid))
		{
			LastError = "钩子没有加载成功（可能被安全软件拦截）";
			return false;
		}
		_injectedPid = pid;
		LastError = "";
		Paths.Log("ClockHook: loaded into explorer " + pid);
		return true;
#endif
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint LoadLibraryEx(string f, nint h, uint flags);

	[DllImport("kernel32.dll")]
	private static extern bool FreeLibrary(nint h);

	[DllImport("kernel32.dll")]
	private static extern bool GetExitCodeThread(nint h, out uint code);

	private static bool RemoteCall(uint pid, nint remoteBase, string localDll, string export, int waitMs)
	{
		nint num = LoadLibraryEx(localDll, IntPtr.Zero, 1u);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		long num2;
		try
		{
			nint procAddress = GetProcAddress(num, export);
			if (procAddress == IntPtr.Zero)
			{
				procAddress = GetProcAddress(num, export + "@4");
			}
			if (procAddress == IntPtr.Zero)
			{
				return false;
			}
			num2 = (long)procAddress - (long)num;
		}
		finally
		{
			FreeLibrary(num);
		}
		return RemoteThread(pid, (nint)(remoteBase + num2), IntPtr.Zero, waitMs);
	}

	private static bool RemoteThread(uint pid, nint start, nint arg, int waitMs)
	{
		nint num = OpenProcess(1082u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		try
		{
			nint num2 = CreateRemoteThread(num, IntPtr.Zero, UIntPtr.Zero, start, arg, 0u, out var _);
			if (num2 == IntPtr.Zero)
			{
				return false;
			}
			bool result = WaitForSingleObject(num2, (uint)waitMs) == 0;
			CloseHandle(num2);
			return result;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private static IEnumerable<(uint pid, nint baseAddr, string path)> FindLoaded(string name)
	{
		List<(uint, nint, string)> list = new List<(uint, nint, string)>();
		Process[] processesByName = Process.GetProcessesByName("explorer");
		foreach (Process process in processesByName)
		{
			try
			{
				foreach (ProcessModule module in process.Modules)
				{
					if (string.Equals(module.ModuleName, name, StringComparison.OrdinalIgnoreCase))
					{
						list.Add(((uint)process.Id, module.BaseAddress, module.FileName));
					}
				}
			}
			catch
			{
			}
			finally
			{
				process.Dispose();
			}
		}
		return list;
	}

	public static void Unload()
	{
#if WIN7_EDITION
		// Win7 版从不注入钩子，退出时也不得远程卸载其他程序（如龙日历）的钩子
		return;
#else
		try
		{
			Clear();
			foreach (var item4 in FindLoaded("longrl4.dll"))
			{
				uint item = item4.pid;
				nint item2 = item4.baseAddr;
				string item3 = item4.path;
				bool flag = RemoteCall(item, item2, File.Exists(item3) ? item3 : DllPath, "LongrlUnload", 4000);
				Paths.Log("ClockHook: unload from explorer " + item + (flag ? " ok" : " timeout"));
			}
			_injectedPid = 0u;
			_lastTry = DateTime.MinValue;
			TryDelete(DllPath);
		}
		catch (Exception ex)
		{
			Paths.Log("ClockHook.Unload " + ex.Message);
		}
		try
		{
			_view?.Dispose();
			_map?.Dispose();
		}
		catch
		{
		}
		_view = null;
		_map = null;
#endif
	}

	private static void CleanupOld()
	{
		if (_oldDone)
		{
			return;
		}
		_oldDone = true;
		try
		{
			string text = Path.Combine(Paths.DefaultDir, "yunclockhook_v1.dll");
			foreach (var (pid, num, text2) in FindLoaded("yunclockhook_v1.dll"))
			{
				if (RemoteCall(pid, num, File.Exists(text2) ? text2 : text, "YunClockUnhook", 3000))
				{
					Thread.Sleep(600);
					nint procAddress = GetProcAddress(GetModuleHandle("kernel32.dll"), "FreeLibrary");
					RemoteThread(pid, procAddress, num, 3000);
					Paths.Log("ClockHook: removed old hook from explorer " + pid);
				}
			}
			TryDelete(text);
			string[] prevDllNames = PrevDllNames;
			foreach (string text3 in prevDllNames)
			{
				string text4 = Path.Combine(Paths.DefaultDir, text3);
				foreach (var item4 in FindLoaded(text3))
				{
					uint item = item4.pid;
					nint item2 = item4.baseAddr;
					string item3 = item4.path;
					bool flag = RemoteCall(item, item2, File.Exists(item3) ? item3 : text4, "LongrlUnload", 4000);
					Paths.Log("ClockHook: removed previous hook " + text3 + " from explorer " + item + (flag ? " ok" : " timeout"));
				}
				TryDelete(text4);
			}
		}
		catch (Exception ex)
		{
			Paths.Log("ClockHook.CleanupOld " + ex.Message);
		}
	}

	private static void TryDelete(string f)
	{
		for (int i = 0; i < 5; i++)
		{
			if (!File.Exists(f))
			{
				break;
			}
			try
			{
				File.Delete(f);
			}
			catch
			{
				Thread.Sleep(100);
			}
		}
	}
}
