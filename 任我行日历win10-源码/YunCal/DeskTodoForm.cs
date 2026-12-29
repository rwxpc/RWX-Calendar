using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 任我行日历win10 · 待办事项窗口（对应截图 5）
/// 标题栏：待办事项 | [顶] [导出] [+] [↑] [↓] [✕]
/// 列表：每行文本（含来源时间）、双击编辑；双击空白处新增
/// 2026-12-25 修订：
///  - 按设计图完整绘制（边框/按钮右对齐/斜纹手柄）；首次出现贴主屏右上角；
///  - 名称统一为「待办事项」；移除底部「双击空白处新建……」提示条；
///  - 允许拖动：按住标题栏即可自由移动，松手时若距屏幕边缘 ≤16px 自动吸附（悬浮感），
///    位移用 Cursor.Position 差值计算，_drag 只在左键按下期间有效，不会误触。
/// </summary>
public sealed class DeskTodoForm : Form, IThemeAware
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
    private readonly ResizeGrip _grip;
    private readonly Action _onStoreChanged;
    private Label _titleLabel;

    private const int BarHeight = 34;

    // —— 拖动与靠边吸附（2026-12-25 新增）——
    // 用 Cursor.Position 计算位移（避免旧实现 e.X/e.Y 相对坐标随窗口移动漂移导致「吸附跟随」），
    // 并严格用 _drag 状态门控：只有「在标题栏按下左键」才开始拖动，松开/失焦立即复位。
    private bool _drag;
    private Point _dragStartCursor;
    private Point _dragStartLocation;
    private const int SnapDist = 16;   // 距工作区边缘 ≤16px 时吸附
    private const int SnapGap = 4;    // 吸附后与边缘留 4px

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
        Text = "待办事项";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font(UiFont.Name, 9.5f);
        // 设计图窗口约 324x410（含 1px 边框），客户区用 320x400，保证所有元素完整显示
        ClientSize = new Size(320, 400);
        MinimumSize = new Size(260, 220);
        UiTheme.Apply(this);
        UiPalette p = UiTheme.P;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Padding = new Padding(1);

        _bar.Dock = DockStyle.Top;
        _bar.Height = BarHeight;
        _bar.BackColor = p.Group;

        Label title = new Label
        {
            Text = "待办事项",
            Font = new Font(UiFont.Name, 9.5f, FontStyle.Bold),
            ForeColor = p.Accent,
            AutoSize = true,
            Location = new Point(10, 8),
            BackColor = p.Group
        };
        _titleLabel = title;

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
            UiPaint.StyleButton(_top, OnTop ? UiButtonStyle.Primary : UiButtonStyle.Ghost);
        };
        _export.Click += (object? _, EventArgs _) => Export();
        _add.Click += (object? _, EventArgs _) => AddNew();
        _up.Click += (object? _, EventArgs _) => Move(-1);
        _down.Click += (object? _, EventArgs _) => Move(1);

        _bar.Controls.AddRange(new Control[] { title, _top, _export, _add, _up, _down, _close });
        _bar.Resize += (object? _, EventArgs _) => PlaceBarButtons();

        // 拖动：仅「在标题栏按下鼠标左键」才进入拖动状态，松开左键 / 窗口失活立刻退出；
        // 不再像旧实现那样只靠 MouseMove 里的残留状态，因此不会「鼠标经过就吸附拖动」。
        // 标题栏空白处（含标题文字）可拖动；按钮上的点击不触发拖动（Button 自己吃掉 MouseDown）。
        _bar.MouseDown += (object? _, MouseEventArgs e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _drag = true;
                _dragStartCursor = Cursor.Position;
                _dragStartLocation = Location;
            }
        };
        _bar.MouseMove += (object? _, MouseEventArgs e) =>
        {
            if (!_drag) return;
            if ((Control.MouseButtons & MouseButtons.Left) == 0)
            {
                _drag = false;
                return;
            }
            Point now = Cursor.Position;
            Location = new Point(_dragStartLocation.X + now.X - _dragStartCursor.X, _dragStartLocation.Y + now.Y - _dragStartCursor.Y);
        };
        _bar.MouseUp += (object? _, MouseEventArgs e) => { EndDragAndSnap(); };
        title.MouseDown += (object? _, MouseEventArgs e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _drag = true;
                _dragStartCursor = Cursor.Position;
                _dragStartLocation = Location;
            }
        };
        title.MouseMove += (object? _, MouseEventArgs e) =>
        {
            if (!_drag) return;
            if ((Control.MouseButtons & MouseButtons.Left) == 0)
            {
                _drag = false;
                return;
            }
            Point now = Cursor.Position;
            Location = new Point(_dragStartLocation.X + now.X - _dragStartCursor.X, _dragStartLocation.Y + now.Y - _dragStartCursor.Y);
        };
        title.MouseUp += (object? _, MouseEventArgs e) => { EndDragAndSnap(); };
        Deactivate += (object? _, EventArgs _) => { _drag = false; };

        _list.Dock = DockStyle.Fill;
        _list.AutoScroll = true;
        _list.BackColor = p.Bg;
        _list.DoubleClick += (object? _, EventArgs _) => AddNew();
        _list.Click += (object? _, EventArgs _) => { _selectedId = ""; RefreshList(); };

        Controls.Add(_list);
        Controls.Add(_bar);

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
        Resize += (object? _, EventArgs _) => { PlaceGrip(); RefreshList(); };

        PlaceBarButtons();
        PlaceGrip();
        RefreshList();
    }

    /// <summary>结束拖动：把窗口吸附到最近的屏幕边缘（工作区四边，带阈值），松手后调用。</summary>
    private void EndDragAndSnap()
    {
        if (!_drag) return;
        _drag = false;
        try
        {
            Screen scr = Screen.FromControl(this);
            Rectangle wa = scr.WorkingArea;
            int x = Left, y = Top;
            // 左/右边吸附
            if (Math.Abs(x - wa.Left) <= SnapDist) x = wa.Left + SnapGap;
            else if (Math.Abs(x + Width - wa.Right) <= SnapDist) x = wa.Right - Width - SnapGap;
            // 上/下边吸附
            if (Math.Abs(y - wa.Top) <= SnapDist) y = wa.Top + SnapGap;
            else if (Math.Abs(y + Height - wa.Bottom) <= SnapDist) y = wa.Bottom - Height - SnapGap;
            // 保证窗口不跑出工作区
            x = Math.Max(wa.Left, Math.Min(x, wa.Right - Width));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height));
            if (x != Left || y != Top) Location = new Point(x, y);
        }
        catch { }
    }

    private void SetupBarButton(Button b, string text, int width, bool blue)
    {
        b.Text = text;
        b.AutoSize = false;
        b.Size = new Size(width, 24);
        b.Font = new Font(UiFont.Name, 9.5f);
        UiPaint.StyleButton(b, blue ? UiButtonStyle.Primary : UiButtonStyle.Ghost);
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
        UiPalette p = UiTheme.P;
        Panel row = new Panel
        {
            Height = 30,
            Width = width,
            BackColor = selected ? p.AccentSoft : p.Elev,
            Cursor = Cursors.Hand
        };
        Label text = new Label
        {
            Text = t.Title + (t.Done ? "  ✓" : ""),
            ForeColor = t.Done ? p.Label3 : (t.Priority >= 2 ? p.Orange : p.Label),
            Font = new Font(UiFont.Name, 10f, t.Done ? FontStyle.Strikeout : FontStyle.Regular),
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(10, 6),
            Size = new Size(Math.Max(60, width - 46), 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        Label del = new Label
        {
            Text = "✕",
            ForeColor = p.Label3,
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
        del.MouseEnter += (object? _, EventArgs _) => del.ForeColor = UiTheme.P.Red;
        del.MouseLeave += (object? _, EventArgs _) => del.ForeColor = UiTheme.P.Label3;
        row.Controls.Add(text);
        row.Controls.Add(del);
        return row;
    }

    public void ApplyUiTheme()
    {
        UiPalette p = UiTheme.P;
        UiTheme.Apply(this);
        _bar.BackColor = p.Group;
        if (_titleLabel != null) { _titleLabel.ForeColor = p.Accent; _titleLabel.BackColor = p.Group; }
        _list.BackColor = p.Bg;
        UiPaint.StyleButton(_top, OnTop ? UiButtonStyle.Primary : UiButtonStyle.Ghost);
        UiPaint.RefreshStyledButtons(this);
        RefreshList();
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
            string name = $"待办事项-{DateTime.Now:yyyyMMdd-HHmmss}.txt";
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
