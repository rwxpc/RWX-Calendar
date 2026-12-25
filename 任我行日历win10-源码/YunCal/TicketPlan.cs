using System;

namespace YunCal;

public class TicketPlan
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public string Travel { get; set; } = "";

	public string SaleTime { get; set; } = "08:00";

	public string Fired { get; set; } = "";

	public DateTime SaleDay
	{
		get
		{
			if (!DateTime.TryParse(Travel, out var result))
			{
				return DateTime.MinValue;
			}
			return result.Date.AddDays(-14.0);
		}
	}
}
