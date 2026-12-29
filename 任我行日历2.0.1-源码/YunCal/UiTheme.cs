using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YunCal;

/// <summary>
/// Apple HIG 语义色与度量令牌（Windows 桌面转译）。
/// 浅/深两套色板由 Windows 系统主题决定，运行时动态跟随。
/// </summary>
public sealed class UiPalette
{
	public bool Dark;
	public Color Bg;
	public Color Elev;
	public Color Cell;
	public Color Group;
	public Color Label;
	public Color Label2;
	public Color Label3;
	public Color Sep;
	public Color Line;
	public Color Fill;
	public Color Fill2;
	public Color Accent;
	public Color AccentFill;
	public Color AccentText;
	public Color AccentSoft;
	public Color Hover;
	public Color Selected;
	public Color Red;
	public Color Green;
	public Color Orange;
	public Color Purple;
	public Color HeadA;
	public Color HeadB;
	public Color HeadCard;
	public Color Glass;
	public Color GlassLine;
	public Color WinLine;
	public Color FocusRing;
	public Color PrimaryFill;
	public Color PrimaryText;
	public Color ShadowNear;
	public Color ShadowFar;

	public static Color Rgb(int r, int g, int b) => Color.FromArgb(r, g, b);

	public static Color A(int a, Color c) => Color.FromArgb(a, c);

	public static UiPalette Light() => new UiPalette
	{
		Dark = false,
		Bg = Rgb(245, 245, 247),
		Elev = Rgb(255, 255, 255),
		Cell = Rgb(255, 255, 255),
		Group = Rgb(242, 242, 247),
		Label = Rgb(29, 29, 31),
		Label2 = Rgb(81, 81, 84),
		Label3 = Rgb(110, 110, 115),
		Sep = A(46, Rgb(60, 60, 67)),
		Line = Rgb(218, 218, 224),
		Fill = A(31, Rgb(120, 120, 128)),
		Fill2 = A(51, Rgb(120, 120, 128)),
		Accent = Rgb(0, 98, 206),
		AccentFill = Rgb(0, 113, 236),
		AccentText = Rgb(255, 255, 255),
		AccentSoft = A(26, Rgb(0, 113, 236)),
		Hover = A(18, Rgb(0, 113, 236)),
		Selected = A(36, Rgb(0, 113, 236)),
		Red = Rgb(215, 0, 21),
		Green = Rgb(24, 122, 50),
		Orange = Rgb(178, 94, 0),
		Purple = Rgb(122, 61, 184),
		HeadA = Rgb(232, 242, 254),
		HeadB = Rgb(244, 248, 255),
		HeadCard = A(188, Rgb(255, 255, 255)),
		Glass = A(205, Rgb(255, 255, 255)),
		GlassLine = A(225, Rgb(255, 255, 255)),
		WinLine = A(36, Rgb(0, 0, 0)),
		FocusRing = Rgb(0, 113, 236),
		PrimaryFill = Rgb(0, 113, 236),
		PrimaryText = Rgb(255, 255, 255),
		ShadowNear = A(20, Rgb(0, 0, 0)),
		ShadowFar = A(56, Rgb(0, 0, 0))
	};

	public static UiPalette DarkTheme() => new UiPalette
	{
		Dark = true,
		Bg = Rgb(0, 0, 0),
		Elev = Rgb(28, 28, 30),
		Cell = Rgb(44, 44, 46),
		Group = Rgb(28, 28, 30),
		Label = Rgb(245, 245, 247),
		Label2 = Rgb(161, 161, 166),
		Label3 = Rgb(174, 174, 178),
		Sep = A(153, Rgb(84, 84, 88)),
		Line = Rgb(68, 68, 72),
		Fill = A(61, Rgb(120, 120, 128)),
		Fill2 = A(92, Rgb(120, 120, 128)),
		Accent = Rgb(63, 158, 255),
		AccentFill = Rgb(9, 116, 223),
		AccentText = Rgb(255, 255, 255),
		AccentSoft = A(46, Rgb(10, 132, 255)),
		Hover = A(36, Rgb(10, 132, 255)),
		Selected = A(64, Rgb(10, 132, 255)),
		Red = Rgb(255, 105, 97),
		Green = Rgb(48, 209, 88),
		Orange = Rgb(255, 159, 10),
		Purple = Rgb(191, 90, 242),
		HeadA = Rgb(27, 40, 56),
		HeadB = Rgb(20, 28, 38),
		HeadCard = A(18, Rgb(255, 255, 255)),
		Glass = A(209, Rgb(44, 44, 46)),
		GlassLine = A(31, Rgb(255, 255, 255)),
		WinLine = A(36, Rgb(255, 255, 255)),
		FocusRing = Rgb(10, 132, 255),
		PrimaryFill = Rgb(9, 116, 223),
		PrimaryText = Rgb(255, 255, 255),
		ShadowNear = A(102, Rgb(0, 0, 0)),
		ShadowFar = A(153, Rgb(0, 0, 0))
	};
}

