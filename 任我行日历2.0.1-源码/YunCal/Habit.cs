using System;
using System.Collections.Generic;
using System.Linq;

namespace YunCal;

public class Habit
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public string Created { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");

	public List<string> Checks { get; set; } = new List<string>();

	public bool Done(DateTime d)
	{
		return Checks.Contains(d.ToString("yyyy-MM-dd"));
	}

	public int Streak()
	{
		DateTime d = DateTime.Today;
		if (!Done(d))
		{
			d = d.AddDays(-1.0);
		}
		int num = 0;
		while (Done(d))
		{
			num++;
			d = d.AddDays(-1.0);
		}
		return num;
	}

	public int Best()
	{
		List<DateTime> list = (from x in (from x in Checks
				select (!DateTime.TryParse(x, out var result)) ? DateTime.MinValue : result.Date into x
				where x > DateTime.MinValue
				select x).Distinct()
			orderby x
			select x).ToList();
		int num = 0;
		int num2 = 0;
		DateTime dateTime = DateTime.MinValue;
		foreach (DateTime item in list)
		{
			num2 = ((!(dateTime != DateTime.MinValue) || (item - dateTime).Days != 1) ? 1 : (num2 + 1));
			num = Math.Max(num, num2);
			dateTime = item;
		}
		return num;
	}
}
