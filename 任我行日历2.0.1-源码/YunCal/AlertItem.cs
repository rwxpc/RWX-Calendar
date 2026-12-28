using System;
using System.Drawing;

namespace YunCal;

public class AlertItem
{
	public string Id;

	public string Title;

	public string Url;

	public string Time;

	public string Level = "";

	public bool Quake;

	public Color Color => Level switch
	{
		"红" => Color.FromArgb(220, 30, 30), 
		"橙" => Color.FromArgb(240, 120, 0), 
		"黄" => Color.FromArgb(220, 170, 0), 
		"蓝" => Color.FromArgb(30, 110, 220), 
		_ => Color.FromArgb(200, 60, 60), 
	};

	public string Short
	{
		get
		{
			if (Quake)
			{
				return "地震";
			}
			int num = Title.IndexOf("发布", StringComparison.Ordinal);
			string text;
			if (num < 0)
			{
				text = Title;
			}
			else
			{
				string title = Title;
				int num2 = num + 2;
				text = title.Substring(num2, title.Length - num2);
			}
			return text.Replace("预警信号", "").Replace("预警", "");
		}
	}
}
