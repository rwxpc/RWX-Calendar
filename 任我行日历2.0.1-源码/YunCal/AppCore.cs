using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YunCal;

internal sealed class AppCore : ApplicationContext
{
	public const string ShowEventName = "RWXCalendarWin10_Local_ShowPanel";

	private EventWaitHandle _showEvent;

	private RegisteredWaitHandle _showWait;

	public static AppSettings? Settings;

	private readonly AppSettings S = (Settings = AppSettings.Load());

	private bool _exiting;

	private readonly ClockHost _clock;

	private bool _warming;

	private CalendarPanel _panel;

	private HoverCard _hover;

	private readonly System.Windows.Forms.Timer _releaseTimer = new System.Windows.Forms.Timer
	{
		Interval = 60000
	};

	private DateTime _lastTrim = DateTime.Now;

	private readonly System.Windows.Forms.Timer _tick = new System.Windows.Forms.Timer
	{
		Interval = 500
	};

	private readonly System.Windows.Forms.Timer _hoverDelay = new System.Windows.Forms.Timer
	{
		Interval = 350
	};

	private int _lastSecond = -1;

	// 到点日程提醒窗口已弹过的去重键（Id|yyyy-MM-dd），避免每秒轮询重复弹窗
	private readonly HashSet<string> _dueShown = new HashSet<string>();

	private int _lastMinute = -1;

	private DateTime _lastWeather = DateTime.MinValue;

	private SettingsForm _settings;

	private ToolsForm _tools;

	private HotkeyManager _hotkeys;

	private bool _syncing;

	private DateTime _lastAlert = DateTime.MinValue;

	private bool _alerting;

	private System.Windows.Forms.Timer _netDebounce;

	private bool _inTick;

	private DateTime _lastMemLog = DateTime.MinValue;

	private DateTime _lastMemGuard = DateTime.MinValue;

	private DateTime _lastUse = DateTime.Now;

	private DateTime _lastHover = DateTime.MinValue;

	private DateTime _toggleAt;

	private ContextMenuStrip _menu;

	private Form _menuHost;

	private int _menuDpi;

	private DateTime _menuAt;

	private int _menuRetry;

	private readonly HashSet<string> _aheadFired = new HashSet<string>();

	private string _dailyDone = "";

	private TimeSpan RetryDelay => Weather.Fails switch
	{
		1 => TimeSpan.FromMinutes(1.0), 
		2 => TimeSpan.FromMinutes(2.0), 
		3 => TimeSpan.FromMinutes(5.0), 
		_ => TimeSpan.FromMinutes(Math.Min(10 * (Weather.Fails - 3), 30)), 
	};

	public AppCore()
	{
		if (!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
		{
			SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
		}
		Program.Ui = SynchronizationContext.Current;
		_clock = new ClockHost(S);
		AlarmService.OpenRequested += () =>
		{
			ShowTools(6);
		};
		Alerts.Changed += () =>
		{
			Program.Ui?.Post((object? _) =>
			{
				try
				{
					_panel?.Invalidate();
					_clock.Tick(DateTime.Now, force: true);
				}
				catch
				{
				}
			}, null);
		};
		FestDb.Custom = S.CustomFestivals;
		Weather.Cfg = S;
		WxSources.LoadCache(S);
		TimerService.Finished += OnTimerFinished;
		TimerService.Restore(S);
		NetworkChange.NetworkAddressChanged += (object? _, EventArgs _) =>
		{
			Program.Ui?.Post((object? obj) =>
			{
				OnNetworkChanged();
			}, null);
		};
		SystemEvents.PowerModeChanged += (object _, PowerModeChangedEventArgs e3) =>
		{
			if (e3.Mode == PowerModes.Resume)
			{
				Program.Ui?.Post((object? obj) =>
				{
					OnNetworkChanged();
				}, null);
			}
		};
		SettingsForm.HotkeyFailures = () => _hotkeys?.Failed;
		HotkeyManager.IsEnabled = (string k) => k switch
		{
			"todo" => S.TodoOn, 
			"quickAdd" => S.QuickAddOn, 
			"views" => S.ViewsOn, 
			"plus" => PlusForm.AnyOn(S), 
			_ => true, 
		};
		if (S.QuickAddOn && !S.Hotkeys.ContainsKey("quickAdd"))
		{
			S.Hotkeys["quickAdd"] = "Ctrl+Alt+N";
			S.Hotkeys.TryAdd("views", "");
		}
		try
		{
			_hotkeys = new HotkeyManager();
			_hotkeys.Pressed += OnHotkey;
			_hotkeys.Apply(S.Hotkeys);
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		if (S.HotkeyConflictTip && _hotkeys != null && _hotkeys.Failed.Count > 0)
		{
			string msg = string.Join("，", _hotkeys.Failed.Select((KeyValuePair<string, string> f) => (HotkeyManager.Actions.FirstOrDefault(((string key, string name) a) => a.key == f.Key).name ?? f.Key) + " " + f.Value));
			System.Windows.Forms.Timer t0 = new System.Windows.Forms.Timer
			{
				Interval = 8000
			};
			t0.Tick += (object? _, EventArgs _) =>
			{
				t0.Stop();
				t0.Dispose();
				new ReminderToast("⌨ 快捷键冲突", "被其他程序占用，未生效：" + msg + "。可在 设置 → 常规 → 快捷键 里换一个。", null, Color.Empty).Show();
			};
			t0.Start();
		}
		_releaseTimer.Tick += (object? _, EventArgs _) =>
		{
			_releaseTimer.Stop();
			if (_panel != null && !_panel.Visible)
			{
				_panel.ReleaseCaches();
			}
			if (S.LowMemory)
			{
				ReleaseSettings();
			}
			if (S.LowMemory && _panel != null && !_panel.Visible)
			{
				_panel.Dispose();
				_panel = null;
			}
			if (S.LowMemory && (_panel == null || !_panel.Visible) && !MouseNearClock())
			{
				Native.TrimMemory();
				_lastTrim = DateTime.Now;
			}
			else
			{
				Native.CollectGarbage();
			}
		};
		System.Windows.Forms.Timer warm = new System.Windows.Forms.Timer
		{
			Interval = 8000
		};
		warm.Tick += (object? _, EventArgs _) =>
		{
			warm.Stop();
			warm.Dispose();
			WarmUp();
		};
		warm.Start();
		_clock.LeftClick += () =>
		{
			_hoverDelay.Stop();
			HideHover();
			if (_panel != null && _panel.Visible)
			{
				_panel.HidePanel();
			}
			else if (_panel == null || !((DateTime.Now - _panel.LastHidden).TotalMilliseconds < 300.0))
			{
				OpenPanel();
			}
		};
		_clock.RightClick += ShowClockMenu;
		_clock.HoverEnter += () =>
		{
			if (_panel == null || !_panel.Visible)
			{
				_hoverDelay.Start();
			}
			_lastHover = DateTime.Now;
			if (_panel == null && !S.LowMemory && !_warming)
			{
				_warming = true;
				BeginWarm();
			}
		};
		_clock.HoverLeave += () =>
		{
			_hoverDelay.Stop();
			HideHover();
		};
		_hoverDelay.Tick += (object? _, EventArgs _) =>
		{
			_hoverDelay.Stop();
			if (_panel == null || !_panel.Visible)
			{
				if (_hover == null)
				{
					_hover = new HoverCard();
				}
				_hover.ShowAt(_clock.ScreenBounds);
			}
		};
		if (S.ClockRev < 1)
		{
			S.ClockKind = 1;
			S.ClockRev = 1;
			S.Save();
		}
		try
		{
			_showEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, "RWXCalendarWin10_Local_ShowPanel");
			_showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent, (object? _, bool _) =>
			{
				Program.Ui?.Post((object? obj) =>
				{
					if (!_exiting)
					{
						HideHover();
						OpenPanel();
						if (_panel != null)
						{
							Native.SetForegroundWindow(_panel.Handle);
						}
					}
				}, null);
			}, null, -1, executeOnlyOnce: false);
		}
		catch (Exception e2)
		{
			Program.Log(e2);
		}
		_tick.Tick += (object? _, EventArgs _) =>
		{
			OnTick();
		};
		_tick.Start();
		RefreshData();
		Ics.Init(S);
		SystemEvents.UserPreferenceChanged += OnUserPref;
		SystemEvents.DisplaySettingsChanged += OnDisplay;
		SystemEvents.SessionEnding += (object _, SessionEndingEventArgs _) =>
		{
			try
			{
				SysClock.RestoreStandalone(S);
			}
			catch
			{
			}
		};
		if (!File.Exists(Paths.File("settings.json")))
		{
			S.Save();
		}
	}

	private static void Start(string target)
	{
		try
		{
			Process.Start(new ProcessStartInfo(target)
			{
				UseShellExecute = true
			})?.Dispose();
		}
		catch
		{
		}
	}

