using System;

namespace YunCal;

public class TimerSave
{
	public TimeSpan Total { get; set; }

	public DateTime EndAt { get; set; }

	public TimeSpan Left { get; set; }

	public bool Running { get; set; }

	public bool Paused { get; set; }

	public bool Stopped { get; set; }

	public string Label { get; set; } = "";
}
