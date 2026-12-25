using System;

namespace YunCal;

public class Course
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public string Place { get; set; } = "";

	public string Teacher { get; set; } = "";

	public int Weekday { get; set; } = 1;

	public int From { get; set; } = 1;

	public int To { get; set; } = 2;

	public string Weeks { get; set; } = "1-16";

	public bool InWeek(int w)
	{
		string[] array = (Weeks ?? "").Replace("，", ",").Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length == 0)
			{
				continue;
			}
			bool flag = text.EndsWith("单");
			bool flag2 = text.EndsWith("双");
			text = text.TrimEnd('单', '双', '周');
			string[] array2 = text.Split('-');
			if (int.TryParse(array2[0], out var result))
			{
				int num = ((array2.Length > 1 && int.TryParse(array2[1], out var result2)) ? result2 : result);
				if (w >= result && w <= num && (!flag || w % 2 == 1) && (!flag2 || w % 2 == 0))
				{
					return true;
				}
			}
		}
		return false;
	}
}
