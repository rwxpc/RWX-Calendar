using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

internal sealed class AboutForm : Form, IThemeAware
{
	private sealed class ScrollList : Control
	{
		private readonly string[] _lines;

		private readonly Timer _t = new Timer
		{
			Interval = 30
		};

		private readonly Font _fText = new Font(UiFont.Name, 9.5f);

		private readonly Font _fHead = new Font(UiFont.Name, 10.5f, FontStyle.Bold);

		private List<(string text, bool head, int y, int h)> _layout = new List<(string, bool, int, int)>();

		private int _total;

		private float _off;

		private bool _in;

		private bool Loops => _total > Height;

		private float Max => Math.Max(0, _total - Height);

		public ScrollList(string[] lines)
		{
			_lines = lines;
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			BackColor = UiTheme.P.Group;
			Cursor = Cursors.Default;
			_t.Tick += (object? _, EventArgs _) =>
			{
				Advance(0.8f);
			};
		}

		private void Layout2()
		{
			_layout.Clear();
			int num = 6;
			int width = Width - 34;
			using Graphics graphics = CreateGraphics();
			string[] lines = _lines;
			foreach (string text in lines)
			{
				if (text.Length == 0)
				{
					num += 8;
					continue;
				}
				bool flag = text.StartsWith("■");
				string text2;
				if (!flag)
				{
					text2 = text;
				}
				else
				{
					string text3 = text;
					text2 = text3.Substring(1, text3.Length - 1).Trim();
				}
				string text4 = text2;
				Font font = (flag ? _fHead : _fText);
				int num2 = (int)Math.Ceiling(graphics.MeasureString(text4, font, width).Height) + (flag ? 6 : 4);
				_layout.Add((text4, flag, num, num2));
				num += num2;
			}
			_total = num + 8;
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			Layout2();
		}

		private void Advance(float d)
		{
			if (_total > 0)
			{
				_off = Math.Clamp(_off + d, 0f, Max);
				if (_off >= Max && d > 0f)
				{
					_t.Stop();
				}
				Invalidate();
			}
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			_in = true;
			if (Loops && _off < Max)
			{
				_t.Start();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			_in = false;
			_t.Stop();
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			Advance((float)(-e.Delta) / 120f * 48f);
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			Focus();
			if (_t.Enabled)
			{
				_t.Stop();
			}
			else if (_in && Loops && _off < Max)
			{
				_t.Start();
			}
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			using (Pen pen = new Pen(Color.FromArgb(225, 228, 232)))
			{
				graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
			}
			if (_layout.Count == 0)
			{
				Layout2();
			}
			graphics.SetClip(new Rectangle(1, 1, Width - 2, Height - 2));
			using SolidBrush brush = new SolidBrush(Color.FromArgb(50, 54, 60));
			using SolidBrush brush2 = new SolidBrush(Color.FromArgb(47, 158, 92));
			using SolidBrush brush3 = new SolidBrush(Color.FromArgb(160, 47, 158, 92));
			int num = Width - 34;
			for (int i = 0; i < 1; i++)
			{
				float num2 = 0f - _off;
				foreach (var item5 in _layout)
				{
					string item = item5.text;
					bool item2 = item5.head;
					int item3 = item5.y;
					int item4 = item5.h;
					float num3 = num2 + (float)item3;
					if (!(num3 > (float)Height) && !(num3 + (float)item4 < 0f))
					{
						if (item2)
						{
							graphics.FillRectangle(brush2, 12f, num3 + 5f, 4f, item4 - 10);
							graphics.DrawString(item, _fHead, brush2, new RectangleF(22f, num3 + 2f, num, item4));
							continue;
						}
						graphics.SmoothingMode = SmoothingMode.AntiAlias;
						graphics.FillEllipse(brush3, 16f, num3 + 8f, 5f, 5f);
						graphics.SmoothingMode = SmoothingMode.None;
						graphics.DrawString(item, _fText, brush, new RectangleF(28f, num3 + 1f, num, item4));
					}
				}
			}
			graphics.ResetClip();
			if (!Loops)
			{
				return;
			}
			float num4 = Math.Max(24f, (float)Height * (float)Height / (float)_total);
			float num5 = ((float)Height - num4) * ((Max > 0f) ? (_off / Max) : 0f);
			using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
			{
				graphics.FillRectangle(brush4, Width - 6, num5 + 2f, 3f, num4 - 4f);
			}
			using LinearGradientBrush brush5 = new LinearGradientBrush(new Rectangle(1, 1, Width - 2, 14), BackColor, Color.FromArgb(0, BackColor), 90f);
			using LinearGradientBrush brush6 = new LinearGradientBrush(new Rectangle(1, Height - 15, Width - 2, 14), Color.FromArgb(0, BackColor), BackColor, 90f);
			graphics.FillRectangle(brush5, 1, 1, Width - 2, 14);
			graphics.FillRectangle(brush6, 1, Height - 15, Width - 2, 14);
		}

		protected override void Dispose(bool d)
		{
			if (d)
			{
				_t.Dispose();
				_fText.Dispose();
				_fHead.Dispose();
			}
			base.Dispose(d);
		}
	}

