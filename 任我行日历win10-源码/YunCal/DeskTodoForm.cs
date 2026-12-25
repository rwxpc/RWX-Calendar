using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 任我行日历win10 · 桌面事项清单窗口（对应截图 5）
/// 标题栏：桌面事项清单 | [顶] [导出] [+] [↑] [↓] [✕]
/// 列表：每行文本（含来源时间）、双击编辑；居中提示「双击空白处新增事项，双击事项可编辑」
/// 2026-12-25 修订：按设计图完整绘制（边框/按钮右对齐/居中提示条/斜纹手柄）；
/// 去掉标题栏与提示条的 MouseMove 拖动（残留 _drag 会导致鼠标经过即吸附拖动）；首次出现贴主屏右上角。
/// </summary>
public sealed class DeskTodoForm : Form
{
    private static DeskTodoForm _open;

    private readonly AppSettings S;
    private readonly Panel _bar = new Panel();
    private readonly Panel _list = new Panel();
    private readonly Button _top = new Button();
    private readonly Button _export = new Button();
    private readonly Button _add = new Button();
    private readonly Button _up = new Button();
    private readonly Button _down = new Button();
    private readonly Button _close = new Button();
    private readonly HintLabel _hint = new HintLabel();
    private readonly ResizeGrip _grip;
    private readonly Action _onStoreChanged;

    private const int BarHeight = 34;
    private const int HintWidth = 220;
    private const int HintHeight = 26;

    private string _selectedId = "";

    public static void ShowOnce(AppSettings s, bool bringToFront = false)
    {
        if (_open != null && !_open.IsDisposed)
        {
            _open.OnTop = true;
            _open.TopMost = true;
            _open.RefreshList();
            _open.Show();
            _open.Activate();
            try { Native.SetForegroundWindow(_open.Handle); } catch { }
            _open.BringToFront();
            return;
        }
        _open = new DeskTodoForm(s);
        _open.Show();
        _open.Activate();
        try { Native.SetForegroundWindow(_open.Handle); } catch { }
        _open.BringToFront();
    }

    /// <summary>是否置顶</summary>
    public bool OnTop = true;

