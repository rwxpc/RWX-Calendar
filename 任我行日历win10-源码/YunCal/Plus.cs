using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace YunCal;

public static class Plus
{
	public record LeavePlan(string Holiday, int Leave, DateTime From, DateTime To, List<DateTime> LeaveDays)
	{
		public int Days => (To - From).Days + 1;
	}

	public const int PresaleDays = 15;

	public static PlusData D = Load();

	public static readonly (string name, string[] keys)[] Purposes = new (string, string[])[12]
	{
		("嫁娶 / 结婚", new string[1] { "嫁娶" }),
		("搬家 / 入宅", new string[2] { "入宅", "移徙" }),
		("开业 / 开市", new string[1] { "开市" }),
		("出行 / 旅游", new string[1] { "出行" }),
		("装修 / 动土", new string[3] { "修造", "动土", "修饰" }),
		("签约 / 交易", new string[3] { "签约", "立券", "交易" }),
		("求财 / 纳财", new string[2] { "求财", "纳财" }),
		("入学", new string[1] { "入学" }),
		("求职 / 上任", new string[2] { "求职", "上任" }),
		("祭祀 / 祈福", new string[2] { "祭祀", "祈福" }),
		("求医 / 治病", new string[2] { "求医", "治病" }),
		("安葬", new string[1] { "安葬" })
	};

	public static DateTime UnlockedUntil = DateTime.MinValue;

	private static string FileName => Paths.File("plus.json");

	private static PlusData Load()
	{
		try
		{
			if (File.Exists(FileName))
			{
				return JsonSerializer.Deserialize<PlusData>(File.ReadAllText(FileName)) ?? new PlusData();
			}
		}
		catch
		{
			string text = Backup.Recover("plus.json", (string x) => JsonSerializer.Deserialize<PlusData>(x) != null);
			if (text != null)
			{
				try
				{
					return JsonSerializer.Deserialize<PlusData>(text) ?? new PlusData();
				}
				catch
				{
				}
			}
		}
		return new PlusData();
	}

	public static void Save()
	{
		try
		{
			Paths.WriteAtomic(FileName, JsonSerializer.Serialize(D, Paths.Json));
		}
		catch (Exception ex)
		{
			Paths.Log("保存 plus.json 失败：" + ex.Message);
		}
	}

	public static string ShiftLabel(AppSettings S, DateTime d)
	{
		if (!S.ShiftOn)
		{
			return null;
		}
		return D.Shifts.FirstOrDefault((ShiftRule x) => x.Show)?.LabelOn(d);
	}

	public static int TeachWeek(DateTime d)
	{
		if (!DateTime.TryParse(D.TermStart, out var result))
		{
			return 0;
		}
		result = result.Date.AddDays(-((int)(result.DayOfWeek + 6) % 7));
		int num = (int)Math.Floor((d.Date - result).TotalDays / 7.0) + 1;
		if (num < 1 || num > Math.Max(1, D.TermWeeks))
		{
			return 0;
		}
		return num;
	}

	public static List<Course> CoursesOn(DateTime d)
	{
		int w = TeachWeek(d);
		if (w == 0)
		{
			return new List<Course>();
		}
		int wd = (int)(d.DayOfWeek + 6) % 7 + 1;
		return (from c in D.Courses
			where c.Weekday == wd && c.InWeek(w)
			orderby c.From
			select c).ToList();
	}

	public static TimeSpan? PeriodStart(int p)
	{
		if (p < 1 || p > D.Periods.Count || !TimeSpan.TryParse(D.Periods[p - 1], out var result))
		{
			return null;
		}
		return result;
	}

	public static List<DateTime> LuckyDays(int purpose, DateTime from, int days, bool weekendOnly)
	{
		string[] item = Purposes[purpose].keys;
		List<DateTime> list = new List<DateTime>();
		for (int i = 0; i < days; i++)
		{
			DateTime dateTime = from.Date.AddDays(i);
			if (weekendOnly)
			{
				Holidays.Info info = Holidays.Get(dateTime);
				bool num;
				if ((object)info == null)
				{
					if (dateTime.DayOfWeek == DayOfWeek.Saturday)
					{
						goto IL_0067;
					}
					num = dateTime.DayOfWeek == DayOfWeek.Sunday;
				}
				else
				{
					num = info.OffDay;
				}
				if (!num)
				{
					continue;
				}
			}
			goto IL_0067;
			IL_0067:
			HuangLi.Info h;
			try
			{
				h = HuangLi.Get(dateTime);
			}
			catch
			{
				continue;
			}
			if (h != null && item.Any((string k) => (h.Yi ?? "").Contains(k)) && !item.Any((string k) => (h.Ji ?? "").Contains(k)))
			{
				list.Add(dateTime);
			}
		}
		return list;
	}

