using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 统一菜单浮层外观：圆角、Regular 材质（减少透明度时降级为不透明实色）、
/// 语义色与悬停反馈。全局应用于 ContextMenuStrip / MenuStrip。
/// </summary>
public sealed class UiMenuRenderer : ToolStripProfessionalRenderer
{
	public UiMenuRenderer() : base(new UiColorTable())
	{
	}

	private static UiPalette P => UiTheme.P;

	private static Color Surface => UiTheme.ReduceTransparency ? P.Elev : P.Glass;

	protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
	{
		Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
		if (r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		UiPaint.DrawShadow(e.Graphics, r, UiPaint.RadiusCard, 6f);
		UiPaint.FillRound(e.Graphics, r, UiPaint.RadiusCard, Surface);
		UiPaint.StrokeRound(e.Graphics, r, UiPaint.RadiusCard, UiTheme.ReduceTransparency ? P.Line : P.GlassLine, 1f);
	}

	protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
	{
		// 圆角描边已在 OnRenderToolStripBackground 中统一绘制
	}

	protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
	{
		UiPalette p = P;
		Rectangle r = new Rectangle(2, 1, e.Item.Width - 5, e.Item.Height - 2);
		if (e.Item.Selected && e.Item.Enabled)
		{
			UiPaint.FillRound(e.Graphics, r, 6f, p.Selected);
		}
		else if (e.Item.Pressed && e.Item.Enabled)
		{
			UiPaint.FillRound(e.Graphics, r, 6f, p.Fill2);
		}
	}

	protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
	{
		Rectangle r = new Rectangle(8, e.Item.Height / 2, e.Item.Width - 16, 1);
		using (SolidBrush b = new SolidBrush(P.Sep))
		{
			e.Graphics.FillRectangle(b, r);
		}
	}

	protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
	{
		UiPalette p = P;
		e.TextColor = e.Item.Enabled ? (e.Item.Selected ? p.Label : p.Label) : p.Label3;
		base.OnRenderItemText(e);
	}

	protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
	{
		// 不绘制原生图像列底色，保持浮层一致
	}

	protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
	{
		Rectangle r = new Rectangle(e.ImageRectangle.X + 1, e.ImageRectangle.Y + 1, e.ImageRectangle.Width - 2, e.ImageRectangle.Height - 2);
		UiPaint.FillRound(e.Graphics, r, 4f, P.PrimaryFill);
		RectangleF cr = r;
		cr.Inflate(-2f, -2f);
		UiPaint.DrawIcon(e.Graphics, "check", cr, P.PrimaryText, 1.6f);
	}

	private sealed class UiColorTable : ProfessionalColorTable
	{
		public override Color MenuStripGradientBegin => P.Elev;
		public override Color MenuStripGradientEnd => P.Elev;
		public override Color MenuBorder => P.Line;
		public override Color ToolStripDropDownBackground => Surface;
		public override Color ImageMarginGradientBegin => Surface;
		public override Color ImageMarginGradientMiddle => Surface;
		public override Color ImageMarginGradientEnd => Surface;
		public override Color MenuItemBorder => P.AccentFill;
		public override Color MenuItemSelected => P.Selected;
		public override Color MenuItemSelectedGradientBegin => P.Selected;
		public override Color MenuItemSelectedGradientEnd => P.Selected;
		public override Color MenuItemPressedGradientBegin => P.Fill2;
		public override Color MenuItemPressedGradientEnd => P.Fill2;
		public override Color SeparatorDark => P.Sep;
		public override Color SeparatorLight => P.Sep;
		public override Color CheckBackground => P.PrimaryFill;
		public override Color CheckSelectedBackground => P.PrimaryFill;
	}
}