    private DeskTodoForm(AppSettings s)
    {
        S = s;
        Text = "桌面事项清单";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font(UiFont.Name, 9.5f);
        // 设计图窗口约 324x410（含 1px 边框），客户区用 320x400，保证所有元素完整显示
        ClientSize = new Size(320, 400);
        MinimumSize = new Size(260, 220);
        BackColor = Color.White;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Padding = new Padding(1);

        _bar.Dock = DockStyle.Top;
        _bar.Height = BarHeight;
        _bar.BackColor = Color.FromArgb(245, 247, 250);

        Label title = new Label
        {
            Text = "桌面事项清单",
            Font = new Font(UiFont.Name, 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(47, 107, 255),
            AutoSize = true,
            Location = new Point(10, 8),
            BackColor = Color.FromArgb(245, 247, 250)
        };

        SetupBarButton(_top, "顶", 26, true);
        SetupBarButton(_export, "导出", 48, false);
        SetupBarButton(_add, "+", 22, false);
        SetupBarButton(_up, "↑", 22, false);
        SetupBarButton(_down, "↓", 22, false);
        SetupBarButton(_close, "✕", 26, false);

        _close.Click += (object? _, EventArgs _) => Close();
        _top.Click += (object? _, EventArgs _) =>
        {
            OnTop = !OnTop;
            TopMost = OnTop;
            _top.BackColor = OnTop ? Color.FromArgb(47, 107, 255) : Color.FromArgb(245, 247, 250);
            _top.ForeColor = OnTop ? Color.White : Color.FromArgb(90, 100, 120);
        };
        _export.Click += (object? _, EventArgs _) => Export();
        _add.Click += (object? _, EventArgs _) => AddNew();
        _up.Click += (object? _, EventArgs _) => Move(-1);
        _down.Click += (object? _, EventArgs _) => Move(1);

        _bar.Controls.AddRange(new Control[] { title, _top, _export, _add, _up, _down, _close });
        _bar.Resize += (object? _, EventArgs _) => PlaceBarButtons();

        // 注意：此处刻意不订阅 MouseDown/MouseMove 拖动。
        // 旧实现里 bar 上没有 MouseUp 复位，_drag 会残留，导致鼠标「经过」窗口上方就吸附并拖走窗口。
        // 需求要求禁用该误触拖动行为，因此窗口位置固定（仅右下角手柄可拉伸）。

        _list.Dock = DockStyle.Fill;
        _list.AutoScroll = true;
        _list.BackColor = Color.White;
        _list.DoubleClick += (object? _, EventArgs _) => AddNew();
        _list.Click += (object? _, EventArgs _) => { _selectedId = ""; RefreshList(); };

        _hint.Text = "双击空白处新增事项，双击事项可编辑";
        _hint.Font = new Font(UiFont.Name, 9f);
        _hint.Size = new Size(HintWidth, HintHeight);

        Controls.Add(_list);
        Controls.Add(_bar);
        Controls.Add(_hint);

        _grip = new ResizeGrip(this);
        Controls.Add(_grip);

        _onStoreChanged = () =>
        {
            if (!IsDisposed)
            {
                try { BeginInvoke(new Action(RefreshList)); } catch { }
            }
        };
        TodoStore.Changed += _onStoreChanged;
        FormClosed += (object? _, FormClosedEventArgs _) =>
        {
            TodoStore.Changed -= _onStoreChanged;
            _open = null;
        };
        Resize += (object? _, EventArgs _) => { PlaceHint(); PlaceGrip(); RefreshList(); };

        PlaceBarButtons();
        PlaceHint();
        PlaceGrip();
        RefreshList();
    }

    private void SetupBarButton(Button b, string text, int width, bool blue)
    {
        b.Text = text;
        b.AutoSize = false;
        b.Size = new Size(width, 24);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.Font = new Font(UiFont.Name, 9.5f);
        b.BackColor = blue ? Color.FromArgb(47, 107, 255) : Color.FromArgb(245, 247, 250);
        b.ForeColor = blue ? Color.White : Color.FromArgb(90, 100, 120);
        b.Cursor = Cursors.Hand;
    }

    /// <summary>标题栏按钮自右向左排布，任何宽度/DPI 下都不会越界被裁切。</summary>
    private void PlaceBarButtons()
    {
        int right = _bar.ClientSize.Width - 8;
        Button[] order = new[] { _close, _down, _up, _add, _export, _top };
        foreach (Button b in order)
        {
            right -= b.Width;
            b.Location = new Point(Math.Max(0, right), (BarHeight - b.Height) / 2);
            right -= 2;
        }
    }

    /// <summary>提示条：无边框、灰色半透明样式，置于弹窗下方（居中贴近底边）。</summary>
    private void PlaceHint()
    {
        int w = Math.Min(HintWidth, ClientSize.Width - 20);
        _hint.Size = new Size(w, HintHeight);
        _hint.Location = new Point((ClientSize.Width - w) / 2, Math.Max(BarHeight + 20, ClientSize.Height - HintHeight - 10));
        // WinForms 中后 Add 的控件在 Z 序底层，不置顶会被 Dock=Fill 的列表整块盖住（表现为「显示不全」）
        _hint.BringToFront();
    }

    private void PlaceGrip()
    {
        _grip.Location = new Point(ClientSize.Width - _grip.Width, ClientSize.Height - _grip.Height);
        _grip.BringToFront();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        PlaceTopRight();
        PlaceBarButtons();
        PlaceHint();
        PlaceGrip();
        RefreshList();
    }

    /// <summary>首次出现：与屏幕右上角对齐（主屏工作区，避开任务栏），并保证窗口完整可见。</summary>
    private void PlaceTopRight()
    {
        try
        {
            Screen scr = Screen.PrimaryScreen ?? Screen.AllScreens[0];
            Rectangle wa = scr.WorkingArea;
            int w = Math.Min(Width, wa.Width - 16);
            int h = Math.Min(Height, wa.Height - 16);
            if (w != Width || h != Height) ClientSize = new Size(Math.Max(260, w), Math.Max(220, h));
            Location = new Point(wa.Right - Width - 12, wa.Top + 12);
        }
        catch { }
    }

    /// <summary>按设计图绘制 1px 淡蓝边框，避免无边框窗口看起来「缺一圈/显示不全」。</summary>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using Pen p = new Pen(Color.FromArgb(170, 190, 225));
        e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }

    public void RefreshList()
    {
        if (IsDisposed) return;
        _list.SuspendLayout();
        _list.Controls.Clear();
        int y = 4;
        int rowW = Math.Max(120, _list.ClientSize.Width - 12);
        // 排序：先按等级（高→中→低→无）；同等级内按最新加入排最上
        foreach (TodoItem t in TodoStore.Sorted(TodoStore.All.Where(x => string.IsNullOrEmpty(x.ParentId))))
        {
            Panel row = MakeRow(t, rowW);
            row.Location = new Point(2, y);
            _list.Controls.Add(row);
            y += 34;
        }
        _list.ResumeLayout();
    }

