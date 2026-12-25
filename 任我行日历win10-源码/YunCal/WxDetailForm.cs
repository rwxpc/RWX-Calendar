using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

public sealed class WxDetailForm : Form
{
	private sealed class Canvas : Panel
	{
		public Canvas()
		{
			DoubleBuffered = true;
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		}
	}

	private static WxDetailForm _one;

	private readonly AppSettings S;

	private readonly Canvas _c;

	private Theme T;

	private float K = 1f;

	private const float LW = 500f;

	private readonly Dictionary<(float, FontStyle), Font> _fonts = new Dictionary<(float, FontStyle), Font>();

	public static void ShowOnce(AppSettings s)
	{
		if (_one == null || _one.IsDisposed)
		{
			_one = new WxDetailForm(s);
			_one.Show();
		}
		else
		{
			_one.Reload();
			if (_one.WindowState == FormWindowState.Minimized)
			{
				_one.WindowState = FormWindowState.Normal;
			}
		}
		_one.Activate();
		try
		{
			Native.SetForegroundWindow(_one.Handle);
		}
		catch
		{
		}
	}

	private WxDetailForm(AppSettings s)
	{
		S = s;
		T = Theme.Current();
		Text = "天气详情 - 任我行日历";
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.None;
		try
		{
			Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		}
		catch
		{
		}
		K = (float)DeviceDpi / 96f * (float)Math.Max(70, Math.Min(160, S.PanelZoom)) / 100f;
		BackColor = T.Back;
		AutoScroll = true;
		ClientSize = new Size((int)(524f * K) + SystemInformation.VerticalScrollBarWidth, (int)Math.Min((double)Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea.Height * 0.85, 900f * K));
		MinimumSize = new Size((int)(380f * K), (int)(300f * K));
		_c = new Canvas
		{
			Location = new Point(0, 0),
			Size = new Size(ClientSize.Width - SystemInformation.VerticalScrollBarWidth, (int)(1600f * K)),
			BackColor = T.Back
		};
		_c.Paint += (object? _, PaintEventArgs e) =>
		{
			Draw(e.Graphics);
		};
		Controls.Add(_c);
		Resize += (object? _, EventArgs _) =>
		{
			int num = ClientSize.Width - (VerticalScroll.Visible ? 0 : 0);
			if (num > 0 && _c.Width != num)
			{
				_c.Width = num;
				_c.Invalidate();
			}
		};
		Shown += (object? _, EventArgs _) =>
		{
			try
			{
				Native.StyleWin11(Handle, T.Dark);
			}
			catch
			{
			}
		};
		Reload();
	}

	private void Reload()
	{
		T = Theme.Current();
		BackColor = T.Back;
		_c.BackColor = T.Back;
		_c.Invalidate();
		if (!WxDetail.Stale || Weather.Cfg == null)
		{
			return;
		}
		WxDetail.RefreshAsync(Weather.Cfg.Lat, Weather.Cfg.Lon).ContinueWith((Task _) =>
		{
			try
			{
				if (IsHandleCreated && !IsDisposed)
				{
					BeginInvoke(_c.Invalidate);
				}
			}
			catch
			{
			}
		});
	}

	private Font F(float sz, FontStyle st = FontStyle.Regular)
	{
		if (!_fonts.TryGetValue((sz, st), out Font value))
		{
			value = (_fonts[(sz, st)] = new Font(UiFont.Name, sz * K, st, GraphicsUnit.Pixel));
		}
		return value;
	}

	private RectangleF R(float x, float y, float w, float h)
	{
		return new RectangleF(x * K, y * K, w * K, h * K);
	}

	private void Txt(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false)
	{
		using StringFormat stringFormat = new StringFormat
		{
			Alignment = h,
			LineAlignment = v,
			Trimming = StringTrimming.EllipsisCharacter
		};
		if (!wrap)
		{
			stringFormat.FormatFlags = StringFormatFlags.NoWrap;
		}
		using SolidBrush brush = new SolidBrush(c);
		g.DrawString(s ?? "", f, brush, r, stringFormat);
	}

	private void Card(Graphics g, RectangleF r, Color c)
	{
		using GraphicsPath graphicsPath = new GraphicsPath();
		float num = 10f * K * 2f;
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		using SolidBrush brush = new SolidBrush(c);
		g.FillPath(brush, graphicsPath);
	}

