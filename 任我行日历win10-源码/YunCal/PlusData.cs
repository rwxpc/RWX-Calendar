using System.Collections.Generic;

namespace YunCal;

public class PlusData
{
	public List<ShiftRule> Shifts { get; set; } = new List<ShiftRule>();

	public string TermStart { get; set; } = "";

	public int TermWeeks { get; set; } = 20;

	public List<string> Periods { get; set; } = new List<string>
	{
		"08:00", "08:55", "10:00", "10:55", "14:00", "14:55", "16:00", "16:55", "19:00", "19:55",
		"20:50", "21:45"
	};

	public List<Course> Courses { get; set; } = new List<Course>();

	public List<Habit> Habits { get; set; } = new List<Habit>();

	public List<TicketPlan> Tickets { get; set; } = new List<TicketPlan>();

	public string BriefFired { get; set; } = "";

	public string CourseFired { get; set; } = "";

	public string HabitFired { get; set; } = "";

	public Dictionary<string, double> DayTemp { get; set; } = new Dictionary<string, double>();

	public List<DocItem> Docs { get; set; } = new List<DocItem>();

	public List<PayItem> Pays { get; set; } = new List<PayItem>();

	public List<BabyItem> Babies { get; set; } = new List<BabyItem>();

	public string LifeFired { get; set; } = "";
}
