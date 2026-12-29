using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 任我行日历win10 · 日程提醒弹窗（右下角，对应截图 4）
/// 顶部：喇叭图标 + 「日程提醒」+ 音乐 + 关闭
/// 每条：彩色竖条 | 蓝色时间胶囊（日期 星期 时间）| 橙色标题 | 按钮 [发送到待办事项] [稍后10分钟] [确认完成]
/// 底部：[全部稍后 10 分钟] [全部完成]；状态栏提示「X 分钟后提醒：… · 完成后归档到日程日志」
/// </summary>
public sealed class ScheduleReminderForm : Form, IThemeAware
{
    private static ScheduleReminderForm _open;
    private static DateTime _openAt;
    private static readonly Dictionary<string, DateTime> SnoozeUntil = new Dictionary<string, DateTime>();
    private static readonly HashSet<string> DoneToday = new HashSet<string>();

    /// <summary>稍后提醒队列：到时间后重新弹出（由 AppCore 的 1 秒定时器驱动）。</summary>
    private static readonly List<KeyValuePair<DateTime, string>> SnoozeQueue = new List<KeyValuePair<DateTime, string>>();

    /// <summary>已发送到桌面清单的日程 Id（持久化在 events.json 的 State="todo"/TodoId），再次弹窗不重复发送。</summary>
    public static bool IsSentToTodo(CalEvent ev)
    {
        if (ev == null) return false;
        if (ev.State == "todo") return true;
        if (!string.IsNullOrEmpty(ev.TodoId) && TodoStore.All.Any(t => t.Id == ev.TodoId)) return true;
        return false;
    }

    /// <summary>循环提示音状态：语音播完后开始循环，直到用户操作/关闭窗口/静音。</summary>
    private static bool _loopWanted;
    /// <summary>用户已做过操作（确认完成/稍后/发送/全部等）→ 本次弹窗不再自动重启循环（按钮点击后 Rebuild 会重新 Arm，需抑制）。</summary>
    private static bool _loopSuppressed;
    private static readonly object _loopLk = new object();

    /// <summary>用户操作：永久停掉本次弹窗的循环，直到下一次新弹窗（ShowFor 新建窗口）才重新允许。</summary>
    public static void StopLoopBeep()
    {
        lock (_loopLk) { _loopWanted = false; _loopSuppressed = true; }
        Chime.StopLoopBeep();
    }

    /// <summary>
    /// 真正「语音还在播」的判定：只看正在播的语音本体（SoundQueue 待办任务 + 正在播的语音音频/朗读），
    /// 不再用 Chime.Busy —— 它把 ChimePending（整点报时排队）、LiveBgm（背景音乐）、SAPI(报时) 也算忙，
    /// 这些状态可能长期挂着，会把循环提示音一直门控住（听感就是「语音播完也不响」）。
    /// </summary>
    private static bool VoiceStillPlaying()
    {
        try
        {
            if (SoundQueue.Busy) return true;          // 队列里还有没播的语音/提示音任务（含正在播的）
            if (Chime.VoiceBusyNow) return true;       // 正在播语音音频（WaveOut Kind.Queue）
            if (Chime.SpeechBusyNow) return true;      // 正在走 SAPI 同步朗读（离线语音路径）
        }
        catch { }
        return false;
    }

    /// <summary>开始循环提示音。先等语音播完（VoiceStillPlaying 返回 false）才开始，避免把语音覆盖掉。</summary>
    public static void StartLoopBeep(Func<bool> isVoiceBusy)
    {
        lock (_loopLk)
        {
            // 用户已经操作过（点了按钮）→ 本次弹窗不再自动重启循环
            if (_loopSuppressed) return;
            _loopWanted = true;
        }
        DateTime start = DateTime.Now;
        // 放行条件：窗口还在提醒（_loopWanted）、未静音、语音已播完（若语音一直不结束，90 秒后也强制开始，避免永远不响）
        Chime.SetLoopGate(() =>
        {
            lock (_loopLk)
            {
                if (!_loopWanted || Quiet.Active) return false;
            }
            try
            {
                if (isVoiceBusy != null && isVoiceBusy() && (DateTime.Now - start).TotalSeconds < 90.0) return false;
            }
            catch { }
            return true;
        });
        Chime.StartLoopBeep(() =>
        {
            lock (_loopLk)
            {
                return _loopWanted && !Quiet.Active;
            }
        });
    }

