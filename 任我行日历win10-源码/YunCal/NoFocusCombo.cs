using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

public sealed class NoFocusCombo : ComboBox
{
	private const int WM_CHANGEUISTATE = 295;

	private const int WM_UPDATEUISTATE = 296;

	private static readonly nint HideFocus = 65537;

	protected override bool ShowFocusCues => false;

	[DllImport("user32.dll")]
	private static extern nint SendMessage(nint h, int msg, nint wp, nint lp);

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		try
		{
			SendMessage(Handle, 295, HideFocus, IntPtr.Zero);
		}
		catch
		{
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 296 || m.Msg == 295)
		{
			m.WParam = HideFocus;
		}
		base.WndProc(ref m);
	}
}
