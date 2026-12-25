using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace YunCal;

public static class Xlsx
{
	private static string X(string s)
	{
		return SecurityElement.Escape(s ?? "");
	}

	private static string Col(int i)
	{
		string text = "";
		for (i++; i > 0; i = (i - 1) / 26)
		{
			int num = (i - 1) % 26;
			text = (char)(65 + num) + text;
		}
		return text;
	}

	public static void Write(string path, string sheet, List<string[]> rows)
	{
		using FileStream stream = new FileStream(path, FileMode.Create);
		ZipArchive z = new ZipArchive(stream, ZipArchiveMode.Create);
		try
		{
			Put("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
			Put("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
			Put("xl/workbook.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"" + X(sheet) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
			Put("xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
			StringBuilder stringBuilder = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><cols><col min=\"1\" max=\"1\" width=\"12\" customWidth=\"1\"/><col min=\"6\" max=\"6\" width=\"40\" customWidth=\"1\"/></cols><sheetData>");
			for (int i = 0; i < rows.Count; i++)
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder2);
				handler.AppendLiteral("<row r=\"");
				handler.AppendFormatted(i + 1);
				handler.AppendLiteral("\">");
				stringBuilder3.Append(ref handler);
				for (int j = 0; j < rows[i].Length; j++)
				{
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder4 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(42, 3, stringBuilder2);
					handler.AppendLiteral("<c r=\"");
					handler.AppendFormatted(Col(j));
					handler.AppendFormatted(i + 1);
					handler.AppendLiteral("\" t=\"inlineStr\"><is><t>");
					handler.AppendFormatted(X(rows[i][j]));
					handler.AppendLiteral("</t></is></c>");
					stringBuilder4.Append(ref handler);
				}
				stringBuilder.Append("</row>");
			}
			Put("xl/worksheets/sheet1.xml", stringBuilder.Append("</sheetData></worksheet>").ToString());
		}
		finally
		{
			if (z != null)
			{
				((IDisposable)z).Dispose();
			}
		}
		void Put(string n, string c)
		{
			using StreamWriter streamWriter = new StreamWriter(z.CreateEntry(n).Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			streamWriter.Write(c);
		}
	}
}