    private readonly AppSettings S;
    private readonly List<CalEvent> _items;
    private readonly Panel _list = new Panel();
    private readonly Label _status = new Label();
    private readonly Label _music = new Label();
    private readonly Label _closeX = new Label();
    private readonly Button _allSnooze = new Button();
    private readonly Button _allDone = new Button();
    private Label _head;

    /// <summary>稍后提醒间隔（分钟）</summary>
    public const int SnoozeMinutes = 10;

    public static bool IsSnoozed(string id) =>
        SnoozeUntil.TryGetValue(id, out DateTime t) && t > DateTime.Now;

    public static void MarkSnooze(string id)
    {
        SnoozeUntil[id] = DateTime.Now.AddMinutes(SnoozeMinutes);
        SnoozeQueue.RemoveAll(x => x.Value == id);
        SnoozeQueue.Add(new KeyValuePair<DateTime, string>(DateTime.Now.AddMinutes(SnoozeMinutes), id));
    }

    /// <summary>取出到期的稍后提醒（由主循环每秒调用），并返回对应日程。</summary>
    public static List<CalEvent> TakeDueSnoozes()
    {
        List<CalEvent> result = new List<CalEvent>();
        if (SnoozeQueue.Count == 0) return result;
        DateTime now = DateTime.Now;
        for (int i = SnoozeQueue.Count - 1; i >= 0; i--)
        {
            if (SnoozeQueue[i].Key <= now)
            {
                string id = SnoozeQueue[i].Value;
                SnoozeQueue.RemoveAt(i);
                SnoozeUntil.Remove(id);
                if (DoneToday.Contains(id)) continue;
                CalEvent ev = EventStore.All.FirstOrDefault(x => x.Id == id);
                // 稍后重弹时跳过已完成的
                if (ev != null && ev.State != "done") result.Add(ev);
            }
        }
        return result;
    }

    public static bool IsDone(string id) => DoneToday.Contains(id);

    public static void MarkDone(string id)
    {
        DoneToday.Add(id);
        SnoozeUntil.Remove(id);
        SnoozeQueue.RemoveAll(x => x.Value == id);
        CalEvent ev = EventStore.All.FirstOrDefault(x => x.Id == id);
        if (ev != null)
        {
            ev.State = "done";
            EventStore.Save();
        }
        ScheduleLog.Add(ev, "完成");
    }

    public static void ShowFor(AppSettings s, List<CalEvent> events)
    {
        if (events == null || events.Count == 0) return;
        if (_open != null && !_open.IsDisposed)
        {
            // 已开着：合并新日程（同 Id 去重），并重新贴到右下角
            bool added = false;
            foreach (CalEvent e in events)
            {
                if (!_open._items.Any(x => x.Id == e.Id)) { _open._items.Add(e); added = true; }
            }
            // 若合并进的是「新到点的日程」（用户并没有对这次提醒操作）→ 恢复循环提示音
            if (added)
            {
                lock (_loopLk) { _loopSuppressed = false; }
            }
            _open._openSlot();
            _open.Rebuild();
            _open.TopMost = true;
            _open.Activate();
            return;
        }
        // 新的一次弹窗：允许再次循环提示音（清掉上一次弹窗里用户操作造成的抑制）
        lock (_loopLk) { _loopSuppressed = false; _loopWanted = false; }
        _open = new ScheduleReminderForm(s, events);
        _openAt = DateTime.Now;
        _open.Show();
        _open._openSlot();
        _open.Activate();
        _open.BringToFront();
    }

