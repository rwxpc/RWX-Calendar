using System.Drawing;

namespace YunCal;

public sealed class Theme
{
	public bool Dark;

	public Color Back;

	public Color Card;

	public Color Text;

	public Color Sub;

	public Color Dim;

	public Color Accent;

	public Color AccentText;

	public Color Festival;

	public Color Weekend;

	public Color Off;

	public Color Work;

	public Color Line;

	public Color Hover;

	public static Theme Current()
	{
		if (!AppSettings.AppsDark)
		{
			return new Theme
			{
				Dark = false,
				Back = Color.FromArgb(243, 243, 243),
				Card = Color.White,
				Text = Color.FromArgb(25, 25, 25),
				Sub = Color.FromArgb(95, 95, 95),
				Dim = Color.FromArgb(175, 175, 175),
				Accent = Color.FromArgb(0, 103, 192),
				AccentText = Color.White,
				Festival = Color.FromArgb(220, 70, 40),
				Weekend = Color.FromArgb(215, 50, 50),
				Off = Color.FromArgb(20, 150, 70),
				Work = Color.FromArgb(120, 120, 120),
				Line = Color.FromArgb(225, 225, 225),
				Hover = Color.FromArgb(232, 232, 232)
			};
		}
		return new Theme
		{
			Dark = true,
			Back = Color.FromArgb(32, 32, 32),
			Card = Color.FromArgb(43, 43, 43),
			Text = Color.FromArgb(240, 240, 240),
			Sub = Color.FromArgb(180, 180, 180),
			Dim = Color.FromArgb(100, 100, 100),
			Accent = Color.FromArgb(76, 160, 255),
			AccentText = Color.Black,
			Festival = Color.FromArgb(255, 140, 110),
			Weekend = Color.FromArgb(255, 120, 120),
			Off = Color.FromArgb(70, 190, 110),
			Work = Color.FromArgb(150, 150, 150),
			Line = Color.FromArgb(60, 60, 60),
			Hover = Color.FromArgb(55, 55, 55)
		};
	}
}