	private static AboutForm? _one;

	private static readonly string[] Features = new string[56]
	{
		"■ 任务栏时钟", "两种时钟模式：系统时钟（改写 Windows 自带时钟显示，原生 Win10/Win11 可用）、独立时钟（自绘，嵌入任务栏或覆盖系统时钟，Win7～Win11 原生任务栏都可用）", "两行自定义显示：日期、时间、秒、星期、农历、干支、生肖、节气、节日、温度、天气、风力、空气质量、天气图标等字段", "9 种预设样式一键套用，12 / 24 小时制", "字体、字号、颜色、加粗可分行设置，自动适配深色 / 浅色任务栏", "彩色动态天气图标：太阳旋转、云朵飘动、雨雪下落、闪电闪烁、夜间星星", "图标位置、点击响应区域可微调，带红框闪烁检查", "鼠标悬停弹出信息卡片，并屏蔽 Windows 自带日期提示", "单击打开任我行日历面板；右键弹出任我行日历菜单（可再打开 Windows 任务栏菜单）", "全屏游戏 / 视频时自动隐藏，开机自动启动",
		"", "■ 日历面板", "公历 + 农历月历，节气、传统节日、公历节日、法定节假日与调休标注", "黄历：宜忌、冲煞、彭祖百忌、吉神凶煞、建除十二神、属相星座", "日程提醒：添加、编辑、重复（每天 / 每周 / 每月 / 每年 / 农历每年），到点弹窗和语音提醒", "年月快速跳转、回到今天，面板颜色、字体、透明度可自定义", "天气动态背景：晴、云、雨、雪、雷、雾、日夜不同的动画场景", "", "■ 天气", "四个天气源：中央气象台（国家站实况 + 官方 7 天预报 + 空气质量，与天气地图同源）、Open-Meteo（15 天预报 + 31 天历史）、中国气象数据网（格点实况，需自己的 API 账号）、自定义 Open-Meteo 兼容接口",
		"自动选源：国内以中央气象台为主、国外以 Open-Meteo 为主，两个源同时获取，一个失败自动换另一个并互相补齐；也可指定天气源、指定气象台站点", "实时天气、体感温度、湿度、风向风力、空气质量（AQI、PM2.5）、紫外线", "逐小时预报与未来 15 天天气，降水概率彩色图标", "多城市管理，可排序，面板里一键切换", "自动定位（系统定位 → 国内 IP 定位），精确到区和街道；可手动搜索城市、街道、小区", "可选高德地图 Key，定位和搜索更准确", "气象灾害预警信号（按省 / 市 / 区县筛选）与附近地震信息，一键打开中央气象台天气地图", "更新间隔 10 分钟 ~ 6 小时可选，或仅手动刷新，显示更新时间和数据来源", "网络适应：系统代理失效时自动直连、IPv4 优先、DNS 异常时改用公共 DNS；获取失败按 1/2/5/10 分钟自动重试，联网或唤醒后立即刷新；断网时先显示上次的天气", "",
		"■ 报时与语音", "整点报时、半点报时，可设置报时时段（如 07:00 ~ 22:00）", "Windows 内置中文语音（清晰可懂，无需联网）", "报时后可附带当前天气、灾害预警（无预警不报）", "每日定时天气播报：今天 / 未来 3 天 / 未来 7 天，含节日和当天日程", "所有语音提示与提醒统一使用 Windows 中文语音，可加背景音乐，无需联网", "", "■ 实用工具", "历史上的今天：大事、出生、逝世，可筛选", "世界时间：各地当前时间、时差与时间换算",
		"节日查询：中国与世界节日（公历、农历）、二十四节气", "自定义节日：生日、纪念日等，支持农历，提前 1 ~ 30 天提醒", "时间同步：阿里云、腾讯、国家授时中心等 NTP 服务器校准电脑时间，可自动同步", "记事本：多条笔记、自动保存、置顶、搜索、插入时间、导出 TXT", "倒计时：目标日倒计时 / 纪念日（公历或农历、每年重复、到时提醒，可显示在任务栏）；计时器 / 番茄钟（关窗口继续计时，到点弹窗 + 语音）；v6.1 起每个倒计时都能暂停 / 继续 / 停止复位，计时器状态关掉程序也保留", "闹钟（v6.0）：仅一次 / 每天 / 法定工作日（含调休）/ 法定节假日 / 自定义星期；清脆、轻柔或自定义铃声；响铃后中文语音播报闹钟详情（可开关），可附带天气；稍后提醒", "提醒排队：闹钟、日程提醒和整点报时同时到点时，先报时，报完再响闹钟、播提醒，互不打断；v6.1 起每段声音以真正播完为准，报时、播报不会再被截断", "预警管理（v6.0）：忽略单条预警、屏蔽某类预警、最低显示等级、新预警语音播报、历史预警", "全局快捷键：打开面板、报时、播报天气、停止播报、刷新天气、打开工具、记事本、倒计时和设置", "",
		"■ 其他", "导出 / 导入数据：与安卓版互相同步日程、节日、记事本、倒计时、城市、订阅日历（不用云，可合并或覆盖）", "一键重置软件（可选是否保留日程、自定义节日、记事本和倒计时）", "重启资源管理器、打开数据文件夹、Windows 日期和时间设置", "占用低：空闲自动整理内存，界面忙时不影响系统鼠标", "兼容代理 / VPN / 杀毒软件网络环境，联网失败自动重试"
	};

