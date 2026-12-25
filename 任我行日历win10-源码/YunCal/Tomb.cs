using System;
using System.Collections.Generic;

namespace YunCal;

public static class Tomb
{
	public static void Add(AppSettings s, string kind, string id)
	{
		if (s == null || string.IsNullOrEmpty(id))
		{
			return;
		}
		if (s.Deleted == null)
		{
			List<string> list = (s.Deleted = new List<string>());
		}
		s.Deleted.RemoveAll((string x) => x.StartsWith(kind + ":" + id + "|"));
		s.Deleted.Add($"{kind}:{id}|{DateTime.Now:yyyyMMddHHmm}");
		if (s.Deleted.Count > 800)
		{
			s.Deleted.RemoveRange(0, s.Deleted.Count - 800);
		}
		try
		{
			s.Save();
		}
		catch
		{
		}
	}
}
