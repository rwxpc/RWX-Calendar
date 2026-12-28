using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

public class TextBox : System.Windows.Forms.TextBox
{
	private string _ph = "";

	public string PlaceholderText
	{
		get
		{
			return _ph;
		}
		set
		{
			_ph = value ?? "";
			if (IsHandleCreated)
			{
				Apply();
			}
		}
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr wp, string lp);

	private void Apply()
	{
		try
		{
			SendMessage(Handle, 5377, (IntPtr)1, _ph);
		}
		catch
		{
		}
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		if (_ph.Length > 0)
		{
			Apply();
		}
	}
}