	public static string Version
	{
		get
		{
			string text = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? Application.ProductVersion;
			int num = text.IndexOf('+');
			if (num <= 0)
			{
				return text;
			}
			return text.Substring(0, num);
		}
	}

	public static void ShowOnce()
	{
		if (_one == null || _one.IsDisposed)
		{
			_one = new AboutForm();
			_one.Show();
		}
		_one.Activate();
		Native.SetForegroundWindow(_one.Handle);
	}

	private AboutForm()
	{
		Text = "关于任我行日历";
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		ShowInTaskbar = true;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9.5f);
		// 2026-12-25：窗口高度按内容收紧，消除滚动区下方那块大空白（内容底部到 ClientSize 只留 8px）
		ClientSize = new Size(560, 506);
		BackColor = UiTheme.P.Bg;
		try
		{
			Icon = YunCal.Environment.AppIcon;
		}
		catch
		{
		}
		PictureBox logo = new PictureBox
		{
			Location = new Point(24, 20),
			Size = new Size(60, 60),
			SizeMode = PictureBoxSizeMode.Zoom
		};
		try
		{
			if (Icon != null)
			{
				logo.Image = new Icon(Icon, 64, 64).ToBitmap();
			}
		}
		catch
		{
		}
		Label title = new Label
		{
			Text = "任我行日历",
			Font = new Font(UiFont.Name, 18f, FontStyle.Bold),
			AutoSize = true,
			Location = new Point(96, 18)
		};
		Label label = new Label
		{
			Text = "版本 " + Version + "  ·  Windows 7 ~ Windows 11  64 位",
			ForeColor = UiTheme.P.Label2,
			AutoSize = true,
			Location = new Point(99, 56)
		};
		Label label2 = new Label
		{
			Text = "作者：任我行电脑工作室 · Copyright © 2026 任我行电脑工作室",
			ForeColor = UiTheme.P.Label2,
			AutoSize = true,
			Location = new Point(99, 74)
		};
		// —— 最新版检查（2026-12-25 新增）：查询 GitHub rwxpc/RWX-Calendar 的 Releases/Tags/仓库信息 ——
		Button btnUpdate = new Button
		{
			Text = "检查更新",
			Location = new Point(24, 466),
			Size = new Size(100, 30),
			Cursor = Cursors.Hand
		};
		Label lblUpdate = new Label
		{
			Text = "发布者：github.com/rwxpc/RWX-Calendar",
			ForeColor = UiTheme.P.Label2,
			AutoSize = false,
			AutoEllipsis = true,
			Location = new Point(132, 472),
			Size = new Size(300, 20)
		};
		btnUpdate.Click += async (object? _, EventArgs _) =>
		{
			btnUpdate.Enabled = false;
			btnUpdate.Text = "检查中…";
			lblUpdate.ForeColor = UiTheme.P.Label2;
			lblUpdate.Text = "正在连接 GitHub 检查更新…";
			try
			{
				(string latest, string url, string note) = await UpdateChecker.CheckAsync();
				if (latest.Length == 0)
				{
					lblUpdate.ForeColor = Color.Chocolate;
					lblUpdate.Text = "检查失败：" + (note.Length > 0 ? note : "网络不可用");
				}
				else if (UpdateChecker.IsNewer(latest, Version))
				{
					lblUpdate.ForeColor = Color.FromArgb(200, 60, 40);
					lblUpdate.Text = $"发现新版本 {latest}（当前 {Version}）";
					lblUpdate.Tag = url;
					lblUpdate.Cursor = Cursors.Hand;
					lblUpdate.Click -= OpenReleaseLink;
					lblUpdate.Click += OpenReleaseLink;
				}
				else
				{
					lblUpdate.ForeColor = Color.FromArgb(39, 158, 92);
					lblUpdate.Text = $"已是最新版本（{Version}）";
				}
			}
			catch (Exception ex)
			{
				lblUpdate.ForeColor = Color.Chocolate;
				lblUpdate.Text = "检查失败：" + ex.Message;
			}
			finally
			{
				btnUpdate.Enabled = true;
				btnUpdate.Text = "检查更新";
			}
		};
		Label head = new Label
		{
			Text = "全部功能（鼠标移到列表上自动向下滚动，到底停止；滚轮可上下翻看）",
			Font = new Font(UiFont.Name, 9.5f, FontStyle.Bold),
			AutoSize = true,
			Location = new Point(24, 100)
		};
		// 「全部功能」滚动区（高 270），下方紧跟数据文件夹、检查更新与确定 —— 不留大块空白（2026-12-25）。
		ScrollList scrollList = new ScrollList(Features)
		{
			Location = new Point(24, 124),
			Size = new Size(512, 270)
		};
		Label label3 = new Label
		{
			Text = "数据文件夹：" + Paths.Dir,
			ForeColor = UiTheme.P.Label2,
			AutoEllipsis = true,
			Location = new Point(24, 404),
			Size = new Size(512, 20)
		};
		Button button = new Button
		{
			Text = "确定",
			Location = new Point(456, 466),
			Size = new Size(80, 30)
		};
		button.Click += (object? _, EventArgs _) =>
		{
			Close();
		};
		AcceptButton = button;
		CancelButton = button;
		Controls.AddRange(new Control[10] { logo, title, label, label2, head, scrollList, label3, btnUpdate, lblUpdate, button });
		Disposed += (object? _, EventArgs _) =>
		{
			try
			{
				logo.Image?.Dispose();
				title.Font.Dispose();
				head.Font.Dispose();
				// 不释放 Icon：它来自 YunCal.Environment.AppIcon 的独立副本/共享缓存，
				// Dispose 会让后续窗口 Show() 抛 ObjectDisposedException（日程窗口打不开）。
			}
			catch
			{
			}
		};
	}