/// <summary>实现此接口的窗体在 Windows 系统主题切换时自动刷新配色。</summary>
public interface IThemeAware
{
	void ApplyUiTheme();
}

public static class UiTheme
{
	private static UiPalette _p;
	private static bool _dark = AppSettings.AppsDark;
	private static bool _started;
	private static ThemeWatcher _watcher;

	public static event Action Changed;

	public static bool Dark => AppSettings.AppsDark;

	public static UiPalette P
	{
		get
		{
			bool dark = AppSettings.AppsDark;
			if (_p == null || dark != _dark)
			{
				_dark = dark;
				_p = dark ? UiPalette.DarkTheme() : UiPalette.Light();
			}
			return _p;
		}
	}

	public static bool ReduceTransparency
	{
		get
		{
			try
			{
				using RegistryKey k = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
				return k?.GetValue("EnableTransparency") is int v && v == 0;
			}
			catch
			{
				return false;
			}
		}
	}

	public static bool ReduceMotion
	{
		get
		{
			try
			{
				using RegistryKey k = Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop");
				byte[] mask = k?.GetValue("UserPreferencesMask") as byte[];
				if (mask == null || mask.Length < 2)
				{
					return false;
				}
				return (mask[1] & 0x02) != 0;
			}
			catch
			{
				return false;
			}
		}
	}

	/// <summary>统一设置窗口底色与字体；深浅模式由 Windows 系统主题决定。</summary>
	public static void Apply(Form form)
	{
		UiPalette p = P;
		form.BackColor = p.Bg;
		form.ForeColor = p.Label;
		form.Shown -= OnFormShown;
		form.Shown += OnFormShown;
	}

	private static void OnFormShown(object? sender, EventArgs e)
	{
		if (sender is Form f)
		{
			ApplyInputs(f);
		}
	}

	/// <summary>同步标准输入控件底色，避免深色主题下出现白底输入框。</summary>
	public static void ApplyInputs(Control root)
	{
		UiPalette p = P;
		foreach (Control c in root.Controls)
		{
			if (c is TextBoxBase || c is ComboBox || c is NumericUpDown || (c is DateTimePicker && p.Dark))
			{
				c.BackColor = p.Elev;
				c.ForeColor = p.Label;
			}
			ApplyInputs(c);
		}
	}

	public static UiFontMetrics Metrics => new UiFontMetrics();

	/// <summary>启动系统主题变化监听（只启动一次）。</summary>
	public static void Start()
	{
		if (_started)
		{
			return;
		}
		_started = true;
		try
		{
			_watcher = new ThemeWatcher();
		}
		catch
		{
		}
	}

	internal static void NotifySystemChanged()
	{
		_p = null;
		_dark = AppSettings.AppsDark;
		try
		{
			Action handler = Changed;
			handler?.Invoke();
		}
		catch
		{
		}
		try
		{
			foreach (Form f in Application.OpenForms)
			{
				if (f is IThemeAware aware)
				{
					aware.ApplyUiTheme();
				}
				else
				{
					f.BackColor = P.Bg;
					f.ForeColor = P.Label;
					f.Invalidate(true);
				}
				ApplyInputs(f);
			}
		}
		catch
		{
		}
	}

	private sealed class ThemeWatcher : NativeWindow
	{
		public ThemeWatcher()
		{
			CreateHandle(new CreateParams
			{
				Caption = "YunCalThemeListener",
				Style = 0,
				ExStyle = 0,
				X = 0,
				Y = 0,
				Width = 0,
				Height = 0
			});
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 0x001A || m.Msg == 0x031A)
			{
				NotifySystemChanged();
			}
			base.WndProc(ref m);
		}
	}
}

public readonly struct UiFontMetrics
{
	public Font Title(float k = 1f) => new Font(UiFont.Name, 16f * k, FontStyle.Bold);

	public Font Clock(float k = 1f) => new Font(UiFont.Name, 31f * k, FontStyle.Bold);

	public Font Body(float k = 1f) => new Font(UiFont.Name, 10f * k);

	public Font BodySemibold(float k = 1f) => new Font(UiFont.Name, 10f * k, FontStyle.Bold);

	public Font Caption(float k = 1f) => new Font(UiFont.Name, 8.5f * k);

	public Font Micro(float k = 1f) => new Font(UiFont.Name, 7.5f * k);
}