    /// <summary>把窗口贴到主屏幕工作区右下角（避开任务栏，不跟随鼠标所在屏）。</summary>
    private void _openSlot()
    {
        try
        {
            Screen scr = Screen.PrimaryScreen ?? Screen.AllScreens[0];
            Rectangle wa = scr.WorkingArea;
            int x = wa.Right - Width - 12;
            int y = wa.Bottom - Height - 12;
            if (x < wa.Left) x = wa.Left + 12;
            if (y < wa.Top) y = wa.Top + 12;
            Location = new Point(x, y);
        }
        catch { }
    }

    private ScheduleReminderForm(AppSettings s, List<CalEvent> events)
    {
        S = s;
        _items = events.ToList();
        Text = "日程提醒";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font(UiFont.Name, 9.5f);
        ClientSize = new Size(470, 380);
        UiTheme.Apply(this);
        UiPalette p = UiTheme.P;

        Label head = new Label
        {
            Text = "日程提醒",
            Font = new Font(UiFont.Name, 11f, FontStyle.Bold),
            ForeColor = p.Accent,
            AutoSize = true,
            Location = new Point(14, 10)
        };
        _head = head;
        _music.Text = "♫"; _music.ForeColor = p.Label2; _music.AutoSize = true; _music.Location = new Point(360, 10); _music.Cursor = Cursors.Hand;
        _closeX.Text = "✕"; _closeX.ForeColor = p.Label2; _closeX.AutoSize = true; _closeX.Location = new Point(430, 10); _closeX.Cursor = Cursors.Hand;
        _closeX.Click += (object? _, EventArgs _) => { StopLoopBeep(); Close(); };
        // ♫ 按钮：用户主动试听一声提示音（先停循环，避免循环提示音与这声重叠）
        _music.Click += (object? _, EventArgs _) =>
        {
            try { Chime.StopLoopBeep(); SoundQueue.Beep(System.Media.SystemSounds.Asterisk); } catch { }
        };

        _list.Location = new Point(10, 40);
        _list.Size = new Size(450, 250);
        _list.AutoScroll = true;
        _list.BackColor = p.Bg;

        _allSnooze.Text = "全部稍后 10 分钟";
        _allSnooze.AutoSize = true;
        _allSnooze.Location = new Point(190, 312);
        UiPaint.StyleButton(_allSnooze, UiButtonStyle.Ghost);
        _allDone.Text = "全部完成";
        _allDone.AutoSize = true;
        _allDone.Location = new Point(340, 312);
        UiPaint.StyleButton(_allDone, UiButtonStyle.Tinted);
        _allSnooze.Click += (object? _, EventArgs _) =>
        {
            StopLoopBeep();
            foreach (CalEvent e in _items.ToList()) MarkSnooze(e.Id);
            _status.Text = $"{SnoozeMinutes} 分钟后再提醒";
            Close();
        };
        _allDone.Click += (object? _, EventArgs _) =>
        {
            StopLoopBeep();
            foreach (CalEvent e in _items.ToList()) MarkDone(e.Id);
            _status.Text = "已完成";
            Close();
        };

        _status.Text = $"{SnoozeMinutes} 分钟后再提醒：「完成」将归档到日程日志。";
        _status.ForeColor = p.Label2;
        _status.AutoSize = false;
        _status.Size = new Size(450, 18);
        _status.Location = new Point(14, 352);

        Controls.AddRange(new Control[] { head, _music, _closeX, _list, _allSnooze, _allDone, _status });
        FormClosed += (object? _, FormClosedEventArgs _) => { StopLoopBeep(); _open = null; };
        Resize += (object? _, EventArgs _) => PlaceFixed();
        Shown += (object? _, EventArgs _) => { _openSlot(); PlaceFixed(); RebuildCards(); Activate(); BringToFront(); };
        PlaceFixed();
        RebuildCards();
    }

