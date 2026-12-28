using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace YunCal;

public static class TodoStore
{
	public static List<TodoItem> All;

	public static AppSettings S;

	private static string FileName => Paths.File("todos.json");

	public static event Action Changed;

	private static List<TodoItem> Load()
	{
		try
		{
			if (File.Exists(FileName))
			{
				return JsonSerializer.Deserialize<List<TodoItem>>(File.ReadAllText(FileName)) ?? new List<TodoItem>();
			}
		}
		catch (Exception ex)
		{
			Paths.Log("读取待办失败：" + ex.Message);
			string text = Backup.Recover("todos.json", (string x) => JsonSerializer.Deserialize<List<TodoItem>>(x) != null);
			if (text != null)
			{
				try
				{
					return JsonSerializer.Deserialize<List<TodoItem>>(text) ?? new List<TodoItem>();
				}
				catch
				{
				}
			}
		}
		return new List<TodoItem>();
	}

	static TodoStore()
	{
		All = Load();
		TimerService.Finished += () =>
		{
			string id = TimerService.TodoId;
			TimerService.TodoId = "";
			TodoItem todoItem = All.FirstOrDefault((TodoItem x) => x.Id == id);
			if (todoItem != null)
			{
				todoItem.Pomos++;
				todoItem.Touch();
				Save();
			}
		};
	}

	public static void Save()
	{
		try
		{
			string text = FileName + ".tmp";
			File.WriteAllText(text, JsonSerializer.Serialize(All, Paths.Json));
			if (File.Exists(FileName))
			{
				File.Replace(text, FileName, FileName + ".bak", ignoreMetadataErrors: true);
			}
			else
			{
				File.Move(text, FileName);
			}
		}
		catch (Exception ex)
		{
			Paths.Log("保存待办失败：" + ex.Message);
			try
			{
				File.WriteAllText(FileName, JsonSerializer.Serialize(All, Paths.Json));
			}
			catch
			{
			}
		}
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
	}

	public static IEnumerable<TodoItem> Children(string id)
	{
		return All.Where((TodoItem x) => x.ParentId == id);
	}

	public static void Remove(TodoItem t)
	{
		Tomb.Add(S, "todo", t.Id);
		foreach (TodoItem item in Children(t.Id))
		{
			Tomb.Add(S, "todo", item.Id);
		}
		foreach (TodoItem item2 in Children(t.Id).ToList())
		{
			All.Remove(item2);
		}
		All.Remove(t);
		Save();
	}

	public static int Rollover(AppSettings s)
	{
		if (s == null || !s.TodoOn || !s.TodoRollover)
		{
			return 0;
		}
		string due = DateTime.Today.ToString("yyyy-MM-dd");
		int num = 0;
		foreach (TodoItem item in All)
		{
			if (item.Done || !string.IsNullOrEmpty(item.ParentId))
			{
				continue;
			}
			DateTime? dueDate = item.DueDate;
			if (dueDate.HasValue)
			{
				DateTime valueOrDefault = dueDate.GetValueOrDefault();
				if (valueOrDefault < DateTime.Today)
				{
					item.Due = due;
					item.Touch();
					num++;
				}
			}
		}
		if (num > 0)
		{
			Save();
		}
		return num;
	}

	public static List<TodoItem> DueToday(AppSettings s)
	{
		if (s == null || !s.TodoOn || !s.TodoRemind)
		{
			return new List<TodoItem>();
		}
		string today = DateTime.Today.ToString("yyyy-MM-dd");
		List<TodoItem> list = All.Where((TodoItem t) => !t.Done && t.Due == today && t.Reminded != today).ToList();
		foreach (TodoItem item in list)
		{
			item.Reminded = today;
		}
		if (list.Count > 0)
		{
			Save();
		}
		return list;
	}

	/// <summary>
	/// 2026-12-25 新排序规则：
	/// 1) 未完成在前、已完成在后；
	/// 2) 先按等级（Priority 高→中→低→无，降序）；
	/// 3) 同等级内按最新加入排最上（Created 降序，旧数据缺 Created 时用 Updated 兜底）；
	/// 4) 再按截止日期近的在前。
	/// 「无等级」的条目因此会排在所有有等级条目之后，且最新的无等级条目最靠上。
	/// </summary>
	public static IEnumerable<TodoItem> Sorted(IEnumerable<TodoItem> l)
	{
		return from t in l
			orderby t.Done, t.Priority descending, (t.Created > 0 ? t.Created : t.Updated) descending, t.DueDate ?? DateTime.MaxValue
			select t;
	}
}
