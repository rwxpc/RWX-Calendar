using System;
using System.Security.Cryptography;

namespace YunCal;

internal static class RandomNumberGenerator
{
	public static byte[] GetBytes(int n)
	{
		byte[] array = new byte[n];
		using System.Security.Cryptography.RandomNumberGenerator randomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator.Create();
		randomNumberGenerator.GetBytes(array);
		return array;
	}

	public static int GetInt32(int max)
	{
		return (int)(BitConverter.ToUInt32(GetBytes(4), 0) % (uint)max);
	}
}
