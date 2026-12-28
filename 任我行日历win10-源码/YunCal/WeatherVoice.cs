using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace YunCal;

public static class WeatherVoice
{
	private sealed class LiveBgm : ISampleProvider
	{
		private static LiveBgm _current;

		private readonly short[] _bgm;

		private readonly WaveOutEvent _out;

		private long _pos;

		private volatile short[] _voice;

		private long _vStart = -1L;

		private long _end = -1L;

		private volatile bool _stopping;

		private const float Intro = 0.55f;

		private const float Duck = 0.16f;

		private const float After = 0.4f;

		private static readonly int R = 11025;

		private static readonly int Fo = 35280;

		private static readonly int Tail = 57330;

		private static readonly int MinIntro = 26460;

		private static readonly int Wait = 661500;

		public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(22050, 1);

		private LiveBgm(short[] bgm)
		{
			//IL_002f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0034: Unknown result type (might be due to invalid IL or missing references)
			//IL_003f: Unknown result type (might be due to invalid IL or missing references)
			//IL_004b: Expected Obj, but got Unknown
			_bgm = bgm;
			_out = new WaveOutEvent
			{
				DesiredLatency = 150,
				NumberOfBuffers = 3
			};
			WaveExtensionMethods.Init((IWavePlayer)(object)_out, (ISampleProvider)(object)this, false);
		}

		public static LiveBgm Start()
		{
			Chime.StopBroadcast();
			short[] array = LoadBgm();
			if (array == null || array.Length == 0)
			{
				return null;
			}
			LiveBgm l = new LiveBgm(array);
			_current = l;
			Chime.LiveStop = StopCurrent;
			Chime.LiveBusy = () => _current != null;
			l._out.PlaybackStopped += (object? _, StoppedEventArgs _) =>
			{
				try
				{
					l._out.Dispose();
				}
				catch
				{
				}
				if (_current == l)
				{
					_current = null;
				}
			};
			l._out.Play();
			return l;
		}

		private static void StopCurrent()
		{
			LiveBgm current = _current;
			_current = null;
			current?.Kill();
		}

		private void Kill()
		{
			_stopping = true;
			try
			{
				_out.Stop();
			}
			catch
			{
			}
		}

		public void SetVoice(short[] v)
		{
			lock (this)
			{
				if (!_stopping)
				{
					_vStart = Math.Max(Interlocked.Read(in _pos) + R + 4410, MinIntro);
					_voice = v;
					_end = _vStart + v.Length + Tail;
				}
			}
		}

		public void Stop()
		{
			lock (this)
			{
				if (_end < 0 || _end > _pos + Fo)
				{
					_end = _pos + Fo;
				}
				_voice = null;
			}
		}

		public int Read(float[] buf, int off, int count)
		{
			if (_stopping)
			{
				return 0;
			}
			long vStart;
			long end;
			short[] voice;
			lock (this)
			{
				vStart = _vStart;
				end = _end;
				voice = _voice;
			}
			if (end < 0 && _pos > Wait)
			{
				lock (this)
				{
					_end = _pos + Fo;
					end = _end;
				}
			}
			int i;
			for (i = 0; i < count; i++)
			{
				long num = _pos + i;
				if (end >= 0 && num >= end)
				{
					break;
				}
				float num2;
				if (vStart < 0)
				{
					num2 = 0.55f;
				}
				else
				{
					long num3 = vStart + (voice?.Length ?? 0);
					if (num < vStart - R)
					{
						num2 = 0.55f;
					}
					else if (num < vStart)
					{
						num2 = 0.55f - 0.39000002f * (float)(num - vStart + R) / (float)R;
					}
					else if (num < num3)
					{
						num2 = 0.16f;
					}
					else
					{
						num2 = ((num < num3 + R) ? (0.16f + 0.24000001f * (float)(num - num3) / (float)R) : 0.4f);
					}
				}
				if (num < 5512)
				{
					num2 *= (float)num / 5512f;
				}
				if (end >= 0 && num >= end - Fo)
				{
					num2 *= Math.Max(0f, (float)(end - num) / (float)Fo);
				}
				float num4 = (float)_bgm[num % _bgm.Length] / 32768f * num2;
				if (voice != null && num >= vStart && num < vStart + voice.Length)
				{
					num4 += (float)voice[num - vStart] / 32768f * 0.95f;
				}
				buf[off + i] = num4;
			}
			Interlocked.Add(ref _pos, i);
			return i;
		}
	}

	private const int Rate = 22050;

	private static int _gen;

	private static int _chimeGen;

	private static readonly string D = "零一二三四五六七八九";

	private static readonly Dictionary<string, string> FestNote = new Dictionary<string, string>
	{
		["春节"] = "农历新年，任我行日历给您拜年了，祝您新春快乐、万事如意",
		["元宵节"] = "有赏花灯、吃元宵、猜灯谜的习俗",
		["龙抬头"] = "有理发、吃春饼的习俗，寓意鸿运当头",
		["端午节"] = "有吃粽子、赛龙舟、挂艾草的习俗",
		["七夕"] = "又称乞巧节，是中国传统的情人节",
		["中元节"] = "民间有祭祖、追思先人的习俗",
		["中秋节"] = "有赏月、吃月饼的习俗，祝您花好月圆、阖家团圆",
		["重阳节"] = "有登高、赏菊、敬老的习俗，别忘了问候家中长辈",
		["腊八节"] = "有喝腊八粥的习俗，过了腊八就是年",
		["小年"] = "有祭灶、扫尘的习俗，年味越来越浓了",
		["除夕"] = "辞旧迎新，记得和家人吃年夜饭、守岁",
		["元旦"] = "新年伊始，祝您新年快乐",
		["情人节"] = "祝有情人终成眷属",
		["妇女节"] = "向女同胞们致以节日的祝福",
		["植树节"] = "种下一棵树，收获一片绿",
		["愚人节"] = "开玩笑也要注意分寸哦",
		["劳动节"] = "向所有劳动者致敬",
		["青年节"] = "祝青年朋友们节日快乐",
		["儿童节"] = "祝小朋友们节日快乐",
		["建党节"] = "是中国共产党成立纪念日",
		["建军节"] = "是中国人民解放军建军纪念日",
		["教师节"] = "向辛勤的老师们致以节日的问候",
		["国庆节"] = "祝伟大祖国繁荣昌盛",
		["平安夜"] = "祝您平平安安",
		["圣诞节"] = "祝您圣诞快乐",
		["母亲节"] = "别忘了向妈妈说一声谢谢",
		["父亲节"] = "别忘了给爸爸打个电话",
		["感恩节"] = "感谢身边每一个温暖的人"
	};