    /// <summary>按当前客户区重排固定控件，保证按钮/状态栏始终完整可点，不越界被裁切。</summary>
    private void PlaceFixed()
    {
        int w = ClientSize.Width;
        int h = ClientSize.Height;
        _closeX.Location = new Point(Math.Max(10, w - _closeX.Width - 12), 10);
        _music.Location = new Point(Math.Max(10, w - _closeX.Width - _music.Width - 26), 10);
        _list.Location = new Point(10, 40);
        _list.Size = new Size(Math.Max(200, w - 20), Math.Max(120, h - 40 - 96));
        int by = Math.Max(40, h - 68);
        _allDone.Location = new Point(Math.Max(10, w - _allDone.Width - 12), by);
        _allSnooze.Location = new Point(Math.Max(10, _allDone.Left - _allSnooze.Width - 12), by);
        _status.Size = new Size(Math.Max(200, w - 28), 18);
        _status.Location = new Point(14, Math.Max(40, h - 28));
    }

    public void ApplyUiTheme()
    {
        UiPalette p = UiTheme.P;
        UiTheme.Apply(this);
        if (_head != null) _head.ForeColor = p.Accent;
        _music.ForeColor = p.Label2;
        _closeX.ForeColor = p.Label2;
        _list.BackColor = p.Bg;
        _status.ForeColor = p.Label2;
        UiPaint.StyleButton(_allSnooze, UiButtonStyle.Ghost);
        UiPaint.StyleButton(_allDone, UiButtonStyle.Tinted);
        UiPaint.RefreshStyledButtons(this);
        Rebuild();
    }

    private void RebuildCards() => Rebuild();

