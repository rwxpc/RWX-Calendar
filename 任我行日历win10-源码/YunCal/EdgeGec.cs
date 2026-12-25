using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace YunCal;

internal static class EdgeGec
{
	private const uint M = uint.MaxValue;

	private static readonly uint[] Init = new uint[8] { 1779033703u, 3144134277u, 1013904242u, 2773480762u, 1359893119u, 2600822924u, 528734635u, 1541459225u };

	private static readonly uint[] State0 = new uint[8] { 4255104674u, 2435071207u, 3192492180u, 3442351626u, 1811967817u, 79508907u, 4272990180u, 66059218u };

	private static readonly uint[] Sched = new uint[14]
	{
		3945054110u, 358115615u, 2696978146u, 217723578u, 2787307148u, 3520959633u, 3235718560u, 4192668342u, 4039316851u, 1884868174u,
		1904797190u, 15051571u, 3529027680u, 1920361828u
	};

	private static readonly uint[] K = new uint[64]
	{
		1116352408u, 1899447441u, 3049323471u, 3921009573u, 961987163u, 1508970993u, 2453635748u, 2870763221u, 3624381080u, 310598401u,
		607225278u, 1426881987u, 1925078388u, 2162078206u, 2614888103u, 3248222580u, 3835390401u, 4022224774u, 264347078u, 604807628u,
		770255983u, 1249150122u, 1555081692u, 1996064986u, 2554220882u, 2821834349u, 2952996808u, 3210313671u, 3336571891u, 3584528711u,
		113926993u, 338241895u, 666307205u, 773529912u, 1294757372u, 1396182291u, 1695183700u, 1986661051u, 2177026350u, 2456956037u,
		2730485921u, 2820302411u, 3259730800u, 3345764771u, 3516065817u, 3600352804u, 4094571909u, 275423344u, 430227734u, 506948616u,
		659060556u, 883997877u, 958139571u, 1322822218u, 1537002063u, 1747873779u, 1955562222u, 2024104815u, 2227730452u, 2361852424u,
		2428436474u, 2756734187u, 3204031479u, 3329325298u
	};

	private const uint Adj = 3386640039u;

	private const uint Sig0Adj = 94112640u;

	private const uint Sig1Adj = 758464u;

	private static readonly uint[] KBlock = K.Take(14).Append(3386640039u).Concat(K.Skip(15))
		.ToArray();

	private static readonly (uint c, uint o)[] Cs = new (uint, uint)[14]
	{
		(3895366065u, 3005677776u),
		(1155409094u, 2296378653u),
		(1005282748u, 693190712u),
		(3365689651u, 3005795295u),
		(2367603217u, 3557143765u),
		(827258325u, 652566332u),
		(3911487921u, 1618477510u),
		(4037392853u, 2192753147u),
		(101076211u, 4199654362u),
		(3665427040u, 545047652u),
		(3201434976u, 1010595059u),
		(2314848760u, 3536931681u),
		(905590982u, 3137643201u),
		(3410617286u, 3311559015u)
	};

	private const uint CsFactor = 2190031155u;

	private const uint CsAdj0 = 4076407578u;

	private const uint CsAdj1 = 186253312u;

	private static uint Rol16(ulong v)
	{
		v &= 0xFFFFFFFFu;
		return (uint)(((v << 16) | (v >> 16)) & 0xFFFFFFFFu);
	}

	private static uint Sigma0(ulong v)
	{
		return (uint)(((v >> 7) ^ (v << 25) ^ (v >> 18) ^ (v << 14) ^ (v >> 3)) & 0xFFFFFFFFu);
	}

	private static uint Sigma1(ulong v)
	{
		return (uint)(((v >> 17) ^ (v << 15) ^ (v >> 19) ^ (v << 13) ^ (v >> 10)) & 0xFFFFFFFFu);
	}

	private static ulong BigS1(ulong e)
	{
		ulong num = e * 4294967297L;
		return (num >> 6) ^ (num >> 11) ^ (num >> 25);
	}

	private static ulong BigS0(ulong a)
	{
		ulong num = a * 4294967297L;
		return (num >> 2) ^ (num >> 13) ^ (num >> 22);
	}

