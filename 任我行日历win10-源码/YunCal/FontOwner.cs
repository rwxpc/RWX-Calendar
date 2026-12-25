using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

public static class FontOwner
{
	public static void Track(Form f)
	{
		List<Font> own = new List<Font>();
		foreach (Control control in f.Controls)
		{
			if (control.Font != null && control.Font != f.Font && !own.Contains(control.Font))
			{
				own.Add(control.Font);
			}
		}
		f.Disposed += (object? _, EventArgs _) =>
		{
			foreach (Font item in own)
			{
				try
				{
					item.Dispose();
				}
				catch
				{
				}
			}
		};
	}
}
