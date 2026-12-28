using System.Security.Cryptography;

namespace YunCal;

internal static class MD5
{
	public static byte[] HashData(byte[] b)
	{
		using System.Security.Cryptography.MD5 mD = System.Security.Cryptography.MD5.Create();
		return mD.ComputeHash(b);
	}
}
