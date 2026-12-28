using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace YunCal;

public static class NoteStore
{
	public static List<NoteItem> All = Load();

	private static string FileName => Paths.File("notes.json");

	private static List<NoteItem> Load()
	{
		try
		{
			if (File.Exists(FileName))
			{
				return JsonSerializer.Deserialize<List<NoteItem>>(File.ReadAllText(FileName)) ?? new List<NoteItem>();
			}
		}
		catch (Exception ex)
		{
			Paths.Log("读取笔记失败：" + ex.Message);
			try
			{
				File.Copy(FileName, FileName + ".bad", overwrite: true);
			}
			catch
			{
			}
			string text = Backup.Recover("notes.json", (string x) => JsonSerializer.Deserialize<List<NoteItem>>(x) != null);
			if (text != null)
			{
				try
				{
					return JsonSerializer.Deserialize<List<NoteItem>>(text) ?? new List<NoteItem>();
				}
				catch
				{
				}
			}
		}
		return new List<NoteItem>();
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
			Paths.Log("保存笔记失败：" + ex.Message);
			try
			{
				File.WriteAllText(FileName, JsonSerializer.Serialize(All, Paths.Json));
			}
			catch
			{
			}
		}
	}

	public static IEnumerable<NoteItem> Sorted(string q)
	{
		IEnumerable<NoteItem> source = All;
		if (!string.IsNullOrWhiteSpace(q))
		{
			source = source.Where((NoteItem n) => n.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || n.Text.Contains(q, StringComparison.OrdinalIgnoreCase));
		}
		return from n in source
			orderby n.Pinned descending, n.Updated descending
			select n;
	}
}
