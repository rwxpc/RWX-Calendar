using System;
using System.Text;

namespace YunCal;

internal static class Convert
{
	public static string ToHexString(byte[] b)
	{
		StringBuilder stringBuilder = new StringBuilder(b.Length * 2);
		foreach (byte b2 in b)
		{
			stringBuilder.Append(b2.ToString("X2"));
		}
		return stringBuilder.ToString();
	}

	public static byte[] FromBase64String(string s)
	{
		return System.Convert.FromBase64String(s);
	}

	public static string ToBase64String(byte[] b)
	{
		return System.Convert.ToBase64String(b);
	}

	public static int ToInt32(string s, int b)
	{
		return System.Convert.ToInt32(s, b);
	}

	public static int ToInt32(object o)
	{
		return System.Convert.ToInt32(o);
	}

	public static double ToDouble(object o)
	{
		return System.Convert.ToDouble(o);
	}
}
