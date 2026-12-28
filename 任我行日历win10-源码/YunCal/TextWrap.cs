using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace YunCal;

/// <summary>
/// 按像素宽度手动断行。GDI+ 的 WordBreak 对连续无空格的长数字/字母串不会折断，
/// 这里逐字符测量并插入显式换行，保证倒计时名称、状态行等在固定宽度内自动换行。
/// </summary>
public static class TextWrap
{
	public static string Break(string text, Font font, int maxWidth)
	{
		if (string.IsNullOrEmpty(text) || font == null) return "";
		if (maxWidth < 20) maxWidth = 20;
		if (text.Length > 4000) text = text.Substring(0, 4000) + "…";
		StringBuilder sb = new StringBuilder(text.Length + 16);
		string[] paragraphs = text.Replace("\r\n", "\n").Split('\n');
		for (int p = 0; p < paragraphs.Length; p++)
		{
			if (p > 0) sb.Append('\n');
			string line = paragraphs[p];
			int start = 0;
			while (start < line.Length)
			{
				// 找到该行在 maxWidth 内可容纳的最右字符
				int end = start + 1;
				while (end <= line.Length && Measure(line.Substring(start, end - start), font) <= maxWidth) end++;
				end--;
				if (end <= start) end = start + 1; // 单字符已超宽时仍放一个，避免死循环
				// 行尾附近优先在空格断开，避免把普通英文单词切两半
				if (end < line.Length)
				{
					int space = line.LastIndexOf(' ', end - 1);
					if (space > start && space >= end - 8) end = space;
				}
				if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append('\n');
				sb.Append(line, start, end - start);
				start = end;
				if (start < line.Length && line[start] == ' ') start++;
			}
		}
		return sb.ToString();
	}

	public static int LineCount(string wrapped)
	{
		if (string.IsNullOrEmpty(wrapped)) return 1;
		int n = 1;
		for (int i = 0; i < wrapped.Length; i++) if (wrapped[i] == '\n') n++;
		return n;
	}

	public static int LineHeight(Font font)
	{
		return Math.Max(16, TextRenderer.MeasureText("Ag", font).Height);
	}

	private static int Measure(string s, Font font)
	{
		return TextRenderer.MeasureText(s, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
	}
}
