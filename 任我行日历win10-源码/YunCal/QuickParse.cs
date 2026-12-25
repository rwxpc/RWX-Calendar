using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace YunCal;

public static class QuickParse
{
	public static string CnNum(string s)
	{
		return Regex.Replace(s, "[零〇一二两三四五六七八九十百]+(?=\\s*(点|时|分|号|日|月|天|周|星期|个|小时|钟|刻|年|:|：))", (Match m) =>
		{
			string value = m.Value;
			if (value.IndexOf('十') < 0 && value.IndexOf('百') < 0)
			{
				return string.Concat(value.Select((char ch) => D(ch).ToString()));
			}
			int num = 0;
			int num2 = 0;
			string text = value;
			foreach (char c in text)
			{
				switch (c)
				{
				case '十':
					num += ((num2 == 0) ? 1 : num2) * 10;
					num2 = 0;
					break;
				case '百':
					num += ((num2 == 0) ? 1 : num2) * 100;
					num2 = 0;
					break;
				default:
					num2 = Math.Max(0, D(c));
					break;
				}
			}
			return (num + num2).ToString();
		});
		static int D(char ch)
		{
			int num = "零〇一二两三四五六七八九".IndexOf(ch);
			switch (num)
			{
			case 0:
			case 1:
				return 0;
			case 2:
				return 1;
			case 3:
			case 4:
				return 2;
			default:
				if (num > 4)
				{
					return num - 2;
				}
				return -1;
			}
		}
	}

	private static int Wd(string c)
	{
		int num = "日天1234567一二三四五六七".IndexOf(c);
		switch (num)
		{
		case 0:
		case 1:
			return 0;
		case 2:
		case 3:
		case 4:
		case 5:
		case 6:
		case 7:
		case 8:
			return (num - 1) % 7;
		default:
		{
			int num2 = num;
			if (num2 >= 9)
			{
				return (num2 - 8) % 7;
			}
			return -1;
		}
		}
	}

