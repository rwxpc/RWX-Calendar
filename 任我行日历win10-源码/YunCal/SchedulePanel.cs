using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 任我行日历win10 · 日程面板（对应截图 2/3）
/// 顶部：日期标题 + 农历/节气副标题 + 关闭按钮
/// 表单：时间输入（带时钟图标，空=全天）、颜色下拉、内容输入（必填）、添加按钮
/// 列表：全部日程 · 按到时间先后，最早排最上 —— 显示「当日 · 日期」，条目左色条 + 时间 + 标题 + 删除 x
/// </summary>
public sealed class SchedulePanel : Form, IThemeAware
{
    private static SchedulePanel _open;

    private readonly AppSettings S;
    private DateTime _day;

    private readonly Label _title = new Label();
    private readonly Label _sub = new Label();
    private readonly DateTimePicker _time = new DateTimePicker();
    private readonly CheckBox _allDay = new CheckBox();
    private readonly Button _remind = new Button();
    private readonly ToolTip _tip = new ToolTip();
    private List<int> _remindSel = null; // null=按默认提醒设置；空列表=不提醒；非空=显式提醒时机
    private readonly ComboBox _color = new ComboBox();
    private readonly TextBox _content = new TextBox();
    private readonly Button _add = new Button();
    private readonly Label _listHead = new Label();
    private readonly Label _count = new Label();
    private readonly Panel _list = new Panel();
    private Panel _card;
    private Panel _divider;

    public static readonly (string name, string value)[] Colors = new[]
    {
        ("蓝", "blue"), ("红", "red"), ("橙", "orange"), ("绿", "green"), ("紫", "purple"), ("灰", "gray")
    };

    public static string ColorValue(string name)
    {
        foreach (var c in Colors) if (c.name == name) return c.value;
        return "blue";
    }

    public static Color ColorOf(string name)
    {
        switch (name)
        {
            case "red": return Color.FromArgb(231, 76, 60);
            case "orange": return Color.FromArgb(230, 126, 34);
            case "green": return Color.FromArgb(39, 174, 96);
            case "purple": return Color.FromArgb(142, 68, 173);
            case "gray": return Color.FromArgb(150, 150, 150);
            default: return Color.FromArgb(47, 107, 255);
        }
    }

    public static void ShowOnce(AppSettings s, DateTime day)
    {
        // 复用已打开的窗口；窗口若处于不可见/异常状态，先清理再重建
        if (_open != null && !_open.IsDisposed)
        {
            try
            {
                _open._day = day;
                _open.RefreshAll();
                if (!_open.Visible) _open.Show();
                _open.Activate();
                _open.BringToFront();
                return;
            }
            catch (Exception e)
            {
                Program.Log(e);
                try { _open.Dispose(); } catch { }
                _open = null;
            }
        }
        else
        {
            _open = null;
        }
        try
        {
            SchedulePanel p = new SchedulePanel(s, day);
            _open = p;
            p.Show();
            p.Activate();
            p.BringToFront();
        }
        catch (Exception e)
        {
            // 图标等资源异常不能让「设置日程 / 查看当日日程」表现为点击无反应
            Program.Log(e);
            _open = null;
            try
            {
                SchedulePanel p2 = new SchedulePanel(s, day);
                _open = p2;
                p2.Show();
                p2.Activate();
            }
            catch (Exception e2)
            {
                Program.Log(e2);
                _open = null;
            }
        }
    }

