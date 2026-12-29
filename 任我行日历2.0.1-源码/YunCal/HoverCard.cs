using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

public sealed class HoverCard : Form, IThemeAware
{
	private Theme T = Theme.Current();

	private float K = 1f;

	private int _wxLine = -1;

	private RectangleF _iconR;

	private readonly Timer _anim = new Timer
	{
		Interval = 60
	};

	private Font? _f;

	private Font? _fb;

	private float _fk;

	protected override bool ShowWithoutActivation => true;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134217864;
			return createParams;
		}
	}

	public HoverCard()
	{
		_anim.Tick += (object? _, EventArgs _) =>
		{
			if (Visible && !_iconR.IsEmpty)
			{
				Invalidate(Rectangle.Ceiling(RectangleF.Inflate(_iconR, 4f, 4f)));
			}
			else
			{
				_anim.Stop();
			}
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_anim.Dispose();
			_f?.Dispose();
			_fb?.Dispose();
		};
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		TopMost = true;
		StartPosition = FormStartPosition.Manual;
		DoubleBuffered = true;
		AllowTransparency = true;
		AutoScaleMode = AutoScaleMode.None;
	}

	public void ApplyUiTheme()
	{
		T = Theme.Current();
		UiPalette p = UiTheme.P;
		BackColor = UiTheme.ReduceTransparency ? p.Elev : p.Glass;
		Invalidate();
	}

	private List<(string text, bool bold)> Lines()
	{
		DateTime now = DateTime.Now;
		List<(string, bool)> list = new List<(string, bool)>();
		AppSettings cfg = Weather.Cfg;
		string text = ((cfg == null) ? "" : Life.WeekInfo(cfg, now, forDay: false));
		string text2 = $"{now:yyyy年M月d日} {Lunar.WeekNamesLong[(int)now.DayOfWeek]}";
		string? text3;
		if (text.Length > 0)
		{
			text3 = "  " + text;
		}
		else
		{
			// 无周信息时兜底也按当前「周数算法」设置（含自定义开始日期）显示；
			// 关闭了「显示周数」则不显示，避免出现「第0周」
			text3 = ((cfg == null) ? $"  第{Calc.WeekNo(now, 0)}周" : ((cfg.WeekInfoOn && cfg.WeekShowNum) ? $"  第{Life.WeekNo(cfg, now)}周" : ""));
		}
		list.Add((text2 + text3, true));
		if (Lunar.InRange(now))
		{
			list.Add(($"农历{Lunar.Get(now)}  {Lunar.YearGanZhi(now)}【{Lunar.ZodiacOf(now)}】{Lunar.DayGanZhi(now)}", false));
		}
		List<string> list2 = Lunar.Festivals(now);
		string text4 = Lunar.SolarTerm(now);
		if (text4 != null)
		{
			list2.Add(text4);
		}
		Holidays.Info info = Holidays.Get(now);
		if (info != null)
		{
			list2.Add(info.OffDay ? (info.Name + "放假") : (info.Name + "调休上班"));
		}
		if (list2.Count > 0)
		{
			list.Add((string.Join("  ", list2), false));
		}
		_wxLine = -1;
		if (Weather.Shown)
		{
			_wxLine = list.Count;
			string value = ((Weather.Days.Count > 0) ? $"，{Math.Round(Weather.Days[0].Min)}~{Math.Round(Weather.Days[0].Max)}℃" : "");
			list.Add(($"{Weather.City} {Weather.Text(Weather.Code)} {Math.Round(Weather.Temp)}℃{value}，湿度{Weather.Humidity:0}%", false));
			List<string> list3 = new List<string>();
			if (Air.Ok)
			{
				list3.Add($"空气{Air.Level(Air.Aqi)} AQI {Air.Aqi}");
			}
			if (Air.Uv >= 0.0)
			{
				list3.Add("紫外线" + Air.UvLevel(Air.Uv));
			}
			if (list3.Count > 0)
			{
				list.Add((string.Join("，", list3), false));
			}
		}
		foreach (AlertItem item in Alerts.Active.Take(3))
		{
			list.Add(("⚠ " + item.Title, true));
		}
		if (TimerService.Running)
		{
			list.Add(($"⏳ {((TimerService.Label.Length > 0) ? TimerService.Label : "计时器")} 剩余 {TimerService.Format(TimerService.Remaining)}{(TimerService.Paused ? "（已暂停）" : "")}", false));
		}
		if (Weather.Cfg != null && Weather.Cfg.PinOn)
		{
			foreach (CountdownItem item2 in (from x in Weather.Cfg.Countdowns
				where x.OnTaskbar && !x.Stopped
				orderby (x.Next(now).Date < now.Date) ? 1 : 0, x.Next(now)
				select x).Take(Math.Clamp(Weather.Cfg.PinMax, 1, 5)))
			{
				list.Add(("⏰ " + item2.Name + "：" + item2.Remaining(now, seconds: false), false));
			}
		}
		if (cfg != null && cfg.BabyOn)
		{
			foreach (BabyItem item3 in Plus.D.Babies.Where((BabyItem x) => x.Show))
			{
				string text5 = Life.BabyLine(item3, now.Date);
				if (text5.Length > 0)
				{
					list.Add(("\ud83d\udc76 " + text5, false));
				}
			}
		}
		foreach (CalEvent item4 in EventStore.On(now.Date).Take(3))
		{
			list.Add(((string.IsNullOrEmpty(item4.Time) ? "全天" : item4.Time) + "  " + item4.Title, false));
		}
		return list;
	}

	public void ShowAt(Rectangle anchor)
	{
		T = Theme.Current();
		UiPalette p = UiTheme.P;
		BackColor = UiTheme.ReduceTransparency ? p.Elev : p.Glass;
		Screen screen = Screen.FromRectangle(anchor);
		K = (float)DeviceDpi / 96f;
		List<(string, bool)> list = Lines();
		Graphics g = CreateGraphics();
		try
		{
			Font f = new Font(UiFont.Name, 12.5f * K, GraphicsUnit.Pixel);
			try
			{
				Font fb = new Font(UiFont.Name, 12.5f * K, FontStyle.Bold, GraphicsUnit.Pixel);
				try
				{
					float num = list.Max(((string text, bool bold) tuple) => g.MeasureString(tuple.text, tuple.bold ? fb : f).Width);
					int num2 = (int)(21f * K);
					float num3 = ((_wxLine >= 0) ? (38f * K) : 0f);
					Size = new Size((int)(num + 24f * K + ((num3 > 0f) ? (num3 + 10f * K) : 0f)), list.Count * num2 + (int)(16f * K));
					Region = new Region(UiPaint.Rounded(new RectangleF(0f, 0f, Width - 1, Height - 1), UiPaint.RadiusCard));
					_iconR = ((num3 > 0f) ? new RectangleF((float)Size.Width - 12f * K - num3, 8f * K + (float)(_wxLine * num2) + (float)num2 - num3 / 2f - 1f * K, num3, num3) : RectangleF.Empty);
					if (!_iconR.IsEmpty && WxIcon.Animate)
					{
						_anim.Start();
					}
					else
					{
						_anim.Stop();
					}
					Rectangle workingArea = screen.WorkingArea;
					int num4 = (int)(8f * K);
					int x = Math.Max(workingArea.Left + num4, Math.Min(anchor.Right - Width, workingArea.Right - Width - num4));
					int y;
					if (anchor.Top >= workingArea.Bottom - 2)
					{
						y = workingArea.Bottom - Height - num4;
					}
					else
					{
						y = ((anchor.Bottom <= workingArea.Top + 2) ? (workingArea.Top + num4) : (anchor.Top - Height - num4));
					}
					Location = new Point(x, y);
					Tag = list;
					if (!Visible)
					{
						Show();
					}
					Native.StyleWin11(Handle, T.Dark);
					Invalidate();
				}
				finally
				{
					if (fb != null)
					{
						((IDisposable)fb).Dispose();
					}
				}
			}
			finally
			{
				if (f != null)
				{
					((IDisposable)f).Dispose();
				}
			}
		}
		finally
		{
			if (g != null)
			{
				((IDisposable)g).Dispose();
			}
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		if (!(Tag is List<(string, bool)> list))
		{
			return;
		}
		Graphics graphics = e.Graphics;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		if (_f == null || _fk != K)
		{
			_f?.Dispose();
			_fb?.Dispose();
			_fk = K;
			_f = new Font(UiFont.Name, 12.5f * K, GraphicsUnit.Pixel);
			_fb = new Font(UiFont.Name, 12.5f * K, FontStyle.Bold, GraphicsUnit.Pixel);
		}
		Font f = _f;
		Font fb = _fb;
		UiPalette p = UiTheme.P;
		UiPaint.StrokeRound(graphics, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), UiPaint.RadiusCard, UiTheme.ReduceTransparency ? p.Line : p.GlassLine, 1f);
		using SolidBrush solidBrush = new SolidBrush(p.Label);
		using SolidBrush solidBrush2 = new SolidBrush(p.Label2);
		float num = 8f * K;
		foreach (var (s, flag) in list)
		{
			graphics.DrawString(Native.Glyph(s), flag ? fb : f, flag ? solidBrush : solidBrush2, 12f * K, num);
			num += 21f * K;
		}
		if (!_iconR.IsEmpty && Weather.Shown)
		{
			int hour = DateTime.Now.Hour;
			WxIcon.Draw(graphics, _iconR, Weather.Kind(Weather.Code), hour < 6 || hour >= 18, WxIcon.T);
		}
	}
}