    private void Rebuild()
    {
        _list.SuspendLayout();
        _list.Controls.Clear();
        UiPalette p = UiTheme.P;
        int y = 0;
        int cardW = Math.Max(300, _list.ClientSize.Width - 10);
        foreach (CalEvent ev in _items)
        {
            Panel card = new Panel { Height = 96, Width = cardW, Location = new Point(0, y), BackColor = p.Elev };
            card.Paint += (object? _, PaintEventArgs e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                UiPaint.StrokeRound(e.Graphics, new RectangleF(0.5f, 0.5f, card.Width - 1, card.Height - 1), UiPaint.RadiusCard, UiTheme.P.Line, 1f);
            };
            Panel strip = new Panel { Width = 3, Dock = DockStyle.Left, BackColor = SchedulePanel.ColorOf(ev.Color) };

            Label time = new Label
            {
                Text = $"{ev.Date:yyyy年M月d日} {Lunar.WeekNames[(int)ev.Date.DayOfWeek]}" + (string.IsNullOrEmpty(ev.Time) ? " 全天" : " " + ev.Time),
                ForeColor = p.Accent,
                BackColor = p.AccentSoft,
                AutoSize = true,
                Location = new Point(12, 8),
                Padding = new Padding(6, 2, 6, 2)
            };
            Label title = new Label
            {
                Text = ev.Title,
                Font = new Font(UiFont.Name, 10f, FontStyle.Bold),
                ForeColor = SchedulePanel.ColorOf(ev.Color),
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(Math.Max(120, cardW - 24), 22),
                Location = new Point(12, 32)
            };
            // 三个按钮放在流式面板里右对齐，随文字/DPI 自动排布，不再互相挤压或越界
            FlowLayoutPanel btns = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(Math.Max(0, cardW - 320), 56),
                Size = new Size(Math.Min(310, cardW - 20), 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            Button done = new Button
            {
                Text = "确认完成",
                AutoSize = true,
                MinimumSize = new Size(88, 30),
                Margin = new Padding(4, 0, 4, 0)
            };
            UiPaint.StyleButton(done, UiButtonStyle.Primary);
            Button snooze = new Button
            {
                Text = $"稍后{SnoozeMinutes}分钟",
                AutoSize = true,
                MinimumSize = new Size(90, 30),
                Margin = new Padding(4, 0, 4, 0)
            };
            UiPaint.StyleButton(snooze, UiButtonStyle.Default);
            bool sent = IsSentToTodo(ev);
            Button send = new Button
            {
                Text = sent ? "已发送到待办事项" : "发送到待办事项",
                AutoSize = true,
                MinimumSize = new Size(88, 30),
                Margin = new Padding(4, 0, 4, 0),
                Enabled = !sent
            };
            UiPaint.StyleButton(send, UiButtonStyle.Tinted);
            btns.Controls.Add(done);
            btns.Controls.Add(snooze);
            btns.Controls.Add(send);

            CalEvent evRef = ev;
            send.Click += (object? _, EventArgs _) =>
            {
                // 已发送过（可能由上次弹窗发送）：不重复写入清单，仅打开并置顶清单窗口
                TodoItem t = ScheduleBridge.SendToTodo(S, evRef);
                if (t != null)
                {
                    _status.Text = "已发送到待办事项：" + evRef.Title;
                    send.Text = "已发送到待办事项";
                }
                send.Enabled = false;
                // 发送的同时弹出待办事项窗口并置顶
                StopLoopBeep();
                DeskTodoForm.ShowOnce(S, bringToFront: true);
            };
            snooze.Click += (object? _, EventArgs _) =>
            {
                StopLoopBeep();
                MarkSnooze(evRef.Id);
                _items.Remove(evRef);
                // 延迟重建：避免在按钮自身的点击事件里销毁自身控件
                BeginInvoke(new Action(Rebuild));
            };
            done.Click += (object? _, EventArgs _) =>
            {
                StopLoopBeep();
                MarkDone(evRef.Id);
                _items.Remove(evRef);
                BeginInvoke(new Action(Rebuild));
            };

            card.Controls.AddRange(new Control[] { title, time, btns, strip });
            _list.Controls.Add(card);
            y += 102;
        }
        _list.ResumeLayout();
        if (_items.Count == 0)
        {
            _status.Text = "所有提醒已处理";
            StopLoopBeep();
            Close();
            return;
        }
        // 语音提醒：播完且用户未操作 → 循环提示音
        ArmLoopBeep();
    }

    /// <summary>语音播完后开始循环提示音（若用户已操作/窗口已关则不再启动）。</summary>
    private void ArmLoopBeep()
    {
        try
        {
            StartLoopBeep(VoiceStillPlaying);
        }
        catch { }
    }
}

/// <summary>日程日志：完成后归档（追加到 %APPDATA%\RWXCalendarWin10\schedule-log.json）。</summary>
public static class ScheduleLog
{
    public sealed class Entry
    {
        public string Time { get; set; } = "";
        public string Title { get; set; } = "";
        public string Action { get; set; } = "";
        public string Detail { get; set; } = "";
    }

    public static List<Entry> All = Load();

    private static string FileName => Paths.File("schedule-log.json");

    private static List<Entry> Load()
    {
        try
        {
            if (System.IO.File.Exists(FileName))
                return System.Text.Json.JsonSerializer.Deserialize<List<Entry>>(System.IO.File.ReadAllText(FileName)) ?? new List<Entry>();
        }
        catch { }
        return new List<Entry>();
    }

    public static void Add(CalEvent? ev, string action)
    {
        if (ev == null) return;
        All.Add(new Entry
        {
            Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Title = ev.Title,
            Action = action,
            Detail = (ev.Date.ToString("yyyy-MM-dd") + " " + ev.Time).Trim()
        });
        if (All.Count > 500) All.RemoveRange(0, All.Count - 500);
        try { System.IO.File.WriteAllText(FileName, System.Text.Json.JsonSerializer.Serialize(All)); } catch { }
    }
}