    private SchedulePanel(AppSettings s, DateTime day)
    {
        S = s;
        _day = day.Date;
        Text = "日程";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font(UiFont.Name, 9.5f);
        ClientSize = new Size(460, 500);
        MinimumSize = new Size(460, 420);
        UiTheme.Apply(this);
        TopMost = true;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath); } catch { }

        // ===== 2026-12-25 UI 优化：整体重排（统一留白 16px、明确层次：头部 → 输入卡片 → 分隔线 → 列表） =====
        int padL = 16;
        int padR = 16;
        int innerW = ClientSize.Width - padL - padR;

        // —— 头部：主标题（大号加粗）+ 副标题 + 关闭按钮，整块高度 64 ——
        UiPalette p = UiTheme.P;
        _title.Font = new Font(UiFont.Name, 13f, FontStyle.Bold);
        _title.ForeColor = p.Label;
        _title.AutoSize = true;
        _title.Location = new Point(padL, 12);
        _sub.Font = new Font(UiFont.Name, 9f);
        _sub.ForeColor = p.Label2;
        _sub.AutoSize = true;
        _sub.Location = new Point(padL + 1, 36);

        // —— 输入卡片：圆角抬升表面，顶部一行（时间 + 全天 + 提醒 + 颜色），第二行（内容 + 添加按钮）——
        Panel card = new Panel
        {
            Location = new Point(padL, 66),
            Size = new Size(innerW, 108),
            BackColor = p.Elev
        };
        _card = card;
        card.Paint += (object? _, PaintEventArgs e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            UiPaint.StrokeRound(e.Graphics, new RectangleF(0.5f, 0.5f, card.Width - 1, card.Height - 1), UiPaint.RadiusCard, UiTheme.P.Line, 1f);
        };

        // 时间输入（HH:mm:ss，带时钟图标；全天勾选时禁用）
        _time.Format = DateTimePickerFormat.Custom;
        _time.CustomFormat = "HH:mm:ss";
        _time.ShowUpDown = true;
        _time.Width = 132;
        _time.Font = new Font(UiFont.Name, 10.5f);
        _time.Location = new Point(14, 12);

        _allDay.Text = "全天";
        _allDay.AutoSize = true;
        _allDay.Font = new Font(UiFont.Name, 9.5f);
        _allDay.Location = new Point(152, 16);

        _color.DropDownStyle = ComboBoxStyle.DropDownList;
        _color.Width = 56; // 压缩颜色选择框宽度，给「提醒」留出位置，避免压住「全天」
        _color.Font = new Font(UiFont.Name, 9.5f);
        _color.Location = new Point(card.Width - 14 - 56, 13);
        foreach (var c in Colors) _color.Items.Add(c.name);
        _color.SelectedIndex = 0;

        // 红框位置：提醒（可选）——与「编辑日程」的提醒（可多选）选项完全一致的多选下拉
        _remind.Text = "提醒（可选）";
        _remind.AutoSize = false;
        _remind.Size = new Size(120, 26);
        _remind.Font = new Font(UiFont.Name, 9.5f);
        _remind.FlatStyle = FlatStyle.Flat;
        _remind.FlatAppearance.BorderColor = Color.FromArgb(210, 216, 228);
        _remind.BackColor = Color.White;
        _remind.Location = new Point(222, 11);
        _remind.Cursor = Cursors.Hand;
        ContextMenuStrip remMenu = new ContextMenuStrip();
        remMenu.ShowItemToolTips = true;
        ToolStripMenuItem defaultItem = new ToolStripMenuItem("按默认设置提醒") { Tag = -2 };
        remMenu.Items.Add(defaultItem);
        remMenu.Items.Add(new ToolStripSeparator());
        foreach (int m in EventEditForm.Choices)
        {
            ToolStripMenuItem mi = new ToolStripMenuItem(EventEditForm.ChoiceText(m))
            {
                CheckOnClick = true,
                Tag = m
            };
            remMenu.Items.Add(mi);
        }
        remMenu.Items.Add(new ToolStripSeparator());
        // 法定工作日：只在法定工作日（含调休上班）提醒；可单独选（=到点提醒），也可与提前量同选
        ToolStripMenuItem workdayItem = new ToolStripMenuItem("法定工作日")
        {
            CheckOnClick = true,
            Tag = EventEditForm.WorkdayOnly,
            ToolTipText = "只在法定工作日提醒（含调休上班，周末与法定节假日不提醒）"
        };
        remMenu.Items.Add(workdayItem);
        remMenu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem noneItem = new ToolStripMenuItem("不提醒") { Tag = -1 };
        remMenu.Items.Add(noneItem);
        foreach (ToolStripItem it in remMenu.Items)
        {
            if (it is ToolStripMenuItem mi) mi.Click += (object? _, EventArgs _) =>
            {
                int tag = mi.Tag is int v ? v : 0;
                if (tag == -2)
                {
                    foreach (ToolStripItem it2 in remMenu.Items)
                        if (it2 is ToolStripMenuItem mi2 && mi2.CheckOnClick) mi2.Checked = false;
                    _remindSel = null;
                }
                else if (tag == -1)
                {
                    foreach (ToolStripItem it2 in remMenu.Items)
                        if (it2 is ToolStripMenuItem mi2 && mi2.CheckOnClick) mi2.Checked = false;
                    _remindSel = new List<int>();
                }
                else
                {
                    List<int> sel = new List<int>();
                    foreach (ToolStripItem it2 in remMenu.Items)
                        if (it2 is ToolStripMenuItem mi2 && mi2.CheckOnClick && mi2.Checked && mi2.Tag is int m2) sel.Add(m2);
                    _remindSel = sel;
                }
                UpdateRemindText();
            };
        }
        _remind.Click += (object? _, EventArgs _) => remMenu.Show(_remind, new Point(0, _remind.Height));
        UpdateRemindText();

        // 第二行：内容输入（留白充足的多行框）+ 添加按钮（等高 42）
        _content.Font = new Font(UiFont.Name, 10.5f);
        _content.Location = new Point(14, 54);
        _content.Width = card.Width - 14 * 2 - 96 - 10;
        _content.Height = 42;
        _content.Multiline = true;
        _content.PlaceholderText = "输入日程内容（必填，Ctrl+Enter 换行）";

        _add.Text = "添加";
        _add.Font = new Font(UiFont.Name, 10f, FontStyle.Bold);
        UiPaint.StyleButton(_add, UiButtonStyle.Primary);
        _add.Location = new Point(card.Width - 14 - 96, 54);
        _add.Size = new Size(96, 42);
        _add.Click += (object? _, EventArgs _) => Add();

        _allDay.CheckedChanged += (object? _, EventArgs _) =>
        {
            _time.Enabled = !_allDay.Checked;
            _time.ForeColor = _allDay.Checked ? UiTheme.P.Label3 : UiTheme.P.Label;
        };

        card.Controls.AddRange(new Control[] { _time, _allDay, _remind, _color, _content, _add });

        // —— 分隔线 + 列表标题行 ——
        Panel divider = new Panel { Location = new Point(padL, 188), Size = new Size(innerW, 1), BackColor = UiTheme.P.Line };
        _divider = divider;

        _listHead.Text = "全部日程";
        _listHead.Font = new Font(UiFont.Name, 10f, FontStyle.Bold);
        _listHead.ForeColor = p.Label;
        _listHead.AutoSize = true;
        _listHead.Location = new Point(padL, 200);

        _count.Text = "0";
        _count.Font = new Font(UiFont.Name, 9f, FontStyle.Bold);
        _count.AutoSize = false;
        _count.TextAlign = ContentAlignment.MiddleRight;
        _count.ForeColor = p.Accent;
        _count.Size = new Size(60, 20);
        _count.Location = new Point(ClientSize.Width - padR - 60, 199);

        _list.Location = new Point(padL, 230);
        _list.Size = new Size(innerW, ClientSize.Height - 230 - 12);
        _list.AutoScroll = true;
        _list.BackColor = p.Bg;
        _list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        Controls.AddRange(new Control[] { _title, _sub, card, divider, _listHead, _count, _list });
        _content.KeyDown += (object? _, KeyEventArgs e) =>
        {
            if (e.KeyCode == Keys.Return && (ModifierKeys & Keys.Control) == Keys.None)
            {
                // 单行回车=添加（Ctrl+Enter 换行）
                e.SuppressKeyPress = true;
                Add();
            }
        };
        FormClosed += (object? _, FormClosedEventArgs _) => _open = null;
        RefreshAll();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        LayoutTopRow();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        LayoutTopRow();
    }

    /// <summary>
    /// 顶部一行按实际 DPI / 字体排版：时间 → 全天 → 提醒（占满中间剩余宽度）→ 颜色下拉（压缩宽度、靠右）。
    /// 防止高 DPI 下自适应的「全天」复选框变宽后被提醒按钮压住。
    /// </summary>
    private void LayoutTopRow()
    {
        Control card = _remind.Parent;
        if (card == null) return;
        try
        {
            float scale = DeviceDpi / 96f;
            if (scale <= 0f) scale = 1f;
            int gap = Math.Max(6, (int)Math.Round(8f * scale));
            int padR = card.ClientSize.Width - _color.Right;
            if (padR < 0) padR = 0;
            int colorW = (int)Math.Round(56f * scale);
            _color.Width = colorW;
            _color.Left = card.ClientSize.Width - padR - colorW;
            int allDayW = Math.Max(_allDay.Width, _allDay.PreferredSize.Width);
            int allDayX = _time.Right + gap;
            _allDay.Location = new Point(allDayX, _time.Top + Math.Max(0, (_time.Height - _allDay.Height) / 2));
            int rx = allDayX + allDayW + gap;
            int rw = _color.Left - gap - rx;
            if (rw < 60) rw = 60;
            _remind.Location = new Point(rx, _time.Top + Math.Max(0, (_time.Height - _remind.Height) / 2));
            _remind.Width = rw;
        }
        catch { }
    }

    public void SetDay(DateTime day)
    {
        _day = day.Date;
        RefreshAll();
    }

    private void UpdateRemindText()
    {
        if (_remindSel == null)
        {
            _remind.Text = "提醒（可选）";
            _tip.SetToolTip(_remind, "按默认提醒设置（到点 + 设置中的提前提醒）");
        }
        else if (_remindSel.Count == 0)
        {
            _remind.Text = "不提醒";
            _tip.SetToolTip(_remind, "此日程不提醒");
        }
        else
        {
            string full = string.Join("、", _remindSel.Select(EventEditForm.ChoiceText));
            _remind.Text = _remindSel.Count == 1 ? full : $"提醒·{_remindSel.Count}项";
            string tip = full;
            if (_remindSel.Contains(EventEditForm.WorkdayOnly))
            {
                tip = (_remindSel.Count == 1) ? "只在法定工作日提醒（含调休上班，周末与法定节假日不提醒）" : full + " · 仅法定工作日提醒";
            }
            _tip.SetToolTip(_remind, tip);
        }
        UiPaint.StyleButton(_remind, (_remindSel != null && _remindSel.Count > 0) ? UiButtonStyle.Tinted : UiButtonStyle.Default);
    }

    private void Add()
    {
        string text = _content.Text.Trim();
        if (text.Length == 0)
        {
            _content.Focus();
            return;
        }
        string time = "";
        if (!_allDay.Checked)
        {
            time = _time.Value.ToString("HH:mm:ss");
        }
        bool hasRemind = _remindSel == null || _remindSel.Count > 0;
        CalEvent ev = new CalEvent
        {
            Title = text,
            Date = _day,
            Time = time,
            Repeat = Repeat.None,
            Remind = hasRemind,
            Reminders = _remindSel == null ? null : (hasRemind ? new List<int>(_remindSel) : new List<int> { -1 }),
            State = "pending",
            Color = ColorValue(_color.SelectedItem as string ?? "蓝")
        };
        EventStore.All.Add(ev);
        EventStore.Save();
        _content.Text = "";
        RefreshAll();
        EventStoreChanged?.Invoke();
    }

    public static event Action? EventStoreChanged;

    public void RefreshAll()
    {
        if (IsDisposed) return;
        _title.Text = $"{_day:yyyy年M月d日} {Lunar.WeekNames[(int)_day.DayOfWeek]}";
        string sub = "";
        try
        {
            if (Lunar.InRange(_day))
            {
                var ld = Lunar.Get(_day);
                sub = $"{Lunar.YearGanZhi(_day)}年 {ld.MonthText}{ld.DayText}";
            }
        }
        catch { }
        try
        {
            var h = Holidays.Get(_day);
            if (h != null) sub += (sub.Length > 0 ? " · " : "") + (h.OffDay ? h.Name : h.Name + "调休");
        }
        catch { }
        _sub.Text = sub;

        if (Lunar.InRange(_day))
        {
            var ld2 = Lunar.Get(_day);
            _sub.Text = $"{Lunar.YearGanZhi(_day)}年 {ld2.MonthText}{ld2.DayText}" + (_sub.Text.Contains(" · ") ? " · " + _sub.Text.Split(" · ")[1] : "");
        }

        _list.SuspendLayout();
        _list.Controls.Clear();
        List<CalEvent> evs = EventStore.On(_day).Where(e => e.OccursOn(_day)).ToList();
        evs = evs.OrderBy(e => string.IsNullOrEmpty(e.Time) ? "99:99:99" : e.Time).ToList();
        _count.Text = evs.Count.ToString();
        int listW = Math.Max(200, _list.ClientSize.Width - 20);
        if (evs.Count == 0)
        {
            // 空状态：淡灰居中文案，占位比原来更醒目
            Label empty = new Label { Text = "暂无日程，可在上方添加", ForeColor = Color.FromArgb(160, 166, 178), AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(UiFont.Name, 9.5f), Size = new Size(listW, 60), Location = new Point(0, 16) };
            _list.Controls.Add(empty);
        }
        else
        {
            Label grp = new Label
            {
                Text = $"当日 · {_day:yyyy年M月d日} {Lunar.WeekNames[(int)_day.DayOfWeek]}",
                ForeColor = Color.FromArgb(47, 107, 255),
                Font = new Font(UiFont.Name, 9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0)
            };
            _list.Controls.Add(grp);
            int y = 26;
            foreach (CalEvent ev in evs)
            {
                Panel row = MakeRow(ev, listW);
                row.Location = new Point(0, y);
                _list.Controls.Add(row);
                y += 40;
            }
        }
        _list.ResumeLayout();
    }

    private Panel MakeRow(CalEvent ev, int width)
    {
        UiPalette p = UiTheme.P;
        Panel row = new Panel { Height = 34, Width = width, BackColor = p.Elev, Cursor = Cursors.Hand };
        row.Paint += (object? _, PaintEventArgs e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            UiPaint.StrokeRound(e.Graphics, new RectangleF(0.5f, 0.5f, row.Width - 1, row.Height - 1), 8f, p.Line, 1f);
        };
        Panel strip = new Panel { Width = 3, Dock = DockStyle.Left, BackColor = ColorOf(ev.Color) };
        Label time = new Label
        {
            Text = string.IsNullOrEmpty(ev.Time) ? "全天" : ev.Time,
            ForeColor = ColorOf(ev.Color),
            Font = new Font(UiFont.Name, 9.5f, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Size = new Size(84, 22),
            Location = new Point(12, 6)
        };
        Label title = new Label
        {
            Text = ev.Title,
            ForeColor = p.Label,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(98, 6),
            Size = new Size(Math.Max(60, width - 98 - 34), 22),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        Label del = new Label
        {
            Text = "✕",
            ForeColor = p.Label3,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(width - 28, 6),
            Size = new Size(22, 22),
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        del.Click += (object? _, EventArgs _) =>
        {
            EventStore.All.Remove(ev);
            Tomb.Add(S, "event", ev.Id);
            EventStore.Save();
            RefreshAll();
            EventStoreChanged?.Invoke();
        };
        row.DoubleClick += (object? _, EventArgs _) =>
        {
            using EventEditForm f = new EventEditForm(S, ev);
            if (f.ShowDialog(this) == DialogResult.OK)
            {
                if (f.Deleted) { EventStore.All.Remove(ev); Tomb.Add(S, "event", ev.Id); }
                EventStore.Save();
                RefreshAll();
                EventStoreChanged?.Invoke();
            }
        };
        del.MouseEnter += (object? _, EventArgs _) => del.ForeColor = UiTheme.P.Red;
        del.MouseLeave += (object? _, EventArgs _) => del.ForeColor = UiTheme.P.Label3;
        row.Controls.Add(title);
        row.Controls.Add(time);
        row.Controls.Add(del);
        row.Controls.Add(strip);
        return row;
    }

    public void ApplyUiTheme()
    {
        UiPalette p = UiTheme.P;
        UiTheme.Apply(this);
        _title.ForeColor = p.Label;
        _sub.ForeColor = p.Label2;
        if (_card != null) _card.BackColor = p.Elev;
        if (_divider != null) _divider.BackColor = p.Line;
        _listHead.ForeColor = p.Label;
        _count.ForeColor = p.Accent;
        _list.BackColor = p.Bg;
        _time.ForeColor = _allDay.Checked ? p.Label3 : p.Label;
        UiPaint.StyleButton(_add, UiButtonStyle.Primary);
        UpdateRemindText();
        UiPaint.RefreshStyledButtons(this);
        RefreshAll();
    }
}
