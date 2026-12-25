using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YunCal;

public sealed class HotkeyManager : NativeWindow, IDisposable
{
	private const int WM_HOTKEY = 786;

	private const uint MOD_ALT = 1u;

	private const uint MOD_CONTROL = 2u;

	private const uint MOD_SHIFT = 4u;

	private const uint MOD_WIN = 8u;

	private const uint MOD_NOREPEAT = 16384u;

	public static readonly (string key, string name)[] Actions = new (string, string)[17]
	{
		("panel", "打开/关闭日历面板"),
		("speakTime", "语音报时（现在几点）"),
		("speakWx", "播报天气"),
		("stop", "停止播报"),
		("refresh", "刷新天气"),
		("history", "历史上的今天"),
		("world", "世界时间"),
		("fest", "节日查询"),
		("customFest", "自定义节日"),
		("notes", "记事本"),
		("countdown", "倒计时 / 计时器"),
		("alarm", "闹钟"),
		("todo", "待办"),
		("quickAdd", "快速添加日程"),
		("views", "日程视图"),
		("plus", "百宝箱"),
		("settings", "打开设置")
	};

	private readonly Dictionary<int, string> _ids = new Dictionary<int, string>();

	public readonly Dictionary<string, string> Failed = new Dictionary<string, string>();

	public static Func<string, bool> IsEnabled;

	public event Action<string> Pressed;

	[DllImport("user32.dll")]
	private static extern bool RegisterHotKey(nint h, int id, uint mod, uint vk);

	[DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(nint h, int id);

	public HotkeyManager()
	{
		CreateHandle(new CreateParams
		{
			Parent = new IntPtr(-3)
		});
	}

	public void Apply(Dictionary<string, string> map)
	{
		Clear();
		Failed.Clear();
		int num = 1;
		foreach (var (text3, text4) in map)
		{
			if (string.IsNullOrWhiteSpace(text4) || (IsEnabled != null && !IsEnabled(text3)))
			{
				continue;
			}
			if (!TryParse(text4, out var mod, out var vk))
			{
				Failed[text3] = text4;
				continue;
			}
			if (RegisterHotKey(Handle, num, mod | 0x4000, vk))
			{
				_ids[num] = text3;
			}
			else
			{
				Failed[text3] = text4;
			}
			num++;
		}
	}

	private void Clear()
	{
		foreach (int key in _ids.Keys)
		{
			UnregisterHotKey(Handle, key);
		}
		_ids.Clear();
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 786 && _ids.TryGetValue(((IntPtr)m.WParam).ToInt32(), out string value))
		{
			try
			{
				Pressed?.Invoke(value);
				return;
			}
			catch (Exception e)
			{
				Program.Log(e);
				return;
			}
		}
		base.WndProc(ref m);
	}

	public void Dispose()
	{
		Clear();
		DestroyHandle();
	}

	public static string Format(Keys mods, Keys key)
	{
		List<string> list = new List<string>();
		if (mods.HasFlag(Keys.Control))
		{
			list.Add("Ctrl");
		}
		if (mods.HasFlag(Keys.Alt))
		{
			list.Add("Alt");
		}
		if (mods.HasFlag(Keys.Shift))
		{
			list.Add("Shift");
		}
		if ((mods & Keys.LWin) == Keys.LWin)
		{
			list.Add("Win");
		}
		list.Add(KeyName(key));
		return string.Join("+", list);
	}

	private static string KeyName(Keys k)
	{
		switch (k)
		{
		case Keys.D0:
		case Keys.D1:
		case Keys.D2:
		case Keys.D3:
		case Keys.D4:
		case Keys.D5:
		case Keys.D6:
		case Keys.D7:
		case Keys.D8:
		case Keys.D9:
			return ((char)(48 + (k - 48))).ToString();
		case Keys.NumPad0:
		case Keys.NumPad1:
		case Keys.NumPad2:
		case Keys.NumPad3:
		case Keys.NumPad4:
		case Keys.NumPad5:
		case Keys.NumPad6:
		case Keys.NumPad7:
		case Keys.NumPad8:
		case Keys.NumPad9:
			return "Num" + (int)(k - 96);
		case Keys.Oemcomma:
			return ",";
		case Keys.OemPeriod:
			return ".";
		case Keys.OemMinus:
			return "-";
		case Keys.Oemplus:
			return "=";
		case Keys.OemQuestion:
			return "/";
		case Keys.OemSemicolon:
			return ";";
		case Keys.OemQuotes:
			return "'";
		case Keys.OemOpenBrackets:
			return "[";
		case Keys.OemCloseBrackets:
			return "]";
		case Keys.OemPipe:
			return "\\";
		case Keys.Oemtilde:
			return "`";
		case Keys.Prior:
			return "PageUp";
		case Keys.Next:
			return "PageDown";
		default:
			return k.ToString();
		}
	}

	public static bool TryParse(string s, out uint mod, out uint vk)
	{
		mod = 0u;
		vk = 0u;
		if (string.IsNullOrWhiteSpace(s))
		{
			return false;
		}
		string[] array = (from x in s.Split('+')
			select x.Trim()).ToArray();
		for (int num = 0; num < array.Length - 1; num++)
		{
			switch (array[num].ToLowerInvariant())
			{
			case "ctrl":
			case "control":
				mod |= 2u;
				break;
			case "alt":
				mod |= 1u;
				break;
			case "shift":
				mod |= 4u;
				break;
			case "win":
				mod |= 8u;
				break;
			default:
				return false;
			}
		}
		string text = array[^1];
		if (text.Length == 0)
		{
			return false;
		}
		Keys value;
		if (text.Length == 1 && char.IsLetter(text[0]))
		{
			vk = char.ToUpperInvariant(text[0]);
		}
		else if (text.Length == 1 && char.IsDigit(text[0]))
		{
			vk = text[0];
		}
		else if (text.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && text.Length == 4 && char.IsDigit(text[3]))
		{
			vk = (uint)(96 + (text[3] - 48));
		}
		else if (new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
		{
			[","] = Keys.Oemcomma,
			["."] = Keys.OemPeriod,
			["-"] = Keys.OemMinus,
			["="] = Keys.Oemplus,
			["/"] = Keys.OemQuestion,
			[";"] = Keys.OemSemicolon,
			["'"] = Keys.OemQuotes,
			["["] = Keys.OemOpenBrackets,
			["]"] = Keys.OemCloseBrackets,
			["\\"] = Keys.OemPipe,
			["`"] = Keys.Oemtilde,
			["PageUp"] = Keys.Prior,
			["PageDown"] = Keys.Next
		}.TryGetValue(text, out value))
		{
			vk = (uint)value;
		}
		else
		{
			if (!Enum.TryParse<Keys>(text, ignoreCase: true, out var result))
			{
				return false;
			}
			vk = (uint)result;
		}
		bool flag = vk >= 112 && vk <= 135;
		return (mod != 0) | flag;
	}
}