	private void OpenReleaseLink(object? sender, EventArgs e)
	{
		try
		{
			string url = (sender as Label)?.Tag as string ?? "";
			if (string.IsNullOrEmpty(url)) url = "https://github.com/rwxpc/RWX-Calendar/releases/latest";
			UpdateChecker.OpenUrl(url);
		}
		catch { }
	}
	public void ApplyUiTheme()
	{
		UiPalette p = UiTheme.P;
		BackColor = p.Bg;
		foreach (Control c in Controls) if (c is Panel) c.BackColor = p.Group;
		Invalidate(true);
	}
}

/// <summary>
/// 最新版检查：查询 GitHub 仓库 rwxpc/RWX-Calendar 的 Releases / Tags / 仓库信息，
/// 返回最新版本号、发布页链接与失败原因。纯 HTTP，不依赖额外库。
/// </summary>
public static class UpdateChecker
{
	public const string Repo = "rwxpc/RWX-Calendar";
	public const string RepoUrl = "https://github.com/rwxpc/RWX-Calendar";
	public const string ReleasesUrl = "https://github.com/rwxpc/RWX-Calendar/releases";

	// 「仓库不存在」判定只认 GitHub 返回的明确文案；其余 404（网关/代理转发错误等）一律按网络错误处理，
	// 避免把「连不上」误报成「仓库尚未创建」（2026-12-25 用户反馈：明明仓库已建好仍提示未创建）。
	private static bool IsRepoNotFound(string body, int code)
	{
		if (code != 404) return false;
		if (string.IsNullOrEmpty(body)) return false;
		return body.Contains("Not Found") || body.Contains("Not found") || body.Contains("Repository not found") || body.Contains("找不到");
	}

