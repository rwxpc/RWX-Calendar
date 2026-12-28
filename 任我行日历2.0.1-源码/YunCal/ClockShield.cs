using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

internal sealed class ClockShield : NativeWindow
{
	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public int mouseData;

		public int dwFlags;

		public int time;

		public IntPtr extra;
	}

	private struct INPUT
	{
		public int type;

		public MOUSEINPUT mi;

		public int pad1;

		public int pad2;
	}

	public bool Shown;

	private IntPtr _owner;

	public bool PassLeft;

	public bool Suspended;

	public Action? Click;

	public Action? RightClick;

	public bool PassRight;

	private bool _rdown;

	private bool _down;

	[DllImport("user32.dll")]
	private static extern uint SendInput(uint n, INPUT[] inputs, int size);

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vk);

	[DllImport("user32.dll")]
	private static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);

	public void ShowAt(Rectangle r)
	{
		if (!r.IsEmpty && !Suspended)
		{
			IntPtr intPtr = Native.FindWindow("Shell_TrayWnd", null);
			if (Handle != IntPtr.Zero && intPtr != _owner)
			{
				DestroyHandle();
			}
			if (Handle == IntPtr.Zero)
			{
				_owner = intPtr;
				CreateHandle(new CreateParams
				{
					Caption = "YunCalShield",
					Parent = (Native.IsWin7OrOlder ? IntPtr.Zero : intPtr),
					Style = int.MinValue,
					ExStyle = 134742152
				});
				SetLayeredWindowAttributes(Handle, 0, 1, 2);
				Native.NoPeek(Handle);
			}
			Native.SetWindowPos(Handle, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, 80u);
			Shown = true;
		}
	}

	public void Hide()
	{
		if (Handle != IntPtr.Zero && Shown)
		{
			Native.ShowWindow(Handle, 0);
		}
		Shown = false;
	}

	protected override void WndProc(ref Message m)
	{
		switch (m.Msg)
		{
		case 33:
			m.Result = (IntPtr)3;
			break;
		case 20:
			m.Result = (IntPtr)1;
			break;
		case 32:
			Native.ArrowCursor();
			m.Result = (IntPtr)1;
			break;
		case 516:
			if (PassRight)
			{
				Forward(8);
			}
			else
			{
				_rdown = true;
			}
			break;
		case 517:
			if (_rdown)
			{
				_rdown = false;
				RightClick?.Invoke();
			}
			break;
		case 123:
			break;
		case 519:
			Forward(32);
			break;
		case 513:
			if (PassLeft || (GetAsyncKeyState(17) & 0x8000) != 0)
			{
				Forward(2);
			}
			else
			{
				_down = true;
			}
			break;
		case 514:
			if (_down)
			{
				_down = false;
				Click?.Invoke();
			}
			break;
		default:
			base.WndProc(ref m);
			break;
		}
	}

	private void Forward(int downFlag)
	{
		Suspended = true;
		Hide();
		INPUT[] inputs = new INPUT[1]
		{
			new INPUT
			{
				type = 0,
				mi = new MOUSEINPUT
				{
					dwFlags = downFlag
				}
			}
		};
		SendInput(1u, inputs, Marshal.SizeOf<INPUT>());
	}
}