	public static bool IsOff(DateTime d)
	{
		Holidays.Info info = Holidays.Get(d);
		if ((object)info == null)
		{
			if (d.DayOfWeek != DayOfWeek.Saturday)
			{
				return d.DayOfWeek == DayOfWeek.Sunday;
			}
			return true;
		}
		return info.OffDay;
	}

	public static int Workdays(DateTime a, DateTime b)
	{
		if (b < a)
		{
			DateTime dateTime = b;
			b = a;
			a = dateTime;
		}
		int num = 0;
		DateTime dateTime2 = a.Date;
		while (dateTime2 <= b.Date)
		{
			if (!IsOff(dateTime2))
			{
				num++;
			}
			dateTime2 = dateTime2.AddDays(1.0);
		}
		return num;
	}

	public static DateTime AddWorkdays(DateTime from, int n)
	{
		DateTime dateTime = from.Date;
		int num = ((n >= 0) ? 1 : (-1));
		n = Math.Abs(n);
		while (n > 0)
		{
			dateTime = dateTime.AddDays(num);
			if (!IsOff(dateTime))
			{
				n--;
			}
		}
		return dateTime;
	}

	public static List<LeavePlan> LeavePlans(int maxLeave)
	{
		List<LeavePlan> list = new List<LeavePlan>();
		DateTime today = DateTime.Today;
		HashSet<string> hashSet = new HashSet<string>();
		for (int i = 0; i < 400; i++)
		{
			DateTime dateTime = today.AddDays(i);
			Holidays.Info h = Holidays.Get(dateTime);
			if (h == null || !h.OffDay || hashSet.Contains(h.Name + dateTime.Year))
			{
				continue;
			}
			hashSet.Add(h.Name + dateTime.Year);
			DateTime dateTime2 = dateTime;
			while (IsOff(dateTime2.AddDays(-1.0)))
			{
				dateTime2 = dateTime2.AddDays(-1.0);
			}
			DateTime dateTime3 = dateTime;
			while (IsOff(dateTime3.AddDays(1.0)))
			{
				dateTime3 = dateTime3.AddDays(1.0);
			}
			for (int j = 1; j <= maxLeave; j++)
			{
				LeavePlan leavePlan = null;
				for (int k = 0; k <= 14; k++)
				{
					for (int l = 0; l <= 14; l++)
					{
						DateTime dateTime4 = dateTime2.AddDays(-k);
						DateTime dateTime5 = dateTime3.AddDays(l);
						if (dateTime4 < today)
						{
							continue;
						}
						List<DateTime> list2 = new List<DateTime>();
						DateTime dateTime6 = dateTime4;
						while (dateTime6 <= dateTime5)
						{
							if (!IsOff(dateTime6))
							{
								list2.Add(dateTime6);
							}
							dateTime6 = dateTime6.AddDays(1.0);
						}
						if (list2.Count == j)
						{
							while (IsOff(dateTime4.AddDays(-1.0)))
							{
								dateTime4 = dateTime4.AddDays(-1.0);
							}
							while (IsOff(dateTime5.AddDays(1.0)))
							{
								dateTime5 = dateTime5.AddDays(1.0);
							}
							LeavePlan leavePlan2 = new LeavePlan(h.Name, j, dateTime4, dateTime5, list2);
							if (leavePlan == null || leavePlan2.Days > leavePlan.Days)
							{
								leavePlan = leavePlan2;
							}
						}
					}
				}
				if (leavePlan != null)
				{
					LeavePlan leavePlan3 = list.LastOrDefault((LeavePlan x) => x.Holiday == h.Name);
					if ((object)leavePlan3 == null || leavePlan.Days > leavePlan3.Days)
					{
						list.Add(leavePlan);
					}
				}
			}
		}
		return list;
	}

