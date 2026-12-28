using System;
using System.Collections.Generic;
using System.Linq;

namespace YunCal;

public sealed class QuickResult
{
	public string Title = "";

	public DateTime Date = DateTime.Today;

	public string Time = "";

	public Repeat Repeat;

	public List<int> Reminders = new List<int>();

	public bool DateFound;

	public bool TimeFound;

	public string Describe()
	{
		char value = "日一二三四五六"[(int)Date.DayOfWeek];
		string text = $"{Date:yyyy年M月d日} 周{value} " + ((Time == "") ? "全天" : Time);
		if (Repeat != Repeat.None)
		{
			text = text + " · " + new CalEvent
			{
				Repeat = Repeat
			}.RepeatText;
		}
		if (Reminders.Count > 0)
		{
			text = text + " · " + string.Join("、", Reminders.Select((int m) => (m != 0) ? ("提前" + AppCore.AheadText(m)) : "到点提醒"));
		}
		return text + "：" + ((Title == "") ? "（没有内容）" : Title);
	}
}
