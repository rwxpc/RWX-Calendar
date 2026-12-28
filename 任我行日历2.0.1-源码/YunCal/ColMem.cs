using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

public static class ColMem
{
	public static void Attach(ListView lv, string key, AppSettings s)
	{
		if (lv == null || s == null)
		{
			return;
		}
		int[] defaults = null;
		bool dragging = false;
		bool applying = false;
		lv.ColumnWidthChanging += (object? _, ColumnWidthChangingEventArgs _) =>
		{
			if (!applying)
			{
				dragging = true;
			}
		};
		Timer timer = new Timer
		{
			Interval = 400
		};
		timer.Tick += (object? _, EventArgs _) =>
		{
			if (Control.MouseButtons == MouseButtons.None)
			{
				timer.Stop();
				if (dragging)
				{
					dragging = false;
					Save();
				}
			}
		};
		lv.ColumnWidthChanged += (object? _, ColumnWidthChangedEventArgs _) =>
		{
			if (!applying & dragging)
			{
				timer.Stop();
				timer.Start();
			}
		};
		lv.Disposed += (object? _, EventArgs _) =>
		{
			if (dragging)
			{
				dragging = false;
				Save();
			}
			timer.Dispose();
		};
		lv.HandleCreated += (object? _, EventArgs _) =>
		{
			Apply();
			ContextMenuStrip contextMenuStrip = lv.ContextMenuStrip;
			if (contextMenuStrip == null)
			{
				contextMenuStrip = new ContextMenuStrip();
				lv.ContextMenuStrip = contextMenuStrip;
			}
			else if (contextMenuStrip.Items.Count > 0)
			{
				contextMenuStrip.Items.Add(new ToolStripSeparator());
			}
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("恢复默认列宽");
			toolStripMenuItem.Click += (object? obj2, EventArgs e) =>
			{
				s.ColWidths?.Remove(key);
				try
				{
					s.Save();
				}
				catch
				{
				}
				if (defaults != null)
				{
					applying = true;
					try
					{
						for (int i = 0; i < Math.Min(defaults.Length, lv.Columns.Count); i++)
						{
							lv.Columns[i].Width = defaults[i];
						}
					}
					finally
					{
						applying = false;
					}
					if (lv.Columns.Count > 0)
					{
						ListView.ColumnHeaderCollection columns = lv.Columns;
						columns[columns.Count - 1].Width = -2;
					}
				}
			};
			contextMenuStrip.Items.Add(toolStripMenuItem);
		};
		void Apply()
		{
			if (defaults == null)
			{
				defaults = (from ColumnHeader c in lv.Columns
					select c.Width).ToArray();
			}
			if (s.ColWidths == null || !s.ColWidths.TryGetValue(key, out int[] value) || value == null)
			{
				return;
			}
			applying = true;
			try
			{
				lv.BeginUpdate();
				for (int num = 0; num < Math.Min(value.Length, lv.Columns.Count); num++)
				{
					if (value[num] > 8)
					{
						lv.Columns[num].Width = (int)Math.Round((float)value[num] * Dpi() / 96f);
					}
				}
			}
			finally
			{
				lv.EndUpdate();
				applying = false;
			}
		}
		float Dpi()
		{
			return Math.Max(96, lv.DeviceDpi);
		}
		void Save()
		{
			AppSettings appSettings = s;
			if (appSettings.ColWidths == null)
			{
				Dictionary<string, int[]> dictionary = (appSettings.ColWidths = new Dictionary<string, int[]>());
			}
			s.ColWidths[key] = (from ColumnHeader c in lv.Columns
				select (int)Math.Round((float)c.Width * 96f / Dpi())).ToArray();
			try
			{
				s.Save();
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		}
	}
}
