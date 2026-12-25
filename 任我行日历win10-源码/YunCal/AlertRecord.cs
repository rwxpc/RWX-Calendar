using System;

namespace YunCal;

public class AlertRecord
{
	public string Id { get; set; } = "";

	public string Title { get; set; } = "";

	public string Time { get; set; } = "";

	public string Url { get; set; } = "";

	public string Level { get; set; } = "";

	public bool Quake { get; set; }

	public DateTime Received { get; set; } = DateTime.Now;
}