	private async Task AutoTimeSync()
	{
		if (_syncing)
		{
			return;
		}
		_syncing = true;
		try
		{
			S.LastTimeSync = DateTime.Now;
			S.Save();
			TimeSpan timeSpan = await TimeSync.QueryOffsetAsync(S.TimeServer);
			S.LastTimeOffsetMs = (int)timeSpan.TotalMilliseconds;
			S.Save();
			bool flag = Math.Abs(timeSpan.TotalSeconds) > 2.0;
			if (flag)
			{
				flag = await Task.Run(() => TimeSync.RunElevatedSync(S.TimeServer));
			}
			if (flag)
			{
				S.LastTimeOffsetMs = 0;
				S.Save();
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		finally
		{
			_syncing = false;
		}
	}

	private async Task RefreshAlerts()
	{
		if (_alerting)
		{
			return;
		}
		_alerting = true;
		try
		{
			await RefreshAlertsCore();
		}
		finally
		{
			_alerting = false;
		}
	}

	private async Task RefreshAlertsCore()
	{
		_lastAlert = DateTime.Now;
		if (!S.AlertEnabled)
		{
			Alerts.Active.Clear();
			Alerts.All.Clear();
			return;
		}
		try
		{
			List<AlertItem> list = await Alerts.RefreshAsync(S);
			foreach (AlertItem item in list.Take(3))
			{
				if (S.AlertPopup)
				{
					new ReminderToast(item.Quake ? "⚠ 地震信息" : "⚠ 气象灾害预警", item.Title, item.Url, item.Color).Show();
				}
			}
			if (list.Count > 0 && S.AlertPopup && !S.AlertVoice)
			{
				SoundQueue.Beep(SystemSounds.Exclamation);
			}
			if (list.Count > 0 && S.AlertVoice)
			{
				SoundQueue.Speak(S, "请注意，" + string.Join("。", from a in list.Take(3)
					select a.Title.Replace("（距你约", "，距离约").Replace("公里）", "公里")) + "。");
			}
			_clock.Tick(DateTime.Now, force: true);
			if (_panel != null && _panel.Visible)
			{
				_panel.Invalidate();
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	private async Task RefreshWeather()
	{
		_lastWeather = DateTime.Now;
		if (_panel != null && _panel.Visible)
		{
			_panel.Invalidate();
		}
		await Weather.RefreshAsync(S);
		await Weather.RefreshOthersAsync(S, force: true);
		await WxDetail.RefreshAsync(S.Lat, S.Lon);
		CheckEventWeather();
		await RefreshAlerts();
		_clock.Tick(DateTime.Now, force: true);
		if (_panel != null && _panel.Visible)
		{
			_panel.Invalidate();
		}
	}

	private void OnNetworkChanged()
	{
		if (_netDebounce == null)
		{
			_netDebounce = new System.Windows.Forms.Timer
			{
				Interval = 6000
			};
		}
		_netDebounce.Stop();
		_netDebounce.Tick -= NetDebounceTick;
		_netDebounce.Tick += NetDebounceTick;
		_netDebounce.Start();
	}

	private void NetDebounceTick(object s, EventArgs e)
	{
		_netDebounce.Stop();
		if (!Weather.Refreshing && (!Weather.Ok || Weather.FromCache || Weather.Fails > 0 || (DateTime.Now - Weather.Updated).TotalMinutes >= 15.0))
		{
			RefreshData();
		}
	}

	private void OnTimerFinished()
	{
		string text = ((TimerService.Label.Length > 0) ? TimerService.Label : "计时");
		new ReminderToast("⏳ 倒计时结束", text + "（" + TimerService.Format(TimerService.Total) + "）时间到", null, Color.Empty).Show();
		AlarmService.PlayCountdownSound(S);
		SoundQueue.Speak(S, "倒计时结束，" + text + "时间到。");
		_clock.Tick(DateTime.Now, force: true);
	}

	private void CheckCountdowns(DateTime now)
	{
		bool flag = false;
		foreach (CountdownItem countdown in S.Countdowns)
		{
			if (!countdown.Remind || countdown.State != 0)
			{
				continue;
			}
			DateTime dateTime;
			if (countdown.Yearly)
			{
				dateTime = countdown.Next(countdown.HasTime ? now.Date.AddTicks(-1L) : now.Date);
			}
			else
			{
				dateTime = (countdown.HasTime ? countdown.Target : countdown.Target.Date);
			}
			DateTime dateTime2 = (countdown.HasTime ? dateTime : (dateTime.Date + (TimeSpan.TryParse(S.FestRemindTime, out var result) ? result : new TimeSpan(9, 0, 0))));
			if (countdown.HasTime || !(dateTime.Date != now.Date))
			{
				string text = dateTime2.ToString("yyyy-MM-dd HH:mm");
				if (!(countdown.LastFired == text) && !(now < dateTime2) && !(now - dateTime2 > TimeSpan.FromHours(countdown.HasTime ? 1 : 15)))
				{
					countdown.LastFired = text;
					flag = true;
					new ReminderToast("⏰ 倒计时到了", countdown.Name + (string.IsNullOrEmpty(countdown.Note) ? "" : ("  " + countdown.Note)), null, Color.Empty).Show();
					AlarmService.PlayCountdownSound(S);
					SpeakReminder(countdown.HasTime ? ("倒计时提醒，" + countdown.Name + "，时间到了。") : ("倒计时提醒，今天是" + countdown.Name + "。"));
				}
			}
		}
		if (flag)
		{
			S.Save();
		}
	}

	private async Task RefreshData()
	{
		_lastWeather = DateTime.Now;
		RefreshHolidays();
		await Task.Run(() => Task.WhenAll(Weather.RefreshAsync(S), Weather.RefreshOthersAsync(S)));
		await Task.Run(() => WxDetail.RefreshAsync(S.Lat, S.Lon));
		CheckEventWeather();
		_clock.Tick(DateTime.Now, force: true);
		if (_panel != null && _panel.Visible)
		{
			_panel.Invalidate();
		}
		if (_panel != null && _panel.Visible)
		{
			PrefetchVoice();
		}
		await RefreshAlerts();
		_clock.Tick(DateTime.Now, force: true);
		if (_panel != null && _panel.Visible)
		{
			_panel.Invalidate();
		}
	}

	private void CheckEventWeather()
	{
		try
		{
			if (!S.EvWx || !Weather.Ok)
			{
				return;
			}
			DateTime now = DateTime.Now;
			if (now.Hour < 6 || now.Hour >= 23)
			{
				return;
			}
			HashSet<string> hashSet = new HashSet<string>(S.EvWxSent ?? new List<string>());
			bool flag = false;
			for (int off = 0; off <= 1; off++)
			{
				if (off == 1 && now.Hour < 18)
				{
					continue;
				}
				DateTime d = now.Date.AddDays(off);
				string item = d.ToString("yyyyMMdd");
				if (hashSet.Contains(item))
				{
					continue;
				}
				List<CalEvent> list = (from calEvent2 in EventStore.On(d)
					where off == 1 || string.IsNullOrEmpty(calEvent2.Time) || (TimeSpan.TryParse(calEvent2.Time, out var result) && d + result > now)
					orderby (!string.IsNullOrEmpty(calEvent2.Time)) ? calEvent2.Time : "99"
					select calEvent2).ToList();
				if (list.Count == 0)
				{
					continue;
				}
				WeatherDay weatherDay = Weather.Days.FirstOrDefault((WeatherDay x) => x.Date.Date == d);
				if (weatherDay == null)
				{
					continue;
				}
				WeatherDay weatherDay2 = Weather.DayOfMain(d.AddDays(-1.0));
				WxKind wxKind = Weather.Kind(weatherDay.Code);
				List<string> list2 = new List<string>();
				if (wxKind == WxKind.Drizzle || wxKind == WxKind.Rain || wxKind == WxKind.Snow || wxKind == WxKind.Thunder || weatherDay.Rain >= 60.0)
				{
					string item2;
					if (wxKind == WxKind.Snow)
					{
						item2 = Weather.Text(weatherDay.Code) + "，注意路滑";
					}
					else
					{
						item2 = ((wxKind == WxKind.Thunder) ? "有雷雨，带好雨具" : (((wxKind == WxKind.Rain || wxKind == WxKind.Drizzle) ? Weather.Text(weatherDay.Code) : "可能下雨") + "，记得带伞"));
					}
					list2.Add(item2);
				}
				if (weatherDay.Wind >= 0.0 && Weather.WindLevel(weatherDay.Wind) >= 6)
				{
					list2.Add($"风力约 {Weather.WindLevel(weatherDay.Wind)} 级");
				}
				if (weatherDay2 != null && weatherDay2.Max > -90.0 && weatherDay.Max > -90.0 && weatherDay2.Max - weatherDay.Max >= 8.0)
				{
					list2.Add($"比前一天降温 {Math.Round(weatherDay2.Max - weatherDay.Max)}°，注意保暖");
				}
				if (list2.Count != 0)
				{
					hashSet.Add(item);
					flag = true;
					CalEvent calEvent = list[0];
					new ReminderToast("\ud83c\udf02 " + ((off == 0) ? "今天" : "明天") + " " + (string.IsNullOrEmpty(calEvent.Time) ? "" : (calEvent.Time + " ")) + calEvent.Title + ((list.Count > 1) ? $" 等 {list.Count} 项" : ""), $"{Math.Round(weatherDay.Min)}~{Math.Round(weatherDay.Max)}°，" + string.Join("，", list2), null, Color.Empty).Show();
				}
			}
			if (flag)
			{
				string lim = DateTime.Today.AddDays(-2.0).ToString("yyyyMMdd");
				S.EvWxSent = hashSet.Where((string x) => string.CompareOrdinal(x, lim) > 0).ToList();
				S.Save();
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	private async Task RefreshHolidays()
	{
		try
		{
			await Task.Run(() => Holidays.RefreshAsync());
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		if (_panel != null && _panel.Visible)
		{
			_panel.Invalidate();
		}
	}

	private void OnTick()
	{
		if (_inTick)
		{
			return;
		}
		_inTick = true;
		try
		{
			DateTime now = DateTime.Now;
			bool flag = now.Second != _lastSecond;
			_lastSecond = now.Second;
			if (flag && now.Minute != _lastMinute)
			{
				_lastMinute = now.Minute;
				if (now.Second <= 10)
				{
					bool flag2 = false;
					bool active = Quiet.Active;
					if (!active)
					{
						if (now.Minute == 0 && S.HourlyChime && S.ChimeAllowed(now.Hour, 0))
						{
							Chime.PlayTime(S, now.Hour, 0, S.ChimeWithWeather);
							flag2 = true;
						}
						else if (now.Minute == 30 && S.HalfHourChime && S.ChimeAllowed(now.Hour, 30))
						{
							Chime.PlayTime(S, now.Hour, 30);
							flag2 = true;
						}
					}
					if ((S.WeatherSpeakDaily && now.ToString("HH:mm") == S.WeatherSpeakTime) & active)
					{
						Quiet.Defer(() =>
						{
							SpeakWeather(S.WeatherSpeakDays);
						});
					}
					else if (S.WeatherSpeakDaily && now.ToString("HH:mm") == S.WeatherSpeakTime)
					{
						if (flag2)
						{
							System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
							{
								Interval = 7000
							};
							t.Tick += (object? _, EventArgs _) =>
							{
								t.Stop();
								t.Dispose();
								SpeakWeather(S.WeatherSpeakDays);
							};
							t.Start();
						}
						else
						{
							SpeakWeather(S.WeatherSpeakDays);
						}
					}
				}
				if (S.WeatherInterval > 0 && (now - _lastWeather).TotalMinutes >= (double)S.WeatherInterval)
				{
					RefreshData();
				}
				else if (Weather.Fails > 0 && !Weather.Refreshing && now - Weather.LastTry >= RetryDelay)
				{
					RefreshData();
				}
				else if (S.WeatherInterval == 0 && (now - _lastWeather).TotalHours >= 12.0)
				{
					_lastWeather = now;
					RefreshHolidays();
				}
				if (S.TimeSyncAuto && (now - S.LastTimeSync).TotalHours >= 24.0)
				{
					AutoTimeSync();
				}
				MemoryWatch(now);
				DailyJobs(now);
				try
				{
					Dav.Tick(S, now);
				}
				catch (Exception e)
				{
					Program.Log(e);
				}
				try
				{
					PlusJobs(now);
				}
				catch (Exception e2)
				{
					Program.Log(e2);
				}
				if (Ics.Due(S))
				{
					Ics.RefreshAsync(S);
				}
				if (S.AlertEnabled && (now - _lastAlert).TotalMinutes >= 15.0 && !Weather.Refreshing)
				{
					RefreshAlerts();
				}
				if ((now - _lastTrim).TotalMinutes >= 30.0 && (_panel == null || !_panel.Visible) && (_hover == null || !_hover.Visible) && (now - _lastUse).TotalMinutes >= 30.0 && (now - _lastHover).TotalMinutes >= 5.0 && !MouseNearClock())
				{
					if (_panel != null && !_panel.Visible && (now - _lastUse).TotalMinutes >= 120.0)
					{
						_panel.Dispose();
						_panel = null;
					}
					Native.TrimMemory();
					_lastTrim = now;
					Rewarm();
				}
			}
			if (flag)
			{
				AlarmService.Tick(S, now);
				CheckReminders(now);
				// 到点日程：每秒检查，统一弹右下角「日程提醒」窗口（支持发送到待办事项/稍后/完成等操作）
				CheckDueWindowReminders(now);
				// 稍后提醒队列到期 → 重新弹出右下角提醒（每秒检查）
				List<CalEvent> snoozes = ScheduleReminderForm.TakeDueSnoozes();
				if (snoozes.Count > 0)
				{
					// 稍后重弹：同样先语音后弹窗，语音播完后由弹窗里的循环提示音接力
					foreach (CalEvent sv in snoozes)
					{
						if (TimeSpan.TryParse(sv.Time, out TimeSpan st)) SpeakReminder($"日程提醒，现在是{SpokenTime(st)}，{sv.Title}。");
					}
					ScheduleReminderForm.ShowFor(S, snoozes);
				}
				AlarmService.TimerTick(S);
				TimerService.Tick();
				if (now.Second % 2 == 0)
				{
					CheckCountdowns(now);
				}
			}
			_tick.Interval = Math.Max(50, 500 - DateTime.Now.Millisecond % 500 + 15);
		}
		catch (Exception e3)
		{
			Program.Log(e3);
		}
		finally
		{
			_inTick = false;
		}
	}

	private void MemoryWatch(DateTime now)
	{
		try
		{
			if ((_lastMemLog == DateTime.MinValue) ? ((now - Program.Started).TotalMinutes >= 3.0) : ((now - _lastMemLog).TotalMinutes >= 60.0))
			{
				_lastMemLog = now;
				string text = Paths.File("memory.log");
				try
				{
					if (File.Exists(text) && new FileInfo(text).Length > 200000)
					{
						File.Delete(text);
					}
				}
				catch
				{
				}
				File.AppendAllText(text, $"{now:yyyy-MM-dd HH:mm} 运行 {(now - Program.Started).TotalHours:0.0} 小时：{Native.MemoryReport()}\r\n");
			}
			if ((now - _lastMemGuard).TotalMinutes >= 10.0 && (_panel == null || !_panel.Visible) && (_hover == null || !_hover.Visible) && (now - _lastUse).TotalMinutes >= 5.0 && !MouseNearClock() && Native.PrivateMB() > 80)
			{
				_lastMemGuard = now;
				string text2 = Native.MemoryReport();
				Native.TrimMemory(emptyWorkingSet: false);
				Paths.Log("内存偏高，已回收。回收前：" + text2 + "；回收后：" + Native.MemoryReport());
			}
		}
		catch
		{
		}
	}

	private bool MouseNearClock()
	{
		try
		{
			Point position = Cursor.Position;
			Rectangle screenBounds = _clock.ScreenBounds;
			if (!screenBounds.IsEmpty && Rectangle.Inflate(screenBounds, 400, 200).Contains(position))
			{
				return true;
			}
			return !Screen.FromPoint(position).WorkingArea.Contains(position);
		}
		catch
		{
			return false;
		}
	}

	private void WarmUp()
	{
		if (HookHelp.Ui == null)
		{
			HookHelp.Ui = SynchronizationContext.Current;
		}
		if (Dav.Ui == null)
		{
			Dav.Ui = SynchronizationContext.Current;
		}
		TodoStore.S = S;
		try
		{
			SecondaryClock.OpenPanel = () =>
			{
				HideHover();
				OpenPanel();
				if (_panel != null)
				{
					Native.SetForegroundWindow(_panel.Handle);
				}
			};
			SecondaryClock.Sync(S);
			DeskWidget.Apply(S);
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		if (Backup.Recovered.Count > 0)
		{
			try
			{
				new ReminderToast("♻ 数据已自动恢复", "有数据文件损坏，已用最近的自动备份恢复：" + string.Join("、", Backup.Recovered), null, Color.Empty).Show();
			}
			catch
			{
			}
		}
		try
		{
			FontCache.Preload();
			if (!S.LowMemory)
			{
				if (_hover == null)
				{
					_hover = new HoverCard();
				}
				_ = _hover.Handle;
				EnsurePanel();
				_panel.WarmUp();
				EnsureTools(0);
				EnsureSettings();
			}
		}
		catch (Exception e2)
		{
			Program.Log(e2);
		}
		Native.TrimMemory();
		_lastTrim = DateTime.Now;
	}

	private void PrefetchVoice()
	{
		try
		{
			if (Weather.Main != null)
			{
				WeatherVoice.Prefetch(S, WeatherVoice.Script(Weather.Main, 0));
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	private void OpenPanel()
	{
		_releaseTimer.Stop();
		_lastUse = DateTime.Now;
		EnsurePanel();
		PrefetchVoice();
		Rectangle anchor = _clock.ScreenBounds;
		if (anchor.IsEmpty || anchor.Width <= 0)
		{
			Rectangle bounds = Screen.FromPoint(Cursor.Position).Bounds;
			anchor = new Rectangle(bounds.Right - 120, bounds.Bottom - 40, 120, 40);
		}
		_panel.ShowAt(anchor);
	}

	private void BeginInvokeToggle()
	{
		if (_exiting)
		{
			return;
		}
		_hoverDelay.Stop();
		HideHover();
		if (_panel != null && _panel.Visible)
		{
			_panel.HidePanel();
		}
		else if ((_panel == null || !((DateTime.Now - _panel.LastHidden).TotalMilliseconds < 250.0)) && !((DateTime.Now - _toggleAt).TotalMilliseconds < 250.0))
		{
			_toggleAt = DateTime.Now;
			OpenPanel();
			if (_panel != null)
			{
				Native.SetForegroundWindow(_panel.Handle);
			}
		}
	}

	private void EnsurePanel()
	{
		if (_panel == null)
		{
			_panel = new CalendarPanel(S);
			_panel.OpenSettings += ShowSettings;
			_panel.ExitRequested += ExitApp;
			_panel.SpeakWeather = SpeakWeather;
			_panel.RefreshWeather = RefreshWeather;
			_panel.Closed2 += () =>
			{
				_releaseTimer.Start();
			};
			_panel.MenuAction += DoAction;
		}
	}

	private void DoAction(string key)
	{
		if (key == null)
		{
			return;
		}
		switch (key.Length)
		{
		case 4:
			switch (key[0])
			{
			case 'o':
				if (key == "open")
				{
					HideHover();
					OpenPanel();
					if (_panel != null)
					{
						Native.SetForegroundWindow(_panel.Handle);
					}
				}
				break;
			case 'f':
				if (key == "fest")
				{
					ShowTools(2);
				}
				break;
			case 't':
				if (key == "todo" && S.TodoOn)
				{
					ShowTools(7);
				}
				break;
			case 'p':
				if (key == "plus")
				{
					PlusForm.ShowOnce(S);
				}
				break;
			case 'h':
				if (key == "half")
				{
					S.HalfHourChime = !S.HalfHourChime;
					S.Save();
				}
				break;
			case 's':
				if (key == "sync")
				{
					SyncChoice();
				}
				break;
			case 'e':
				if (key == "exit")
				{
					ExitApp();
				}
				break;
			}
			break;
		case 8:
			switch (key[0])
			{
			case 's':
				if (key == "settings")
				{
					ShowSettings();
				}
				if (key == "schedule")
				{
					SchedulePanel.ShowOnce(S, DateTime.Today);
				}
				break;
			case 'w':
				if (key == "wxdetail")
				{
					WxDetailForm.ShowOnce(S);
				}
				break;
			case 'q':
				if (key == "quickAdd")
				{
					QuickAddForm.ShowOnce(S);
				}
				break;
			case 'd':
				if (key == "datetime")
				{
					Start("ms-settings:dateandtime");
				}
				if (key == "desktodo")
				{
					DeskTodoForm.ShowOnce(S);
				}
				break;
			case 'e':
				if (key == "explorer")
				{
					RestartExplorer();
				}
				break;
			}
			break;
		case 7:
			switch (key[0])
			{
			case 'r':
				if (key == "refresh")
				{
					RefreshWeather();
				}
				break;
			case 'h':
				if (key == "history")
				{
					ShowTools(0);
				}
				break;
			case 's':
				if (key == "sysmenu")
				{
					SysClock.ShowSystemMenu(_clock.ScreenBounds);
				}
				break;
			case 't':
				if (key == "taskmgr")
				{
					Start("taskmgr.exe");
				}
				break;
			}
			break;
		case 5:
			switch (key[0])
			{
			case 's':
				if (key == "speak")
				{
					SpeakWeather(S.WeatherSpeakDays);
				}
				break;
			case 'w':
				if (key == "world")
				{
					ShowTools(1);
				}
				break;
			case 'n':
				if (key == "notes")
				{
					ShowTools(4);
				}
				break;
			case 'a':
				if (!(key == "alarm"))
				{
					if (key == "about")
					{
						AboutForm.ShowOnce();
					}
				}
				else
				{
					ShowTools(6);
				}
				break;
			case 'v':
				if (key == "views")
				{
					ViewsForm.ShowOnce(S);
				}
				break;
			case 'r':
				if (key == "reset")
				{
					ResetApp();
				}
				break;
			}
			break;
		case 6:
			switch (key[0])
			{
			case 'a':
				if (key == "alerts")
				{
					AlertManagerForm.ShowOnce(S);
				}
				break;
			case 'n':
				if (key == "nmcmap")
				{
					OpenNmcMap();
				}
				break;
			case 'h':
				if (key == "hourly")
				{
					S.HourlyChime = !S.HourlyChime;
					S.Save();
				}
				break;
			case 'f':
				if (key == "folder")
				{
					Start(Paths.Dir);
				}
				break;
			case 'e':
				if (key == "export")
				{
					ExportData();
				}
				break;
			case 'i':
				if (key == "import")
				{
					ImportData();
				}
				break;
			}
			break;
		case 10:
			if (key == "customFest")
			{
				ShowTools(3);
			}
			break;
		case 9:
			if (key == "countdown")
			{
				ShowTools(5);
			}
			break;
		}
	}

	private void ShowClockMenu()
	{
		if (_exiting || (_menu != null && _menu.Visible) || (DateTime.Now - _menuAt).TotalMilliseconds < 350.0)
		{
			return;
		}
		if ((Control.MouseButtons & MouseButtons.Right) != 0 && _menuRetry < 20)
		{
			_menuRetry++;
			System.Windows.Forms.Timer w = new System.Windows.Forms.Timer
			{
				Interval = 30
			};
			w.Tick += (object? _, EventArgs _) =>
			{
				w.Stop();
				w.Dispose();
				ShowClockMenu();
			};
			w.Start();
		}
		else
		{
			_menuRetry = 0;
			_menuAt = DateTime.Now;
			ShowClockMenuCore(retry: false);
		}
	}

	private void ShowClockMenuCore(bool retry)
	{
		_hoverDelay.Stop();
		HideHover();
		if (_panel != null && _panel.Visible)
		{
			_panel.HidePanel();
		}
		if (_menu == null)
		{
			_menu = new ContextMenuStrip
			{
				Font = new Font(UiFont.Name, 9.5f),
				ShowImageMargin = false,
				ShowCheckMargin = true
			};
			Add("打开任我行日历", "open");
			Add("设置…", "settings");
			Sep();
			Add("刷新天气", "refresh");
			Add("播报天气", "speak");
			Add("天气详情", "wxdetail");
			Add("整点报时", "hourly");
			Add("半点报时", "half");
			Sep();
			Add("历史上的今天", "history");
			Add("世界时间", "world");
			Add("节日查询", "fest");
			Add("自定义节日", "customFest");
			Add("记事本", "notes");
			Add("倒计时 / 计时器", "countdown");
			Add("闹钟", "alarm");
			Add("待办", "todo");
			Add("日程", "schedule");
			Add("待办事项", "desktodo");
			Add("快速添加日程…", "quickAdd");
			Add("日程视图（周/列表/年/多月）", "views");
			Add("百宝箱（历法、吉日、拼假、打卡、排班…）", "plus");
			_menu.Opening += (object? _, CancelEventArgs _) =>
			{
				foreach (ToolStripItem item in _menu.Items)
				{
					switch (item.Tag as string)
					{
					case "todo":
						item.Visible = S.TodoOn;
						break;
					case "quickAdd":
						item.Visible = S.QuickAddOn;
						break;
					case "views":
						item.Visible = S.ViewsOn;
						break;
					case "plus":
						item.Visible = PlusForm.AnyOn(S);
						break;
					}
				}
			};
			Add("预警管理", "alerts");
			Add("导出 / 导入数据", "sync");
			Add("中央气象台天气地图", "nmcmap");
			Sep();
			Add("Windows 任务栏菜单", "sysmenu");
			Add("任务管理器", "taskmgr");
			Add("日期和时间设置", "datetime");
			Add("重启资源管理器", "explorer");
			Sep();
			Add("关于任我行日历", "about");
			Add("重置软件…", "reset");
			Add("退出任我行日历", "exit");
			((ToolStripMenuItem)_menu.Items[0]).Font = new Font(_menu.Font, FontStyle.Bold);
			if (_menuHost == null)
			{
				_menuHost = new Form
				{
					FormBorderStyle = FormBorderStyle.None,
					ShowInTaskbar = false,
					Size = new Size(1, 1),
					StartPosition = FormStartPosition.Manual,
					Location = new Point(-32000, -32000),
					Opacity = 0.0
				};
				_menuHost.Show();
				_menuHost.Hide();
			}
		}
		foreach (ToolStripItem item2 in _menu.Items)
		{
			if (item2 is ToolStripMenuItem toolStripMenuItem)
			{
				toolStripMenuItem.Checked = (((string)toolStripMenuItem.Tag == "hourly") ? S.HourlyChime : ((string)toolStripMenuItem.Tag == "half" && S.HalfHourChime));
			}
		}
		Point position = Cursor.Position;
		Rectangle workingArea = Screen.FromPoint(position).WorkingArea;
		_menuHost.Location = new Point(Math.Max(workingArea.Left, Math.Min(position.X, workingArea.Right - 2)), Math.Max(workingArea.Top, Math.Min(position.Y, workingArea.Bottom - 2)));
		_menuHost.Show();
		Native.SetForegroundWindow(_menuHost.Handle);
		int dpiForWindow = (int)Native.GetDpiForWindow(_menuHost.Handle);
		if (_menuDpi != 0 && dpiForWindow != _menuDpi)
		{
			ContextMenuStrip menu = _menu;
			_menu = null;
			_menuHost.Hide();
			try
			{
				menu.Dispose();
			}
			catch
			{
			}
			_menuDpi = dpiForWindow;
			ShowClockMenuCore(retry);
			return;
		}
		_menuDpi = dpiForWindow;
		_menu.Closed -= MenuClosed;
		_menu.Closed += MenuClosed;
		_menu.PerformLayout();
		_menu.Show(position, (position.Y <= workingArea.Bottom - 40) ? ToolStripDropDownDirection.Default : ToolStripDropDownDirection.AboveLeft);
		if (retry)
		{
			return;
		}
		System.Windows.Forms.Timer chk = new System.Windows.Forms.Timer
		{
			Interval = 80
		};
		chk.Tick += (object? _, EventArgs _) =>
		{
			chk.Stop();
			chk.Dispose();
			if (_menu != null && _menu.Visible && (_menu.Width < 40 || _menu.Height < 40))
			{
				Program.Log(new Exception($"右键菜单尺寸异常 {_menu.Width}x{_menu.Height}，重新显示"));
				_menu.Close();
				ContextMenuStrip menu2 = _menu;
				_menu = null;
				try
				{
					menu2.Dispose();
				}
				catch
				{
				}
				ShowClockMenuCore(retry: true);
			}
		};
		chk.Start();
		void Add(string text, string key)
		{
			ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem(text)
			{
				Tag = key
			};
			toolStripMenuItem2.Click += (object? _, EventArgs _) =>
			{
				BeginInvokeAction(key);
			};
			_menu.Items.Add(toolStripMenuItem2);
		}
		void Sep()
		{
			_menu.Items.Add(new ToolStripSeparator());
		}
	}

	private void MenuClosed(object s, ToolStripDropDownClosedEventArgs e)
	{
		try
		{
			_menuHost?.Hide();
		}
		catch
		{
		}
	}

	private void BeginInvokeAction(string key)
	{
		System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
		{
			Interval = 120
		};
		t.Tick += (object? _, EventArgs _) =>
		{
			t.Stop();
			t.Dispose();
			DoAction(key);
		};
		t.Start();
	}

	private void ChangeDataDir(string? target)
	{
		string dir = Paths.Dir;
		if (target == null)
		{
			using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
			{
				Description = "选择任我行日历数据的新保存位置（会在里面使用这个文件夹本身）",
				ShowNewFolderButton = true,
#if !NET48
				UseDescriptionForTitle = true,
				InitialDirectory = dir
#endif
			};
			if (folderBrowserDialog.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(folderBrowserDialog.SelectedPath))
			{
				return;
			}
			target = folderBrowserDialog.SelectedPath;
			bool flag = Path.GetPathRoot(target)?.TrimEnd('\\') == target.TrimEnd('\\');
			bool flag2 = Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any() && !File.Exists(Path.Combine(target, "settings.json"));
			if (flag | flag2)
			{
				target = Path.Combine(target, "任我行日历数据");
			}
		}
		target = Path.GetFullPath(target);
		if (Paths.Same(target, dir))
		{
			MessageBox.Show("新位置和当前位置相同。", "任我行日历");
			return;
		}
		if (target.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
		{
			MessageBox.Show("新位置不能放在当前数据文件夹里面。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			return;
		}
		try
		{
			Directory.CreateDirectory(target);
		}
		catch (Exception ex)
		{
			MessageBox.Show("无法创建文件夹：" + ex.Message, "任我行日历");
			return;
		}
		if (!Paths.Writable(target))
		{
			MessageBox.Show("这个位置没有写入权限，请换一个文件夹。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			return;
		}
		bool flag3 = File.Exists(Path.Combine(target, "settings.json")) || File.Exists(Path.Combine(target, "events.json"));
		TaskDialogRadioButton taskDialogRadioButton = new TaskDialogRadioButton("迁移原数据到新位置（推荐）")
		{
			Checked = true
		};
		TaskDialogRadioButton item = new TaskDialogRadioButton(flag3 ? "不迁移，直接使用新位置里已有的任我行日历数据" : "不迁移，新位置从头开始（设置恢复默认，日程为空）");
		TaskDialogPage taskDialogPage = new TaskDialogPage
		{
			Caption = "更改数据保存位置",
			Heading = "数据保存位置改为：\n" + target,
			Text = "数据包括设置、日程、自定义节日、天气缓存、自定义报时语音等。" + (flag3 ? "\n\n注意：新位置里已经有任我行日历数据，选择迁移会用原数据覆盖它。" : "") + "\n\n更改后任我行日历会自动重新启动。",
			RadioButtons = { taskDialogRadioButton, item },
			Verification = new TaskDialogVerificationCheckBox("迁移成功后删除原位置的数据"),
			Icon = TaskDialogIcon.Information,
			Buttons = 
			{
				new TaskDialogButton("确定并重启"),
				TaskDialogButton.Cancel
			},
			DefaultButton = TaskDialogButton.Cancel
		};
		TaskDialogButton taskDialogButton = TaskDialog.ShowDialog(taskDialogPage, TaskDialogStartupLocation.CenterScreen);
		if (taskDialogButton == TaskDialogButton.Cancel || taskDialogButton == null)
		{
			return;
		}
		bool flag4 = taskDialogRadioButton.Checked;
		bool flag5 = flag4 && taskDialogPage.Verification.Checked;
		_settings?.Hide();
		Cursor.Current = Cursors.WaitCursor;
		try
		{
			S.Save();
			if (flag4)
			{
				int value = CopyDir(dir, target);
				Paths.Log($"数据已迁移到 {target}，共 {value} 个文件");
			}
			if (Paths.Same(target, Paths.DefaultDir))
			{
				try
				{
					File.Delete(Paths.PointerFile);
				}
				catch
				{
				}
			}
			else
			{
				File.WriteAllText(Paths.PointerFile, target);
			}
			if (flag5)
			{
				string[] files = Directory.GetFiles(dir);
				foreach (string text in files)
				{
					if (!Paths.Same(text, Paths.PointerFile))
					{
						try
						{
							File.Delete(text);
						}
						catch
						{
						}
					}
				}
				files = Directory.GetDirectories(dir);
				foreach (string path in files)
				{
					try
					{
						Directory.Delete(path, recursive: true);
					}
					catch
					{
					}
				}
				if (!Paths.Same(dir, Paths.DefaultDir))
				{
					try
					{
						Directory.Delete(dir, recursive: false);
					}
					catch
					{
					}
				}
			}
		}
		catch (Exception ex2)
		{
			Cursor.Current = Cursors.Default;
			Program.Log(ex2);
			MessageBox.Show("更改数据位置失败：" + ex2.Message + "\n\n原数据未改动，仍使用原位置。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			try
			{
				if (Paths.Same(dir, Paths.DefaultDir))
				{
					File.Delete(Paths.PointerFile);
				}
				else
				{
					File.WriteAllText(Paths.PointerFile, dir);
				}
				return;
			}
			catch
			{
				return;
			}
		}
		try
		{
			_tick.Stop();
			try
			{
				_hotkeys?.Dispose();
			}
			catch
			{
			}
			_clock.Dispose();
			Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart")
			{
				UseShellExecute = false
			})?.Dispose();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		ExitThread();
	}

	private static int CopyDir(string src, string dst)
	{
		int num = 0;
		Directory.CreateDirectory(dst);
		string[] files = Directory.GetFiles(src);
		foreach (string text in files)
		{
			if (!Paths.Same(text, Paths.PointerFile))
			{
				File.Copy(text, Path.Combine(dst, Path.GetFileName(text)), overwrite: true);
				num++;
			}
		}
		files = Directory.GetDirectories(src);
		foreach (string text2 in files)
		{
			num += CopyDir(text2, Path.Combine(dst, Path.GetFileName(text2)));
		}
		return num;
	}

	private void SyncChoice()
	{
		TaskDialogButton taskDialogButton = new TaskDialogButton("导出数据…");
		TaskDialogButton taskDialogButton2 = new TaskDialogButton("导入数据…");
		TaskDialogButton taskDialogButton3 = TaskDialog.ShowDialog(new TaskDialogPage
		{
			Caption = "任我行日历",
			Heading = "电脑版与安卓版同步（不用云）",
			Text = "导出：把日程、自定义节日、记事本、倒计时、城市、订阅日历存成一个文件，拷到手机后在安卓版“设置 → 数据 → 导入数据”导入。\n\n导入：选择安卓版或另一台电脑导出的同步文件。",
			Icon = TaskDialogIcon.Information,
			Buttons = 
			{
				taskDialogButton,
				taskDialogButton2,
				TaskDialogButton.Cancel
			},
			DefaultButton = taskDialogButton
		}, TaskDialogStartupLocation.CenterScreen);
		if (taskDialogButton3 == taskDialogButton)
		{
			ExportData();
		}
		else if (taskDialogButton3 == taskDialogButton2)
		{
			ImportData();
		}
	}

	private void ExportData()
	{
		try
		{
			S.Save();
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Title = "导出任我行日历数据",
				Filter = "任我行日历同步文件 (*.json)|*.json",
				DefaultExt = "json",
				AddExtension = true,
				FileName = "任我行日历同步_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".json",
				InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
			};
			if (saveFileDialog.ShowDialog() == DialogResult.OK)
			{
				string text = SyncData.Build(S);
				File.WriteAllText(saveFileDialog.FileName, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				JsonNode o = JsonNode.Parse(text);
				MessageBox.Show("已导出到：\n" + saveFileDialog.FileName + "\n\n" + SyncData.Summary(o) + "\n\n把这个文件用数据线、U 盘或微信/QQ 文件传输发到手机，在安卓版“设置 → 数据 → 导入数据”里选它即可。\n\n注意：文件里有记事本内容和高德 Key，请勿发给别人。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			}
		}
		catch (Exception ex)
		{
			Program.Log(ex);
			MessageBox.Show("导出失败：" + ex.Message, "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
	}

	private void ImportData()
	{
		string fileName;
		using (OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "导入任我行日历数据",
			Filter = "任我行日历同步文件 (*.json)|*.json|所有文件 (*.*)|*.*",
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
		})
		{
			if (openFileDialog.ShowDialog() != DialogResult.OK)
			{
				return;
			}
			fileName = openFileDialog.FileName;
		}
		JsonNode jsonNode = SyncData.Read(fileName, out string err);
		if (jsonNode == null)
		{
			MessageBox.Show(err, "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			return;
		}
		TaskDialogRadioButton item = new TaskDialogRadioButton("合并（推荐）：两边的数据都保留，同一条以文件里的为准，记事本保留最后修改的那份")
		{
			Checked = true
		};
		TaskDialogRadioButton taskDialogRadioButton = new TaskDialogRadioButton("覆盖：本机的日程、节日、记事本、倒计时、城市、订阅日历全部换成文件里的");
		TaskDialogPage taskDialogPage = new TaskDialogPage();
		taskDialogPage.Caption = "导入任我行日历数据";
		taskDialogPage.Heading = "导入“" + Path.GetFileName(fileName) + "”";
		taskDialogPage.Text = "来自：" + (jsonNode["app"]?.ToString() ?? "任我行日历") + "，导出于 " + jsonNode["exported"]?.ToString() + "\n" + SyncData.Summary(jsonNode) + "\n\n导入前会自动备份本机数据（数据文件夹里的 backup_导入前_*.json），导入后任我行日历自动重新启动。";
		taskDialogPage.RadioButtons.Add(item);
		taskDialogPage.RadioButtons.Add(taskDialogRadioButton);
		taskDialogPage.Icon = TaskDialogIcon.Information;
		taskDialogPage.Buttons.Add(new TaskDialogButton("导入并重启"));
		taskDialogPage.Buttons.Add(TaskDialogButton.Cancel);
		taskDialogPage.DefaultButton = TaskDialogButton.Cancel;
		TaskDialogButton taskDialogButton = TaskDialog.ShowDialog(taskDialogPage, TaskDialogStartupLocation.CenterScreen);
		if (taskDialogButton == TaskDialogButton.Cancel || taskDialogButton == null)
		{
			return;
		}
		string text;
		try
		{
			S.Save();
			try
			{
				File.WriteAllText(Paths.File("backup_导入前_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json"), SyncData.Build(S), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch
			{
			}
			text = SyncData.Apply(S, jsonNode, taskDialogRadioButton.Checked);
		}
		catch (Exception ex)
		{
			Program.Log(ex);
			MessageBox.Show("导入失败：" + ex.Message, "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			return;
		}
		MessageBox.Show(text + "\n\n任我行日历将重新启动。", "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
		try
		{
			_tick.Stop();
			try
			{
				_hotkeys?.Dispose();
			}
			catch
			{
			}
			_clock.Dispose();
			Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart")
			{
				UseShellExecute = false
			})?.Dispose();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		ExitThread();
	}

	private void RestoreBackup(string zip)
	{
		try
		{
			_tick.Stop();
			try
			{
				_hotkeys?.Dispose();
			}
			catch
			{
			}
			try
			{
				_clock.Dispose();
			}
			catch
			{
			}
			Backup.Restore(S, zip);
			Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart")
			{
				UseShellExecute = false
			})?.Dispose();
		}
		catch (Exception ex)
		{
			Program.Log(ex);
			MessageBox.Show("还原失败：" + ex.Message, "任我行日历", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
		ExitThread();
	}

	private void ResetApp()
	{
		TaskDialogPage taskDialogPage = new TaskDialogPage
		{
			Caption = "重置任我行日历",
			Heading = "把任我行日历恢复到刚安装时的状态？",
			Text = "所有设置（显示格式、时钟模式、城市、报时、语音、快捷键、面板外观等）都会恢复默认，系统时钟格式会还原，然后自动重新启动。",
			Verification = new TaskDialogVerificationCheckBox("同时清空日程、自定义节日、记事本和倒计时"),
			Icon = TaskDialogIcon.Warning,
			Buttons = 
			{
				new TaskDialogButton("重置并重启"),
				TaskDialogButton.Cancel
			},
			DefaultButton = TaskDialogButton.Cancel
		};
		TaskDialogButton taskDialogButton = TaskDialog.ShowDialog(taskDialogPage, TaskDialogStartupLocation.CenterScreen);
		if (taskDialogButton == TaskDialogButton.Cancel || taskDialogButton == null)
		{
			return;
		}
		bool flag = taskDialogPage.Verification.Checked;
		try
		{
			_tick.Stop();
			try
			{
				_hotkeys?.Dispose();
			}
			catch
			{
			}
			_clock.Dispose();
			AppSettings appSettings = new AppSettings();
			if (!flag)
			{
				appSettings.CustomFestivals = S.CustomFestivals;
				appSettings.Countdowns = S.Countdowns;
			}
			appSettings.Save();
			string[] array;
			if (flag)
			{
				array = new string[3] { "events.json", "notes.json", "notes.json.bak" };
				foreach (string name in array)
				{
					try
					{
						File.Delete(Paths.File(name));
					}
					catch
					{
					}
				}
			}
			array = new string[2] { "wx_cache.json", "error.log" };
			foreach (string name2 in array)
			{
				try
				{
					File.Delete(Paths.File(name2));
				}
				catch
				{
				}
			}
			Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart")
			{
				UseShellExecute = false
			})?.Dispose();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		ExitThread();
	}

	private void OpenNmcMap()
	{
		string target = ((!string.IsNullOrEmpty(Weather.PageUrl)) ? Weather.PageUrl : "https://www.nmc.cn/publish/forecast.html");
		if (string.IsNullOrEmpty(Weather.PageUrl) && Nmc.Covers(S.Lat, S.Lon))
		{
			string text = Nmc.ProvinceCode((Nmc.ByCode(S.NmcStation) ?? Nmc.Nearest(S.Lat, S.Lon).st)?.Prov);
			if (text != null)
			{
				target = "https://www.nmc.cn/publish/forecast/" + text + ".html";
			}
		}
		Start(target);
	}

	private void EnsureTools(int tab)
	{
		if (_tools != null && !_tools.IsDisposed)
		{
			return;
		}
		_tools = new ToolsForm(S, tab)
		{
			KeepAlive = !S.LowMemory
		};
		_tools.FestChanged += () =>
		{
			_panel?.Invalidate();
			_clock.Tick(DateTime.Now, force: true);
		};
		_tools.CountdownChanged += () =>
		{
			_clock.Tick(DateTime.Now, force: true);
		};
		_tools.FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_tools = null;
			_releaseTimer.Stop();
			_releaseTimer.Start();
		};
		_tools.VisibleChanged += (object? _, EventArgs _) =>
		{
			if (_tools != null && !_tools.Visible)
			{
				_releaseTimer.Stop();
				_releaseTimer.Start();
			}
		};
		_ = _tools.Handle;
	}

	private void Rewarm()
	{
		if (S.LowMemory)
		{
			return;
		}
		System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
		{
			Interval = 3000
		};
		t.Tick += (object? _, EventArgs _) =>
		{
			t.Stop();
			t.Dispose();
			try
			{
				if (_panel != null && !_panel.Visible)
				{
					_panel.WarmUp();
				}
				if (_tools != null && !_tools.Visible)
				{
					_ = _tools.Handle;
				}
			}
			catch
			{
			}
			try
			{
				if (_settings != null && (!_settings.Visible || _settings.Parked) && !_settings.IsDisposed)
				{
					using (Bitmap bitmap = new Bitmap(Math.Max(1, _settings.Width), Math.Max(1, _settings.Height)))
					{
						_settings.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
						return;
					}
				}
			}
			catch
			{
			}
		};
		t.Start();
	}

	private void ShowTools(int tab)
	{
		_lastUse = DateTime.Now;
		EnsureTools(tab);
		if (!_tools.Visible)
		{
			_tools.ShowTab(tab);
			_tools.Show();
		}
		else
		{
			_tools.ShowTab(tab);
		}
		_tools.Activate();
		Native.SetForegroundWindow(_tools.Handle);
	}

	private void OnHotkey(string key)
	{
		if (key == null)
		{
			return;
		}
		switch (key.Length)
		{
		case 5:
			switch (key[0])
			{
			case 'p':
				if (key == "panel")
				{
					if (_panel != null && _panel.Visible)
					{
						_panel.HidePanel();
						break;
					}
					HideHover();
					OpenPanel();
					Native.SetForegroundWindow(_panel.Handle);
				}
				break;
			case 'w':
				if (key == "world")
				{
					ShowTools(1);
				}
				break;
			case 'n':
				if (key == "notes")
				{
					ShowTools(4);
				}
				break;
			case 'a':
				if (key == "alarm")
				{
					ShowTools(6);
				}
				break;
			case 'v':
				if (key == "views")
				{
					ViewsForm.ShowOnce(S);
				}
				break;
			}
			break;
		case 9:
			switch (key[0])
			{
			case 's':
				if (key == "speakTime")
				{
					DateTime now = DateTime.Now;
					Chime.PlayTime(S, now.Hour, now.Minute);
				}
				break;
			case 'c':
				if (key == "countdown")
				{
					ShowTools(5);
				}
				break;
			}
			break;
		case 7:
			switch (key[0])
			{
			case 's':
				if (key == "speakWx")
				{
					SpeakWeather(S.WeatherSpeakDays);
				}
				break;
			case 'r':
				if (key == "refresh")
				{
					RefreshWeather();
				}
				break;
			case 'h':
				if (key == "history")
				{
					ShowTools(0);
				}
				break;
			}
			break;
		case 4:
			switch (key[0])
			{
			case 's':
				if (key == "stop")
				{
					WeatherVoice.Cancel();
				}
				break;
			case 'f':
				if (key == "fest")
				{
					ShowTools(2);
				}
				break;
			case 't':
				if (key == "todo" && S.TodoOn)
				{
					ShowTools(7);
				}
				break;
			case 'p':
				if (key == "plus")
				{
					PlusForm.ShowOnce(S);
				}
				break;
			}
			break;
		case 8:
			switch (key[0])
			{
			case 'q':
				if (key == "quickAdd")
				{
					QuickAddForm.ShowOnce(S);
				}
				break;
			case 's':
				if (key == "settings")
				{
					ShowSettings();
				}
				break;
			}
			break;
		case 10:
			if (key == "customFest")
			{
				ShowTools(3);
			}
			break;
		case 6:
			break;
		}
	}

	private void HideHover()
	{
		if (_hover == null || !_hover.Visible)
		{
			return;
		}
		try
		{
			_hover.Hide();
		}
		catch
		{
		}
	}

	private static void Speak(string text)
	{
		Chime.Speak(text);
	}

	public void SpeakWeather(int days)
	{
		WeatherVoice.Speak(S, WeatherVoice.Script(Weather.Main, days));
	}

	private void CheckFestReminders(DateTime now)
	{
		if (!TimeSpan.TryParse(S.FestRemindTime, out var result))
		{
			result = new TimeSpan(9, 0, 0);
		}
		if (now.TimeOfDay < result)
		{
			return;
		}
		List<(CustomFest, int, DateTime)> list = FestDb.DueToday(now.Date);
		if (list.Count == 0)
		{
			return;
		}
		string lastFired = now.ToString("yyyy-MM-dd");
		List<string> list2 = new List<string>();
		foreach (var item4 in list)
		{
			CustomFest item = item4.Item1;
			int item2 = item4.Item2;
			DateTime item3 = item4.Item3;
			item.LastFired = lastFired;
			list2.Add(FestDb.RemindSentence(item, item2, item3));
		}
		S.Save();
		new ReminderToast("\ud83c\udf89 节日提醒", string.Join("；", list2), null, Color.Empty).Show();
		SpeakReminder("节日提醒，" + string.Join("。", list2) + "。");
	}

	public static string SpokenTime(TimeSpan t)
	{
		int hours = t.Hours;
		int minutes = t.Minutes;
		string text;
		if (hours < 5)
		{
			text = "凌晨";
		}
		else if (hours < 9)
		{
			text = "早上";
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
		return text + ((hours > 12) ? (hours - 12) : ((hours != 0) ? hours : 0)) + "点" + ((minutes == 0) ? "整" : (minutes + "分"));
	}

	private void SpeakReminder(string text)
	{
		if (S.EventVoice)
		{
			SoundQueue.Speak(S, text);
		}
		else
		{
			SoundQueue.Beep(SystemSounds.Asterisk);
		}
	}

	private void CheckReminders(DateTime now)
	{
		if (now.Second == 5)
		{
			CheckFestReminders(now);
		}
		string text = now.ToString("yyyy-MM-dd");
		bool flag = false;
		foreach (CalEvent item3 in Ics.On(now.Date))
		{
			if (string.IsNullOrEmpty(item3.Time) || !item3.Remind || !TimeSpan.TryParse(item3.Time, out var result))
			{
				continue;
			}
			DateTime dateTime = now.Date + result;
			if (S.EventAhead > 0 && now < dateTime && now >= dateTime.AddMinutes(-S.EventAhead))
			{
				string item = item3.Id + "|" + text;
				if (!_aheadFired.Contains(item))
				{
					_aheadFired.Add(item);
					int value = (int)Math.Ceiling((dateTime - now).TotalMinutes);
					new ReminderToast("⏰ 即将开始", $"{item3.Time}  {item3.Title}（{value} 分钟后）", null, Color.Empty).Show();
					SpeakReminder($"日程提醒，{value}分钟后，{SpokenTime(result)}，{item3.Title}。");
				}
			}
			if (!Ics.Fired(item3) && now >= dateTime && now - dateTime < TimeSpan.FromMinutes(10.0))
			{
				Ics.SetFired(item3);
				// 融合版修订：到点统一弹右下角「日程提醒」窗口，不再弹旧的 ReminderToast 小提示条
				string key = item3.Id + "|" + now.ToString("yyyy-MM-dd");
				if (!_dueShown.Contains(key))
				{
					_dueShown.Add(key);
					// 先播语音，再弹窗口：ScheduleReminderForm.ShowFor 会立即启动「语音播完后的循环提示音」，
					// 若先弹窗再说话，ArmLoopBeep 的门控还没看到语音排队就会抢跑响一声。
					SpeakReminder($"日程提醒，现在是{SpokenTime(result)}，{item3.Title}。");
					ScheduleReminderForm.ShowFor(S, new List<CalEvent> { item3 });
				}
			}
		}
		if (now.Second % 5 != 0)
		{
			return;
		}
		TimeSpan timeSpan = (TimeSpan.TryParse(S.FestRemindTime, out var result2) ? result2 : new TimeSpan(9, 0, 0));
		foreach (CalEvent item4 in EventStore.All)
		{
			List<int> list = Offsets(item4, out var explicitSet);
			if (list.Count == 0)
			{
				continue;
			}
			bool flag2 = string.IsNullOrEmpty(item4.Time);
			if (flag2 && !explicitSet)
			{
				continue;
			}
			TimeSpan result3;
			if (flag2)
			{
				result3 = timeSpan;
			}
			else if (!TimeSpan.TryParse(item4.Time, out result3))
			{
				continue;
			}
			// 勾选了「法定工作日」的日程：只在法定工作日（含调休上班）提醒
			bool workdayOnly = explicitSet && EventEditForm.IsWorkdayOnly(item4.Reminders);
			int num = list.Max();
			DateTime dateTime2 = now.Date;
			while (dateTime2 <= now.Date.AddMinutes(num).AddDays(1.0))
			{
				if (item4.OccursOn(dateTime2) && (!workdayOnly || Life.IsWorkday(dateTime2)))
				{
					DateTime dateTime3 = dateTime2 + result3;
					foreach (int item5 in list)
					{
						DateTime dateTime4 = dateTime3.AddMinutes(-item5);
						if (now < dateTime4 || now - dateTime4 >= TimeSpan.FromMinutes(10.0))
						{
							continue;
						}
						string item2 = dateTime2.ToString("yyyy-MM-dd") + "|" + item5;
						CalEvent calEvent = item4;
						if (calEvent.Fired == null)
						{
							List<string> list2 = (calEvent.Fired = new List<string>());
						}
						if (item4.Fired.Contains(item2) || (item5 == 0 && item4.LastFired == dateTime2.ToString("yyyy-MM-dd")) || (item5 > 0 && item5 == S.EventAhead && item4.LastAhead == dateTime2.ToString("yyyy-MM-dd")))
						{
							continue;
						}
						item4.Fired.Add(item2);
						if (item4.Fired.Count > 40)
						{
							item4.Fired.RemoveRange(0, item4.Fired.Count - 40);
						}
						if (item5 == 0)
						{
							item4.LastFired = dateTime2.ToString("yyyy-MM-dd");
							// 兼容旧数据：未显式设置 Remind 的日程默认提醒
							item4.Remind = true;
						}
						flag = true;
						string text2;
						if (flag2)
						{
							if (dateTime2 == now.Date)
							{
								text2 = "今天";
							}
							else
							{
								text2 = ((dateTime2 == now.Date.AddDays(1.0)) ? "明天" : dateTime2.ToString("M月d日"));
							}
						}
						else
						{
							string text3 = ((dateTime2 == now.Date) ? "" : ((dateTime2 == now.Date.AddDays(1.0)) ? "明天" : dateTime2.ToString("M月d日")));
							text2 = text3 + item4.Time;
						}
					if (item5 == 0)
					{
						// 融合版修订：这里只登记 Fired/LastFired（每 5 秒一次的老循环）；
						// 到点弹窗与语音统一交给 CheckDueWindowReminders 每秒检查，避免双弹窗/双语音。
					}
						else
						{
							string text4 = AheadText(item5);
							new ReminderToast("⏰ " + text4 + "后", text2 + "  " + item4.Title, null, Color.Empty).Show();
							string value2;
							if (dateTime2 == now.Date)
							{
								value2 = "今天";
							}
							else
							{
								value2 = ((dateTime2 == now.Date.AddDays(1.0)) ? "明天" : dateTime2.ToString("M月d日"));
							}
							SpeakReminder($"日程提醒，{text4}后，{value2}{(flag2 ? "" : SpokenTime(result3))}，{item4.Title}。");
						}
					}
				}
				dateTime2 = dateTime2.AddDays(1.0);
			}
		}
		if (flag)
		{
			EventStore.Save();
		}
	}

	/// <summary>
	/// 到点日程提醒：每秒检查一次，统一在屏幕右下角弹出「日程提醒」窗口（截图 4），
	/// 窗口内含 [发送到待办事项] [稍后10分钟] [确认完成] [全部稍后] [全部完成] 等可操作按钮。
	/// 与主循环的 5 秒节流老提醒链解耦，避免 Fired 记录状态导致到点不弹或双弹。
	/// </summary>
	private void CheckDueWindowReminders(DateTime now)
	{
		foreach (CalEvent ev in EventStore.All.ToList())
		{
			if (ev == null || !ev.Remind || ev.State == "done" || string.IsNullOrEmpty(ev.Time))
			{
				continue;
			}
			if (!TimeSpan.TryParse(ev.Time, out TimeSpan t))
			{
				continue;
			}
			if (!ev.OccursOn(now.Date))
			{
				continue;
			}
			// 勾选了「法定工作日」的日程：非工作日不弹到点提醒
			if (S.EvMulti && EventEditForm.IsWorkdayOnly(ev.Reminders) && !Life.IsWorkday(now.Date))
			{
				continue;
			}
			DateTime due = now.Date + t;
			// 已发送到待办事项/已完成/已稍后的日程不再自动弹窗（稍后由 TakeDueSnoozes 按队列重弹）
			if (ev.State == "done" || ev.State == "todo" || ScheduleReminderForm.IsSentToTodo(ev) || ScheduleReminderForm.IsDone(ev.Id) || ScheduleReminderForm.IsSnoozed(ev.Id))
			{
				continue;
			}
			if (now < due || now - due >= TimeSpan.FromMinutes(10.0))
			{
				continue;
			}
			string key = ev.Id + "|" + now.ToString("yyyy-MM-dd");
			if (_dueShown.Contains(key) || ScheduleReminderForm.IsDone(ev.Id) || ScheduleReminderForm.IsSnoozed(ev.Id))
			{
				continue;
			}
			_dueShown.Add(key);
			// 先播语音再弹窗（顺序原因见 Clock 的 ICS 分支）：循环提示音的门控才能看到「语音还在播」
			SpeakReminder($"日程提醒，现在是{SpokenTime(t)}，{ev.Title}。");
			ScheduleReminderForm.ShowFor(S, new List<CalEvent> { ev });
		}
		if (_dueShown.Count > 500)
		{
			_dueShown.Clear();
		}
	}

	private List<int> Offsets(CalEvent ev, out bool explicitSet)
	{
		explicitSet = S.EvMulti && ev.Reminders != null && ev.Reminders.Count > 0;
		if (explicitSet)
		{
			List<int> list2 = ev.Reminders.Where((int x) => x >= 0 && x <= 44640).Distinct().ToList();
			// 只勾了「法定工作日」而未选任何提前量：按到点提醒处理
			if (list2.Count == 0 && EventEditForm.IsWorkdayOnly(ev.Reminders))
			{
				list2.Add(0);
			}
			return list2;
		}
		List<int> list = new List<int> { 0 };
		if (S.EventAhead > 0)
		{
			list.Add(S.EventAhead);
		}
		return list;
	}

	public static string AheadText(int m)
	{
		if (m % 10080 != 0)
		{
			if (m % 1440 != 0)
			{
				if (m % 60 == 0)
				{
					return $"{m / 60}小时";
				}
				return $"{m}分钟";
			}
			return $"{m / 1440}天";
		}
		return $"{m / 10080}周";
	}

	private void PlusJobs(DateTime now)
	{
		string today = now.ToString("yyyy-MM-dd");
		bool save = false;
		DeskWidget.Refresh();
		if (now.Minute % 5 == 0)
		{
			SecondaryClock.Sync(S);
		}
		try
		{
			WeatherDay weatherDay = (Weather.Ok ? Weather.Main.DayOf(now.Date) : null);
			if (weatherDay != null && (!Plus.D.DayTemp.TryGetValue(today, out var value) || value != weatherDay.Max))
			{
				Plus.D.DayTemp[today] = weatherDay.Max;
				foreach (string item in Plus.D.DayTemp.Keys.Where((string k) => string.CompareOrdinal(k, now.AddDays(-40.0).ToString("yyyy-MM-dd")) < 0).ToList())
				{
					Plus.D.DayTemp.Remove(item);
				}
				save = true;
			}
		}
		catch
		{
		}
		if (S.BriefOn)
		{
			if (S.BriefMorningOn)
			{
				Brief(m: true, S.BriefMorning);
			}
			if (S.BriefEveningOn)
			{
				Brief(m: false, S.BriefEvening);
			}
		}
		if (S.CourseOn && S.CourseRemind)
		{
			foreach (Course item2 in Plus.CoursesOn(now.Date))
			{
				TimeSpan? timeSpan = Plus.PeriodStart(item2.From);
				if (timeSpan.HasValue)
				{
					DateTime dateTime = now.Date + timeSpan.Value - TimeSpan.FromMinutes(Math.Clamp(S.CourseAhead, 0, 120));
					string text = today + item2.Id;
					if (now >= dateTime && now - dateTime < TimeSpan.FromMinutes(5.0) && !Plus.D.CourseFired.Contains(text))
					{
						Plus.D.CourseFired = ((Plus.D.CourseFired.Length > 2000) ? "" : Plus.D.CourseFired) + text + ";";
						save = true;
						new ReminderToast("\ud83d\udcda 上课提醒", $"{timeSpan.Value.Hours:00}:{timeSpan.Value.Minutes:00} {item2.Name}" + ((item2.Place.Length > 0) ? (" @" + item2.Place) : ""), null, Color.Empty).Show();
						SpeakReminder("上课提醒，" + SpokenTime(timeSpan.Value) + "，" + item2.Name + ((item2.Place.Length > 0) ? ("，在" + item2.Place) : "") + "。");
					}
				}
			}
		}
		if (S.HabitOn && S.HabitRemind && Due(S.HabitTime, now.Date) && Plus.D.HabitFired != today)
		{
			Plus.D.HabitFired = today;
			save = true;
			List<string> list = (from h in Plus.D.Habits
				where !h.Done(now.Date)
				select h.Name).ToList();
			if (list.Count > 0)
			{
				new ReminderToast("✅ 习惯打卡", "今天还没打卡：" + string.Join("、", list), null, Color.Empty).Show();
				SpeakReminder("习惯打卡提醒，今天还没打卡：" + string.Join("，", list) + "。");
			}
		}
		if (S.TicketOn)
		{
			foreach (TicketPlan ticket in Plus.D.Tickets)
			{
				DateTime saleDay = ticket.SaleDay;
				if (!(saleDay == DateTime.MinValue) && TimeSpan.TryParse(ticket.SaleTime, out var result))
				{
					DateTime dateTime2 = saleDay + result - TimeSpan.FromMinutes(Math.Clamp(S.TicketAhead, 0, 120));
					if (S.TicketDayBefore && now.Date == saleDay.AddDays(-1.0) && Due("20:00", now.Date) && !ticket.Fired.Contains("b"))
					{
						ticket.Fired += "b";
						save = true;
						new ReminderToast("\ud83d\ude84 明天开售", $"{ticket.Name}：{ticket.Travel} 的车票明天 {ticket.SaleTime} 起售", null, Color.Empty).Show();
						SpeakReminder($"抢票提醒，{ticket.Name}的车票明天{SpokenTime(result)}开始发售。");
					}
					if (now >= dateTime2 && now - dateTime2 < TimeSpan.FromMinutes(10.0) && !ticket.Fired.Contains("s"))
					{
						ticket.Fired += "s";
						save = true;
						new ReminderToast("\ud83d\ude84 马上开售", $"{ticket.Name}：{ticket.Travel} 的车票 {ticket.SaleTime} 起售，准备抢票", "https://www.12306.cn/", Color.Empty).Show();
						SpeakReminder($"抢票提醒，{ticket.Name}的车票{SpokenTime(result)}开始发售，请准备。");
					}
				}
			}
		}
		if (S.ExportOn && S.IcsPublish && now.Minute % 30 == 0)
		{
			string contents = PlusForm.BuildIcs(includePrivate: false);
			if (!string.IsNullOrWhiteSpace(S.IcsPublishPath))
			{
				try
				{
					File.WriteAllText(S.IcsPublishPath, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				}
				catch
				{
				}
			}
		}
		try
		{
			Quiet.Flush();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		if ((S.DocOn && Due(S.DocTime, now.Date)) || (S.PayOn && Due(S.PayTime, now.Date)) || (S.BabyOn && Due(S.BabyTime, now.Date)))
		{
			foreach (var item3 in Life.DueOn(S, now.Date))
			{
				string text2 = item3.key.Substring(10, 3);
				string hhmm;
				if (text2 == "doc")
				{
					hhmm = S.DocTime;
				}
				else
				{
					hhmm = ((text2 == "pay") ? S.PayTime : S.BabyTime);
				}
				if (Due(hhmm, now.Date) && !(Plus.D.LifeFired ?? "").Contains(item3.key))
				{
					Plus.D.LifeFired = string.Join(";", (from x in (Plus.D.LifeFired ?? "").Split(';')
						where x.StartsWith(today)
						select x).Append(item3.key));
					save = true;
					new ReminderToast(item3.title, item3.text, null, Color.Empty).Show();
					SpeakReminder(item3.say);
				}
			}
		}
		try
		{
			Rest.Tick(S, now, (string t, string x, string say) =>
			{
				if (!Quiet.Active)
				{
					new ReminderToast(t, x, null, Color.Empty).Show();
					if (S.RestVoice)
					{
						SoundQueue.Speak(S, say);
					}
				}
			});
		}
		catch (Exception e2)
		{
			Program.Log(e2);
		}
		try
		{
			Power.Tick(S, now);
		}
		catch (Exception e3)
		{
			Program.Log(e3);
		}
		if (save)
		{
			Plus.Save();
		}
		void Brief(bool m, string hhmm2)
		{
			string text3 = today + (m ? "m" : "e");
			if (Due(hhmm2, now.Date) && !(Plus.D.BriefFired ?? "").Contains(text3))
			{
				Plus.D.BriefFired = string.Join(";", (from x in (Plus.D.BriefFired ?? "").Split(';')
					where x.StartsWith(today)
					select x).Append(text3));
				save = true;
				SoundQueue.Speak(S, Plus.Brief(S, m));
			}
		}
		bool Due(string s, DateTime day)
		{
			if (TimeSpan.TryParse(s, out var result2) && now >= day + result2)
			{
				return now - (day + result2) < TimeSpan.FromMinutes(10.0);
			}
			return false;
		}
	}

	private void DailyJobs(DateTime now)
	{
		string text = now.ToString("yyyy-MM-dd");
		if (_dailyDone != text && now.Second >= 0)
		{
			_dailyDone = text;
			AppSettings s = S;
			Task.Run(() =>
			{
				try
				{
					Backup.Run(s);
				}
				catch
				{
				}
			});
			try
			{
				TodoStore.Rollover(S);
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		}
		if (!S.TodoOn || !S.TodoRemind || !(now.ToString("HH:mm") == S.FestRemindTime))
		{
			return;
		}
		List<TodoItem> list = TodoStore.DueToday(S);
		if (list.Count > 0)
		{
			string text2 = ((list.Count == 1) ? list[0].Title : $"{list[0].Title} 等 {list.Count} 项");
			new ReminderToast("✅ 今天到期的待办", text2, null, Color.Empty).Show();
			SpeakReminder("待办提醒，今天到期：" + string.Join("，", from t in list.Take(5)
				select t.Title) + "。");
		}
	}

	private void ReleaseSettings()
	{
		try
		{
			if (_settings != null && (!_settings.Visible || _settings.Parked) && !_settings.IsDisposed)
			{
				SettingsForm settings = _settings;
				_settings = null;
				settings.CloseForReal();
				settings.Dispose();
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	private void EnsureSettings()
	{
		if (_settings != null && !_settings.IsDisposed)
		{
			return;
		}
		_settings = new SettingsForm(S, _clock.Status)
		{
			RefreshWeather = RefreshWeather
		};
		_settings.Applied += () =>
		{
			try
			{
				_hotkeys?.Apply(S.Hotkeys);
			}
			catch
			{
			}
			try
			{
				DeskWidget.Apply(S);
				SecondaryClock.Sync(S);
			}
			catch
			{
			}
			_clock.Reset();
			if (_tools != null && !_tools.Visible)
			{
				try
				{
					_tools.CloseForReal();
				}
				catch
				{
				}
				_tools = null;
			}
			if (_panel != null && !_panel.Visible)
			{
				_panel.Dispose();
				_panel = null;
			}
			RefreshData();
			BeginWarm();
		};
		_settings.ExitRequested += () =>
		{
			_settings.CloseForReal();
			ExitApp();
		};
		_settings.ResetRequested += () =>
		{
			_settings.Hide();
			ResetApp();
		};
		_settings.DataDirRequested += () =>
		{
			ChangeDataDir(null);
		};
		_settings.DataDirDefaultRequested += () =>
		{
			ChangeDataDir(Paths.DefaultDir);
		};
		_settings.ExportRequested += ExportData;
		_settings.RestoreRequested += (string zip) =>
		{
			_settings.Hide();
			RestoreBackup(zip);
		};
		_settings.ImportRequested += () =>
		{
			_settings.Hide();
			ImportData();
		};
		_settings.Hidden += () =>
		{
			_releaseTimer.Stop();
			_releaseTimer.Start();
		};
		_settings.FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			_settings = null;
		};
		_settings.StartPosition = FormStartPosition.Manual;
		_settings.Silent = true;
		_settings.Opacity = 0.0;
		_settings.Location = new Point(-32000, -32000);
		_settings.Show();
		if (!_settings.Park(giveBackFocus: false))
		{
			_settings.Hide();
			_settings.Stealth(on: true);
		}
		_settings.Opacity = 1.0;
		_settings.Silent = false;
		_settings.WarmPages();
	}

	private void ShowSettings()
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		bool flag = _settings == null || _settings.IsDisposed;
		EnsureSettings();
		long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
		if (_settings.Visible && !_settings.Parked)
		{
			_settings.Activate();
			return;
		}
		_settings.NoteForeground();
		_settings.Reload(_clock.Status);
		long elapsedMilliseconds2 = stopwatch.ElapsedMilliseconds;
		Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
		Point point = new Point(workingArea.Left + Math.Max(0, (workingArea.Width - _settings.Width) / 2), workingArea.Top + Math.Max(0, (workingArea.Height - _settings.Height) / 2));
		_lastUse = DateTime.Now;
		if (!_settings.Parked)
		{
			_settings.Location = point;
		}
		_settings.PrepareShow();
		long elapsedMilliseconds3 = stopwatch.ElapsedMilliseconds;
		if (!_settings.Unpark(point))
		{
			if (!_settings.Visible)
			{
				_settings.Location = point;
			}
			_settings.Show();
			_settings.Activate();
			_settings.Update();
			_settings.CompositeDone();
		}
		if (stopwatch.ElapsedMilliseconds > 300)
		{
			Paths.Log($"打开设置用了 {stopwatch.ElapsedMilliseconds} 毫秒（{(flag ? ("新建窗口 " + elapsedMilliseconds + " 毫秒，") : "复用窗口，")}填值 {elapsedMilliseconds2 - elapsedMilliseconds}，排版 {elapsedMilliseconds3 - elapsedMilliseconds2}，显示 {stopwatch.ElapsedMilliseconds - elapsedMilliseconds3}；专用内存 {Native.PrivateMB()} MB）");
		}
	}

	private void BeginWarm()
	{
		System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
		{
			Interval = 1500
		};
		t.Tick += (object? _, EventArgs _) =>
		{
			t.Stop();
			t.Dispose();
			_warming = false;
			if (S.LowMemory)
			{
				return;
			}
			try
			{
				EnsurePanel();
				_panel.WarmUp();
			}
			catch
			{
			}
		};
		t.Start();
	}

	private void RestartExplorer()
	{
		try
		{
			_clock.Reset();
			Process[] processesByName = Process.GetProcessesByName("explorer");
			foreach (Process process in processesByName)
			{
				using (process)
				{
					process.Kill();
				}
			}
		}
		catch
		{
		}
	}

	private void OnUserPref(object? s, UserPreferenceChangedEventArgs e)
	{
		if (!_exiting)
		{
			_clock.Tick(DateTime.Now, force: true);
		}
	}

	private void OnDisplay(object? s, EventArgs e)
	{
		if (!_exiting)
		{
			_clock.Reset();
		}
	}

	private void ExitApp()
	{
		if (_exiting)
		{
			return;
		}
		_exiting = true;
		Thread thread = new Thread(() =>
		{
			Thread.Sleep(6000);
			try
			{
				SysClock.RestoreStandalone();
			}
			catch
			{
			}
			Native.HardExit();
		});
		thread.IsBackground = true;
		thread.Name = "YunCal.ExitWatchdog";
		thread.Start();
		_tick.Stop();
		_hoverDelay.Stop();
		try
		{
			SystemEvents.UserPreferenceChanged -= OnUserPref;
			SystemEvents.DisplaySettingsChanged -= OnDisplay;
		}
		catch
		{
		}
		try
		{
			_hotkeys?.Dispose();
		}
		catch
		{
		}
		try
		{
			_menu?.Close();
			_menuHost?.Hide();
		}
		catch
		{
		}
		try
		{
			HideHover();
			_panel?.Hide();
		}
		catch
		{
		}
		try
		{
			_showWait?.Unregister(null);
			_showEvent?.Dispose();
		}
		catch
		{
		}
		try
		{
			_clock.Dispose();
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
		ExitThread();
	}

	protected override void ExitThreadCore()
	{
		_exiting = true;
		try
		{
			_clock.Dispose();
		}
		catch
		{
		}
		base.ExitThreadCore();
	}
}