	public static string HashPwd(string pwd, string salt)
	{
		using Rfc2898DeriveBytes rfc2898DeriveBytes = new Rfc2898DeriveBytes(pwd ?? "", Encoding.UTF8.GetBytes(salt ?? ""), 20000, HashAlgorithmName.SHA256);
		return Convert.ToBase64String(rfc2898DeriveBytes.GetBytes(32));
	}

	public static bool Locked(AppSettings S)
	{
		if (S.LockOn && !string.IsNullOrEmpty(S.LockHash))
		{
			return DateTime.Now > UnlockedUntil;
		}
		return false;
	}

	public static bool Unlock(AppSettings S, IWin32Window owner)
	{
		if (!Locked(S))
		{
			return true;
		}
		using Form form = new Form
		{
			Text = "任我行日历 密码锁",
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			StartPosition = FormStartPosition.CenterScreen,
			AutoScaleMode = AutoScaleMode.Dpi,
			Font = new Font(UiFont.Name, 10f),
			ClientSize = new Size(320, 110),
			TopMost = true,
			ShowInTaskbar = false
		};
		TextBox textBox = new TextBox
		{
			UseSystemPasswordChar = true,
			Bounds = new Rectangle(14, 36, 290, 26)
		};
		Label label = new Label
		{
			Text = "请输入密码：",
			AutoSize = true,
			Location = new Point(12, 12)
		};
		Button button = new Button
		{
			Text = "解锁",
			DialogResult = DialogResult.OK,
			Bounds = new Rectangle(140, 72, 80, 28)
		};
		Button button2 = new Button
		{
			Text = "取消",
			DialogResult = DialogResult.Cancel,
			Bounds = new Rectangle(226, 72, 80, 28)
		};
		form.Controls.AddRange(new Control[4] { label, textBox, button, button2 });
		form.AcceptButton = button;
		form.CancelButton = button2;
		while (form.ShowDialog(owner) == DialogResult.OK)
		{
			if (HashPwd(textBox.Text, S.LockSalt) == S.LockHash)
			{
				UnlockedUntil = DateTime.Now.AddMinutes(Math.Clamp(S.LockMinutes, 1, 120));
				return true;
			}
			label.Text = "密码不对，请重新输入：";
			textBox.Text = "";
		}
		return false;
	}

