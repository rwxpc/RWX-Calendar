using System;
using System.Runtime.InteropServices;
using System.Text;

namespace YunCal;

public static class Secret
{
	private struct Blob
	{
		public int Len;

		public nint Data;
	}

	[DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CryptProtectData(ref Blob input, string desc, nint entropy, nint reserved, nint prompt, int flags, ref Blob output);

	[DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CryptUnprotectData(ref Blob input, nint desc, nint entropy, nint reserved, nint prompt, int flags, ref Blob output);

	[DllImport("kernel32.dll")]
	private static extern nint LocalFree(nint p);

	private static byte[] Run(byte[] data, bool protect)
	{
		Blob input = new Blob
		{
			Len = data.Length,
			Data = Marshal.AllocHGlobal(Math.Max(1, data.Length))
		};
		Blob output = default;
		try
		{
			Marshal.Copy(data, 0, input.Data, data.Length);
			if (!(protect ? CryptProtectData(ref input, "YunCal", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, ref output) : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, ref output)))
			{
				return null;
			}
			byte[] array = new byte[output.Len];
			Marshal.Copy(output.Data, array, 0, output.Len);
			return array;
		}
		finally
		{
			Marshal.FreeHGlobal(input.Data);
			if (output.Data != IntPtr.Zero)
			{
				LocalFree(output.Data);
			}
		}
	}

	public static string Protect(string plain)
	{
		if (string.IsNullOrEmpty(plain))
		{
			return "";
		}
		try
		{
			byte[] array = Run(Encoding.UTF8.GetBytes(plain), protect: true);
			if (array != null)
			{
				return "dp:" + Convert.ToBase64String(array);
			}
		}
		catch
		{
		}
		return "b64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plain));
	}

	public static string Unprotect(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		try
		{
			if (s.StartsWith("dp:"))
			{
				string text = s;
				byte[] array = Run(Convert.FromBase64String(text.Substring(3, text.Length - 3)), protect: false);
				return (array == null) ? "" : Encoding.UTF8.GetString(array);
			}
			if (s.StartsWith("b64:"))
			{
				return Encoding.UTF8.GetString(Convert.FromBase64String(s.Substring(4, s.Length - 4)));
			}
		}
		catch
		{
		}
		return s;
	}
}
