using System.Drawing;

namespace YunCal;

/// <summary>
/// 兼容旧代码的主题适配层：底层统一使用 UiTheme 的 Apple HIG 语义色板，
/// 并跟随 Windows 系统深浅主题自动切换。
/// </summary>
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
		UiPalette p = UiTheme.P;
		return new Theme
		{
			Dark = p.Dark,
			Back = p.Bg,
			Card = p.Elev,
			Text = p.Label,
			Sub = p.Label2,
			Dim = p.Label3,
			Accent = p.PrimaryFill,
			AccentText = p.PrimaryText,
			Festival = p.Red,
			Weekend = p.Red,
			Off = p.Green,
			Work = p.Label2,
			Line = p.Line,
			Hover = UiPaint.Blend(p.Group, p.Fill2, p.Dark ? 0.35 : 0.25)
		};
	}
}
