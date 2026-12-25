using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace YunCal;

public static class SyncData
{
	public const string Format = "longrili-sync";

	private const string D = "yyyy-MM-dd";

	private static readonly JsonSerializerOptions CaseInsensitive = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	private static readonly JsonSerializerOptions CamelCase = new JsonSerializerOptions
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase
	};

	private static long Ms(DateTime t)
	{
		try
		{
			return new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Local)).ToUnixTimeMilliseconds();
		}
		catch
		{
			return 0L;
		}
	}

	private static DateTime FromMs(long ms)
	{
		try
		{
			return DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
		}
		catch
		{
			return DateTime.Now;
		}
	}

	private static DateTime Day(string s, DateTime def)
	{
		if (!DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
		{
			return def;
		}
		return result;
	}

	private static TimeSpan? Hm(string s)
	{
		if (!TimeSpan.TryParseExact(s ?? "", "hh\\:mm", CultureInfo.InvariantCulture, out var result))
		{
			if (!TimeSpan.TryParse(s ?? "", out var result2) || !(result2.TotalHours < 24.0))
			{
				return null;
			}
			return result2;
		}
		return result;
	}

	private static string Str(JsonNode n, string k, string def = "")
	{
		try
		{
			JsonNode jsonNode = n?[k];
			string result;
			if (jsonNode == null)
			{
				result = def;
			}
			else
			{
				result = ((jsonNode.GetValueKind() == JsonValueKind.String) ? jsonNode.GetValue<string>() : jsonNode.ToJsonString());
			}
			return result;
		}
		catch
		{
			return def;
		}
	}

	private static int Int(JsonNode n, string k, int def = 0)
	{
		try
		{
			JsonNode jsonNode = n?[k];
			int result;
			if (jsonNode == null)
			{
				result = def;
			}
			else if (jsonNode.GetValueKind() == JsonValueKind.Number)
			{
				result = (int)jsonNode.GetValue<double>();
			}
			else
			{
				result = (int.TryParse(jsonNode.ToString(), out var result2) ? result2 : def);
			}
			return result;
		}
		catch
		{
			return def;
		}
	}

	private static long Long(JsonNode n, string k, long def = 0L)
	{
		try
		{
			JsonNode jsonNode = n?[k];
			return (jsonNode == null) ? def : ((long)jsonNode.GetValue<double>());
		}
		catch
		{
			return def;
		}
	}

	private static double Dbl(JsonNode n, string k, double def = 0.0)
	{
		try
		{
			return (n?[k])?.GetValue<double>() ?? def;
		}
		catch
		{
			return def;
		}
	}

	private static bool Bool(JsonNode n, string k, bool def = false)
	{
		try
		{
			JsonNode jsonNode = n?[k];
			return (jsonNode == null) ? def : (jsonNode.GetValueKind() == JsonValueKind.True || ((jsonNode.GetValueKind() != JsonValueKind.False) & def));
		}
		catch
		{
			return def;
		}
	}

	private static IEnumerable<JsonNode> Arr(JsonNode root, string k)
	{
		if (!(root?[k] is JsonArray source))
		{
			return Enumerable.Empty<JsonNode>();
		}
		return source.Where((JsonNode x) => x != null);
	}

	public static string Build(AppSettings s)
	{
		JsonObject jsonObject = new JsonObject
		{
			["format"] = "longrili-sync",
			["ver"] = 1,
			["app"] = "任我行日历 Windows " + typeof(SyncData).Assembly.GetName().Version?.ToString(3),
			["device"] = "windows",
			["exported"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
		};
		JsonArray jsonArray = new JsonArray();
		foreach (CalEvent item in EventStore.All)
		{
			JsonObject jsonObject2 = new JsonObject
			{
				["id"] = item.Id,
				["title"] = item.Title,
				["date"] = item.Date.ToString("yyyy-MM-dd"),
				["time"] = item.Time ?? "",
				["repeat"] = (int)item.Repeat,
				["lunarMonth"] = item.LunarMonth,
				["lunarDay"] = item.LunarDay,
				["persist"] = item.Persist,
				["private"] = item.Private
			};
			if (item.Reminders != null)
			{
				JsonArray jsonArray2 = new JsonArray();
				foreach (int reminder in item.Reminders)
				{
					jsonArray2.Add(reminder);
				}
				jsonObject2["reminders"] = jsonArray2;
			}
			jsonArray.Add(jsonObject2);
		}
		jsonObject["events"] = jsonArray;
		JsonArray jsonArray3 = new JsonArray();
		foreach (CustomFest customFestival in s.CustomFestivals)
		{
			jsonArray3.Add(new JsonObject
			{
				["name"] = customFestival.Name,
				["lunar"] = customFestival.Lunar,
				["month"] = customFestival.Month,
				["day"] = customFestival.Day,
				["year"] = customFestival.Year,
				["note"] = customFestival.Note ?? "",
				["remind"] = customFestival.Remind
			});
		}
		jsonObject["festivals"] = jsonArray3;
		JsonArray jsonArray4 = new JsonArray();
		foreach (NoteItem item2 in NoteStore.All)
		{
			if (!string.IsNullOrWhiteSpace(item2.Title) || !string.IsNullOrWhiteSpace(item2.Text))
			{
				jsonArray4.Add(new JsonObject
				{
					["id"] = item2.Id,
					["title"] = item2.Title,
					["text"] = item2.Text,
					["pinned"] = item2.Pinned,
					["created"] = Ms(item2.Created),
					["updated"] = Ms(item2.Updated)
				});
			}
		}
		jsonObject["notes"] = jsonArray4;
		JsonArray jsonArray5 = new JsonArray();
		foreach (TodoItem item3 in TodoStore.All)
		{
			jsonArray5.Add(new JsonObject
			{
				["id"] = item3.Id,
				["parent"] = item3.ParentId ?? "",
				["title"] = item3.Title,
				["note"] = item3.Note ?? "",
				["done"] = item3.Done,
				["due"] = item3.Due ?? "",
				["priority"] = item3.Priority,
				["important"] = item3.Important,
				["pomos"] = item3.Pomos,
				["created"] = item3.Created,
				["updated"] = item3.Updated,
				["doneAt"] = item3.DoneAt
			});
		}
		jsonObject["todos"] = jsonArray5;
		JsonArray jsonArray6 = new JsonArray();
		foreach (CountdownItem countdown in s.Countdowns)
		{
			jsonArray6.Add(new JsonObject
			{
				["id"] = countdown.Id,
				["name"] = countdown.Name,
				["date"] = countdown.Target.ToString("yyyy-MM-dd"),
				["time"] = (countdown.HasTime ? countdown.Target.ToString("HH:mm") : ""),
				["hasTime"] = countdown.HasTime,
				["lunar"] = countdown.Lunar,
				["lunarMonth"] = countdown.LunarMonth,
				["lunarDay"] = countdown.LunarDay,
				["yearly"] = countdown.Yearly,
				["remind"] = countdown.Remind,
				["note"] = countdown.Note ?? "",
				["onTaskbar"] = countdown.OnTaskbar,
				["lunarLeap"] = countdown.LunarLeap
			});
		}
		jsonObject["countdowns"] = jsonArray6;
		JsonArray jsonArray7 = new JsonArray();
		foreach (AlarmItem alarm in s.Alarms)
		{
			jsonArray7.Add(new JsonObject
			{
				["id"] = alarm.Id,
				["enabled"] = alarm.Enabled,
				["hour"] = alarm.Hour,
				["minute"] = alarm.Minute,
				["days"] = alarm.Days,
				["workday"] = alarm.Workday,
				["holiday"] = alarm.Holiday,
				["label"] = alarm.Label ?? "",
				["detail"] = alarm.Detail ?? "",
				["voice"] = alarm.Voice,
				["weather"] = alarm.Weather,
				["sound"] = ((alarm.Sound != 3) ? alarm.Sound : 0)
			});
		}
		jsonObject["alarms"] = jsonArray7;
		JsonArray jsonArray8 = new JsonArray();
		foreach (SavedCity city in s.Cities)
		{
			jsonArray8.Add(new JsonObject
			{
				["name"] = city.Name,
				["lat"] = city.Lat,
				["lon"] = city.Lon
			});
		}
		jsonObject["cities"] = jsonArray8;
		JsonArray jsonArray9 = new JsonArray();
		foreach (string worldCity in s.WorldCities)
		{
			jsonArray9.Add(worldCity);
		}
		jsonObject["worldCities"] = jsonArray9;
		JsonArray jsonArray10 = new JsonArray();
		foreach (IcsSub icsSub in s.IcsSubs)
		{
			jsonArray10.Add(new JsonObject
			{
				["name"] = icsSub.Name,
				["url"] = icsSub.Url,
				["enabled"] = icsSub.Enabled,
				["remind"] = icsSub.Remind
			});
		}
		jsonObject["icsSubs"] = jsonArray10;
		JsonArray jsonArray11 = new JsonArray();
		foreach (string item4 in s.Deleted ?? new List<string>())
		{
			jsonArray11.Add(item4);
		}
		jsonObject["deleted"] = jsonArray11;
		try
		{
			jsonObject["plus"] = JsonNode.Parse(JsonSerializer.Serialize(Plus.D, CamelCase));
		}
		catch
		{
		}
		jsonObject["settings"] = new JsonObject
		{
			["festRemindTime"] = s.FestRemindTime,
			["icsHours"] = s.IcsHours,
			["weekStartsMonday"] = s.WeekStartsMonday,
			["amapKey"] = s.AmapKey ?? "",
			["features"] = WithForeign(s, Features(s))
		};
		return jsonObject.ToJsonString(Paths.Json);
	}

	private static JsonObject Features(AppSettings s)
	{
		JsonArray jsonArray = new JsonArray();
		foreach (int item in s.EvDefaultReminders ?? new List<int>())
		{
			jsonArray.Add(item);
		}
		return new JsonObject
		{
			["autoBackup"] = s.AutoBackup,
			["backupKeep"] = s.BackupKeep,
			["backupRecover"] = s.BackupRecover,
			["hookWarn"] = s.HookWarn,
			["keepAlive"] = s.KeepAlive,
			["todoOn"] = s.TodoOn,
			["todoRollover"] = s.TodoRollover,
			["todoQuadrant"] = s.TodoQuadrant,
			["todoRemind"] = s.TodoRemind,
			["pomoLink"] = s.PomoLink,
			["pomoMin"] = s.PomoMinutes,
			["evMulti"] = s.EvMulti,
			["evDefRem"] = jsonArray,
			["evPersist"] = s.EvPersist,
			["persistEvery"] = s.PersistEvery,
			["persistMax"] = s.PersistMax,
			["evWorkday"] = s.EvWorkday,
			["viewsOn"] = s.ViewsOn,
			["viewWeek"] = s.ViewWeek,
			["viewList"] = s.ViewList,
			["viewYear"] = s.ViewYear,
			["viewMonths"] = s.ViewMonths,
			["listDays"] = s.ListDays,
			["monthsCount"] = s.MonthsCount,
			["weekFrom"] = s.WeekFromHour,
			["weekTo"] = s.WeekToHour,
			["quickAdd"] = s.QuickAddOn,
			["aiOn"] = s.AiOn,
			["aiUrl"] = s.AiUrl,
			["aiModel"] = s.AiModel,
			["webdavOn"] = s.WebDavOn,
			["webdavUrl"] = s.WebDavUrl,
			["webdavUser"] = s.WebDavUser,
			["webdavMin"] = s.WebDavMinutes,
			["caldavOn"] = s.CalDavOn,
			["caldavUrl"] = s.CalDavUrl,
			["caldavUser"] = s.CalDavUser,
			["caldavMin"] = s.CalDavMinutes,
			["birthdayImport"] = s.BirthdayImport,
			["shiftOn"] = s.ShiftOn,
			["shiftOnPanel"] = s.ShiftOnPanel,
			["courseOn"] = s.CourseOn,
			["courseRemind"] = s.CourseRemind,
			["courseAhead"] = s.CourseAhead,
			["deskOn"] = s.DeskOn,
			["deskMonth"] = s.DeskMonth,
			["deskTodo"] = s.DeskTodo,
			["deskCountdown"] = s.DeskCountdown,
			["deskOpacity"] = s.DeskOpacity,
			["secClockOn"] = s.SecClockOn,
			["almanacOn"] = s.AlmanacOn,
			["alm72"] = s.Alm72,
			["almShuJiu"] = s.AlmShuJiu,
			["almSanFu"] = s.AlmSanFu,
			["almMoon"] = s.AlmMoon,
			["almTermTime"] = s.AlmTermTime,
			["luckyOn"] = s.LuckyOn,
			["dateCalcOn"] = s.DateCalcOn,
			["leaveOn"] = s.LeaveOn,
			["leaveMax"] = s.LeaveMax,
			["ticketOn"] = s.TicketOn,
			["ticketAhead"] = s.TicketAhead,
			["ticketDayBefore"] = s.TicketDayBefore,
			["briefOn"] = s.BriefOn,
			["briefMorningOn"] = s.BriefMorningOn,
			["briefMorning"] = s.BriefMorning,
			["briefEveningOn"] = s.BriefEveningOn,
			["briefEvening"] = s.BriefEvening,
			["briefDate"] = s.BriefDate,
			["briefLunar"] = s.BriefLunar,
			["briefWeather"] = s.BriefWeather,
			["briefTempDiff"] = s.BriefTempDiff,
			["briefEvents"] = s.BriefEvents,
			["briefTodo"] = s.BriefTodo,
			["briefHoliday"] = s.BriefHoliday,
			["habitOn"] = s.HabitOn,
			["habitRemind"] = s.HabitRemind,
			["habitTime"] = s.HabitTime,
			["exportOn"] = s.ExportOn,
			["icsPublish"] = s.IcsPublish,
			["lockOn"] = s.LockOn,
			["lockNotes"] = s.LockNotes,
			["lockPrivate"] = s.LockPrivate,
			["lockMinutes"] = s.LockMinutes,
			["docOn"] = s.DocOn,
			["docAheads"] = s.DocAheads,
			["docTime"] = s.DocTime,
			["quietOn"] = s.QuietOn,
			["quietFull"] = s.QuietFullscreen,
			["quietAppsOn"] = s.QuietAppsOn,
			["quietApps"] = s.QuietApps,
			["quietFlush"] = s.QuietFlush,
			["quietDnd"] = s.QuietDnd,
			["restOn"] = s.RestOn,
			["restSit"] = s.RestSit,
			["restSitMin"] = s.RestSitMin,
			["restWater"] = s.RestWater,
			["restWaterMin"] = s.RestWaterMin,
			["restEye"] = s.RestEye,
			["restEyeMin"] = s.RestEyeMin,
			["restIdle"] = s.RestIdle,
			["restFrom"] = s.RestFrom,
			["restTo"] = s.RestTo,
			["restWorkday"] = s.RestWorkday,
			["restVoice"] = s.RestVoice,
			["payOn"] = s.PayOn,
			["payTime"] = s.PayTime,
			["payAhead"] = s.PayAhead,
			["lunarRuleOn"] = s.LunarRuleOn,
			["lunarLeap"] = s.LunarLeapRule,
			["lunar30"] = s.Lunar30Rule,
			["copyOn"] = s.CopyOn,
			["copyFormats"] = s.CopyFormats,
			["hoverOn"] = s.HoverOn,
			["hoverDelay"] = s.HoverDelay,
			["hoverEvents"] = s.HoverEvents,
			["hoverAlmanac"] = s.HoverAlmanac,
			["hoverWeather"] = s.HoverWeather,
			["weekInfoOn"] = s.WeekInfoOn,
			["weekMode"] = s.WeekNumMode,
			["weekStart"] = s.WeekNumStart ?? "",
			["weekShowNum"] = s.WeekShowNum,
			["showDoy"] = s.ShowDayOfYear,
			["showYearPct"] = s.ShowYearPct,
			["hkConflictTip"] = s.HotkeyConflictTip,
			["powerOn"] = s.PowerOn,
			["powerAction"] = s.PowerAction,
			["powerDaily"] = s.PowerDaily,
			["powerTime"] = s.PowerTime,
			["powerDate"] = s.PowerDate,
			["powerWarn"] = s.PowerWarn,
			["babyOn"] = s.BabyOn,
			["babyVaccine"] = s.BabyVaccine,
			["babyCheckup"] = s.BabyCheckup,
			["babyAhead"] = s.BabyAhead,
			["babyTime"] = s.BabyTime,
			["pinOn"] = s.PinOn,
			["pinMax"] = s.PinMax,
			["pinNotify"] = s.PinNotify
		};
	}

	private static JsonObject WithForeign(AppSettings s, JsonObject f)
	{
		foreach (KeyValuePair<string, string> item in s.ForeignFeatures ?? new Dictionary<string, string>())
		{
			if (f[item.Key] == null)
			{
				try
				{
					f[item.Key] = JsonNode.Parse(item.Value);
				}
				catch
				{
				}
			}
		}
		return f;
	}

	private static void ApplyFeatures(AppSettings s, JsonNode f)
	{
		if (!(f is JsonObject jsonObject))
		{
			return;
		}
		JsonObject jsonObject2 = Features(s);
		if (s.ForeignFeatures == null)
		{
			Dictionary<string, string> dictionary = (s.ForeignFeatures = new Dictionary<string, string>());
		}
		foreach (KeyValuePair<string, JsonNode> item in jsonObject)
		{
			if (jsonObject2[item.Key] == null && item.Value != null)
			{
				s.ForeignFeatures[item.Key] = item.Value.ToJsonString();
			}
		}
		s.AutoBackup = B("autoBackup", s.AutoBackup);
		s.BackupKeep = I("backupKeep", s.BackupKeep, 1, 365);
		s.BackupRecover = B("backupRecover", s.BackupRecover);
		Backup.SetRecover(s.BackupRecover);
		s.HookWarn = B("hookWarn", s.HookWarn);
		s.KeepAlive = B("keepAlive", s.KeepAlive);
		s.TodoOn = B("todoOn", s.TodoOn);
		s.TodoRollover = B("todoRollover", s.TodoRollover);
		s.TodoQuadrant = B("todoQuadrant", s.TodoQuadrant);
		s.TodoRemind = B("todoRemind", s.TodoRemind);
		s.PomoLink = B("pomoLink", s.PomoLink);
		s.PomoMinutes = I("pomoMin", s.PomoMinutes, 5, 120);
		s.EvMulti = B("evMulti", s.EvMulti);
		s.EvPersist = B("evPersist", s.EvPersist);
		s.PersistEvery = I("persistEvery", s.PersistEvery, 1, 30);
		s.PersistMax = I("persistMax", s.PersistMax, 1, 240);
		s.EvWorkday = B("evWorkday", s.EvWorkday);
		s.ViewsOn = B("viewsOn", s.ViewsOn);
		s.ViewWeek = B("viewWeek", s.ViewWeek);
		s.ViewList = B("viewList", s.ViewList);
		s.ViewYear = B("viewYear", s.ViewYear);
		s.ViewMonths = B("viewMonths", s.ViewMonths);
		s.ListDays = I("listDays", s.ListDays, 1, 366);
		s.MonthsCount = I("monthsCount", s.MonthsCount, 2, 36);
		s.WeekFromHour = I("weekFrom", s.WeekFromHour, 0, 23);
		s.WeekToHour = I("weekTo", s.WeekToHour, 1, 24);
		s.QuickAddOn = B("quickAdd", s.QuickAddOn);
		s.AiOn = B("aiOn", s.AiOn);
		s.AiUrl = S("aiUrl", s.AiUrl);
		s.AiModel = S("aiModel", s.AiModel);
		s.WebDavOn = B("webdavOn", s.WebDavOn);
		s.WebDavUrl = S("webdavUrl", s.WebDavUrl);
		s.WebDavUser = S("webdavUser", s.WebDavUser);
		s.WebDavMinutes = I("webdavMin", s.WebDavMinutes, 5, 1440);
		s.CalDavOn = B("caldavOn", s.CalDavOn);
		s.CalDavUrl = S("caldavUrl", s.CalDavUrl);
		s.CalDavUser = S("caldavUser", s.CalDavUser);
		s.CalDavMinutes = I("caldavMin", s.CalDavMinutes, 5, 1440);
		s.BirthdayImport = B("birthdayImport", s.BirthdayImport);
		s.ShiftOn = B("shiftOn", s.ShiftOn);
		s.ShiftOnPanel = B("shiftOnPanel", s.ShiftOnPanel);
		s.CourseOn = B("courseOn", s.CourseOn);
		s.CourseRemind = B("courseRemind", s.CourseRemind);
		s.CourseAhead = I("courseAhead", s.CourseAhead, 0, 120);
		s.DeskOn = B("deskOn", s.DeskOn);
		s.DeskMonth = B("deskMonth", s.DeskMonth);
		s.DeskTodo = B("deskTodo", s.DeskTodo);
		s.DeskCountdown = B("deskCountdown", s.DeskCountdown);
		s.DeskOpacity = I("deskOpacity", s.DeskOpacity, 30, 100);
		s.SecClockOn = B("secClockOn", s.SecClockOn);
		s.AlmanacOn = B("almanacOn", s.AlmanacOn);
		s.Alm72 = B("alm72", s.Alm72);
		s.AlmShuJiu = B("almShuJiu", s.AlmShuJiu);
		s.AlmSanFu = B("almSanFu", s.AlmSanFu);
		s.AlmMoon = B("almMoon", s.AlmMoon);
		s.AlmTermTime = B("almTermTime", s.AlmTermTime);
		s.LuckyOn = B("luckyOn", s.LuckyOn);
		s.DateCalcOn = B("dateCalcOn", s.DateCalcOn);
		s.LeaveOn = B("leaveOn", s.LeaveOn);
		s.LeaveMax = I("leaveMax", s.LeaveMax, 1, 10);
		s.TicketOn = B("ticketOn", s.TicketOn);
		s.TicketAhead = I("ticketAhead", s.TicketAhead, 0, 120);
		s.TicketDayBefore = B("ticketDayBefore", s.TicketDayBefore);
		s.BriefOn = B("briefOn", s.BriefOn);
		s.BriefMorningOn = B("briefMorningOn", s.BriefMorningOn);
		s.BriefMorning = S("briefMorning", s.BriefMorning);
		s.BriefEveningOn = B("briefEveningOn", s.BriefEveningOn);
		s.BriefEvening = S("briefEvening", s.BriefEvening);
		s.BriefDate = B("briefDate", s.BriefDate);
		s.BriefLunar = B("briefLunar", s.BriefLunar);
		s.BriefWeather = B("briefWeather", s.BriefWeather);
		s.BriefTempDiff = B("briefTempDiff", s.BriefTempDiff);
		s.BriefEvents = B("briefEvents", s.BriefEvents);
		s.BriefTodo = B("briefTodo", s.BriefTodo);
		s.BriefHoliday = B("briefHoliday", s.BriefHoliday);
		s.HabitOn = B("habitOn", s.HabitOn);
		s.HabitRemind = B("habitRemind", s.HabitRemind);
		s.HabitTime = S("habitTime", s.HabitTime);
		s.ExportOn = B("exportOn", s.ExportOn);
		s.IcsPublish = B("icsPublish", s.IcsPublish);
		s.LockOn = B("lockOn", s.LockOn) && !string.IsNullOrEmpty(s.LockHash);
		s.LockNotes = B("lockNotes", s.LockNotes);
		s.LockPrivate = B("lockPrivate", s.LockPrivate);
		s.LockMinutes = I("lockMinutes", s.LockMinutes, 1, 120);
		s.DocOn = B("docOn", s.DocOn);
		s.DocAheads = S("docAheads", s.DocAheads);
		s.DocTime = S("docTime", s.DocTime);
		s.QuietOn = B("quietOn", s.QuietOn);
		s.QuietFullscreen = B("quietFull", s.QuietFullscreen);
		s.QuietAppsOn = B("quietAppsOn", s.QuietAppsOn);
		s.QuietApps = S("quietApps", s.QuietApps);
		s.QuietFlush = B("quietFlush", s.QuietFlush);
		s.QuietDnd = B("quietDnd", s.QuietDnd);
		s.RestOn = B("restOn", s.RestOn);
		s.RestSit = B("restSit", s.RestSit);
		s.RestSitMin = I("restSitMin", s.RestSitMin, 10, 240);
		s.RestWater = B("restWater", s.RestWater);
		s.RestWaterMin = I("restWaterMin", s.RestWaterMin, 10, 240);
		s.RestEye = B("restEye", s.RestEye);
		s.RestEyeMin = I("restEyeMin", s.RestEyeMin, 5, 120);
		s.RestIdle = I("restIdle", s.RestIdle, 1, 60);
		s.RestFrom = S("restFrom", s.RestFrom);
		s.RestTo = S("restTo", s.RestTo);
		s.RestWorkday = B("restWorkday", s.RestWorkday);
		s.RestVoice = B("restVoice", s.RestVoice);
		s.PayOn = B("payOn", s.PayOn);
		s.PayTime = S("payTime", s.PayTime);
		s.PayAhead = I("payAhead", s.PayAhead, 0, 30);
		s.LunarRuleOn = B("lunarRuleOn", s.LunarRuleOn);
		s.LunarLeapRule = I("lunarLeap", s.LunarLeapRule, 0, 1);
		s.Lunar30Rule = I("lunar30", s.Lunar30Rule, 0, 1);
		s.CopyOn = B("copyOn", s.CopyOn);
		if (f["copyFormats"] != null)
		{
			s.CopyFormats = Str(f, "copyFormats", s.CopyFormats) ?? "";
		}
		s.HoverOn = B("hoverOn", s.HoverOn);
		s.HoverDelay = I("hoverDelay", s.HoverDelay, 200, 3000);
		s.HoverEvents = B("hoverEvents", s.HoverEvents);
		s.HoverAlmanac = B("hoverAlmanac", s.HoverAlmanac);
		s.HoverWeather = B("hoverWeather", s.HoverWeather);
		s.WeekInfoOn = B("weekInfoOn", s.WeekInfoOn);
		s.WeekNumMode = I("weekMode", s.WeekNumMode, 0, 2);
		s.WeekNumStart = Str(f, "weekStart", s.WeekNumStart ?? "");
		s.WeekShowNum = B("weekShowNum", s.WeekShowNum);
		s.ShowDayOfYear = B("showDoy", s.ShowDayOfYear);
		s.ShowYearPct = B("showYearPct", s.ShowYearPct);
		s.HotkeyConflictTip = B("hkConflictTip", s.HotkeyConflictTip);
		s.PowerOn = B("powerOn", s.PowerOn);
		s.PowerAction = I("powerAction", s.PowerAction, 0, 2);
		s.PowerDaily = B("powerDaily", s.PowerDaily);
		s.PowerTime = S("powerTime", s.PowerTime);
		if (f["powerDate"] != null)
		{
			s.PowerDate = Str(f, "powerDate", s.PowerDate) ?? "";
		}
		s.PowerWarn = B("powerWarn", s.PowerWarn);
		s.BabyOn = B("babyOn", s.BabyOn);
		s.BabyVaccine = B("babyVaccine", s.BabyVaccine);
		s.BabyCheckup = B("babyCheckup", s.BabyCheckup);
		s.BabyAhead = I("babyAhead", s.BabyAhead, 0, 30);
		s.BabyTime = S("babyTime", s.BabyTime);
		s.PinOn = B("pinOn", s.PinOn);
		s.PinMax = I("pinMax", s.PinMax, 1, 5);
		s.PinNotify = B("pinNotify", s.PinNotify);
		if (!(f["evDefRem"] is JsonArray source))
		{
			return;
		}
		s.EvDefaultReminders = (from x in source.Where((JsonNode x) => x != null).Select((JsonNode x) =>
			{
				try
				{
					return (int)x.GetValue<double>();
				}
				catch
				{
					return -1;
				}
			})
			where x >= 0
			select x).Distinct().ToList();
		bool B(string k, bool cur)
		{
			if (f[k] != null)
			{
				return Bool(f, k, cur);
			}
			return cur;
		}
		int I(string k, int cur, int min, int max)
		{
			if (f[k] != null)
			{
				return Math.Clamp(Int(f, k, cur), min, max);
			}
			return cur;
		}
		string S(string k, string cur)
		{
			string text = Str(f, k, null);
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text.Trim();
			}
			return cur;
		}
	}

	public static string Summary(JsonNode o)
	{
		return $"日程 {Arr(o, "events").Count()} 条、待办 {Arr(o, "todos").Count()} 项、自定义节日 {Arr(o, "festivals").Count()} 个、记事本 {Arr(o, "notes").Count()} 篇、倒计时 {Arr(o, "countdowns").Count()} 个、闹钟 {Arr(o, "alarms").Count()} 个、天气城市 {Arr(o, "cities").Count()} 个、世界时间城市 {Arr(o, "worldCities").Count()} 个、订阅日历 {Arr(o, "icsSubs").Count()} 个";
	}

	public static JsonNode Read(string path, out string err)
	{
		err = null;
		try
		{
			JsonNode jsonNode = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8).TrimStart('\ufeff'));
			if (jsonNode is JsonObject && Str(jsonNode, "format") == "longrili-sync")
			{
				return jsonNode;
			}
			if (jsonNode?["data"] is JsonObject && Str(jsonNode, "app").Contains("安卓"))
			{
				err = "这是安卓版“数据保存位置”里的自动备份文件，不能直接导入电脑版。\n请在安卓版“设置 → 数据 → 导出数据”里导出同步文件。";
			}
			else
			{
				err = "这不是任我行日历的同步文件。";
			}
		}
		catch (Exception ex)
		{
			err = "无法读取文件：" + ex.Message;
		}
		return null;
	}

	public static string Apply(AppSettings s, JsonNode o, bool replace)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		HashSet<string> dead = new HashSet<string>();
		if (!replace && o?["deleted"] is JsonArray jsonArray)
		{
			foreach (JsonNode item in jsonArray)
			{
				string text = item?.ToString() ?? "";
				int num5 = text.IndexOf('|');
				string key = ((num5 > 0) ? text.Substring(0, num5) : text);
				if (key.Length != 0)
				{
					dead.Add(key);
					if (s.Deleted == null)
					{
						List<string> list = (s.Deleted = new List<string>());
					}
					if (!s.Deleted.Any((string z) => z.StartsWith(key + "|")))
					{
						s.Deleted.Add(text);
					}
				}
			}
		}
		if (!replace)
		{
			foreach (string item2 in s.Deleted ?? new List<string>())
			{
				int num6 = item2.IndexOf('|');
				dead.Add((num6 > 0) ? item2.Substring(0, num6) : item2);
			}
		}
		Dictionary<string, CalEvent> dictionary = EventStore.All.ToDictionary((CalEvent e) => e.Id, (CalEvent e) => e);
		List<CalEvent> list3 = (replace ? new List<CalEvent>() : EventStore.All.ToList());
		foreach (JsonNode item3 in Arr(o, "events"))
		{
			string text2 = Str(item3, "title").Trim();
			if (text2.Length == 0)
			{
				continue;
			}
			string id = Str(item3, "id");
			if (string.IsNullOrEmpty(id))
			{
				id = Guid.NewGuid().ToString("N");
			}
			CalEvent calEvent = list3.FirstOrDefault((CalEvent z) => z.Id == id);
			if (calEvent == null)
			{
				calEvent = new CalEvent
				{
					Id = id
				};
				if (dictionary.TryGetValue(id, out var value))
				{
					calEvent.LastFired = value.LastFired;
				}
				list3.Add(calEvent);
			}
			calEvent.Title = text2;
			calEvent.Date = Day(Str(item3, "date"), DateTime.Today);
			TimeSpan? timeSpan = Hm(Str(item3, "time"));
			calEvent.Time = ((!timeSpan.HasValue) ? "" : timeSpan.Value.ToString("hh\\:mm"));
			calEvent.Repeat = (Repeat)Math.Clamp(Int(item3, "repeat"), 0, 6);
			calEvent.LunarMonth = Int(item3, "lunarMonth");
			calEvent.LunarDay = Int(item3, "lunarDay");
			if (item3["reminders"] is JsonArray source)
			{
				calEvent.Reminders = source.Where((JsonNode z) => z != null).Select((JsonNode z) =>
				{
					try
					{
						return (int)z.GetValue<double>();
					}
					catch
					{
						return 0;
					}
				}).ToList();
			}
			else if ((item3["reminders"] != null) | replace)
			{
				calEvent.Reminders = null;
			}
			calEvent.Persist = Bool(item3, "persist");
			calEvent.Private = Bool(item3, "private");
			num++;
		}
		list3.RemoveAll((CalEvent e) => Dead("event", e.Id));
		EventStore.All = list3;
		EventStore.Save();
		List<CustomFest> list4 = (replace ? new List<CustomFest>() : s.CustomFestivals.ToList());
		Dictionary<string, CustomFest> dictionary2 = (from f in s.CustomFestivals
			group f by FKey(f.Name, f.Lunar, f.Month, f.Day)).ToDictionary((IGrouping<string, CustomFest> g) => g.Key, (IGrouping<string, CustomFest> g) => g.First());
		foreach (JsonNode item4 in Arr(o, "festivals"))
		{
			string text3 = Str(item4, "name").Trim();
			if (text3.Length == 0)
			{
				continue;
			}
			bool flag = Bool(item4, "lunar");
			int num7 = Math.Clamp(Int(item4, "month", 1), 1, 12);
			int num8 = Math.Clamp(Int(item4, "day", 1), 1, flag ? 30 : 31);
			string k = FKey(text3, flag, num7, num8);
			CustomFest customFest = list4.FirstOrDefault((CustomFest z) => FKey(z.Name, z.Lunar, z.Month, z.Day) == k);
			if (customFest == null)
			{
				customFest = new CustomFest
				{
					Name = text3,
					Lunar = flag,
					Month = num7,
					Day = num8
				};
				if (dictionary2.TryGetValue(k, out var value2))
				{
					customFest.LastFired = value2.LastFired;
				}
				list4.Add(customFest);
			}
			customFest.Year = Int(item4, "year");
			customFest.Note = Str(item4, "note");
			customFest.Remind = Int(item4, "remind");
			num2++;
		}
		s.CustomFestivals = list4;
		List<NoteItem> list5 = (replace ? new List<NoteItem>() : NoteStore.All.ToList());
		foreach (JsonNode item5 in Arr(o, "notes"))
		{
			string text4 = Str(item5, "title");
			string text5 = Str(item5, "text");
			if (string.IsNullOrWhiteSpace(text4) && string.IsNullOrWhiteSpace(text5))
			{
				continue;
			}
			string id2 = Str(item5, "id");
			if (string.IsNullOrEmpty(id2))
			{
				id2 = Guid.NewGuid().ToString("N");
			}
			DateTime dateTime = FromMs(Long(item5, "updated", Ms(DateTime.Now)));
			NoteItem noteItem = list5.FirstOrDefault((NoteItem z) => z.Id == id2);
			if (noteItem == null || replace || !(noteItem.Updated > dateTime))
			{
				if (noteItem == null)
				{
					noteItem = new NoteItem
					{
						Id = id2
					};
					list5.Add(noteItem);
				}
				noteItem.Title = text4;
				noteItem.Text = text5;
				noteItem.Pinned = Bool(item5, "pinned");
				noteItem.Created = FromMs(Long(item5, "created", Long(item5, "updated", 0L)));
				noteItem.Updated = dateTime;
				num3++;
			}
		}
		list5.RemoveAll((NoteItem n) => Dead("note", n.Id));
		NoteStore.All = list5;
		NoteStore.Save();
		int num9 = 0;
		if ((o?["todos"] is JsonArray) | replace)
		{
			List<TodoItem> list6 = (replace ? new List<TodoItem>() : TodoStore.All.ToList());
			foreach (JsonNode item6 in Arr(o, "todos"))
			{
				string text6 = Str(item6, "title").Trim();
				if (text6.Length == 0)
				{
					continue;
				}
				string id3 = Str(item6, "id");
				if (string.IsNullOrEmpty(id3))
				{
					id3 = Guid.NewGuid().ToString("N");
				}
				long num10 = Long(item6, "updated", DateTimeOffset.Now.ToUnixTimeMilliseconds());
				TodoItem todoItem = list6.FirstOrDefault((TodoItem z) => z.Id == id3);
				if (todoItem == null || replace || todoItem.Updated <= num10)
				{
					if (todoItem == null)
					{
						todoItem = new TodoItem
						{
							Id = id3
						};
						list6.Add(todoItem);
					}
					todoItem.ParentId = Str(item6, "parent");
					todoItem.Title = text6;
					todoItem.Note = Str(item6, "note");
					todoItem.Done = Bool(item6, "done");
					todoItem.Due = Str(item6, "due");
					todoItem.Priority = Math.Clamp(Int(item6, "priority"), 0, 3);
					todoItem.Important = Bool(item6, "important");
					todoItem.Pomos = Int(item6, "pomos");
					todoItem.Created = Long(item6, "created", num10);
					todoItem.Updated = num10;
					todoItem.DoneAt = Long(item6, "doneAt", 0L);
					num9++;
				}
			}
			list6.RemoveAll((TodoItem t) => Dead("todo", t.Id));
			TodoStore.All = list6;
			TodoStore.Save();
		}
		Dictionary<string, CountdownItem> dictionary3 = (from c in s.Countdowns
			group c by c.Id).ToDictionary((IGrouping<string, CountdownItem> g) => g.Key, (IGrouping<string, CountdownItem> g) => g.First());
		List<CountdownItem> list7 = (replace ? new List<CountdownItem>() : s.Countdowns.ToList());
		foreach (JsonNode item7 in Arr(o, "countdowns"))
		{
			string text7 = Str(item7, "name").Trim();
			if (text7.Length == 0)
			{
				continue;
			}
			string id4 = Str(item7, "id");
			if (string.IsNullOrEmpty(id4))
			{
				id4 = Guid.NewGuid().ToString("N");
			}
			CountdownItem countdownItem = list7.FirstOrDefault((CountdownItem z) => z.Id == id4);
			if (countdownItem == null)
			{
				countdownItem = new CountdownItem
				{
					Id = id4
				};
				if (dictionary3.TryGetValue(id4, out var value3))
				{
					countdownItem.LastFired = value3.LastFired;
					countdownItem.OnTaskbar = value3.OnTaskbar;
					countdownItem.State = value3.State;
					countdownItem.PausedAt = value3.PausedAt;
				}
				list7.Add(countdownItem);
			}
			countdownItem.Name = text7;
			countdownItem.HasTime = Bool(item7, "hasTime");
			DateTime dateTime2 = Day(Str(item7, "date"), DateTime.Today);
			TimeSpan? timeSpan2 = Hm(Str(item7, "time"));
			countdownItem.Target = ((countdownItem.HasTime && timeSpan2.HasValue) ? (dateTime2 + timeSpan2.Value) : dateTime2);
			countdownItem.Lunar = Bool(item7, "lunar");
			countdownItem.LunarMonth = Int(item7, "lunarMonth");
			countdownItem.LunarDay = Int(item7, "lunarDay");
			countdownItem.LunarLeap = Bool(item7, "lunarLeap");
			countdownItem.Yearly = Bool(item7, "yearly");
			countdownItem.Remind = Bool(item7, "remind", def: true);
			countdownItem.Note = Str(item7, "note");
			if (item7["onTaskbar"] != null)
			{
				countdownItem.OnTaskbar = Bool(item7, "onTaskbar");
			}
			num4++;
		}
		list7.RemoveAll((CountdownItem c) => Dead("countdown", c.Id));
		s.Countdowns = list7;
		if ((o?["alarms"] is JsonArray) | replace)
		{
			List<AlarmItem> list8 = (replace ? new List<AlarmItem>() : s.Alarms.ToList());
			foreach (JsonNode item8 in Arr(o, "alarms"))
			{
				string id5 = Str(item8, "id");
				if (string.IsNullOrEmpty(id5))
				{
					id5 = Guid.NewGuid().ToString("N");
				}
				AlarmItem alarmItem = list8.FirstOrDefault((AlarmItem z) => z.Id == id5);
				AlarmItem alarmItem2 = s.Alarms.FirstOrDefault((AlarmItem z) => z.Id == id5);
				if (alarmItem == null)
				{
					alarmItem = new AlarmItem
					{
						Id = id5
					};
					list8.Add(alarmItem);
				}
				alarmItem.Enabled = Bool(item8, "enabled", def: true);
				alarmItem.Hour = Math.Clamp(Int(item8, "hour", 7), 0, 23);
				alarmItem.Minute = Math.Clamp(Int(item8, "minute"), 0, 59);
				alarmItem.Days = Int(item8, "days") & 0x7F;
				alarmItem.Workday = Bool(item8, "workday");
				alarmItem.Holiday = Bool(item8, "holiday");
				alarmItem.Label = Str(item8, "label", "闹钟");
				alarmItem.Detail = Str(item8, "detail");
				alarmItem.Voice = Bool(item8, "voice", def: true);
				alarmItem.Weather = Bool(item8, "weather");
				int num11 = Math.Clamp(Int(item8, "sound"), 0, 2);
				if (alarmItem2 == null || alarmItem2.Sound != 3 || num11 != 0)
				{
					alarmItem.Sound = num11;
				}
				if (alarmItem2 != null)
				{
					alarmItem.LastFired = alarmItem2.LastFired;
				}
				alarmItem.Created = DateTime.Now;
			}
			s.Alarms = list8;
		}
		if (o?["plus"] is JsonObject jsonObject)
		{
			try
			{
				PlusData plusData = JsonSerializer.Deserialize<PlusData>(jsonObject.ToJsonString(), CaseInsensitive);
				if (plusData != null)
				{
					PlusData d = Plus.D;
					if (replace)
					{
						d.Shifts = plusData.Shifts;
						d.Courses = plusData.Courses;
						d.Habits = plusData.Habits;
						d.Tickets = plusData.Tickets;
						d.Docs = plusData.Docs ?? new List<DocItem>();
						d.Pays = plusData.Pays ?? new List<PayItem>();
						d.Babies = plusData.Babies ?? new List<BabyItem>();
					}
					else
					{
						foreach (ShiftRule x in plusData.Shifts)
						{
							d.Shifts.RemoveAll((ShiftRule z) => z.Id == x.Id);
							d.Shifts.Add(x);
						}
						foreach (Course x2 in plusData.Courses)
						{
							d.Courses.RemoveAll((Course z) => z.Id == x2.Id);
							d.Courses.Add(x2);
						}
						foreach (DocItem x3 in plusData.Docs ?? new List<DocItem>())
						{
							d.Docs.RemoveAll((DocItem z) => z.Id == x3.Id);
							d.Docs.Add(x3);
						}
						foreach (PayItem x4 in plusData.Pays ?? new List<PayItem>())
						{
							d.Pays.RemoveAll((PayItem z) => z.Id == x4.Id);
							d.Pays.Add(x4);
						}
						foreach (BabyItem x5 in plusData.Babies ?? new List<BabyItem>())
						{
							d.Babies.RemoveAll((BabyItem z) => z.Id == x5.Id);
							d.Babies.Add(x5);
						}
						d.Docs.RemoveAll((DocItem docItem) => Dead("doc", docItem.Id));
						d.Pays.RemoveAll((PayItem payItem) => Dead("pay", payItem.Id));
						d.Babies.RemoveAll((BabyItem babyItem) => Dead("baby", babyItem.Id));
						foreach (TicketPlan x6 in plusData.Tickets)
						{
							TicketPlan ticketPlan = d.Tickets.FirstOrDefault((TicketPlan z) => z.Id == x6.Id);
							if (ticketPlan != null)
							{
								x6.Fired = ticketPlan.Fired;
							}
							d.Tickets.RemoveAll((TicketPlan z) => z.Id == x6.Id);
							d.Tickets.Add(x6);
						}
						foreach (Habit x7 in plusData.Habits)
						{
							Habit habit = d.Habits.FirstOrDefault((Habit z) => z.Id == x7.Id);
							if (habit == null)
							{
								d.Habits.Add(x7);
								continue;
							}
							habit.Name = x7.Name;
							habit.Checks = habit.Checks.Union(x7.Checks).ToList();
						}
					}
					if (!string.IsNullOrEmpty(plusData.TermStart))
					{
						d.TermStart = plusData.TermStart;
						d.TermWeeks = plusData.TermWeeks;
						List<string> periods = plusData.Periods;
						if (periods != null && periods.Count > 0)
						{
							d.Periods = plusData.Periods;
						}
					}
					Plus.Save();
				}
			}
			catch (Exception ex)
			{
				Paths.Log("导入 plus 失败：" + ex.Message);
			}
		}
		List<SavedCity> list9 = (replace ? new List<SavedCity>() : s.Cities.ToList());
		foreach (JsonNode item9 in Arr(o, "cities"))
		{
			string name = Str(item9, "name").Trim();
			double num12 = Dbl(item9, "lat");
			double num13 = Dbl(item9, "lon");
			if (name.Length == 0 || (num12 == 0.0 && num13 == 0.0))
			{
				continue;
			}
			SavedCity savedCity = list9.FirstOrDefault((SavedCity z) => z.Name == name);
			if (savedCity == null)
			{
				if (list9.Count >= 10)
				{
					continue;
				}
				savedCity = new SavedCity
				{
					Name = name
				};
				list9.Add(savedCity);
			}
			savedCity.Lat = num12;
			savedCity.Lon = num13;
		}
		s.Cities = list9;
		List<string> list10 = (from jsonNode in Arr(o, "worldCities")
			select (jsonNode.GetValueKind() != JsonValueKind.String) ? "" : jsonNode.GetValue<string>().Trim() into text10
			where text10.Length > 0
			select text10).ToList();
		if (o["worldCities"] is JsonArray)
		{
			if (replace)
			{
				s.WorldCities = list10.Distinct().ToList();
			}
			else
			{
				foreach (string item10 in list10)
				{
					if (!s.WorldCities.Contains(item10))
					{
						s.WorldCities.Add(item10);
					}
				}
			}
		}
		List<IcsSub> list11 = (replace ? new List<IcsSub>() : s.IcsSubs.ToList());
		foreach (JsonNode item11 in Arr(o, "icsSubs"))
		{
			string url = Str(item11, "url").Trim();
			if (url.Length == 0)
			{
				continue;
			}
			IcsSub icsSub = list11.FirstOrDefault((IcsSub z) => Norm(z.Url) == Norm(url));
			if (icsSub == null)
			{
				icsSub = s.IcsSubs.FirstOrDefault((IcsSub z) => Norm(z.Url) == Norm(url))?.Clone() ?? new IcsSub
				{
					Url = url
				};
				list11.Add(icsSub);
			}
			string text8 = Str(item11, "name").Trim();
			if (text8.Length > 0)
			{
				icsSub.Name = text8;
			}
			icsSub.Enabled = Bool(item11, "enabled", def: true);
			icsSub.Remind = Bool(item11, "remind");
		}
		s.IcsSubs = list11;
		if (o["settings"] is JsonObject jsonObject2)
		{
			TimeSpan? timeSpan3 = Hm(Str(jsonObject2, "festRemindTime"));
			if (timeSpan3.HasValue)
			{
				s.FestRemindTime = timeSpan3.Value.ToString("hh\\:mm");
			}
			int num14 = Int(jsonObject2, "icsHours");
			if (num14 > 0)
			{
				s.IcsHours = num14;
			}
			if (jsonObject2["weekStartsMonday"] != null)
			{
				s.WeekStartsMonday = Bool(jsonObject2, "weekStartsMonday", def: true);
			}
			string text9 = Str(jsonObject2, "amapKey").Trim();
			if (text9.Length > 0)
			{
				s.AmapKey = text9;
			}
			ApplyFeatures(s, jsonObject2["features"]);
		}
		s.Save();
		return $"已导入：日程 {num} 条、待办 {num9} 项、自定义节日 {num2} 个、记事本 {num3} 篇、倒计时 {num4} 个，城市和订阅日历也已{(replace ? "替换" : "合并")}。";
		bool Dead(string kind, string text10)
		{
			return dead.Contains(kind + ":" + text10);
		}
		static string FKey(string n, bool l, int m, int value4)
		{
			return $"{n.Trim()}|{l}|{m}|{value4}";
		}
		static string Norm(string u)
		{
			u = u.Trim();
			if (u.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
			{
				string text10 = u;
				u = "https://" + text10.Substring(9, text10.Length - 9);
			}
			return u.TrimEnd('/').ToLowerInvariant();
		}
	}
}
