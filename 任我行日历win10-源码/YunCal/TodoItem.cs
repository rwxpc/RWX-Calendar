using System;
using System.Globalization;
using System.Text.Json.Serialization;

namespace YunCal;

public class TodoItem
{
	public static readonly string[] PriNames = new string[4] { "无", "低", "中", "高" };

	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string ParentId { get; set; } = "";

	public string Title { get; set; } = "";

	public string Note { get; set; } = "";

	public bool Done { get; set; }

	public string Due { get; set; } = "";

	public int Priority { get; set; }

	public bool Important { get; set; }

	public int Pomos { get; set; }

	public long Created { get; set; } = DateTimeOffset.Now.ToUnixTimeMilliseconds();

	public long Updated { get; set; } = DateTimeOffset.Now.ToUnixTimeMilliseconds();

	public long DoneAt { get; set; }

	public string Reminded { get; set; } = "";

	// —— 融合字段 ——
	/// <summary>对应日程（CalEvent.Id），为空表示独立事项。</summary>
	public string EventId { get; set; } = "";

	/// <summary>来源：event=由日程发送；todo=手动；legacy=旧数据导入。</summary>
	public string Source { get; set; } = "";

	[JsonIgnore]
	public DateTime? DueDate
	{
		get
		{
			if (!DateTime.TryParseExact(Due ?? "", "yyyy-MM-dd", null, DateTimeStyles.None, out var result))
			{
				return null;
			}
			return result;
		}
	}

	[JsonIgnore]
	public bool IsImportant
	{
		get
		{
			if (!Important)
			{
				return Priority >= 3;
			}
			return true;
		}
	}

	[JsonIgnore]
	public bool IsUrgent
	{
		get
		{
			DateTime? dueDate = DueDate;
			if (dueDate.HasValue)
			{
				DateTime valueOrDefault = dueDate.GetValueOrDefault();
				return valueOrDefault <= DateTime.Today.AddDays(1.0);
			}
			return false;
		}
	}

	public void Touch()
	{
		Updated = DateTimeOffset.Now.ToUnixTimeMilliseconds();
	}
}
