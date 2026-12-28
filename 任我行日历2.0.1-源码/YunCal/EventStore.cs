using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace YunCal;

public static class EventStore
{
	public static List<CalEvent> All = Load();

	private static List<CalEvent> Load()
	{
		try
		{
			return JsonSerializer.Deserialize<List<CalEvent>>(File.ReadAllText(Paths.File("events.json"))) ?? new List<CalEvent>();
		}
		catch
		{
			string text = Backup.Recover("events.json", (string x) => JsonSerializer.Deserialize<List<CalEvent>>(x) != null);
			if (text != null)
			{
				try
				{
					return JsonSerializer.Deserialize<List<CalEvent>>(text) ?? new List<CalEvent>();
				}
				catch
				{
				}
			}
			return new List<CalEvent>();
		}
	}

	public static void Save()
	{
		Paths.WriteAtomic(Paths.File("events.json"), JsonSerializer.Serialize(All, Paths.Json));
	}

	public static List<CalEvent> On(DateTime d)
	{
		return (from e in All.ToArray()
			where e.OccursOn(d)
			select e).Concat(Ics.On(d)).OrderBy((CalEvent e) => (!string.IsNullOrEmpty(e.Time)) ? e.Time : "", StringComparer.Ordinal).ToList();
	}

	public static bool Any(DateTime d)
	{
		if (Ics.Any(d))
		{
			return true;
		}
		CalEvent[] array = All.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].OccursOn(d))
			{
				return true;
			}
		}
		return false;
	}
}