	/// <summary>带状态码的 GET（用 SocketsHttpHandler 直连，不受系统代理/WinHTTP 设置干扰）。</summary>
	private static async Task<(int code, string body)> GetAsync(string url, int timeoutSec)
	{
#if NET48
		using var handler = new System.Net.Http.HttpClientHandler
		{
			AllowAutoRedirect = true,
			AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
			UseProxy = false
		};
#else
		using var handler = new System.Net.Http.SocketsHttpHandler
		{
			AllowAutoRedirect = true,
			AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
			ConnectTimeout = TimeSpan.FromSeconds(timeoutSec),
			PooledConnectionLifetime = TimeSpan.FromMinutes(2),
			UseProxy = false
		};
#endif
		using var cli = new System.Net.Http.HttpClient(handler) { Timeout = TimeSpan.FromSeconds(timeoutSec) };
		cli.DefaultRequestHeaders.UserAgent.ParseAdd("RWXCalendar/" + (AboutForm.Version ?? "0"));
		cli.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
		try
		{
			using System.Net.Http.HttpResponseMessage resp = await cli.GetAsync(url);
			string body = await resp.Content.ReadAsStringAsync();
			return ((int)resp.StatusCode, body);
		}
		catch (Exception ex)
		{
			return (-1, ex.GetType().Name + ": " + ex.Message);
		}
	}

	/// <summary>依次用「最新 Release → 全部 Release 列表 → Tags 列表 → 仓库信息」，任何一个成功即返回。</summary>
	public static async Task<(string latest, string url, string note)> CheckAsync()
	{
		string lastErr = "";
		bool apiReachable = false;
		int lastCode = -1;
		try
		{
			// 1) 最新 Release（tag_name 如 v1.0.4）
			var (code, body) = await GetAsync("https://api.github.com/repos/" + Repo + "/releases/latest", 12);
			lastCode = code;
			if (code == 200)
			{
				apiReachable = true;
				(string tag, string html) = ParseTagAndUrl(body);
				if (tag.Length > 0) return (Normalize(tag), html.Length > 0 ? html : ReleasesUrl, "");
			}
			else
			{
				lastErr = code > 0 ? body : "code=" + code + " " + body;
				if (IsRepoNotFound(body, code)) return ("", RepoUrl, "仓库尚未创建或暂无发布（rwxpc/RWX-Calendar）");
			}
			// 2) 全部 Release（取 tag_name 最大）
			(code, body) = await GetAsync("https://api.github.com/repos/" + Repo + "/releases?per_page=30", 12);
			lastCode = code;
			if (code == 200)
			{
				apiReachable = true;
				string best = "";
				string url = ReleasesUrl;
				foreach (System.Text.Json.JsonElement e in System.Text.Json.JsonDocument.Parse(body).RootElement.EnumerateArray())
				{
					string tag = e.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
					if (tag.Length == 0) continue;
					if (best.Length == 0 || Compare(tag, best) > 0)
					{
						best = tag;
						url = e.TryGetProperty("html_url", out var u) ? (u.GetString() ?? ReleasesUrl) : ReleasesUrl;
					}
				}
				if (best.Length > 0) return (Normalize(best), url, "");
			}
			else
			{
				lastErr = body;
			}
			// 3) Tags 列表（取版本号最大的）
			(code, body) = await GetAsync("https://api.github.com/repos/" + Repo + "/tags?per_page=50", 12);
			lastCode = code;
			if (code == 200)
			{
				apiReachable = true;
				string best = "";
				foreach (System.Text.Json.JsonElement e in System.Text.Json.JsonDocument.Parse(body).RootElement.EnumerateArray())
				{
					string tag = e.TryGetProperty("name", out var t) ? (t.GetString() ?? "") : "";
					if (tag.Length == 0) continue;
					if (best.Length == 0 || Compare(tag, best) > 0) best = tag;
				}
				if (best.Length > 0) return (Normalize(best), RepoUrl + "/tags", "");
			}
			else
			{
				lastErr = body;
			}
			// 4) 仓库信息：能访问但还没有任何 Release/Tag → 视为当前仓库最新
			(code, body) = await GetAsync("https://api.github.com/repos/" + Repo, 12);
			lastCode = code;
			if (code == 200) return (AboutForm.Version ?? "", RepoUrl, "仓库暂无 Release/Tag");
			if (IsRepoNotFound(body, code)) return ("", RepoUrl, "仓库尚未创建或暂无发布（rwxpc/RWX-Calendar）");
			lastErr = body;
			// 5) API 不通（被墙/代理拦截）：退回网页 HTML 抓取 releases 页
			var (wcode, wbody) = await GetAsync(ReleasesUrl, 12);
			if (wcode == 200)
			{
				string? tag = ExtractLatestTagFromHtml(wbody);
				if (!string.IsNullOrEmpty(tag)) return (Normalize(tag), ReleasesUrl, "");
			}
			return ("", RepoUrl, ShortErr(lastErr, lastCode, apiReachable));
		}
		catch (Exception ex)
		{
			return ("", RepoUrl, ShortErr(ex.GetType().Name + ": " + ex.Message, lastCode, apiReachable));
		}
	}