	private static uint[] Rounds(uint[] st, List<uint> w, int first = 0)
	{
		uint[] array = ((first == 14) ? KBlock : K);
		ulong num = st[0];
		ulong num2 = st[1];
		ulong num3 = st[2];
		ulong num4 = st[3];
		ulong num5 = st[4];
		ulong num6 = st[5];
		ulong num7 = st[6];
		ulong num8 = st[7];
		for (int i = first; i < 64; i++)
		{
			ulong num9 = num8 + BigS1(num5) + (num7 ^ (num5 & (num6 ^ num7))) + array[i] + w[i];
			ulong num10 = BigS0(num) + ((num & num2) | (num3 & (num | num2)));
			num8 = num7;
			num7 = num6;
			num6 = num5;
			num5 = (num4 + num9) & 0xFFFFFFFFu;
			num4 = num3;
			num3 = num2;
			num2 = num;
			num = (num9 + num10) & 0xFFFFFFFFu;
		}
		return new uint[8]
		{
			(uint)num,
			(uint)num2,
			(uint)num3,
			(uint)num4,
			(uint)num5,
			(uint)num6,
			(uint)num7,
			(uint)num8
		};
	}

	private static void Expand(List<uint> w, int first = 16)
	{
		for (int i = first; i < 64; i++)
		{
			ulong num = w[i - 2];
			ulong num2 = w[i - 15];
			ulong num3 = (num >> 17) ^ (num << 15) ^ (num >> 19) ^ (num << 13) ^ (num >> 10);
			ulong num4 = (num2 >> 7) ^ (num2 << 25) ^ (num2 >> 18) ^ (num2 << 14) ^ (num2 >> 3);
			w.Add((uint)((num3 + w[i - 7] + num4 + w[i - 16]) & 0xFFFFFFFFu));
		}
	}

