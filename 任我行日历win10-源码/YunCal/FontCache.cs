using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Threading.Tasks;

namespace YunCal;

public static class FontCache
{
	private static string[] _names;

	private static HashSet<string> _set;

	private static readonly object _lock = new object();

	public static string[] Names
	{
		get
		{
			Ensure();
			return _names;
		}
	}

	public static bool Has(string name)
	{
		Ensure();
		return _set.Contains(name);
	}

	public static void Preload()
	{
		Task.Run(() =>
		{
			try
			{
				Ensure();
			}
			catch
			{
			}
		});
	}

	private static void Ensure()
	{
		if (_names != null)
		{
			return;
		}
		lock (_lock)
		{
			if (_names != null)
			{
				return;
			}
			using InstalledFontCollection installedFontCollection = new InstalledFontCollection();
			string[] array = installedFontCollection.Families.Select((FontFamily f) => f.Name).Distinct().ToArray();
			FontFamily[] families = installedFontCollection.Families;
			for (int num = 0; num < families.Length; num++)
			{
				families[num].Dispose();
			}
			_set = new HashSet<string>(array, StringComparer.OrdinalIgnoreCase);
			_names = array;
		}
	}
}