	/// <summary>从 releases 页面 HTML 里找最新 tag（/releases/tag/vX.Y.Z）。</summary>
	private static string ExtractLatestTagFromHtml(string html)
	{
		if (string.IsNullOrEmpty(html)) return "";
		string best = "";
		try
		{
			foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(html, @"/releases/tag/([vV]?\d+(?:\.\d+){0,3})"))
			{
				string tag = m.Groups[1].Value;
				if (best.Length == 0 || Compare(tag, best) > 0) best = tag;
			}
		}
		catch { }
		return best;
	}

	private static string ShortErr(string e, int code = -1, bool apiReachable = false)
	{
		if (string.IsNullOrEmpty(e)) return "网络不可用";
		if (e.Contains("仓库尚未创建")) return "仓库尚未创建或暂无发布（rwxpc/RWX-Calendar）";
		if (e.Contains("timed out") || e.Contains("Timeout") || e.Contains("超时") || e.Contains("TaskCanceled")) return "连接超时，无法访问 GitHub（请检查网络/代理）";
		if (code == 403 || code == 429 || e.Contains("403") || e.Contains("429")) return "请求过多，请稍后再试";
		if (code == 502 || code == 503 || code == 407 || code == 504 || e.Contains("502") || e.Contains("proxy") || e.Contains("Proxy")) return "网络代理/网关异常，无法连接 GitHub";
		if (e.Contains("NameResolution") || e.Contains("No such host") || e.Contains("Name or service not known")) return "无法解析 api.github.com（请检查 DNS/网络）";
		if (code < 0 && e.StartsWith("code=")) return "网络不可用：" + e.Substring(0, Math.Min(30, e.Length));
		return e.Length > 48 ? e.Substring(0, 48) + "…" : e;
	}

	private static (string tag, string url) ParseTagAndUrl(string body)
	{
		using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(body);
		string tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
		string url = doc.RootElement.TryGetProperty("html_url", out var u) ? (u.GetString() ?? "") : "";
		return (tag, url);
	}

	/// <summary>去掉前缀 v，只留版本号。</summary>
	public static string Normalize(string tag)
	{
		string s = (tag ?? "").Trim();
		if (s.Length > 0 && (s[0] == 'v' || s[0] == 'V')) s = s.Substring(1);
		return s;
	}

	/// <summary>版本比较：返回 a 与 b 的大小关系（支持 1.0.3 / 1.2 / v2.0.0）。</summary>
	public static int Compare(string a, string b)
	{
		int[] x = Parts(a), y = Parts(b);
		for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
		{
			int xi = i < x.Length ? x[i] : 0;
			int yi = i < y.Length ? y[i] : 0;
			if (xi != yi) return xi > yi ? 1 : -1;
		}
		return 0;
	}

	public static bool IsNewer(string remote, string local) => Compare(remote, local) > 0;

	private static int[] Parts(string v)
	{
		string s = Normalize(v);
		int cut = s.IndexOfAny(new[] { '-', '+', ' ' });
		if (cut >= 0) s = s.Substring(0, cut);
		string[] sp = s.Split('.');
		int[] arr = new int[Math.Max(1, sp.Length)];
		for (int i = 0; i < sp.Length && i < arr.Length; i++)
		{
			int n = 0;
			foreach (char c in sp[i])
			{
				if (c < '0' || c > '9') break;
				n = n * 10 + (c - '0');
			}
			arr[i] = n;
		}
		return arr;
	}

	/// <summary>用系统默认浏览器打开网址。</summary>
	public static void OpenUrl(string url)
	{
		try
		{
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = url, UseShellExecute = true });
		}
		catch { }
	}

}
