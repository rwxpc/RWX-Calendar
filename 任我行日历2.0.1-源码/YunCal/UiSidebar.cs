using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 设置窗口左侧固定侧边栏容器：完整替代 TabControl，9 个分页一一对应、名称与顺序不变，
/// 不保留任何原生标签头，避免遮挡或残留。
/// </summary>
public sealed class UiSidebarTabs : Panel
{
	private readonly List<TabPage> _pages = new List<TabPage>();
	private readonly List<Panel> _hosts = new List<Panel>();
	private readonly Panel _content = new Panel();
	private readonly UiSidebarPanel _sidebar;
	private int _selected = -1;

	public event TabControlCancelEventHandler Selecting;

	public event TabControlEventHandler Selected;

	public event TabControlCancelEventHandler Deselecting;

	public event EventHandler SelectedIndexChanged;

	public TabPageCollection TabPages { get; }

	public int TabCount => _pages.Count;

	public int SelectedIndex
	{
		get => _selected;
		set => Select(value, false);
	}

	public UiSidebarTabs()
	{
		DoubleBuffered = true;
		SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
		BackColor = UiTheme.P.Group;
		_content.Dock = DockStyle.Fill;
		Controls.Add(_content);
		_sidebar = new UiSidebarPanel(this)
		{
			Dock = DockStyle.Left,
			Width = (int)(176f * DeviceDpi / 96f)
		};
		Controls.Add(_sidebar);
		TabPages = new TabPageCollection(this);
	}

	public void ApplyUiTheme()
	{
		BackColor = UiTheme.P.Group;
		_sidebar.ApplyUiTheme();
		Invalidate(true);
	}

	internal int SelectedIndexCore => _selected;

	internal int PageCount => _pages.Count;

	internal string PageText(int i) => _pages[i].Text;

	internal void SelectFromSidebar(int i) => Select(i, true);

	public void AddPage(TabPage page)
	{
		_pages.Add(page);
		Panel host = new Panel { Dock = DockStyle.Fill, Visible = false };
		while (page.Controls.Count > 0)
		{
			host.Controls.Add(page.Controls[0]);
		}
		_hosts.Add(host);
		_content.Controls.Add(host);
		if (_selected < 0)
		{
			Select(0, false);
		}
		_sidebar.Invalidate();
	}

	private void Select(int index, bool fromUser)
	{
		if (index < 0 || index >= _pages.Count || index == _selected)
		{
			return;
		}
		TabControlCancelEventArgs ce = new TabControlCancelEventArgs(_pages[index], index, false, TabControlAction.Selecting);
		Selecting?.Invoke(this, ce);
		if (ce.Cancel)
		{
			return;
		}
		if (_selected >= 0 && _selected < _hosts.Count)
		{
			TabControlCancelEventArgs de = new TabControlCancelEventArgs(_pages[_selected], _selected, false, TabControlAction.Deselecting);
			Deselecting?.Invoke(this, de);
			if (de.Cancel)
			{
				return;
			}
			_hosts[_selected].Visible = false;
		}
		_selected = index;
		_hosts[index].Visible = true;
		_hosts[index].BringToFront();
		Selected?.Invoke(this, new TabControlEventArgs(_pages[index], index, TabControlAction.Selected));
		SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
		_sidebar.Invalidate();
	}

	public sealed class TabPageCollection
	{
		private readonly UiSidebarTabs _owner;

		public TabPageCollection(UiSidebarTabs owner) => _owner = owner;

		public int Count => _owner._pages.Count;

		public TabPage this[int index] => _owner._pages[index];

		public void Add(TabPage page) => _owner.AddPage(page);

		public void Clear() => _owner._pages.Clear();
	}
}

/// <summary>设置窗口左侧 9 项自绘侧边栏。</summary>
public sealed class UiSidebarPanel : Panel
{
	private static readonly string[] Icons = new string[9]
	{
		"clock", "bell", "calendar", "todo", "speaker", "cloud", "sun", "more", "gear"
	};

	private readonly UiSidebarTabs _owner;
	private int _hot = -1;

	public UiSidebarPanel(UiSidebarTabs owner)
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

	private float K => (float)DeviceDpi / 96f;

	private int ItemTop(int i) => (int)((44f + i * 40f) * K);

	private int ItemHeight => (int)(34f * K);

	private int ItemLeft => (int)(10f * K);

	private int ItemWidth => Width - (int)(20f * K);

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		UiPalette p = UiTheme.P;
		Graphics g = e.Graphics;
		g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

		using (Brush b = new SolidBrush(p.Label))
		using (Font f = new Font(UiFont.Name, 15f * K, FontStyle.Bold))
		{
			g.DrawString("设置", f, b, 16f * K, 12f * K);
		}
		using (Pen pen = new Pen(p.Sep, 1f))
		{
			g.DrawLine(pen, 0f, 38f * K, Width, 38f * K);
			g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
		}

		Font itemFont = new Font(UiFont.Name, 9.5f * K);
		Font itemFontBold = new Font(UiFont.Name, 9.5f * K, FontStyle.Bold);
		try
		{
			for (int i = 0; i < _owner.PageCount; i++)
			{
				Rectangle r = new Rectangle(ItemLeft, ItemTop(i), ItemWidth, ItemHeight);
				bool selected = i == _owner.SelectedIndexCore;
				bool hover = i == _hot && !selected;
				if (selected)
				{
					UiPaint.FillRound(g, r, UiPaint.RadiusControl, p.AccentSoft);
					UiPaint.FillRound(g, new Rectangle(r.X, r.Y + (int)(7f * K), (int)(3f * K), r.Height - (int)(14f * K)), 1.5f * K, p.PrimaryFill);
				}
				else if (hover)
				{
					UiPaint.FillRound(g, r, UiPaint.RadiusControl, p.Fill);
				}
				RectangleF iconR = new RectangleF(r.X + 11f * K, r.Y + (r.Height - 15f * K) / 2f, 15f * K, 15f * K);
				UiPaint.DrawIcon(g, i < Icons.Length ? Icons[i] : "more", iconR, selected ? p.Accent : p.Label2, 1.6f * K);
				using (Brush tb = new SolidBrush(selected ? p.Accent : (hover ? p.Label : p.Label2)))
				using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
				{
					g.DrawString(_owner.PageText(i), selected ? itemFontBold : itemFont, tb, new RectangleF(r.X + 33f * K, r.Y, r.Width - 40f * K, r.Height), sf);
				}
			}
		}
		finally
		{
			itemFont.Dispose();
			itemFontBold.Dispose();
		}
	}

	private int Hit(Point pt)
	{
		for (int i = 0; i < _owner.PageCount; i++)
		{
			Rectangle r = new Rectangle(ItemLeft, ItemTop(i), ItemWidth, ItemHeight);
			if (r.Contains(pt))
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
			_owner.SelectFromSidebar(hit);
			_hot = hit;
			Invalidate();
		}
		base.OnMouseDown(e);
	}
}
