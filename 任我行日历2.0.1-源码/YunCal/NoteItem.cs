using System;
using System.Linq;

namespace YunCal;

public class NoteItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Title { get; set; } = "";

	public string Text { get; set; } = "";

	public bool Pinned { get; set; }

	public DateTime Created { get; set; } = DateTime.Now;

	public DateTime Updated { get; set; } = DateTime.Now;

	public string Display
	{
		get
		{
			string text = Title.Trim();
			if (text.Length == 0)
			{
				text = (from x in (Text ?? "").Split('\n')
					select x.Trim()).FirstOrDefault((string x) => x.Length > 0) ?? "";
			}
			if (text.Length == 0)
			{
				text = "（空白笔记）";
			}
			if (text.Length <= 40)
			{
				return text;
			}
			return text.Substring(0, 40) + "…";
		}
	}
}