	private static readonly Dictionary<string, string> TermNote = new Dictionary<string, string>
	{
		["小寒"] = "开始进入一年中最寒冷的时段，注意防寒保暖",
		["大寒"] = "是一年中最冷的时候，注意保暖",
		["立春"] = "春天开始了，万物复苏",
		["雨水"] = "降水开始增多，气温回升",
		["惊蛰"] = "春雷始鸣，万物萌动",
		["春分"] = "昼夜平分，春意正浓",
		["清明"] = "气清景明，是踏青扫墓的时节",
		["谷雨"] = "雨生百谷，是春季最后一个节气",
		["立夏"] = "夏天开始了，气温逐渐升高",
		["小满"] = "夏熟作物籽粒渐满",
		["芒种"] = "是农忙时节，有收有种",
		["夏至"] = "是一年中白天最长的一天",
		["小暑"] = "开始进入炎热时节，注意防暑",
		["大暑"] = "是一年中最热的时候，注意防暑降温",
		["立秋"] = "秋天开始了，但暑热未消",
		["处暑"] = "炎热的暑天即将结束",
		["白露"] = "天气转凉，早晚温差加大",
		["秋分"] = "昼夜平分，秋高气爽",
		["寒露"] = "气温明显下降，注意添衣保暖",
		["霜降"] = "天气渐冷，开始有霜",
		["立冬"] = "冬天开始了，注意防寒",
		["小雪"] = "气温下降，开始降雪",
		["大雪"] = "降雪增多，注意出行安全",
		["冬至"] = "是一年中白天最短的一天，北方吃饺子，南方吃汤圆"
	};

	private static readonly LinkedList<KeyValuePair<string, byte[]>> _cache = new LinkedList<KeyValuePair<string, byte[]>>();

	private static readonly object _cacheLock = new object();

	private static readonly HashSet<string> _prefetching = new HashSet<string>();

	public static readonly string[] EdgeVoices = new string[4] { "zh-CN-XiaoxiaoNeural", "zh-CN-XiaoyiNeural", "zh-CN-YunxiNeural", "zh-CN-YunjianNeural" };

	// 统一使用 Windows 内置中文语音（SAPI zh-CN），不再依赖联网「真人语音」或内置录音
	public static readonly string[] BroadcastVoices = new string[2] { "中文语音（Windows 慧慧，推荐）", "中文语音（Windows 系统默认）" };

	private static short[] _bgm;

	private static string _bgmFile = "";

	private static int _bgmVol = 100;

	private static string _bgmKey;

	private static short[] _bgmCache;

	private static Timer _bgmTimer;

	private static readonly object _bgmLock = new object();

	public static void Cancel()
	{
		_gen++;
		_chimeGen++;
		Chime.Stop();
	}

	public static string Cn(int n)
	{
		if (n < 0)
		{
			return "零下" + Cn(-n);
		}
		char reference;
		if (n < 10)
		{
			reference = D[n];
			return reference.ToString();
		}
		if (n < 20)
		{
			string text;
			if (n % 10 <= 0)
			{
				text = "";
			}
			else
			{
				reference = D[n % 10];
				text = reference.ToString();
			}
			return "十" + text;
		}
		char reference2;
		char reference3;
		if (n < 100)
		{
			reference = D[n / 10];
			ReadOnlySpan<char> readOnlySpan = new ReadOnlySpan<char>(in reference);
			reference2 = '十';
			ReadOnlySpan<char> readOnlySpan2 = new ReadOnlySpan<char>(in reference2);
			string text2;
			if (n % 10 <= 0)
			{
				text2 = "";
			}
			else
			{
				reference3 = D[n % 10];
				text2 = reference3.ToString();
			}
			return string.Concat(readOnlySpan, readOnlySpan2, text2);
		}
		if (n < 1000)
		{
			reference2 = D[n / 100];
			ReadOnlySpan<char> readOnlySpan3 = new ReadOnlySpan<char>(in reference2);
			reference = '百';
			ReadOnlySpan<char> readOnlySpan4 = new ReadOnlySpan<char>(in reference);
			string text3;
			if (n % 100 != 0)
			{
				if (n % 100 >= 10)
				{
					text3 = ((n % 100 < 20) ? "一" : "") + Cn(n % 100);
				}
				else
				{
					reference3 = '零';
					text3 = string.Concat(new ReadOnlySpan<char>(in reference3), new ReadOnlySpan<char>(D[n % 10]));
				}
			}
			else
			{
				text3 = "";
			}
			return string.Concat(readOnlySpan3, readOnlySpan4, text3);
		}
		return n.ToString();
	}

	private static string T(double t)
	{
		return Cn((int)Math.Round(t));
	}

	private static string Range(WeatherDay d)
	{
		if (Math.Round(d.Min) != Math.Round(d.Max))
		{
			return T(d.Min) + "到" + T(d.Max) + "度";
		}
		return T(d.Max) + "度";
	}

	private static string DateCn(DateTime d)
	{
		return Cn(d.Month) + "月" + Cn(d.Day) + "日";
	}

