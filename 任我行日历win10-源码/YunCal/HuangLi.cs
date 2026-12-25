using System;
using System.Collections.Concurrent;

namespace YunCal;

public static class HuangLi
{
	public class Info
	{
		public string YearGZ;

		public string MonthGZ;

		public string DayGZ;

		public string Officer;

		public string Yi;

		public string Ji;

		public string Chong;

		public string Sha;

		public string Peng;

		public string Constellation;

		public string NextTerm;

		public int NextTermDays;
	}

	private static readonly string[] Stems = new string[10] { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };

	private static readonly string[] Branches = new string[12]
	{
		"子", "丑", "寅", "卯", "辰", "巳", "午", "未", "申", "酉",
		"戌", "亥"
	};

	private static readonly string[] Zodiac = new string[12]
	{
		"鼠", "牛", "虎", "兔", "龙", "蛇", "马", "羊", "猴", "鸡",
		"狗", "猪"
	};

	private static readonly string[] Officers = new string[12]
	{
		"建", "除", "满", "平", "定", "执", "破", "危", "成", "收",
		"开", "闭"
	};

	private static readonly string[] Yi = new string[12]
	{
		"出行 上任 会友 求财 祈福", "扫舍 求医 沐浴 祭祀 除服", "祭祀 祈福 开市 交易 纳财", "修饰垣墙 平治道涂 涂泥", "嫁娶 纳采 交易 立券 入学", "捕捉 栽种 纳畜 结网", "破屋坏垣 求医 治病", "祭祀 安床 修造", "嫁娶 开市 入学 签约 入宅", "纳财 收账 捕捉 纳畜",
		"开市 嫁娶 入宅 求职 出行", "筑堤 安葬 补垣 塞穴"
	};

	private static readonly string[] Ji = new string[12]
	{
		"动土 开仓 嫁娶 安葬", "嫁娶 远行 出货", "栽种 安葬 上任 诉讼", "开渠 栽种 嫁娶", "诉讼 出行 远行", "开市 出行 搬家 交易", "诸事不宜（大事勿用）", "登高 行船 出行", "诉讼 争执", "安葬 出行 放债",
		"安葬 动土 伐木", "开市 出行 求医 开仓"
	};

	private static readonly string[] PengStem = new string[10] { "甲不开仓财物耗散", "乙不栽植千株不长", "丙不修灶必见灾殃", "丁不剃头头必生疮", "戊不受田田主不祥", "己不破券二比并亡", "庚不经络织机虚张", "辛不合酱主人不尝", "壬不泱水更难提防", "癸不词讼理弱敌强" };

	private static readonly string[] PengBranch = new string[12]
	{
		"子不问卜自惹祸殃", "丑不冠带主不还乡", "寅不祭祀神鬼不尝", "卯不穿井水泉不香", "辰不哭泣必主重丧", "巳不远行财物伏藏", "午不苫盖屋主更张", "未不服药毒气入肠", "申不安床鬼祟入房", "酉不会客醉坐颠狂",
		"戌不吃犬作怪上床", "亥不嫁娶不利新郎"
	};

	private static readonly ConcurrentDictionary<int, DateTime> TermCache = new ConcurrentDictionary<int, DateTime>();

	private static readonly ConcurrentDictionary<DateTime, Info> InfoCache = new ConcurrentDictionary<DateTime, Info>();

	private static DateTime TermDate(int year, int k)
	{
		return TermCache.GetOrAdd(year * 32 + k, (int _) => TermDateRaw(year, k));
	}

	private static DateTime TermDateRaw(int year, int k)
	{
		string text = Lunar.TermNames[k];
		int month = k / 2 + 1;
		for (int i = 1; i <= 31 && i <= DateTime.DaysInMonth(year, month); i++)
		{
			if (Lunar.SolarTerm(new DateTime(year, month, i)) == text)
			{
				return new DateTime(year, month, i);
			}
		}
		return new DateTime(year, month, 1);
	}

	public static Info Get(DateTime d)
	{
		d = d.Date;
		if (InfoCache.TryGetValue(d, out Info value))
		{
			return value;
		}
		if (InfoCache.Count > 1000)
		{
			InfoCache.Clear();
		}
		Info raw = GetRaw(d);
		if (raw != null)
		{
			InfoCache[d] = raw;
		}
		return raw;
	}

	private static Info GetRaw(DateTime d)
	{
		Info info = new Info();
		int year = d.Year;
		if (year < 1902 || year > 2099)
		{
			return null;
		}
		int num = ((d >= TermDate(year, 2)) ? year : (year - 1));
		int num2 = ((num - 4) % 10 + 10) % 10;
		int num3 = ((num - 4) % 12 + 12) % 12;
		info.YearGZ = Stems[num2] + Branches[num3] + "年";
		int num4 = -1;
		for (int num5 = 22; num5 >= -2; num5 -= 2)
		{
			int year2 = ((num5 < 0) ? (year - 1) : year);
			int num6 = ((num5 < 0) ? (num5 + 24) : num5);
			if (d >= TermDate(year2, num6))
			{
				num4 = (num6 / 2 - 1 + 12) % 12;
				break;
			}
		}
		int num7 = (2 + num4) % 12;
		int num8 = (num2 * 2 + 2 + num4) % 10;
		info.MonthGZ = Stems[num8] + Branches[num7] + "月";
		int num9 = (int)(((d - new DateTime(1900, 1, 1)).TotalDays + 10.0) % 60.0);
		int num10 = num9 % 10;
		int num11 = num9 % 12;
		info.DayGZ = Stems[num10] + Branches[num11] + "日";
		int num12 = (num11 - num7 + 12) % 12;
		info.Officer = Officers[num12] + "日";
		info.Yi = Yi[num12];
		info.Ji = Ji[num12];
		info.Chong = "冲" + Zodiac[(num11 + 6) % 12] + "（" + Stems[(num10 + 6) % 10] + Branches[(num11 + 6) % 12] + "）";
		Info info2 = info;
		string text;
		switch (num11)
		{
		case 0:
		case 4:
		case 8:
			text = "南";
			break;
		case 2:
		case 6:
		case 10:
			text = "北";
			break;
		case 3:
		case 7:
		case 11:
			text = "西";
			break;
		default:
			text = "东";
			break;
		}
		info2.Sha = "煞" + text;
		info.Peng = PengStem[num10] + "  " + PengBranch[num11];
		info.Constellation = Constellation(d);
		for (int i = 1; i <= 20; i++)
		{
			string text2 = Lunar.SolarTerm(d.AddDays(i));
			if (text2 != null)
			{
				info.NextTerm = text2;
				info.NextTermDays = i;
				break;
			}
		}
		return info;
	}

	private static string Constellation(DateTime d)
	{
		int num = d.Month * 100 + d.Day;
		if (num <= 520)
		{
			if (num > 320)
			{
				if (num <= 419)
				{
					return "白羊座";
				}
				return "金牛座";
			}
			if (num >= 120)
			{
				if (num <= 218)
				{
					return "水瓶座";
				}
				return "双鱼座";
			}
		}
		else
		{
			if (num <= 922)
			{
				if (num <= 722)
				{
					if (num <= 621)
					{
						return "双子座";
					}
					return "巨蟹座";
				}
				if (num <= 822)
				{
					return "狮子座";
				}
				return "处女座";
			}
			if (num <= 1122)
			{
				if (num <= 1023)
				{
					return "天秤座";
				}
				return "天蝎座";
			}
			if (num <= 1221)
			{
				return "射手座";
			}
		}
		return "摩羯座";
	}
}
