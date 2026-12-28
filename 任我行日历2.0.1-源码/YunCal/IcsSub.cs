using System;

namespace YunCal;

public class IcsSub
{
	public string Name { get; set; } = "";

	public string Url { get; set; } = "";

	public bool Enabled { get; set; } = true;

	public bool Remind { get; set; }

	public DateTime LastOk { get; set; }

	public int Count { get; set; }

	public string LastError { get; set; } = "";

	public IcsSub Clone()
	{
		return (IcsSub)MemberwiseClone();
	}
}
