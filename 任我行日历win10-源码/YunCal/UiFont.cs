using System.Drawing;

namespace YunCal;

public static class UiFont
{
	private static string _name;

	public static string Name => _name ?? (_name = Pick());

	private static string Pick()
	{
		string[] array = new string[3] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑" };
		foreach (string text in array)
		{
			try
			{
				using (new FontFamily(text))
				{
					return text;
				}
			}
			catch
			{
			}
		}
		try
		{
			return SystemFonts.MessageBoxFont.Name;
		}
		catch
		{
			return "SimSun";
		}
	}
}
