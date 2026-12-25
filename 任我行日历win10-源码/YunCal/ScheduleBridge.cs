using System;
using System.Collections.Generic;
using System.Linq;

namespace YunCal;

/// <summary>日程 ↔ 桌面事项 双向关联：发送到清单（去重）、转成日程。</summary>
public static class ScheduleBridge
{
    /// <summary>把一条日程发送到桌面事项清单（TodoStore）。已发送过则返回已有项（不重复写入）。</summary>
    public static TodoItem SendToTodo(AppSettings S, CalEvent ev)
    {
        if (ev == null) return null;
        TodoItem exist = null;
        if (!string.IsNullOrEmpty(ev.TodoId)) exist = TodoStore.All.FirstOrDefault(t => t.Id == ev.TodoId);
        if (exist == null)
        {
            // 兜底：按 EventId / Note 反查，避免旧数据 TodoId 丢失时重复发送
            exist = TodoStore.All.FirstOrDefault(t => t.EventId == ev.Id || t.Note == ev.Id);
        }
        if (exist != null)
        {
            if (ev.TodoId != exist.Id)
            {
                ev.TodoId = exist.Id;
                ev.State = "todo";
                EventStore.Save();
            }
            return exist;
        }
        string text = $"{ev.Title}（{ev.Date:yyyy年M月d日} {Lunar.WeekNames[(int)ev.Date.DayOfWeek]}" + (string.IsNullOrEmpty(ev.Time) ? " 全天" : " " + ev.Time) + "）";
        TodoItem t = new TodoItem
        {
            Title = text,
            Note = ev.Id,
            EventId = ev.Id,
            Source = "event",
            Due = ev.Date.ToString("yyyy-MM-dd")
        };
        TodoStore.All.Add(t);
        TodoStore.Save();
        ev.TodoId = t.Id;
        ev.State = "todo";
        EventStore.Save();
        return t;
    }

    /// <summary>把一条桌面事项转成日程（取截止日，否则今天）。</summary>
    public static CalEvent CreateEventFromTodo(TodoItem t)
    {
        if (t == null) return null;
        CalEvent ev = new CalEvent
        {
            Title = t.Title,
            Date = t.DueDate ?? DateTime.Today,
            Time = "",
            Repeat = Repeat.None,
            State = "pending"
        };
        EventStore.All.Add(ev);
        EventStore.Save();
        return ev;
    }
}