	private static string Label(DateTime d)
	{
		return (d.Date - DateTime.Today).Days switch
		{
			2 => "后天", 
			1 => "明天", 
			0 => "今天", 
			_ => Lunar.WeekNamesLong[(int)d.DayOfWeek], 
		};
	}

	private static string WindCn(double dir, double kmh)
	{
		if (kmh < 0.0)
		{
			return "";
		}
		int num = Weather.WindLevel(kmh);
		string text = Weather.DirText(dir);
		if (num <= 1)
		{
			return "微风";
		}
		return ((text == "") ? "风力" : text) + Cn(num) + "级";
	}

	private static string Place(CityWx c)
	{
		if (!string.IsNullOrWhiteSpace(c.Name))
		{
			return c.Name;
		}
		return "";
	}

	private static WeatherDay TodayOf(CityWx c)
	{
		return c.Days.FirstOrDefault((WeatherDay x) => x.Date.Date == DateTime.Today) ?? c.Days.FirstOrDefault();
	}

	private static string Tip(CityWx c, WeatherDay d)
	{
		WxKind wxKind = Weather.Kind(d.Code);
		string text = wxKind switch
		{
			WxKind.Thunder => "有雷雨，出门记得带伞，尽量避免户外活动", 
			WxKind.Snow => "有降雪，路面湿滑，出行注意安全", 
			_ => (d.Rain >= 50.0 || wxKind == WxKind.Rain) ? "出门记得带伞" : ((d.Max >= 35.0) ? "天气炎热，注意防暑降温" : ((d.Min <= 0.0) ? "天气寒冷，注意防寒保暖" : ((Weather.WindLevel(d.Wind) >= 6) ? "风力较大，注意防风" : ((c.IsMain && Air.Ok && Air.Aqi > 150) ? "空气质量较差，外出最好戴口罩" : ((d.Max - d.Min >= 10.0) ? "早晚温差大，注意适时增减衣物" : ((c.UvMax >= 7.0) ? "紫外线较强，外出注意防晒" : "")))))), 
		};
		if (!(text == ""))
		{
			return "任我行日历提醒您，" + text + "。";
		}
		return "";
	}

	private static string AlertText(CityWx c)
	{
		if (!c.IsMain || Alerts.Active.Count == 0)
		{
			return "";
		}
		List<string> values = (from a in Alerts.Active.Take(3)
			select a.Title.Replace("（距你约", "，距离约").Replace("公里）", "公里")).ToList();
		return string.Join("；", values) + "，请注意防范。";
	}