	public static QuickResult Parse(string input, DateTime now)
	{
		QuickResult r = new QuickResult
		{
			Date = now.Date
		};
		string s = " " + (input ?? "").Trim() + " ";
		s = s.Replace("今晚", "今天晚上").Replace("明晚", "明天晚上").Replace("今早", "今天早上")
			.Replace("明早", "明天早上");
		Match match = Regex.Match(s, "每个?(周|星期|礼拜)([一二三四五六日天1-7])");
		if (match.Success)
		{
			r.Repeat = Repeat.Weekly;
			s = s.Remove(match.Index, match.Length).Insert(match.Index, " 周" + match.Groups[2].Value + " ");
		}
		Match match2 = Regex.Match(s, "(下下|下个?|这个?|本)?(周|星期|礼拜)([一二三四五六日天1-7])");
		if (match2.Success)
		{
			int num = Wd(match2.Groups[3].Value);
			int num2 = (int)(now.DayOfWeek + 6) % 7;
			DateTime dateTime = now.Date.AddDays(-num2);
			int num3 = (num + 6) % 7;
			DateTime dateTime2 = dateTime.AddDays(num3);
			string value = match2.Groups[1].Value;
			if (value.StartsWith("下下"))
			{
				dateTime2 = dateTime2.AddDays(14.0);
			}
			else if (value.StartsWith("下"))
			{
				dateTime2 = dateTime2.AddDays(7.0);
			}
			else if (value == "" && dateTime2 < now.Date)
			{
				dateTime2 = dateTime2.AddDays(7.0);
			}
			r.Date = dateTime2;
			r.DateFound = true;
			s = s.Remove(match2.Index, match2.Length).Insert(match2.Index, " ");
		}
		Match match3 = Regex.Match(s, "每个?(工作日|天|日|周|星期|礼拜|月|年)");
		if (r.Repeat != Repeat.Weekly)
		{
			if (match3.Success)
			{
				QuickResult quickResult = r;
				Repeat repeat;
				switch (match3.Groups[1].Value)
				{
				case "工作日":
					repeat = Repeat.Workday;
					break;
				case "天":
				case "日":
					repeat = Repeat.Daily;
					break;
				case "月":
					repeat = Repeat.Monthly;
					break;
				case "年":
					repeat = Repeat.Yearly;
					break;
				default:
					repeat = Repeat.Weekly;
					break;
				}
				quickResult.Repeat = repeat;
				s = s.Remove(match3.Index, match3.Length).Insert(match3.Index, " ");
			}
			else
			{
				Match match4 = Regex.Match(s, "工作日");
				if (match4.Success)
				{
					r.Repeat = Repeat.Workday;
					s = s.Remove(match4.Index, match4.Length);
				}
			}
		}
		s = CnNum(s);
		bool flag;
		foreach (Match item2 in Regex.Matches(s, "提前\\s*(\\d+)\\s*(分钟|分|个?小时|个?钟头|天|周|星期)(提醒)?"))
		{
			int num4 = int.Parse(item2.Groups[1].Value);
			string value2 = item2.Groups[2].Value;
			int num5;
			if (value2.Contains("小时") || value2.Contains("钟头"))
			{
				num5 = num4 * 60;
			}
			else
			{
				int num6;
				switch (value2)
				{
				case "天":
					num6 = num4 * 1440;
					break;
				case "周":
				case "星期":
					flag = true;
					goto IL_042d;
				default:
					{
						flag = false;
						goto IL_042d;
					}
					IL_042d:
					num6 = (flag ? (num4 * 10080) : num4);
					break;
				}
				num5 = num6;
			}
			int item = num5;
			if (!r.Reminders.Contains(item))
			{
				r.Reminders.Add(item);
			}
		}
		s = Regex.Replace(s, "提前\\s*\\d+\\s*(分钟|分|个?小时|个?钟头|天|周|星期)(提醒)?", " ");
		if (Regex.IsMatch(s, "(到点|准时)提醒"))
		{
			if (!r.Reminders.Contains(0))
			{
				r.Reminders.Insert(0, 0);
			}
			s = Regex.Replace(s, "(到点|准时)提醒", " ");
		}
		if (r.Reminders.Count > 0 && !r.Reminders.Contains(0))
		{
			r.Reminders.Insert(0, 0);
		}
		if (!r.DateFound)
		{
			if (Take("(\\d{4})\\s*[年\\-/.]\\s*(\\d{1,2})\\s*[月\\-/.]\\s*(\\d{1,2})\\s*[日号]?", (Match m) => Safe(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value))) || Take("(\\d{1,2})\\s*月\\s*(\\d{1,2})\\s*[日号]?", (Match m) =>
			{
				DateTime? dateTime3 = Safe(now.Year, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
				return (!dateTime3.HasValue || !(dateTime3 < now.Date)) ? dateTime3 : new DateTime?(dateTime3.Value.AddYears(1));
			}) || Take("(?<![\\d:：])(\\d{1,2})[/](\\d{1,2})(?![\\d:：])", (Match m) =>
			{
				DateTime? dateTime3 = Safe(now.Year, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
				return (!dateTime3.HasValue || !(dateTime3 < now.Date)) ? dateTime3 : new DateTime?(dateTime3.Value.AddYears(1));
			}) || Take("大后天", (Match _) => now.Date.AddDays(3.0)) || Take("后天", (Match _) => now.Date.AddDays(2.0)) || Take("(明天|明日)", (Match _) => now.Date.AddDays(1.0)) || Take("(今天|今日)", (Match _) => now.Date) || Take("(\\d+)\\s*天(以)?后", (Match m) => now.Date.AddDays(int.Parse(m.Groups[1].Value))) || Take("(\\d+)\\s*(周|个星期)(以)?后", (Match m) => now.Date.AddDays(7 * int.Parse(m.Groups[1].Value))) || Take("下个?月\\s*(\\d{1,2})\\s*[日号]", (Match m) =>
			{
				DateTime dateTime3 = now.Date.AddMonths(1);
				return Safe(dateTime3.Year, dateTime3.Month, int.Parse(m.Groups[1].Value));
			}))
			{
				_ = 1;
			}
			else
				Take("(?<![\\d月])(\\d{1,2})\\s*[日号](?!\\s*[点时:])", (Match m) =>
				{
					DateTime? dateTime3 = Safe(now.Year, now.Month, int.Parse(m.Groups[1].Value));
					if (dateTime3.HasValue && dateTime3 < now.Date)
					{
						DateTime dateTime4 = now.Date.AddMonths(1);
						dateTime3 = Safe(dateTime4.Year, dateTime4.Month, int.Parse(m.Groups[1].Value));
					}
					return dateTime3;
				});
		}
		Match match6 = Regex.Match(s, "(凌晨|早上|早晨|清晨|上午|中午|午后|下午|傍晚|晚上|夜里|夜间|晚)?\\s*(\\d{1,2})\\s*(?:[:：]\\s*(\\d{1,2})|[点时]\\s*(半|一刻|三刻|(\\d{1,2})\\s*分?)?)");
		int num7;
		int num8;
		string value3;
		if (match6.Success)
		{
			num7 = int.Parse(match6.Groups[2].Value);
			num8 = 0;
			if (match6.Groups[3].Success)
			{
				num8 = int.Parse(match6.Groups[3].Value);
			}
			else if (match6.Groups[4].Value == "半")
			{
				num8 = 30;
			}
			else if (match6.Groups[4].Value == "一刻")
			{
				num8 = 15;
			}
			else if (match6.Groups[4].Value == "三刻")
			{
				num8 = 45;
			}
			else if (match6.Groups[5].Success)
			{
				num8 = int.Parse(match6.Groups[5].Value);
			}
			value3 = match6.Groups[1].Value;
			if (value3 != null)
			{
				int num5 = value3.Length;
				if (num5 != 1)
				{
					if (num5 == 2)
					{
						char c = value3[1];
						if ((uint)c <= 21518u)
						{
							if (c != '上')
							{
								if (c != '午')
								{
									if (c == '后' && value3 == "午后")
									{
										goto IL_0873;
									}
								}
								else if (value3 == "下午")
								{
									goto IL_0873;
								}
							}
							else if (value3 == "晚上")
							{
								goto IL_0873;
							}
						}
						else if (c != '晚')
						{
							if (c != '里')
							{
								if (c == '间' && value3 == "夜间")
								{
									goto IL_0873;
								}
							}
							else if (value3 == "夜里")
							{
								goto IL_0873;
							}
						}
						else if (value3 == "傍晚")
						{
							goto IL_0873;
						}
					}
				}
				else if (value3 == "晚")
				{
					goto IL_0873;
				}
			}
			flag = false;
			goto IL_087b;
		}
		goto IL_09b7;
		IL_09b7:
		string input2 = Regex.Replace(s, "\\s+", " ").Trim();
		input2 = Regex.Replace(input2, "^(提醒我|提醒|记得|别忘了|要|在|于|的|，|,|。|：|:)+", "").Trim();
		input2 = Regex.Replace(input2, "(提醒我|提醒|一下|，|,|。)+$", "").Trim();
		input2 = Regex.Replace(input2, "^(去|要)?(的)", "").Trim();
		r.Title = input2;
		return r;
		IL_087b:
		if (flag && num7 < 12)
		{
			num7 += 12;
		}
		if (value3 == "中午" && num7 < 6)
		{
			num7 += 12;
		}
		if (value3 == "凌晨" && num7 == 12)
		{
			num7 = 0;
		}
		if (num7 < 24 && num8 < 60)
		{
			r.Time = $"{num7:00}:{num8:00}";
			r.TimeFound = true;
			s = s.Remove(match6.Index, match6.Length).Insert(match6.Index, " ");
			if (!r.DateFound && now.Date + new TimeSpan(num7, num8, 0) < now && r.Repeat == Repeat.None)
			{
				r.Date = now.Date.AddDays(1.0);
			}
		}
		goto IL_09b7;
		IL_0873:
		flag = true;
		goto IL_087b;
		static DateTime? Safe(int y, int mo, int d)
		{
			try
			{
				return new DateTime(y, mo, d);
			}
			catch
			{
				return null;
			}
		}
		bool Take(string pat, Func<Match, DateTime?> f)
		{
			Match match7 = Regex.Match(s, pat);
			if (!match7.Success)
			{
				return false;
			}
			DateTime? dateTime3 = f(match7);
			if (!dateTime3.HasValue)
			{
				return false;
			}
			r.Date = dateTime3.Value;
			r.DateFound = true;
			s = s.Remove(match7.Index, match7.Length).Insert(match7.Index, " ");
			return true;
		}
	}

	public static async Task<QuickResult> ParseAi(AppSettings S, string input, DateTime now)
	{
		if (string.IsNullOrWhiteSpace(S.AiKey) || string.IsNullOrWhiteSpace(S.AiUrl))
		{
			return null;
		}
		try
		{
			string text = S.AiUrl.TrimEnd('/');
			if (!text.EndsWith("/chat/completions"))
			{
				text += "/chat/completions";
			}
			string text2 = "你是日程识别器。把用户的一句话解析成 JSON：{\"title\":\"\",\"date\":\"yyyy-MM-dd\",\"time\":\"HH:mm 或空\",\"repeat\":\"none|daily|weekly|monthly|yearly|workday\",\"reminders\":[提前分钟数]}。今天是 " + now.ToString("yyyy-MM-dd dddd HH:mm", new CultureInfo("zh-CN")) + "。只输出 JSON。";
			JsonObject jsonObject = new JsonObject();
			jsonObject["model"] = (string.IsNullOrWhiteSpace(S.AiModel) ? "deepseek-chat" : S.AiModel);
			jsonObject["temperature"] = 0;
			jsonObject["messages"] = new JsonArray(new JsonObject
			{
				["role"] = "system",
				["content"] = text2
			}, new JsonObject
			{
				["role"] = "user",
				["content"] = input
			});
			JsonObject jsonObject2 = jsonObject;
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, text)
			{
				Content = new StringContent(jsonObject2.ToJsonString(), Encoding.UTF8, "application/json")
			};
			req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + Dav.Unprotect(S.AiKey).Trim());
			using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(15.0));
			using HttpResponseMessage resp = await Dav.Http.SendAsync(req, cts.Token);
			string text3 = JsonNode.Parse(await resp.Content.ReadAsStringAsync())?["choices"]?[0]?["message"]?["content"]?.ToString() ?? "";
			int num = text3.IndexOf('{');
			int num2 = text3.LastIndexOf('}');
			if (num < 0 || num2 <= num)
			{
				return null;
			}
			JsonNode jsonNode = JsonNode.Parse(text3.Substring(num, num2 - num + 1));
			QuickResult quickResult = new QuickResult
			{
				Title = (jsonNode?["title"]?.ToString() ?? "")
			};
			if (DateTime.TryParse(jsonNode?["date"]?.ToString(), out var result))
			{
				quickResult.Date = result.Date;
				quickResult.DateFound = true;
			}
			if (TimeSpan.TryParse(jsonNode?["time"]?.ToString() ?? "", out var result2) && result2.TotalHours < 24.0)
			{
				quickResult.Time = $"{result2.Hours:00}:{result2.Minutes:00}";
				quickResult.TimeFound = true;
			}
			QuickResult quickResult2 = quickResult;
			quickResult2.Repeat = (jsonNode?["repeat"]?.ToString() ?? "") switch
			{
				"daily" => Repeat.Daily, 
				"weekly" => Repeat.Weekly, 
				"monthly" => Repeat.Monthly, 
				"yearly" => Repeat.Yearly, 
				"workday" => Repeat.Workday, 
				_ => Repeat.None, 
			};
			if (jsonNode?["reminders"] is JsonArray jsonArray)
			{
				foreach (JsonNode item in jsonArray)
				{
					if (int.TryParse(item?.ToString(), out var result3) && result3 >= 0)
					{
						quickResult.Reminders.Add(result3);
					}
				}
			}
			return (quickResult.Title.Length > 0) ? quickResult : null;
		}
		catch (Exception ex)
		{
			Paths.Log("AI 识别失败：" + ex.Message);
			return null;
		}
	}
}