	private float Title(Graphics g, float y, string t)
	{
		Txt(g, t, F(14f, FontStyle.Bold), T.Text, R(26f, y + 8f, 470f, 22f));
		return y + 34f;
	}

	private void Draw(Graphics g)
	{
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		float x = 12f;
		float w = 500f;
		float num = 10f;
		float num2 = (float)_c.Width / K / 524f;
		if (num2 > 1.01f)
		{
			w = 500f * Math.Min(num2, 1.6f);
		}
		Card(g, R(x, num, w, 96f), T.Card);
		if (!Weather.Ok)
		{
			Txt(g, string.IsNullOrEmpty(Weather.LastError) ? "天气加载中…" : Weather.LastError, F(14f), T.Sub, R(x + 16f, num, w - 32f, 96f));
			num += 106f;
		}
		else
		{
			bool night = WxDetail.Sunrise != default(DateTime) && (DateTime.Now < WxDetail.Sunrise || DateTime.Now > WxDetail.Sunset);
			WxIcon.Draw(g, R(x + 12f, num + 14f, 66f, 66f), Weather.Kind(Weather.Code), night);
			Txt(g, $"{Math.Round(Weather.Temp)}°", F(40f), T.Text, R(x + 86f, num + 8f, 120f, 56f));
			Txt(g, Weather.Text(Weather.Code), F(16f), T.Text, R(x + 196f, num + 14f, w - 210f, 26f));
			WeatherDay weatherDay = Weather.Days.FirstOrDefault((WeatherDay z) => z.Date.Date == DateTime.Today);
			Txt(g, (weatherDay == null) ? "" : $"{Math.Round(weatherDay.Min)} ~ {Math.Round(weatherDay.Max)}℃", F(13f), T.Sub, R(x + 196f, num + 40f, w - 210f, 22f));
			Txt(g, $"{Weather.City}  {Weather.Updated:HH:mm} 更新", F(11.5f), T.Dim, R(x + 90f, num + 66f, w - 100f, 20f));
			num += 106f;
		}
		num = Title(g, num, "实况");
		List<(string, string)> list = new List<(string, string)>
		{
			("体感", (Weather.Feels > -90.0) ? $"{Math.Round(Weather.Feels)}°" : "—"),
			("湿度", (Weather.Humidity >= 0.0) ? $"{Math.Round(Weather.Humidity)}%" : "—"),
			("风", (Weather.Wind >= 0.0) ? $"{Weather.DirText(Weather.WindDir)} {Weather.WindLevel(Weather.Wind)}级" : "—"),
			("气压", (WxDetail.Pressure > 0.0) ? $"{Math.Round(WxDetail.Pressure)} hPa" : "—"),
			("能见度", (!(WxDetail.Visibility >= 0.0)) ? "—" : ((WxDetail.Visibility >= 1000.0) ? $"{WxDetail.Visibility / 1000.0:0.#} 公里" : $"{Math.Round(WxDetail.Visibility)} 米")),
			("紫外线", (Air.Uv >= 0.0) ? $"{Math.Round(Air.Uv)} {Air.UvLevel(Air.Uv)}" : ((Air.UvMax >= 0.0) ? $"{Math.Round(Air.UvMax)} {Air.UvLevel(Air.UvMax)}" : "—")),
			("日出", (WxDetail.Sunrise != default(DateTime)) ? WxDetail.Sunrise.ToString("HH:mm") : "—"),
			("日落", (WxDetail.Sunset != default(DateTime)) ? WxDetail.Sunset.ToString("HH:mm") : "—")
		};
		Card(g, R(x, num, w, 120f), T.Card);
		float num3 = (w - 16f) / 4f;
		for (int num4 = 0; num4 < list.Count; num4++)
		{
			float x2 = x + 8f + num3 * (float)(num4 % 4);
			float num5 = num + 8f + (float)(54 * (num4 / 4));
			Txt(g, list[num4].Item2, F(15f, FontStyle.Bold), T.Text, R(x2, num5 + 2f, num3, 26f), StringAlignment.Center);
			Txt(g, list[num4].Item1, F(11.5f), T.Sub, R(x2, num5 + 28f, num3, 18f), StringAlignment.Center);
		}
		num += 130f;
		num = Title(g, num, "短时降水");
		string text = WxDetail.RainNow();
		double[] rain = WxDetail.Rain15;
		int num6;
		int num7;
		if (rain != null)
		{
			num6 = (rain.Any((double num50) => num50 >= 0.05) ? 1 : 0);
			if (num6 != 0)
			{
				num7 = 110;
				goto IL_08ae;
			}
		}
		else
		{
			num6 = 0;
		}
		num7 = 44;
		goto IL_08ae;
		IL_08ae:
		float num8 = num7;
		Card(g, R(x, num, w, num8), T.Card);
		Graphics g2 = g;
		string s;
		if (string.IsNullOrEmpty(text))
		{
			s = (WxDetail.Ok ? "暂无数据" : "加载中…");
		}
		else
		{
			s = text;
		}
		Txt(g2, s, F(14f), T.Text, R(x + 14f, num + 6f, w - 28f, 32f));
		if (num6 != 0)
		{
			float num9 = x + 14f;
			float num10 = w - 28f;
			float num11 = num + 42f;
			float num12 = num + num8 - 22f;
			double num13 = Math.Max(0.5, rain.Max());
			float num14 = num10 / (float)rain.Length;
			using SolidBrush brush = new SolidBrush(Color.FromArgb(200, T.Accent));
			for (int num15 = 0; num15 < rain.Length; num15++)
			{
				float num16 = (float)(rain[num15] / num13) * (num12 - num11);
				if (rain[num15] >= 0.05)
				{
					num16 = Math.Max(num16, 2f);
				}
				g.FillRectangle(brush, (num9 + num14 * (float)num15 + num14 * 0.15f) * K, (num12 - num16) * K, num14 * 0.7f * K, num16 * K);
				if (num15 % 4 == 0)
				{
					Txt(g, WxDetail.Rain15Start.AddMinutes(num15 * 15).ToString("HH:mm"), F(10.5f), T.Sub, R(num9 + num14 * (float)num15, num12 + 2f, num14 * 4f, 16f));
				}
			}
		}
		num += num8 + 10f;
		num = Title(g, num, "24 小时预报");
		List<WxDetail.Hour> hours = WxDetail.Hours;
		float num17 = ((hours.Count >= 2) ? 150 : 44);
		Card(g, R(x, num, w, num17), T.Card);
		if (hours.Count < 2)
		{
			Txt(g, WxDetail.Ok ? "暂无数据" : "加载中…", F(13f), T.Sub, R(x + 14f, num, w - 28f, num17));
		}
		else
		{
			int count = hours.Count;
			float num18 = (w - 16f) / (float)count;
			double num19 = hours.Min((WxDetail.Hour z) => z.Temp);
			double num20 = hours.Max((WxDetail.Hour z) => z.Temp);
			if (num20 - num19 < 4.0)
			{
				double num21 = (num20 + num19) / 2.0;
				num19 = num21 - 2.0;
				num20 = num21 + 2.0;
			}
			float num22 = num + 30f;
			float num23 = num + 78f;
			PointF[] array = new PointF[count];
			for (int num24 = 0; num24 < count; num24++)
			{
				array[num24] = new PointF((x + 8f + num18 * ((float)num24 + 0.5f)) * K, (float)((double)num23 - (hours[num24].Temp - num19) / (num20 - num19) * (double)(num23 - num22)) * K);
			}
			using (Pen pen = new Pen(T.Accent, 2f * K))
			{
				g.DrawCurve(pen, array, 0.4f);
			}
			using SolidBrush brush2 = new SolidBrush(T.Accent);
			bool flag = num18 >= 22f;
			for (int num25 = 0; num25 < count; num25++)
			{
				g.FillEllipse(brush2, array[num25].X - 2.5f * K, array[num25].Y - 2.5f * K, 5f * K, 5f * K);
				if (flag || num25 % 2 != 1)
				{
					float num26 = x + 8f + num18 * (float)num25;
					float num27 = (flag ? num18 : (num18 * 2f));
					if (!flag)
					{
						num26 -= num18 * 0.5f;
					}
					Txt(g, $"{Math.Round(hours[num25].Temp)}°", F(11f), T.Text, new RectangleF(array[num25].X - num27 * K / 2f, array[num25].Y - 18f * K, num27 * K, 16f * K), StringAlignment.Center);
					bool night2 = WxDetail.Sunrise != default(DateTime) && (hours[num25].Time.TimeOfDay < WxDetail.Sunrise.TimeOfDay || hours[num25].Time.TimeOfDay > WxDetail.Sunset.TimeOfDay);
					float num28 = Math.Min(18f, num27 - 2f);
					WxIcon.Draw(g, R(num26 + (num27 - num28) / 2f, num + 88f, num28, num28), Weather.Kind(hours[num25].Code), night2);
					if (hours[num25].Pop >= 30.0)
					{
						Txt(g, $"{Math.Round(hours[num25].Pop)}%", F(9.5f), T.Accent, R(num26, num + 108f, num27, 14f), StringAlignment.Center);
					}
					Txt(g, (num25 == 0) ? "现在" : hours[num25].Time.ToString("HH"), F(10.5f), T.Sub, R(num26, num + 124f, num27, 18f), StringAlignment.Center);
				}
			}
		}
		num += num17 + 10f;
		num = Title(g, num, "空气质量");
		Card(g, R(x, num, w, 120f), T.Card);
		if (!Air.Ok)
		{
			Txt(g, "暂无数据", F(13f), T.Sub, R(x + 14f, num, w - 28f, 120f));
		}
		else
		{
			Color c = Air.LevelColor(Air.Aqi);
			Txt(g, Air.Aqi.ToString(), F(34f, FontStyle.Bold), c, R(x + 10f, num + 12f, 96f, 50f), StringAlignment.Center);
			Txt(g, Air.Level(Air.Aqi), F(13f, FontStyle.Bold), c, R(x + 10f, num + 62f, 96f, 22f), StringAlignment.Center);
			Txt(g, "AQI（中国标准）", F(10.5f), T.Dim, R(x + 4f, num + 88f, 108f, 18f), StringAlignment.Center);
			(string, double, string, double)[] array2 = new (string, double, string, double)[6]
			{
				("PM2.5", Air.Pm25, "μg/m³", 75.0),
				("PM10", Air.Pm10, "μg/m³", 150.0),
				("O₃", Air.O3, "μg/m³", 200.0),
				("NO₂", Air.No2, "μg/m³", 200.0),
				("SO₂", Air.So2, "μg/m³", 500.0),
				("CO", Air.Co, "mg/m³", 10.0)
			};
			float num29 = x + 120f;
			float num30 = (w - 130f) / 3f;
			for (int num31 = 0; num31 < array2.Length; num31++)
			{
				float num32 = num29 + num30 * (float)(num31 % 3);
				float num33 = num + 10f + (float)(52 * (num31 / 3));
				var (text2, num34, text3, num35) = array2[num31];
				Graphics g3 = g;
				string s2;
				if (num34 < 0.0)
				{
					s2 = "—";
				}
				else
				{
					s2 = ((num34 < 10.0) ? num34.ToString("0.#") : Math.Round(num34).ToString());
				}
				Txt(g3, s2, F(15f, FontStyle.Bold), T.Text, R(num32, num33, num30, 24f), StringAlignment.Center);
				Txt(g, text2 + " " + text3, F(10.5f), T.Sub, R(num32, num33 + 24f, num30, 16f), StringAlignment.Center);
				if (!(num34 >= 0.0))
				{
					continue;
				}
				float num36 = (float)Math.Min(1.0, num34 / num35);
				using SolidBrush brush3 = new SolidBrush(T.Line);
				Color color;
				if (num36 < 0.5f)
				{
					color = Color.FromArgb(0, 170, 80);
				}
				else
				{
					color = ((num36 < 1f) ? Color.FromArgb(220, 160, 0) : Color.FromArgb(230, 60, 40));
				}
				using SolidBrush brush4 = new SolidBrush(color);
				g.FillRectangle(brush3, (num32 + 14f) * K, (num33 + 42f) * K, (num30 - 28f) * K, 3f * K);
				g.FillRectangle(brush4, (num32 + 14f) * K, (num33 + 42f) * K, (num30 - 28f) * num36 * K, 3f * K);
			}
		}
		num += 130f;
		List<WxDetail.Idx> list2 = WxDetail.Indices();
		if (list2.Count > 0)
		{
			num = Title(g, num, "生活指数");
			int num37 = 3;
			int num38 = (list2.Count + num37 - 1) / num37;
			float num39 = (w - 16f) / (float)num37;
			float num40 = 62f;
			Card(g, R(x, num, w, (float)num38 * num40 + 12f), T.Card);
			Color color2 = Color.FromArgb(230, 120, 0);
			for (int num41 = 0; num41 < list2.Count; num41++)
			{
				float num42 = x + 8f + num39 * (float)(num41 % num37);
				float num43 = num + 6f + num40 * (float)(num41 / num37);
				Txt(g, list2[num41].Name, F(11.5f), T.Sub, R(num42 + 6f, num43 + 4f, 60f, 18f));
				Txt(g, list2[num41].Level, F(14f, FontStyle.Bold), WxDetail.IdxGood(list2[num41].Level) ? T.Off : color2, R(num42 + 6f, num43 + 20f, num39 - 10f, 22f));
				Txt(g, list2[num41].Tip, F(10.5f), T.Dim, R(num42 + 6f, num43 + 42f, num39 - 10f, 16f));
			}
			num += (float)num38 * num40 + 22f;
		}
		HuangLi.Info info = HuangLi.Get(DateTime.Today);
		float ry;
		if (info != null)
		{
			num = Title(g, num, "今日黄历");
			Card(g, R(x, num, w, 196f), T.Card);
			string v = HuangLiEx.DayGod(DateTime.Today, info.MonthGZ, out var isGood);
			ry = num + 8f;
			Row("值神", v, isGood ? T.Off : T.Weekend);
			Row("星宿", HuangLiEx.XiuOf(DateTime.Today), T.Text);
			Row("方位", HuangLiEx.Gods(DateTime.Today), T.Text);
			List<(string, string, string, bool)> list3 = HuangLiEx.Hours(DateTime.Today);
			int num44 = HuangLiEx.HourIdx(DateTime.Now);
			float num45 = (w - 20f) / 6f;
			float num46 = ry + 4f;
			for (int num47 = 0; num47 < 12; num47++)
			{
				(string, string, string, bool) tuple2 = list3[num47];
				string item = tuple2.Item1;
				string item2 = tuple2.Item2;
				string item3 = tuple2.Item3;
				bool item4 = tuple2.Item4;
				float num48 = x + 10f + num45 * (float)(num47 % 6);
				float num49 = num46 + (float)(58 * (num47 / 6));
				if (num47 == num44)
				{
					Card(g, R(num48 + 2f, num49, num45 - 4f, 54f), Color.FromArgb(T.Dark ? 60 : 36, T.Accent));
				}
				Txt(g, item + (item4 ? " 吉" : " 凶"), F(12f, FontStyle.Bold), item4 ? T.Off : T.Weekend, R(num48, num49 + 2f, num45, 18f), StringAlignment.Center);
				Txt(g, item2, F(10.5f), T.Sub, R(num48, num49 + 20f, num45, 16f), StringAlignment.Center);
				Txt(g, item3, F(10.5f), T.Sub, R(num48, num49 + 36f, num45, 16f), StringAlignment.Center);
			}
			num += 206f;
		}
		Txt(g, "气压、能见度、短时降水、逐小时数据来自 Open-Meteo；生活指数与黄历为推算，仅供参考。", F(10.5f), T.Dim, R(x + 4f, num, w - 8f, 34f), StringAlignment.Near, StringAlignment.Near, wrap: true);
		num += 40f;
		int need = (int)(num * K);
		if (Math.Abs(_c.Height - need) > 2)
		{
			BeginInvoke(() =>
			{
				_c.Height = need;
				AutoScrollMinSize = new Size(0, need);
			});
		}
		void Row(string k, string s3, Color c2)
		{
			Txt(g, k, F(12f), T.Sub, R(x + 14f, ry, 56f, 22f));
			Txt(g, s3, F(13f), c2, R(x + 72f, ry, w - 86f, 22f));
			ry += 24f;
		}
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		foreach (Font value in _fonts.Values)
		{
			value.Dispose();
		}
		_fonts.Clear();
		base.OnFormClosed(e);
	}
}
