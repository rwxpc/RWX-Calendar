using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace YunCal;

public static class TimeSync
{
	private struct SYSTEMTIME
	{
		public ushort Year;

		public ushort Month;

		public ushort DayOfWeek;

		public ushort Day;

		public ushort Hour;

		public ushort Minute;

		public ushort Second;

		public ushort Ms;
	}

	public static readonly string[] Servers = new string[5] { "ntp.aliyun.com", "ntp.tencent.com", "cn.pool.ntp.org", "ntp.ntsc.ac.cn", "time.windows.com" };

	public static async Task<TimeSpan> QueryOffsetAsync(string server, int timeoutMs = 3000)
	{
		IPAddress address = (await Dns.GetHostAddressesAsync(server)).First((IPAddress a) => a.AddressFamily == AddressFamily.InterNetwork);
		using UdpClient udp = new UdpClient();
		udp.Connect(new IPEndPoint(address, 123));
		byte[] array = new byte[48];
		array[0] = 27;
		DateTime t0 = DateTime.UtcNow;
		await udp.SendAsync(array, array.Length);
		Task<UdpReceiveResult> recv = udp.ReceiveAsync();
		if (await Task.WhenAny(recv, Task.Delay(timeoutMs)) != recv)
		{
			throw new TimeoutException("服务器无响应");
		}
		DateTime utcNow = DateTime.UtcNow;
		byte[] d = recv.Result.Buffer;
		if (d.Length < 48)
		{
			throw new Exception("响应无效");
		}
		DateTime dateTime = Ts(32);
		DateTime dateTime2 = Ts(40);
		return TimeSpan.FromTicks(((dateTime - t0).Ticks + (dateTime2 - utcNow).Ticks) / 2);
		DateTime Ts(int i)
		{
			ulong num = ((ulong)d[i] << 24) | ((ulong)d[i + 1] << 16) | ((ulong)d[i + 2] << 8) | d[i + 3];
			ulong num2 = ((ulong)d[i + 4] << 24) | ((ulong)d[i + 5] << 16) | ((ulong)d[i + 6] << 8) | d[i + 7];
			return new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks((long)(num * 10000000 + (num2 * 10000000 >> 32)));
		}
	}

	public static bool RunElevatedSync(string server)
	{
		try
		{
			Process process = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--synctime " + server)
			{
				UseShellExecute = true,
				Verb = "runas"
			});
			process?.WaitForExit(20000);
			return process != null && process.HasExited && process.ExitCode == 0;
		}
		catch
		{
			return false;
		}
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetSystemTime(ref SYSTEMTIME st);

	public static int ElevatedMain(string server)
	{
		try
		{
			Run("sc", "config w32time start= auto");
			Run("net", "start w32time");
			Run("w32tm", "/config /manualpeerlist:\"" + server + ",0x9\" /syncfromflags:manual /update");
			TimeSpan result = QueryOffsetAsync(server).GetAwaiter().GetResult();
			DateTime dateTime = DateTime.UtcNow + result;
			SYSTEMTIME st = new SYSTEMTIME
			{
				Year = (ushort)dateTime.Year,
				Month = (ushort)dateTime.Month,
				Day = (ushort)dateTime.Day,
				Hour = (ushort)dateTime.Hour,
				Minute = (ushort)dateTime.Minute,
				Second = (ushort)dateTime.Second,
				Ms = (ushort)dateTime.Millisecond
			};
			if (!SetSystemTime(ref st))
			{
				Run("w32tm", "/resync /force");
			}
			return 0;
		}
		catch (Exception e)
		{
			Program.Log(e);
			return 1;
		}
	}

	private static void Run(string exe, string args)
	{
		try
		{
			using Process process = Process.Start(new ProcessStartInfo(exe, args)
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
			process?.WaitForExit(8000);
		}
		catch
		{
		}
	}
}
