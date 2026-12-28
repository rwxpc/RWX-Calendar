using System;

namespace YunCal;

public class BabyItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "宝宝";

	public int Kind { get; set; }

	public string Date { get; set; } = "";

	public bool Vaccine { get; set; } = true;

	public bool Checkup { get; set; } = true;

	public bool Show { get; set; } = true;

	public DateTime? Day0
	{
		get
		{
			if (!DateTime.TryParse(Date, out var result))
			{
				return null;
			}
			return result.Date;
		}
	}
}
