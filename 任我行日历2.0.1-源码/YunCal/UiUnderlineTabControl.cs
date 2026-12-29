using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 工具窗口轻量下划线标签栏容器：上方自绘横向标签与 2px 蓝色指示，
/// 下方仍由原生 TabControl 承载各 TabPage（保留页面原有布局/AutoScroll 行为），
/// 原生标签条高度压至 1px 不可见，避免残留或遮挡。
/// </summary>
public sealed class UiUnderlineTabControl : Panel
{
	private const int BarH = 36;
	private readonly UiTabBar _bar;
	private readonly HiddenHeaderTabs _native;
	private readonly Panel _mask;

	public event TabControlCancelEventHandler Selecting
	{
		add => _native.Selecting += value;
		remove => _native.Selecting -= value;
	}

	public event TabControlEventHandler Selected
	{
		add => _native.Selected += value;
		remove => _native.Selected -= value;
	}

	public event TabControlCancelEventHandler Deselecting
	{
		add => _native.Deselecting += value;
		remove => _native.Deselecting -= value;
	}

	public event EventHandler SelectedIndexChanged
	{
		add => _native.SelectedIndexChanged += value;
		remove => _native.SelectedIndexChanged -= value;
	}

	public TabControl.TabPageCollection TabPages => _native.TabPages;

	public int TabCount => _native.TabCount;

	public int SelectedIndex
	{
		get => _native.SelectedIndex;
		set => _native.SelectedIndex = value;
	}

	public TabPage SelectedTab => _native.SelectedTab;

	public UiUnderlineTabControl()
	{
		DoubleBuffered = true;
		SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
		BackColor = UiTheme.P.Bg;
		_native = new HiddenHeaderTabs
		{
			Dock = DockStyle.Fill,
			ItemSize = new Size(1, 1),
		};
		_mask = new Panel
		{
			Dock = DockStyle.Top,
			Height = 10,
			BackColor = UiTheme.P.Bg
		};
		Controls.Add(_mask);
		Controls.Add(_native);
		_bar = new UiTabBar(this) { Dock = DockStyle.Top, Height = BarH };
		Controls.Add(_bar);
		_native.SelectedIndexChanged += (object? _, EventArgs _) => _bar.Invalidate();
	}

	public void ApplyUiTheme()
	{
		BackColor = UiTheme.P.Bg;
		_native.BackColor = UiTheme.P.Bg;
		_mask.BackColor = UiTheme.P.Bg;
		_bar.ApplyUiTheme();
		Invalidate(true);
	}

	internal int SelectedIndexCore => _native.SelectedIndex;

	internal int PageCount => _native.TabCount;

	internal string PageText(int i) => _native.TabPages[i].Text;

	internal void SelectFromBar(int i) => _native.SelectedIndex = i;

	private sealed class HiddenHeaderTabs : TabControl
	{
		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			// 原生 1px 标签条用内容底色覆盖，彻底消除可见残留
			using (SolidBrush b = new SolidBrush(UiTheme.P.Bg))
			{
				e.Graphics.FillRectangle(b, 0, 0, Width, 24);
			}
		}
	}
}

/// <summary>顶部轻量下划线标签条。</summary>
public sealed class UiTabBar : Panel
{
	private readonly UiUnderlineTabControl _owner;
	private int _hot = -1;
	private readonly List<Rectangle> _rects = new List<Rectangle>();

	public UiTabBar(UiUnderlineTabControl owner)
	{
		_owner = owner;
		DoubleBuffered = true;
		SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
		BackColor = UiTheme.P.Group;
	}

	public void ApplyUiTheme()
	{
		BackColor = UiTheme.P.Group;
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		UiPalette p = UiTheme.P;
		Graphics g = e.Graphics;
		g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

		using (SolidBrush bar = new SolidBrush(p.Group))
		{
			g.FillRectangle(bar, 0, 0, Width, Height);
		}
		using (Pen line = new Pen(p.Sep, 1f))
		{
			g.DrawLine(line, 0, Height - 1, Width, Height - 1);
		}

		_rects.Clear();
		int count = _owner.PageCount;
		if (count == 0)
		{
			return;
		}
		float[] weights = new float[count];
		float total = 0f;
		for (int i = 0; i < count; i++)
		{
			weights[i] = Math.Max(4f, _owner.PageText(i).Length) + 2f;
			total += weights[i];
		}
		float x = 0f;
		using Font font = new Font(UiFont.Name, 9f);
		using Font fontBold = new Font(UiFont.Name, 9f, FontStyle.Bold);
		using StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
		for (int i = 0; i < count; i++)
		{
			int w = (int)(Width * weights[i] / total);
			if (i == count - 1)
			{
				w = Width - (int)x;
			}
			Rectangle r = new Rectangle((int)x, 0, w, Height - 1);
			_rects.Add(r);
			bool selected = i == _owner.SelectedIndexCore;
			bool hover = i == _hot && !selected;
			if (hover)
			{
				UiPaint.FillRound(g, new RectangleF(r.X + 2, 4, r.Width - 4, Height - 9), 6f, p.Fill);
			}
			using (Brush tb = new SolidBrush(selected ? p.Accent : (hover ? p.Label : p.Label2)))
			{
				g.DrawString(_owner.PageText(i), selected ? fontBold : font, tb, r, sf);
			}
			if (selected)
			{
				UiPaint.FillRound(g, new RectangleF(r.X + (r.Width - 32) / 2f, Height - 4, 32f, 2.5f), 1.25f, p.PrimaryFill);
			}
			x += w;
		}
	}

	private int Hit(Point pt)
	{
		for (int i = 0; i < _rects.Count; i++)
		{
			if (_rects[i].Contains(pt))
			{
				return i;
			}
		}
		return -1;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		int hit = Hit(e.Location);
		if (hit != _hot)
		{
			_hot = hit;
			Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
			Invalidate();
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		if (_hot != -1)
		{
			_hot = -1;
			Invalidate();
		}
		base.OnMouseLeave(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		int hit = Hit(e.Location);
		if (hit >= 0)
		{
			_owner.SelectFromBar(hit);
			_hot = hit;
			Invalidate();
		}
		base.OnMouseDown(e);
	}
}
