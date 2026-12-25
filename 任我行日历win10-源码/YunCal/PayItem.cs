using System;

namespace YunCal;

public class PayItem
{
	public static readonly string[] KindNames = new string[3] { "发薪", "还款", "其他" };

	public static readonly string[] RuleNames = new string[3] { "每月 N 号", "每月最后一个工作日", "每月最后一天" };

	public static readonly string[] AdjustNames = new string[3] { "不调整", "遇休息日提前到前一个工作日", "遇休息日顺延到下一个工作日" };

	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public int Kind { get; set; }

	public int Rule { get; set; }

	public int Day { get; set; } = 10;

	public int Adjust { get; set; }

	public int Ahead { get; set; } = -1;

	public string Note { get; set; } = "";

	public string RuleText
	{
		get
		{
			string obj = ((Rule == 0) ? $"每月 {Day} 号" : RuleNames[Math.Clamp(Rule, 0, 2)]);
			string text;
			if (Rule == 1 || Adjust <= 0)
			{
				text = "";
			}
			else
			{
				text = ((Adjust == 1) ? "，遇休提前" : "，遇休顺延");
			}
			return obj + text;
		}
	}

	public DateTime OnMonth(int y, int m)
	{
		return Calc.PayDate(y, m, Rule, Day, Adjust, Life.IsWorkday);
	}

	public DateTime Next(DateTime from)
	{
		return Calc.PayNext(from, Rule, Day, Adjust, Life.IsWorkday);
	}
}