	private static uint[] ShaInit(byte[] d)
	{
		List<uint> list = new List<uint>(new uint[14]);
		list.Add((uint)((d[0] << 16) | (d[1] << 8) | d[2]));
		list.Add(BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(3, 4)));
		for (int i = 16; i < 30; i++)
		{
			ulong num = Sched[i - 16];
			if (i - 2 >= 14)
			{
				num += ((i == 16) ? (Sigma1(list[i - 2]) ^ 0xB92C0) : Sigma1(list[i - 2]));
			}
			if (i - 7 >= 14)
			{
				num += list[i - 7];
			}
			if (i - 15 >= 14)
			{
				num += ((i == 29) ? (Sigma0(list[i - 15]) ^ 0x59C0B80) : Sigma0(list[i - 15]));
			}
			list.Add((uint)(num & 0xFFFFFFFFu));
		}
		list.Add((uint)(((long)Sigma1(list[28]) + (long)list[23] + Sigma0(list[15]) + list[14] + 3386640039u - K[14]) & 0xFFFFFFFFu));
		Expand(list, 31);
		uint[] array = Rounds(State0, list, 14);
		uint[] array2 = new uint[8];
		for (int j = 0; j < 8; j++)
		{
			array2[j] = (uint)(((long)Init[j] + (long)array[j]) & 0xFFFFFFFFu);
		}
		return array2;
	}

	private static byte[] Sha(byte[] data)
	{
		int num = 57 + data.Length;
		int num2 = ((55 - num) % 64 + 64) % 64;
		List<byte> list = new List<byte>(data.Skip(7));
		list.Add(128);
		list.AddRange(new byte[num2]);
		byte[] array = new byte[8];
		BinaryPrimitives.WriteUInt64BigEndian(array, (ulong)num * 8uL);
		list.AddRange(array);
		byte[] array2 = list.ToArray();
		uint[] array3 = ShaInit(data.Take(7).ToArray());
		for (int i = 0; i < array2.Length; i += 64)
		{
			List<uint> list2 = new List<uint>(64);
			for (int j = 0; j < 16; j++)
			{
				list2.Add(BinaryPrimitives.ReadUInt32BigEndian(array2.AsSpan(i + j * 4, 4)));
			}
			Expand(list2);
			uint[] array4 = Rounds(array3, list2);
			for (int k = 0; k < 8; k++)
			{
				array3[k] = (uint)(((long)array3[k] + (long)array4[k]) & 0xFFFFFFFFu);
			}
		}
		byte[] array5 = new byte[32];
		for (int l = 0; l < 8; l++)
		{
			BinaryPrimitives.WriteUInt32BigEndian(array5.AsSpan(l * 4), array3[l]);
		}
		return array5;
	}

	private static (uint, uint) Cs64(byte[] data, byte[] digest)
	{
		ulong num = BinaryPrimitives.ReadUInt32LittleEndian(digest.AsSpan(0, 4)) | 1;
		ulong num2 = BinaryPrimitives.ReadUInt32LittleEndian(digest.AsSpan(4, 4)) | 1;
		ulong[] array = new ulong[2]
		{
			(num * 2190031155u) & 0xFFFFFFFFu,
			(num2 * 2190031155u) & 0xFFFFFFFFu
		};
		List<ulong> list = new List<ulong>();
		List<ulong> list2 = new List<ulong>();
		for (int i = 0; i < Cs.Length; i++)
		{
			list.Add((Cs[i].c * array[i % 2]) & 0xFFFFFFFFu);
			list2.Add(Cs[i].o);
		}
		byte[] array2 = new byte[1 + data.Length];
		data.CopyTo(array2, 1);
		int num3 = (4 - array2.Length % 4) % 4;
		byte[] array3 = array2.Concat(new byte[num3]).ToArray();
		List<ulong> list3 = new List<ulong>();
		for (int j = 0; j < array3.Length; j += 4)
		{
			list3.Add(BinaryPrimitives.ReadUInt32LittleEndian(array3.AsSpan(j, 4)));
		}
		if (list3.Count % 2 == 1)
		{
			list3.Add(0uL);
		}
		for (int k = 0; k < list3.Count; k++)
		{
			ulong num4 = list3[k];
			ulong num5 = num4 * ((k % 2 == 0) ? num : num2);
			ulong num6 = (ulong)Rol16(num4) * (ulong)((k % 2 == 0) ? 4010109435u : 3273069531u);
			if (k == 0)
			{
				num5 += 4076407578u * array[0];
				num6 += 186253312;
			}
			list.Add(num5 & 0xFFFFFFFFu);
			list2.Add(num6 & 0xFFFFFFFFu);
		}
		ulong num7 = 0uL;
		ulong num8 = 0uL;
		ulong num9 = 0uL;
		ulong num10 = 0uL;
		for (int l = 0; l < list.Count; l += 2)
		{
			ulong num11 = list[l];
			ulong num12 = list[l + 1];
			ulong num13 = (ulong)(((long)Rol16((list2[l] + num11) & 0xFFFFFFFFu) * 1995771700L) & 0xFFFFFFFFu);
			num7 += (ulong)(((long)Rol16(num13) * 3287280279L + (long)num13) & 0xFFFFFFFFu);
			num13 = (ulong)(((long)Rol16((list2[l + 1] + num12) & 0xFFFFFFFFu) * 411160124L) & 0xFFFFFFFFu);
			num8 = (ulong)(((long)Rol16(num13) * 901586633L + (long)num13) & 0xFFFFFFFFu);
			num7 = (num7 + num8) & 0xFFFFFFFFu;
			num9 = (num9 * num + num11) & 0xFFFFFFFFu;
			num9 = (ulong)(((long)Rol16(num9) * 3482890513L) & 0xFFFFFFFFu);
			num9 = (ulong)(((long)Rol16(num9) * 2265471903L) & 0xFFFFFFFFu);
			num9 = (ulong)(((long)Rol16(num9) * 315537773L) & 0xFFFFFFFFu);
			num9 = (ulong)(((long)Rol16(num9) * 629022083L) & 0xFFFFFFFFu);
			num10 += num9;
			num9 = (ulong)(((long)Rol16((ulong)(((long)Rol16((ulong)(((long)Rol16((ulong)(((long)Rol16((num9 * num2 + num12) & 0xFFFFFFFFu) * 2725517045L) & 0xFFFFFFFFu)) * 3548616447L) & 0xFFFFFFFFu)) * 2090019721L) & 0xFFFFFFFFu)) * 3215236969L) & 0xFFFFFFFFu);
			num10 = (num10 + num9) & 0xFFFFFFFFu;
		}
		return ((uint)(num8 ^ num9), (uint)(num7 ^ num10));
	}

	public static string Generate(double unixSeconds, string token)
	{
		double num = unixSeconds + 11644473600.0;
		num -= num % 300.0;
		byte[] bytes = Encoding.ASCII.GetBytes((num * 10000000.0).ToString("F0", CultureInfo.InvariantCulture) + token);
		byte[] array = Sha(bytes);
		(uint, uint) tuple = Cs64(bytes, array);
		uint item = tuple.Item1;
		uint item2 = tuple.Item2;
		byte[] array2 = new byte[8];
		BinaryPrimitives.WriteUInt32LittleEndian(array2, item);
		BinaryPrimitives.WriteUInt32LittleEndian(array2.AsSpan(4), item2);
		return Convert.ToHexString(array2) + "-" + Convert.ToHexString(array);
	}
}