	public static string Brief(AppSettings S, bool morning)
	{
		DateTime now = DateTime.Now;
		DateTime day = (morning ? now.Date : now.Date.AddDays(1.0));
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(morning ? "早上好。" : "晚上好。");
		if (S.BriefDate)
		{
			stringBuilder.Append(morning ? $"今天是{now:M月d日}，{Lunar.WeekNamesLong[(int)now.DayOfWeek]}。" : $"明天是{day:M月d日}，{Lunar.WeekNamesLong[(int)day.DayOfWeek]}。");
		}
		if (S.BriefLunar && Lunar.InRange(day))
		{
			Lunar.LunarDate lunarDate = Lunar.Get(day);
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 2, stringBuilder2);
			handler.AppendLiteral("农历");
			handler.AppendFormatted(lunarDate.MonthText);
			handler.AppendFormatted(lunarDate.DayText);
			handler.AppendLiteral("。");
			stringBuilder3.Append(ref handler);
			List<string> list = Lunar.Festivals(day);
			string text = Lunar.SolarTerm(day);
			if (text != null)
			{
				list.Insert(0, text);
			}
			if (list.Count > 0)
			{
				stringBuilder.Append(string.Join("，", list) + "。");
			}
		}
		try
		{
			if (S.BriefWeather && Weather.Ok)
			{
				CityWx main = Weather.Main;
				WeatherDay weatherDay = main.DayOf(day);
				if (weatherDay != null)
				{
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder4 = stringBuilder2;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 4, stringBuilder2);
					handler.AppendFormatted(morning ? "今天" : "明天");
					handler.AppendFormatted(Weather.Text(weatherDay.Code));
					handler.AppendLiteral("，");
					handler.AppendFormatted(weatherDay.Min, "0");
					handler.AppendLiteral("到");
					handler.AppendFormatted(weatherDay.Max, "0");
					handler.AppendLiteral("度。");
					stringBuilder4.Append(ref handler);
				}
				if (S.BriefTempDiff && weatherDay != null)
				{
					WeatherDay? weatherDay2 = main.DayOf(day.AddDays(-1.0));
					double? num;
					if (weatherDay2 != null)
					{
						num = weatherDay2.Max;
					}
					else
					{
						num = (D.DayTemp.TryGetValue(day.AddDays(-1.0).ToString("yyyy-MM-dd"), out var value) ? new double?(value) : ((double?)null));
					}
					if (num.HasValue)
					{
						double num2 = weatherDay.Max - num.Value;
						if (Math.Abs(num2) >= 1.0)
						{
							StringBuilder stringBuilder2 = stringBuilder;
							StringBuilder stringBuilder5 = stringBuilder2;
							StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 4, stringBuilder2);
							handler.AppendLiteral("最高气温比");
							handler.AppendFormatted(morning ? "昨天" : "今天");
							handler.AppendFormatted((num2 > 0.0) ? "高" : "低");
							handler.AppendFormatted(Math.Abs(num2), "0");
							handler.AppendLiteral("度");
							string value2;
							if (num2 <= -5.0)
							{
								value2 = "，注意保暖";
							}
							else
							{
								value2 = ((num2 >= 5.0) ? "，注意防暑" : "");
							}
							handler.AppendFormatted(value2);
							handler.AppendLiteral("。");
							stringBuilder5.Append(ref handler);
						}
						else
						{
							StringBuilder stringBuilder2 = stringBuilder;
							StringBuilder stringBuilder6 = stringBuilder2;
							StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder2);
							handler.AppendLiteral("气温和");
							handler.AppendFormatted(morning ? "昨天" : "今天");
							handler.AppendLiteral("差不多。");
							stringBuilder6.Append(ref handler);
						}
					}
				}
			}
		}
		catch
		{
		}
		if (S.BriefEvents)
		{
			List<CalEvent> list2 = EventStore.On(day);
			stringBuilder.Append((list2.Count == 0) ? ((morning ? "今天" : "明天") + "没有日程。") : ($"{(morning ? "今天" : "明天")}有{list2.Count}个日程：" + string.Join("，", from e in list2.Take(5)
				select (string.IsNullOrEmpty(e.Time) ? "" : (e.Time + "，")) + ((e.Private && Locked(S)) ? "一个私密日程" : e.Title)) + "。"));
			if (S.CourseOn)
			{
				List<Course> list3 = CoursesOn(day);
				if (list3.Count > 0)
				{
					stringBuilder.Append($"有{list3.Count}节课：" + string.Join("，", from c in list3.Take(5)
						select c.Name) + "。");
				}
			}
		}
		if (S.BriefTodo && S.TodoOn)
		{
			List<TodoItem> list4 = TodoStore.All.Where((TodoItem t) =>
			{
				if (!t.Done)
				{
					DateTime? dueDate = t.DueDate;
					if (dueDate.HasValue)
					{
						DateTime valueOrDefault = dueDate.GetValueOrDefault();
						return valueOrDefault <= day;
					}
				}
				return false;
			}).ToList();
			if (list4.Count > 0)
			{
				stringBuilder.Append($"有{list4.Count}项待办到期：" + string.Join("，", from t in list4.Take(3)
					select t.Title) + "。");
			}
		}
		if (S.BriefHoliday)
		{
			for (int num3 = 1; num3 < 200; num3++)
			{
				DateTime d = day.AddDays(num3);
				Holidays.Info info = Holidays.Get(d);
				if (info != null && info.OffDay)
				{
					Holidays.Info info2 = Holidays.Get(d.AddDays(-1.0));
					if ((object)info2 == null || !info2.OffDay || !(Holidays.Get(d.AddDays(-1.0))?.Name == info.Name))
					{
						StringBuilder stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder7 = stringBuilder2;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder2);
						handler.AppendLiteral("距离");
						handler.AppendFormatted(info.Name);
						handler.AppendLiteral("假期还有");
						handler.AppendFormatted(num3);
						handler.AppendLiteral("天。");
						stringBuilder7.Append(ref handler);
						break;
					}
				}
			}
		}
		stringBuilder.Append(morning ? "祝你今天顺利。" : "早点休息，晚安。");
		return stringBuilder.ToString();
	}
}
