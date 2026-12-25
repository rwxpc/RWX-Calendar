using System;
using System.Collections.Generic;

namespace YunCal;

public static class HuangLiEx
{
	private static readonly string[] Stems = new string[10] { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };

	private const string Branches = "子丑寅卯辰巳午未申酉戌亥";

	private static readonly string[] God12 = new string[12]
	{
		"青龙", "明堂", "天刑", "朱雀", "金匮", "天德", "白虎", "玉堂", "天牢", "玄武",
		"司命", "勾陈"
	};

	private static readonly bool[] GodOk = new bool[12]
	{
		true, true, false, false, true, true, false, true, false, false,
		true, false
	};

	private static readonly string[] Xiu = new string[28]
	{
		"角木蛟", "亢金龙", "氐土貉", "房日兔", "心月狐", "尾火虎", "箕水豹", "斗木獬", "牛金牛", "女土蝠",
		"虚日鼠", "危月燕", "室火猪", "壁水貐", "奎木狼", "娄金狗", "胃土雉", "昴日鸡", "毕月乌", "觜火猴",
		"参水猿", "井木犴", "鬼金羊", "柳土獐", "星日马", "张月鹿", "翼火蛇", "轸水蚓"
	};

	private static readonly bool[] XiuOk = new bool[28]
	{
		true, false, false, true, false, true, true, true, false, false,
		false, false, true, true, false, true, true, false, true, false,
		true, true, false, false, true, true, false, true
	};

	private static readonly string[] Xi = new string[10] { "东北", "西北", "西南", "正南", "东南", "东北", "西北", "西南", "正南", "东南" };

	private static readonly string[] Cai = new string[10] { "东北", "东北", "西南", "西南", "正北", "正北", "正东", "正东", "正南", "正南" };

	private static readonly string[] Range = new string[12]
	{
		"23-01", "01-03", "03-05", "05-07", "07-09", "09-11", "11-13", "13-15", "15-17", "17-19",
		"19-21", "21-23"
	};

	private static int DayIdx(DateTime d)
	{
		int num = (int)(((d.Date - new DateTime(1900, 1, 1)).TotalDays + 10.0) % 60.0);
		if (num >= 0)
		{
			return num;
		}
		return num + 60;
	}

	private static int Dragon(int branch)
	{
		return ((branch % 6 - 2) * 2 % 12 + 12) % 12;
	}

	public static string DayGod(DateTime d, string monthGZ, out bool isGood)
	{
		isGood = false;
		if (string.IsNullOrEmpty(monthGZ) || monthGZ.Length < 2)
		{
			return "";
		}
		int num = "子丑寅卯辰巳午未申酉戌亥".IndexOf(monthGZ[1]);
		if (num < 0)
		{
			return "";
		}
		int num2 = (DayIdx(d) % 12 - Dragon(num) + 12) % 12;
		isGood = GodOk[num2];
		return God12[num2] + (GodOk[num2] ? "（黄道吉日）" : "（黑道日）");
	}

	public static List<(string gz, string range, string god, bool good)> Hours(DateTime d)
	{
		List<(string, string, string, bool)> list = new List<(string, string, string, bool)>();
		int num = DayIdx(d);
		int num2 = num % 10;
		int branch = num % 12;
		int num3 = num2 % 5 * 2;
		int num4 = Dragon(branch);
		for (int i = 0; i < 12; i++)
		{
			int num5 = (i - num4 + 12) % 12;
			list.Add((Stems[(num3 + i) % 10] + "子丑寅卯辰巳午未申酉戌亥"[i], Range[i], God12[num5], GodOk[num5]));
		}
		return list;
	}

	public static string XiuOf(DateTime d)
	{
		int num = (int)(((d.Date - new DateTime(2026, 11, 18)).TotalDays % 28.0 + 28.0 + 6.0) % 28.0);
		return Xiu[num] + "（" + (XiuOk[num] ? "吉" : "凶") + "）";
	}

	public static string Gods(DateTime d)
	{
		int num = DayIdx(d) % 10;
		return "喜神" + Xi[num] + "  财神" + Cai[num];
	}

	public static int HourIdx(DateTime t)
	{
		return (t.Hour + 1) / 2 % 12;
	}
}