	private static string DaySentence(WeatherDay d, bool label = true)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (label)
		{
			stringBuilder.Append(Label(d.Date)).Append("，");
			List<string> list = Lunar.Festivals(d.Date);
			if (list.Count > 0)
			{
				stringBuilder.Append(string.Join("、", list)).Append("，");
			}
		}
		stringBuilder.Append(Weather.Text(d.Code)).Append("，").Append(Range(d));
		string text = WindCn(d.WindDir, d.Wind);
		if (text != "")
		{
			stringBuilder.Append("，").Append(text);
		}
		return stringBuilder.ToString();
	}

	private static string TimeCn(string hhmm)
	{
		if (!TimeSpan.TryParse(hhmm, out var result))
		{
			return "";
		}
		int hours = result.Hours;
		int minutes = result.Minutes;
		string text;
		if (hours < 6)
		{
			text = "凌晨";
		}
		else if (hours < 12)
		{
			text = "上午";
		}
		else if (hours < 13)
		{
			text = "中午";
		}
		else
		{
			text = ((hours < 18) ? "下午" : "晚上");
		}
		int num = ((hours > 12) ? (hours - 12) : hours);
		string text2 = ((num == 2) ? "两" : Cn(num));
		string text3;
		if (minutes != 0)
		{
			if (minutes == 30)
			{
				text3 = "半";
			}
			else
			{
				text3 = ((minutes < 10) ? ("零" + Cn(minutes) + "分") : (Cn(minutes) + "分"));
			}
		}
		else
		{
			text3 = "";
		}
		return text + text2 + "点" + text3;
	}

	private static string ScheduleText(DateTime day, bool isToday)
	{
		List<CalEvent> list = EventStore.On(day);
		if (list.Count == 0)
		{
			return "";
		}
		string text = (isToday ? "今天" : "这天") + ((list.Count == 1) ? "您有一项日程：" : ("您有" + Cn(list.Count) + "项日程："));
		IEnumerable<string> values = list.Select((CalEvent e) => (string.IsNullOrEmpty(e.Time) ? "全天，" : (TimeCn(e.Time) + "，")) + e.Title.Trim());
		return text + string.Join("；", values) + "。";
	}

	private static string FestivalText(DateTime day, bool isToday)
	{
		string text = (isToday ? "今天" : "这天");
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string item in Lunar.Festivals(day))
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(1, 2, stringBuilder2);
			handler.AppendFormatted(text);
			handler.AppendLiteral("是");
			handler.AppendFormatted(item);
			stringBuilder3.Append(ref handler).Append(FestNote.TryGetValue(item, out string value) ? ("，" + value) : "").Append("。");
		}
		string text2 = Lunar.SolarTerm(day);
		if (!string.IsNullOrEmpty(text2))
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 2, stringBuilder2);
			handler.AppendFormatted(text);
			handler.AppendLiteral("是");
			handler.AppendFormatted(text2);
			handler.AppendLiteral("节气");
			stringBuilder4.Append(ref handler).Append(TermNote.TryGetValue(text2, out string value2) ? ("，" + value2) : "").Append("。");
		}
		Holidays.Info info = Holidays.Get(day);
		if (info != null)
		{
			if (info.OffDay)
			{
				DateTime dateTime = day.Date;
				while (true)
				{
					Holidays.Info info2 = Holidays.Get(dateTime.AddDays(-1.0));
					if ((object)info2 == null || !info2.OffDay || !(info2.Name == info.Name))
					{
						break;
					}
					dateTime = dateTime.AddDays(-1.0);
				}
				DateTime dateTime2 = day.Date;
				while (true)
				{
					Holidays.Info info3 = Holidays.Get(dateTime2.AddDays(1.0));
					if ((object)info3 == null || !info3.OffDay || !(info3.Name == info.Name))
					{
						break;
					}
					dateTime2 = dateTime2.AddDays(1.0);
				}
				int n = (day.Date - dateTime).Days + 1;
				int num = (dateTime2 - dateTime).Days + 1;
				stringBuilder.Append((num > 1) ? $"{text}是{info.Name}假期第{Cn(n)}天，假期共{Cn(num)}天。" : (text + info.Name + "放假一天。"));
			}
			else
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 2, stringBuilder2);
				handler.AppendFormatted(text);
				handler.AppendLiteral("是");
				handler.AppendFormatted(info.Name);
				handler.AppendLiteral("调休上班日，别忘了上班。");
				stringBuilder5.Append(ref handler);
			}
		}
		return stringBuilder.ToString();
	}

	private static string Greeting(DateTime t)
	{
		if (t.Hour >= 5)
		{
			if (t.Hour >= 11)
			{
				if (t.Hour >= 13)
				{
					if (t.Hour >= 18)
					{
						return "晚上好";
					}
					return "下午好";
				}
				return "中午好";
			}
			return "早上好";
		}
		return "夜深了";
	}

	public static string Script(CityWx c, int future)
	{
		if (c == null || !c.Ok || c.Days.Count == 0)
		{
			return "";
		}
		DateTime now = DateTime.Now;
		WeatherDay weatherDay = TodayOf(c);
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(5, 3, stringBuilder2);
		handler.AppendFormatted(Greeting(now));
		handler.AppendLiteral("！今天是");
		handler.AppendFormatted(DateCn(now));
		handler.AppendLiteral("，");
		handler.AppendFormatted(Lunar.WeekNamesLong[(int)now.DayOfWeek]);
		stringBuilder3.Append(ref handler);
		if (Lunar.InRange(now))
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
			handler.AppendLiteral("，农历");
			handler.AppendFormatted(Lunar.Get(now));
			stringBuilder4.Append(ref handler);
		}
		stringBuilder.Append("。");
		if (future >= 0)
		{
			stringBuilder.Append(FestivalText(DateTime.Today, isToday: true));
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder2);
		handler.AppendLiteral("任我行日历为您播报");
		handler.AppendFormatted(Place(c));
		handler.AppendLiteral("天气。");
		stringBuilder5.Append(ref handler);
		if (future >= 0)
		{
			stringBuilder.Append("今天").Append(DaySentence(weatherDay, label: false)).Append("。");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder2);
			handler.AppendLiteral("现在气温");
			handler.AppendFormatted(T(c.Temp));
			handler.AppendLiteral("度");
			stringBuilder6.Append(ref handler);
			if (c.IsMain && Air.Ok)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder7 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder2);
				handler.AppendLiteral("，空气质量");
				handler.AppendFormatted(Air.Level(Air.Aqi));
				stringBuilder7.Append(ref handler);
			}
			stringBuilder.Append("。");
			if (weatherDay.Rain >= 40.0)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder8 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(8, 1, stringBuilder2);
				handler.AppendLiteral("降水概率百分之");
				handler.AppendFormatted(Cn((int)Math.Round(weatherDay.Rain)));
				handler.AppendLiteral("。");
				stringBuilder8.Append(ref handler);
			}
			stringBuilder.Append(AlertText(c));
			if (c.IsMain)
			{
				stringBuilder.Append(ScheduleText(DateTime.Today, isToday: true));
			}
		}
		int num = Math.Abs(future);
		if (num > 0)
		{
			List<WeatherDay> list = c.Days.Where((WeatherDay x) => x.Date.Date > DateTime.Today).Take(num).ToList();
			if (list.Count > 0)
			{
				stringBuilder.Append(string.Join("；", list.Select((WeatherDay d) => DaySentence(d)))).Append("。");
			}
		}
		if (future < 0)
		{
			stringBuilder.Append(AlertText(c));
		}
		stringBuilder.Append(Tip(c, (future >= 0) ? weatherDay : (c.Days.FirstOrDefault((WeatherDay x) => x.Date.Date > DateTime.Today) ?? weatherDay)));
		stringBuilder.Append("祝您生活愉快！");
		return stringBuilder.ToString();
	}

	public static string OneDay(CityWx c, WeatherDay d)
	{
		string text = $"{Place(c)}{Label(d.Date)}，{DateCn(d.Date)}，{DaySentence(d, label: false)}";
		if (d.Rain >= 40.0)
		{
			text = text + "，降水概率百分之" + Cn((int)Math.Round(d.Rain));
		}
		return text + "。" + FestivalText(d.Date, d.Date == DateTime.Today) + (c.IsMain ? ScheduleText(d.Date, d.Date == DateTime.Today) : "") + Tip(c, d);
	}

	public static string Brief()
	{
		if (!Weather.Ok)
		{
			return "";
		}
		string text = "现在气温" + T(Weather.Temp) + "度，" + Weather.Text(Weather.Code);
		WeatherDay weatherDay = TodayOf(Weather.Main);
		if (weatherDay != null && weatherDay.Rain >= 50.0)
		{
			text += "，出门记得带伞";
		}
		return text + "。";
	}

	public static void Speak(AppSettings s, string text, bool music = true, byte[] prefixWav = null)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			text = "暂无天气数据，请稍后再试。";
		}
		SetBgm(s.BgmFile, s.BgmVolume);
		bool chime = prefixWav != null;
		int gen = ((!chime) ? (++_gen) : (++_chimeGen));
		SynchronizationContext ui = SynchronizationContext.Current;
		int bv = Math.Clamp(s.BroadcastVoice, 0, BroadcastVoices.Length - 1);
		bool sapi = bv == BroadcastVoices.Length - 1;
		if (sapi && (!music || !s.WeatherMusic))
		{
			if (chime)
			{
				Chime.Play cp = Chime.PlayChimeWav(prefixWav);
				Interlocked.Increment(ref Chime.ChimePending);
				Task.Run(() =>
				{
					cp?.WaitDone(60000);
					Thread.Sleep(200);
					OnUi(() =>
					{
						try
						{
							Chime.Speak(text, chime: true);
						}
						finally
						{
							Interlocked.Decrement(ref Chime.ChimePending);
						}
					});
				});
				return;
			}
			Task.Run(() =>
			{
				Chime.WaitForBroadcast(90);
				OnUi(() =>
				{
					Chime.StopBroadcast();
					Chime.Speak(text);
				});
			});
			return;
		}
		Chime.Play prefixPlay = null;
		if (chime)
		{
			prefixPlay = Chime.PlayChimeWav(prefixWav);
			Interlocked.Increment(ref Chime.ChimePending);
		}
		bool useMusic = music && s.WeatherMusic;
		string key = bv + "|" + text;
		byte[] cached = (chime ? null : CacheGet(key));
		LiveBgm live = null;
		if (((cached == null && !chime) & useMusic) && !Chime.ChimeBusy && !Chime.QueueBusy)
		{
			try
			{
				live = LiveBgm.Start();
			}
			catch (Exception e)
			{
				Program.Log(e);
				live = null;
			}
		}
		Task.Run(() =>
		{
			byte[] wav = null;
			byte[] array = cached;
			try
			{
				if (array == null)
				{
					array = SynthVoice(bv, sapi, text, useMusic);
					if (array != null && !chime)
					{
						CachePut(key, array);
					}
				}
				if (live != null)
				{
					if (!Cur())
					{
						live.Stop();
					}
					else if (array != null)
					{
						live.SetVoice(Pcm(array, out var _));
					}
					else
					{
						live.Stop();
						OnUi(() =>
						{
							Chime.Speak(text);
						});
					}
					return;
				}
				if (array != null && Cur())
				{
					wav = (useMusic ? Mix(array) : Wrap(array, 0));
				}
			}
			catch (Exception e2)
			{
				Program.Log(e2);
				live?.Stop();
			}
			if (chime)
			{
				prefixPlay?.WaitDone(60000);
				Thread.Sleep(250);
				if (!Cur())
				{
					Interlocked.Decrement(ref Chime.ChimePending);
				}
				else
				{
					OnUi(() =>
					{
						try
						{
							if (wav != null)
							{
								Chime.PlayChimeWav(wav);
							}
							else
							{
								Chime.Speak(text, chime: true);
							}
						}
						finally
						{
							Interlocked.Decrement(ref Chime.ChimePending);
						}
					});
				}
			}
			else
			{
				Chime.WaitForBroadcast(90);
				if (Cur())
				{
					OnUi(() =>
					{
						if (wav != null)
						{
							Chime.PlayWav(wav);
						}
						else
						{
							Chime.StopBroadcast();
							Chime.Speak(text);
						}
					});
				}
			}
		});
		bool Cur()
		{
			if (!chime)
			{
				return gen == _gen;
			}
			return gen == _chimeGen;
		}
		void OnUi(Action a)
		{
			if (ui != null)
			{
				ui.Post((object? _) =>
				{
					a();
				}, null);
			}
			else
			{
				a();
			}
		}
	}

	public static byte[] RenderSpeech(AppSettings s, string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		int num = Math.Clamp(s.BroadcastVoice, 0, BroadcastVoices.Length - 1);
		bool sapi = num == BroadcastVoices.Length - 1;
		string key = "r|" + num + "|" + text;
		byte[] array = CacheGet(key);
		if (array != null)
		{
			return Wrap(array, 0);
		}
		byte[] array2 = SynthVoice(num, sapi, text, useMusic: false);
		if (array2 == null)
		{
			return null;
		}
		CachePut(key, array2);
		return Wrap(array2, 0);
	}

	private static byte[] SynthVoice(int bv, bool sapi, string text, bool useMusic)
	{
		// 所有播报统一走中文 SAPI 语音，清晰可懂、无需联网
		return SapiWav(text);
	}

	private static byte[] CacheGet(string key)
	{
		lock (_cacheLock)
		{
			for (LinkedListNode<KeyValuePair<string, byte[]>> linkedListNode = _cache.First; linkedListNode != null; linkedListNode = linkedListNode.Next)
			{
				if (linkedListNode.Value.Key == key)
				{
					_cache.Remove(linkedListNode);
					_cache.AddFirst(linkedListNode);
					return linkedListNode.Value.Value;
				}
			}
		}
		return null;
	}

	private static void CachePut(string key, byte[] voice)
	{
		lock (_cacheLock)
		{
			for (LinkedListNode<KeyValuePair<string, byte[]>> linkedListNode = _cache.First; linkedListNode != null; linkedListNode = linkedListNode.Next)
			{
				if (linkedListNode.Value.Key == key)
				{
					_cache.Remove(linkedListNode);
					break;
				}
			}
			_cache.AddFirst(new KeyValuePair<string, byte[]>(key, voice));
			while (_cache.Count > 6)
			{
				_cache.RemoveLast();
			}
		}
	}

	public static void Prefetch(AppSettings s, string text)
	{
		if (s == null || string.IsNullOrWhiteSpace(text))
		{
			return;
		}
		int bv = Math.Clamp(s.BroadcastVoice, 0, BroadcastVoices.Length - 1);
		if (bv == BroadcastVoices.Length - 1)
		{
			return;
		}
		string key = bv + "|" + text;
		if (CacheGet(key) != null)
		{
			return;
		}
		lock (_cacheLock)
		{
			if (!_prefetching.Add(key))
			{
				return;
			}
		}
		bool music = s.WeatherMusic;
		Task.Run(() =>
		{
			try
			{
				byte[] array = SynthVoice(bv, sapi: false, text, music);
				if (array != null)
				{
					CachePut(key, array);
				}
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
			finally
			{
				lock (_cacheLock)
				{
					_prefetching.Remove(key);
				}
			}
		});
	}

		/// <summary>把数字、时间转成适合中文语音朗读的文本，供 SAPI 直接朗读时复用。</summary>
	public static string ForSpeech(string t) => ForPiper(t);

	private static string ForPiper(string t)
	{
		if (string.IsNullOrEmpty(t)) return "";
		// 时间读成「几点几分几秒」，避免中文语音把冒号念成「冒号」
		t = Regex.Replace(t, @"\b(\d{1,2}):(\d{2})(?::(\d{2}))?\b", (Match m) =>
		{
			int h = int.Parse(m.Groups[1].Value);
			int mi = int.Parse(m.Groups[2].Value);
			string s = Cn(h) + "点" + Cn(mi) + "分";
			if (m.Groups[3].Success) s += Cn(int.Parse(m.Groups[3].Value)) + "秒";
			return s;
		});
		return Regex.Replace(t, "\\d+(\\.\\d+)?", (Match m) =>
		{
			string[] array = m.Value.Split('.');
			string text = ((int.TryParse(array[0], out var result) && result < 10000) ? Cn(result) : string.Concat(array[0].Select((char ch) => D[ch - 48])));
			return (array.Length <= 1) ? text : string.Concat(text, "点", string.Concat(array[1].Select((char ch) => D[ch - 48])));
		});
	}

	private static int Dur(byte[] wav)
	{
		short[] array = Pcm(wav, out var rate);
		if (array != null && rate > 0)
		{
			return (int)((long)array.Length * 22050L / rate);
		}
		return 0;
	}

	public static short[] Pcm(byte[] b, out int rate)
	{
		rate = ((b.Length >= 28) ? BitConverter.ToInt32(b, 24) : 0);
		int num;
		for (int i = 12; i + 8 <= b.Length; i += 8 + num + (num & 1))
		{
			num = BitConverter.ToInt32(b, i + 4);
			if (b[i] == 100 && b[i + 1] == 97 && b[i + 2] == 116 && b[i + 3] == 97)
			{
				num = Math.Min(num, b.Length - i - 8);
				short[] array = new short[num / 2];
				Buffer.BlockCopy(b, i + 8, array, 0, array.Length * 2);
				return array;
			}
			if (num < 0)
			{
				break;
			}
		}
		return null;
	}

	private static byte[] ToWav(float[] x)
	{
		MemoryStream memoryStream = new MemoryStream();
		using BinaryWriter binaryWriter = new BinaryWriter(memoryStream, Encoding.ASCII, leaveOpen: true);
		int num = x.Length * 2;
		binaryWriter.Write(Encoding.ASCII.GetBytes("RIFF"));
		binaryWriter.Write(36 + num);
		binaryWriter.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)1);
		binaryWriter.Write(22050);
		binaryWriter.Write(44100);
		binaryWriter.Write((short)2);
		binaryWriter.Write((short)16);
		binaryWriter.Write(Encoding.ASCII.GetBytes("data"));
		binaryWriter.Write(num);
		foreach (float num2 in x)
		{
			binaryWriter.Write((short)Math.Clamp(num2 * 32767f, -32768f, 32767f));
		}
		return memoryStream.ToArray();
	}

	private static byte[] Wrap(byte[] voiceWav, int lead)
	{
		short[] array = Pcm(voiceWav, out var _);
		float[] array2 = new float[lead + ((lead > 0) ? 5512 : 0) + array.Length + 4410];
		int num = lead + ((lead > 0) ? 5512 : 0);
		for (int i = 0; i < array.Length; i++)
		{
			array2[num + i] = (float)array[i] / 32768f;
		}
		return ToWav(array2);
	}

	private static byte[] SapiWav(string text)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected Obj, but got Unknown
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Expected Obj, but got Unknown
		try
		{
			SpeechSynthesizer val = new SpeechSynthesizer();
			try
			{
				// 优先选中文（zh-CN）女声，确保播报清晰可懂
				InstalledVoice val2 = val.GetInstalledVoices()
					.Where((InstalledVoice v) => v.Enabled && v.VoiceInfo.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
					.OrderByDescending((InstalledVoice v) => v.VoiceInfo.Culture.Name.Equals("zh-CN", StringComparison.OrdinalIgnoreCase))
					.FirstOrDefault();
				if (val2 != null)
				{
					val.SelectVoice(val2.VoiceInfo.Name);
				}
				val.Rate = 0;
				val.Volume = 100;
				using MemoryStream memoryStream = new MemoryStream();
				val.SetOutputToAudioStream((Stream)memoryStream, new SpeechAudioFormatInfo(22050, (AudioBitsPerSample)16, (AudioChannel)1));
				val.Speak(ForPiper(text));
				byte[] array = memoryStream.ToArray();
				float[] array2 = new float[array.Length / 2];
				for (int num = 0; num < array2.Length; num++)
				{
					array2[num] = (float)BitConverter.ToInt16(array, num * 2) / 32768f;
				}
				return (array2.Length != 0) ? ToWav(array2) : null;
			}
			finally
			{
				((IDisposable)val)?.Dispose();
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
			return null;
		}
	}

	public static void SetBgm(string file, int volume)
	{
		_bgmFile = file ?? "";
		_bgmVol = Math.Clamp((volume <= 0) ? 100 : volume, 10, 150);
	}

	private static short[] LoadBgm()
	{
		string bgmFile = _bgmFile;
		int bgmVol = _bgmVol;
		string text = bgmFile + "|" + bgmVol + "|" + (File.Exists(bgmFile) ? File.GetLastWriteTimeUtc(bgmFile).Ticks : 0);
		lock (_bgmLock)
		{
			if (text == _bgmKey && _bgmCache != null)
			{
				_bgmTimer?.Change(60000, -1);
				return _bgmCache;
			}
			short[] array = LoadBgmRaw(bgmFile);
			if (array != null && bgmVol != 100)
			{
				short[] array2 = new short[array.Length];
				float num = (float)bgmVol / 100f;
				for (int i = 0; i < array.Length; i++)
				{
					array2[i] = (short)Math.Clamp((float)array[i] * num, -32767f, 32767f);
				}
				array = array2;
			}
			_bgmKey = text;
			_bgmCache = array;
			if (_bgmTimer == null)
			{
				_bgmTimer = new Timer((object? _) =>
				{
					lock (_bgmLock)
					{
						_bgmCache = null;
						_bgmKey = null;
					}
				});
			}
			_bgmTimer.Change(60000, -1);
			return array;
		}
	}

	private static short[] ReadMusic(string f)
	{
		byte[] array = File.ReadAllBytes(f);
		byte[] array2 = (f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? Audio.Mp3ToWav(array, 22050) : array);
		int rate = 0;
		short[] array3 = ((array2 == null) ? null : Pcm(array2, out rate));
		if (array3 == null || array3.Length == 0)
		{
			return null;
		}
		if (rate > 0 && rate != 22050)
		{
			array3 = Resample(array3, rate);
		}
		if (array3.Length > 3969000)
		{
			Array.Resize(ref array3, 3969000);
		}
		int num = 1;
		short[] array4 = array3;
		for (int i = 0; i < array4.Length; i++)
		{
			int num2 = Math.Abs((int)array4[i]);
			if (num2 > num)
			{
				num = num2;
			}
		}
		float num3 = 23592.24f / (float)num;
		if (num3 < 1f || num3 > 1.2f)
		{
			for (int j = 0; j < array3.Length; j++)
			{
				array3[j] = (short)Math.Clamp((float)array3[j] * num3, -32767f, 32767f);
			}
		}
		int num4 = Math.Min(array3.Length / 2, 661);
		for (int k = 0; k < num4; k++)
		{
			float num5 = (float)k / (float)num4;
			array3[k] = (short)((float)array3[k] * num5);
			array3[array3.Length - 1 - k] = (short)((float)array3[array3.Length - 1 - k] * num5);
		}
		return array3;
	}

	public static bool TryMusic(string f, out string error)
	{
		error = null;
		try
		{
			if (ReadMusic(f) != null)
			{
				return true;
			}
			error = "无法读取这个音乐文件";
		}
		catch (Exception ex)
		{
			error = ex.Message;
		}
		return false;
	}

	private static short[] LoadBgmRaw(string custom)
	{
		try
		{
			if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
			{
				try
				{
					short[] array = ReadMusic(custom);
					if (array != null)
					{
						return array;
					}
				}
				catch (Exception ex)
				{
					Program.Log(new Exception("自定义背景音乐读取失败，改用内置伴奏：" + ex.Message));
				}
			}
			string[] array2 = new string[2]
			{
				Paths.Dir,
				AppContext.BaseDirectory
			};
			int i;
			for (i = 0; i < array2.Length; i++)
			{
				string path = array2[i];
				string[] array3 = new string[2] { "bgm.mp3", "bgm.wav" };
				foreach (string path2 in array3)
				{
					string text = Path.Combine(path, path2);
					if (File.Exists(text))
					{
						short[] array4 = ReadMusic(text);
						if (array4 != null)
						{
							return array4;
						}
					}
				}
			}
			using Stream stream = typeof(WeatherVoice).Assembly.GetManifestResourceStream("bgm.mp3");
			if (stream != null)
			{
				using MemoryStream memoryStream = new MemoryStream();
				stream.CopyTo(memoryStream);
				byte[] array5 = Audio.Mp3ToWav(memoryStream.ToArray(), 22050);
				if (array5 != null)
				{
					short[] array6 = Pcm(array5, out i);
					if (array6 != null && array6.Length != 0)
					{
						return array6;
					}
				}
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		return SynthBgm();
	}

	private static short[] Resample(short[] p, int from)
	{
		short[] array = new short[(int)((long)p.Length * 22050L / from)];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = p[Math.Min(p.Length - 1, (int)((long)i * (long)from / 22050))];
		}
		return array;
	}

	private static short[] SynthBgm()
	{
		int num = 12721;
		int num2 = num * 4;
		int num3 = 8;
		int n = num2 * num3;
		int num4 = num / 2;
		float[] x = new float[n];
		Random rnd = new Random(7);
		int[][] array = new int[8][]
		{
			new int[5] { 48, 64, 67, 71, 74 },
			new int[5] { 45, 60, 64, 67, 71 },
			new int[5] { 50, 60, 65, 69, 72 },
			new int[5] { 43, 59, 62, 65, 69 },
			new int[5] { 41, 60, 64, 69, 72 },
			new int[5] { 40, 59, 62, 67, 71 },
			new int[5] { 50, 60, 65, 69, 74 },
			new int[5] { 43, 59, 62, 65, 67 }
		};
		for (int i = 0; i < num3; i++)
		{
			int num5 = i * num2;
			int[] array2 = array[i];
			int[] array3 = new int[2]
			{
				0,
				num + num4
			};
			foreach (int num6 in array3)
			{
				for (int k = 1; k < array2.Length; k++)
				{
					EPiano(num5 + num6 + k * 40, array2[k], 0.055f, num * 2);
				}
			}
			int num7 = array2[0];
			Bass(num5, num7, 0.32f, num - 200);
			Bass(num5 + num + num4, num7 + 7, 0.24f, num4);
			Bass(num5 + num * 2, num7 + 12, 0.22f, num - 200);
			Bass(num5 + num * 3, num7 + ((i % 2 == 0) ? 9 : 5), 0.2f, num - 200);
			for (int l = 0; l < 8; l++)
			{
				Shaker(num5 + l * num4, (l % 2 == 1) ? 0.07f : 0.04f);
			}
		}
		int[,] array4 = new int[36, 2]
		{
			{ 0, 76 },
			{ 2, 79 },
			{ 3, 81 },
			{ 5, 79 },
			{ 6, 76 },
			{ 8, 74 },
			{ 10, 76 },
			{ 11, 72 },
			{ 14, 69 },
			{ 16, 72 },
			{ 18, 74 },
			{ 19, 76 },
			{ 21, 79 },
			{ 22, 81 },
			{ 24, 79 },
			{ 26, 76 },
			{ 28, 74 },
			{ 30, 79 },
			{ 32, 84 },
			{ 34, 81 },
			{ 35, 79 },
			{ 37, 76 },
			{ 38, 79 },
			{ 40, 76 },
			{ 42, 74 },
			{ 43, 72 },
			{ 46, 74 },
			{ 48, 77 },
			{ 50, 76 },
			{ 51, 74 },
			{ 53, 72 },
			{ 54, 74 },
			{ 56, 79 },
			{ 58, 74 },
			{ 60, 71 },
			{ 62, 74 }
		};
		for (int m = 0; m < array4.GetLength(0); m++)
		{
			Bell(array4[m, 0] * num4, array4[m, 1], 0.12f);
		}
		float num8 = 0f;
		for (int num9 = 0; num9 < n; num9++)
		{
			x[num9] = (float)Math.Tanh((double)x[num9] * 1.2);
			num8 = Math.Max(num8, Math.Abs(x[num9]));
		}
		short[] array5 = new short[n];
		float num10 = ((num8 > 0f) ? (0.72f / num8) : 0f);
		for (int num11 = 0; num11 < n; num11++)
		{
			array5[num11] = (short)(x[num11] * num10 * 32767f);
		}
		return array5;
		void Bass(int start, int midi, float amp, int len)
		{
			double num12 = Hz(midi);
			for (int num13 = 0; num13 < len; num13++)
			{
				double num14 = (double)num13 / 22050.0;
				double num15 = Math.Exp((0.0 - num14) * 3.5) * Math.Min(1.0, num14 * 400.0) * Math.Min(1.0, (double)(len - num13) / 441.0);
				x[(start + num13) % n] += (float)((double)amp * num15 * (Math.Sin(Math.PI * 2.0 * num12 * num14) + 0.25 * Math.Sin(Math.PI * 4.0 * num12 * num14)));
			}
		}
		void Bell(int start, int midi, float amp)
		{
			double num12 = Hz(midi);
			int num13 = 33075;
			for (int num14 = 0; num14 < num13; num14++)
			{
				double num15 = (double)num14 / 22050.0;
				double num16 = Math.Exp((0.0 - num15) * 3.0) * Math.Min(1.0, num15 * 500.0);
				x[(start + num14) % n] += (float)((double)amp * num16 * (Math.Sin(Math.PI * 2.0 * num12 * num15) + 0.3 * Math.Exp((0.0 - num15) * 12.0) * Math.Sin(Math.PI * 2.0 * num12 * 2.76 * num15)));
			}
		}
		void EPiano(int start, int midi, float amp, int len)
		{
			double num12 = Hz(midi);
			for (int num13 = 0; num13 < len; num13++)
			{
				double num14 = (double)num13 / 22050.0;
				double num15 = Math.Exp((0.0 - num14) * 2.2) * Math.Min(1.0, num14 * 300.0);
				double num16 = 1.6 * Math.Exp((0.0 - num14) * 6.0);
				x[(start + num13) % n] += (float)((double)amp * num15 * Math.Sin(Math.PI * 2.0 * num12 * num14 + num16 * Math.Sin(Math.PI * 2.0 * num12 * num14)));
			}
		}
		static double Hz(int midi)
		{
			return 440.0 * Math.Pow(2.0, (double)(midi - 69) / 12.0);
		}
		void Shaker(int start, float amp)
		{
			int num12 = 1102;
			double num13 = 0.0;
			for (int num14 = 0; num14 < num12; num14++)
			{
				double num15 = rnd.NextDouble() * 2.0 - 1.0;
				double num16 = num15 - num13;
				num13 = num13 * 0.6 + num15 * 0.4;
				x[(start + num14) % n] += (float)((double)amp * Math.Exp((double)(-num14) / 264.6) * num16);
			}
		}
	}

	private static byte[] Mix(byte[] voiceWav)
	{
		short[] array = Pcm(voiceWav, out var _);
		_bgm = LoadBgm();
		if (_bgm == null || _bgm.Length == 0)
		{
			return Wrap(voiceWav, 0);
		}
		int num = 39690;
		int num2 = 57330;
		int num3 = num + array.Length + num2;
		int num4 = 11025;
		int num5 = 35280;
		int num6 = num + array.Length;
		float[] array2 = new float[num3];
		for (int i = 0; i < num3; i++)
		{
			float num7;
			if (i < num - num4)
			{
				num7 = 0.55f;
			}
			else if (i < num)
			{
				num7 = 0.55f - 0.39f * (float)(i - num + num4) / (float)num4;
			}
			else if (i < num6)
			{
				num7 = 0.16f;
			}
			else
			{
				num7 = ((i < num6 + num4) ? (0.16f + 0.24f * (float)(i - num6) / (float)num4) : 0.4f);
			}
			if (i >= num3 - num5)
			{
				num7 *= (float)(num3 - i) / (float)num5;
			}
			array2[i] = (float)_bgm[i % _bgm.Length] / 32768f * num7;
			if (i >= num && i < num6)
			{
				array2[i] += (float)array[i - num] / 32768f * 0.95f;
			}
		}
		_bgm = null;
		return ToWav(array2);
	}
}