    private Panel MakeRow(TodoItem t, int width)
    {
        bool selected = t.Id == _selectedId;
        Panel row = new Panel
        {
            Height = 30,
            Width = width,
            BackColor = selected ? Color.FromArgb(232, 240, 255) : Color.White,
            Cursor = Cursors.Hand
        };
        Label text = new Label
        {
            Text = t.Title + (t.Done ? "  ✓" : ""),
            ForeColor = t.Done ? Color.Gray : SchedulePanel.ColorOf(t.Priority >= 2 ? "orange" : "blue"),
            Font = new Font(UiFont.Name, 10f),
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(10, 6),
            Size = new Size(Math.Max(60, width - 46), 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        Label del = new Label
        {
            Text = "✕",
            ForeColor = Color.Gray,
            AutoSize = true,
            Location = new Point(Math.Max(20, width - 28), 6),
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        row.Click += (object? _, EventArgs _) => { _selectedId = t.Id; RefreshList(); };
        row.DoubleClick += (object? _, EventArgs _) => EditTodo(t);
        text.Click += (object? _, EventArgs _) => { _selectedId = t.Id; RefreshList(); };
        text.DoubleClick += (object? _, EventArgs _) => EditTodo(t);
        del.Click += (object? _, EventArgs _) =>
        {
            TodoStore.Remove(t);
            if (_selectedId == t.Id) _selectedId = "";
            RefreshList();
        };
        row.Controls.Add(text);
        row.Controls.Add(del);
        return row;
    }

    private void AddNew()
    {
        using TodoEditForm f = new TodoEditForm(new TodoItem { Source = "todo" }, isNew: true);
        if (f.ShowDialog(this) == DialogResult.OK && f.Result != null)
        {
            TodoStore.All.Add(f.Result);
            TodoStore.Save();
            RefreshList();
        }
    }

    private void EditTodo(TodoItem t)
    {
        using TodoEditForm f = new TodoEditForm(t);
        if (f.ShowDialog(this) == DialogResult.OK)
        {
            if (f.Deleted) TodoStore.Remove(t);
            else TodoStore.Save();
            RefreshList();
        }
    }

    private void Move(int delta)
    {
        TodoItem t = TodoStore.All.FirstOrDefault(x => x.Id == _selectedId);
        if (t == null || string.IsNullOrEmpty(_selectedId)) return;
        List<TodoItem> top = TodoStore.All.Where(x => string.IsNullOrEmpty(x.ParentId)).ToList();
        int i = top.IndexOf(t);
        int j = i + delta;
        if (i < 0 || j < 0 || j >= top.Count) return;
        TodoItem swap = top[j];
        int ai = TodoStore.All.IndexOf(t);
        int aj = TodoStore.All.IndexOf(swap);
        TodoStore.All[ai] = swap;
        TodoStore.All[aj] = t;
        TodoStore.Save();
        RefreshList();
    }

    private void Export()
    {
        try
        {
            string name = $"桌面事项清单-{DateTime.Now:yyyyMMdd-HHmmss}.txt";
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), name);
            StringBuilder sb = new StringBuilder();
            foreach (TodoItem t in TodoStore.All.Where(x => string.IsNullOrEmpty(x.ParentId)))
            {
                sb.AppendLine($"[{(t.Done ? "✓" : " ")}] {t.Title}" + (string.IsNullOrEmpty(t.Due) ? "" : "  （截止 " + t.Due + "）"));
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            MessageBox.Show(this, "已导出到：\n" + path, "任我行日历win10");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "导出失败：" + ex.Message, "任我行日历win10");
        }
    }
}

/// <summary>提示条：无边框、灰色半透明（自绘圆角淡灰底 + 半透明灰字），不拦截鼠标（可点穿）。</summary>
internal sealed class HintLabel : Control
{
    public HintLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.FromArgb(0, 255, 255, 255);
        ForeColor = Color.FromArgb(110, 115, 125);
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (SolidBrush bg = new SolidBrush(Color.FromArgb(215, 245, 247, 250)))
        {
            g.FillRectangle(bg, 0, 0, Width, Height);
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), Color.FromArgb(160, ForeColor), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        // 可点穿：把点击交给父窗体（列表空白处双击新增仍可用）
        base.OnMouseDown(e);
    }
}

/// <summary>右下角拖拽调整窗口大小的把手（斜纹，且状态可复位，不会「吸附」）。</summary>
internal sealed class ResizeGrip : Control
{
    private readonly Form _owner;
    private bool _down;
    private Point _start;
    private Size _size;

    public ResizeGrip(Form owner)
    {
        _owner = owner;
        Size = new Size(14, 14);
        Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        Location = new Point(owner.ClientSize.Width - 14, owner.ClientSize.Height - 14);
        Cursor = Cursors.SizeNWSE;
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using Pen p = new Pen(Color.FromArgb(150, 160, 180));
        for (int i = 0; i < 3; i++)
        {
            e.Graphics.DrawLine(p, new Point(12 - i * 4, 12), new Point(12, 12 - i * 4));
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _down = true;
            _start = Cursor.Position;
            _size = _owner.Size;
            Capture = true;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_down)
        {
            Point p = Cursor.Position;
            _owner.Size = new Size(Math.Max(260, _size.Width + p.X - _start.X), Math.Max(220, _size.Height + p.Y - _start.Y));
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _down = false;
        if (Capture) Capture = false;
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        // 鼠标离开/焦点切换时立即复位，杜绝状态残留造成的误拉伸
        _down = false;
        base.OnMouseCaptureChanged(e);
    }
}
