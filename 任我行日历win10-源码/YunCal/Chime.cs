using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace YunCal;

public static class Chime
{
	public enum Kind
	{
		Chime,
		Broadcast,
		Queue
	}

	public sealed class Play
	{
		public Kind Kind;

		internal WaveOutEvent Wo;

		internal IDisposable Reader;

		internal nint Buf;

		public volatile bool Done;

		public volatile bool Cut;

		public volatile bool ByUser;

		public DateTime Expect;

		public bool WaitDone(int maxMs)
		{
			DateTime dateTime = DateTime.Now.AddMilliseconds(maxMs);
			while (!Done && DateTime.Now < dateTime)
			{
				Thread.Sleep(50);
			}
			return Done;
		}
	}

	private static SpeechSynthesizer _tts;

	private const uint SND_ASYNC = 1u;

	private const uint SND_NODEFAULT = 2u;

	private const uint SND_MEMORY = 4u;

	private static readonly object _pl = new object();

	private static Play _cur;

	public static Action LiveStop;

	public static Func<bool> LiveBusy;

	public static DateTime ChimeEnd = DateTime.MinValue;

	public static int ChimePending;

	private static volatile bool _sapiChime;

	private static int _syncSapi;

	private static readonly object _sapiLock = new object();

	private static int _sapiBusy;

	private static Prompt _chimePrompt;

	private static int _sapiGen;

	public static bool ChimeBusy
	{
		get
		{
			if (ChimePending <= 0 && !CurIs(Kind.Chime))
			{
				return _sapiChime;
			}
			return true;
		}
	}

	/// <summary>当前是否有「语音音频」正在播（WaveOut 播放中的语音，非报时/背景音乐）。</summary>
	public static bool VoiceBusyNow => CurIs(Kind.Queue);

	/// <summary>当前是否正在走 SAPI 同步朗读（离线语音路径，由 SoundQueue → SpeakSync 触发）。</summary>
	public static bool SpeechBusyNow => _syncSapi > 0;

	/// <summary>当前是否正在播报时/背景音乐（Chime 类音频）。</summary>
	public static bool ChimeKindBusy => CurIs(Kind.Chime) || Live();

	public static bool Busy
	{
		get
		{
			if (!ChimeBusy && (_cur == null || _cur.Done) && !Live() && _sapiBusy <= 0)
			{
				return _syncSapi > 0;
			}
			return true;
		}
	}

	public static bool QueueBusy
	{
		get
		{
			if (!CurIs(Kind.Queue))
			{
				return _syncSapi > 0;
			}
			return true;
		}
	}

	private static bool BroadcastBusy
	{
		get
		{
			if (!CurIs(Kind.Broadcast) && !Live())
			{
				if (_sapiBusy > 0)
				{
					return !_sapiChime;
				}
				return false;
			}
			return true;
		}
	}

	public static void PlayTime(AppSettings s, int hour, int minute, bool withWeather = false)
	{
		string wx = (withWeather ? WeatherVoice.Brief() : "");
		if (minute == 0 && s.ChimeWithAlert)
		{
			wx += AlertText();
		}
		string text0 = ((minute == 0) ? $"现在是北京时间{hour}点整" : $"现在是北京时间{hour}点{minute}分");
		if (s.ChimeVoice == 0)
		{
			int bv = ((s.BroadcastVoice >= 0 && s.BroadcastVoice < WeatherVoice.EdgeVoices.Length) ? s.BroadcastVoice : 0);
			string full = ((wx != "") ? (text0 + "，" + wx) : text0);
			SynchronizationContext ui = SynchronizationContext.Current;
			Interlocked.Increment(ref ChimePending);
			Task.Run(() =>
			{
				WaitBroadcast(60);
				byte[] wav = null;
				try
				{
					byte[] array = EdgeTts.Synthesize(full, WeatherVoice.EdgeVoices[bv], "-6%", 12);
					if (array != null)
					{
						wav = Audio.PadLead(Audio.Mp3ToWav(array, 22050), 300);
					}
					else
					{
						Program.Log(new Exception("报时真人语音（在线）失败，改用内置录音：" + EdgeTts.LastError));
					}
				}
				catch (Exception e)
				{
					Program.Log(e);
				}
				if (ui != null)
				{
					ui.Post((object? _) =>
					{
						Go2();
					}, null);
				}
				else
				{
					Go2();
				}
				void Go2()
				{
					try
					{
						if (wav != null)
						{
							PlayChimeWav(wav);
						}
						else
						{
							PlayClip(s, hour, minute, wx, text0);
						}
					}
					finally
					{
						Interlocked.Decrement(ref ChimePending);
					}
				}
			});
			return;
		}
		SynchronizationContext ctx = SynchronizationContext.Current;
		Interlocked.Increment(ref ChimePending);
		Task.Run(() =>
		{
			WaitBroadcast(60);
			if (ctx != null)
			{
				ctx.Post((object? _) =>
				{
					Go();
				}, null);
			}
			else
			{
				Go();
			}
		});
		void Go()
		{
			try
			{
				if (s.ChimeVoice == 2)
				{
					PlayClip(s, hour, minute, wx, text0);
				}
				else
				{
					Speak((wx != "") ? (text0 + "，" + wx) : text0, chime: true);
				}
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
			finally
			{
				Interlocked.Decrement(ref ChimePending);
			}
		}
	}

	private static void PlayClip(AppSettings s, int hour, int minute, string wx, string text0)
	{
		byte[] array = Audio.PadLead(ClipBytes(hour, minute), 300);
		if (array != null)
		{
			if (wx != "")
			{
				WeatherVoice.Speak(s, wx, music: false, array);
			}
			else
			{
				PlayChimeWav(array);
			}
		}
		else
		{
			Speak((wx != "") ? (text0 + "，" + wx) : text0, chime: true);
		}
	}

	public static string AlertText()
	{
		try
		{
			List<AlertItem> list = Alerts.Active.ToList();
			if (list.Count == 0)
			{
				return "";
			}
			IEnumerable<string> values = (from a in list.Take(3)
				select (!a.Quake) ? (a.Short + "预警") : Regex.Replace(a.Title, "[（(](.*?)[）)]", "，$1")).Distinct();
			string text = "请注意，" + (list.Any((AlertItem a) => !a.Quake) ? "当前有" : "") + string.Join("，", values);
			if (list.Count > 3)
			{
				text += $"，共{list.Count}条预警";
			}
			return text + "。";
		}
		catch (Exception e)
		{
			Program.Log(e);
			return "";
		}
	}

	private static byte[] ClipBytes(int hour, int minute)
	{
		try
		{
			string text = $"v{hour:00}{minute:00}.wav";
			string path = Path.Combine(Paths.Dir, "voice", text);
			if (File.Exists(path))
			{
				return File.ReadAllBytes(path);
			}
			using Stream stream = typeof(Chime).Assembly.GetManifestResourceStream("voice." + Path.ChangeExtension(text, ".mp3"));
			if (stream == null)
			{
				return null;
			}
			MemoryStream memoryStream = new MemoryStream();
			stream.CopyTo(memoryStream);
			return Audio.Mp3ToWav(memoryStream.ToArray(), 22050);
		}
		catch (Exception e)
		{
			Program.Log(e);
			return null;
		}
	}

	[DllImport("winmm.dll", CharSet = CharSet.Unicode)]
	private static extern bool PlaySound(nint sound, nint hmod, uint flags);

	private static bool Live()
	{
		try
		{
			return LiveBusy?.Invoke() ?? false;
		}
		catch
		{
			return false;
		}
	}

	private static bool CurIs(Kind k)
	{
		Play cur = _cur;
		if (cur != null && !cur.Done)
		{
			return cur.Kind == k;
		}
		return false;
	}

	private static void Finish(Play p, bool cut, bool user)
	{
		WaveOutEvent wo;
		IDisposable rd;
		nint buf;
		lock (_pl)
		{
			if (p.Done)
			{
				return;
			}
			p.Cut = cut;
			p.ByUser = user;
			p.Done = true;
			if (_cur == p)
			{
				_cur = null;
			}
			wo = p.Wo;
			rd = p.Reader;
			buf = p.Buf;
			p.Wo = null;
			p.Reader = null;
			p.Buf = IntPtr.Zero;
			if (buf != IntPtr.Zero)
			{
				PlaySound(IntPtr.Zero, IntPtr.Zero, 0u);
			}
		}
		if (wo != null)
		{
			try
			{
				if (cut)
				{
					wo.Stop();
				}
			}
			catch
			{
			}
			Task.Run(() =>
			{
				try
				{
					wo.Dispose();
				}
				catch
				{
				}
				try
				{
					rd?.Dispose();
				}
				catch
				{
				}
			});
		}
		else
		{
			try
			{
				rd?.Dispose();
			}
			catch
			{
			}
		}
		if (buf != IntPtr.Zero)
		{
			Marshal.FreeHGlobal(buf);
		}
	}

	private static Play Start(byte[] wav, Kind kind)
	{
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b2: Expected Obj, but got Unknown
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Expected Obj, but got Unknown
		if (wav == null || wav.Length < 44)
		{
			return null;
		}
		Play p = new Play
		{
			Kind = kind
		};
		Play cur;
		lock (_pl)
		{
			cur = _cur;
		}
		if (cur != null)
		{
			Finish(cur, cut: true, user: false);
		}
		if (kind != Kind.Broadcast)
		{
			try
			{
				LiveStop?.Invoke();
			}
			catch
			{
			}
		}
		double num = Audio.Seconds(wav);
		p.Expect = DateTime.Now.AddSeconds((num > 0.0) ? num : 30.0);
		try
		{
			WaveFileReader val = new WaveFileReader((Stream)new MemoryStream(wav, writable: false));
			WaveOutEvent val2 = new WaveOutEvent
			{
				DesiredLatency = 200,
				NumberOfBuffers = 3
			};
			val2.Init((IWaveProvider)(object)val);
			p.Wo = val2;
			p.Reader = (IDisposable)val;
			val2.PlaybackStopped += (object? _, StoppedEventArgs e2) =>
			{
				if (e2.Exception != null)
				{
					Program.Log(e2.Exception);
				}
				Finish(p, cut: false, user: false);
			};
			lock (_pl)
			{
				_cur = p;
			}
			val2.Play();
		}
		catch (Exception ex)
		{
			Program.Log(new Exception("WaveOut 播放失败，改用 PlaySound：" + ex.Message));
			try
			{
				WaveOutEvent wo = p.Wo;
				if (wo != null)
				{
					wo.Dispose();
				}
			}
			catch
			{
			}
			try
			{
				p.Reader?.Dispose();
			}
			catch
			{
			}
			p.Wo = null;
			p.Reader = null;
			try
			{
				lock (_pl)
				{
					PlaySound(IntPtr.Zero, IntPtr.Zero, 0u);
					p.Buf = Marshal.AllocHGlobal(wav.Length);
					Marshal.Copy(wav, 0, p.Buf, wav.Length);
					_cur = p;
					PlaySound(p.Buf, IntPtr.Zero, 7u);
				}
				Task.Delay((int)Math.Min(600000.0, ((num > 0.0) ? num : 30.0) * 1000.0 + 1500.0)).ContinueWith((Task _) =>
				{
					lock (_pl)
					{
						if (_cur == p)
						{
							p.Done = true;
						}
					}
				});
			}
			catch (Exception e)
			{
				Program.Log(e);
				p.Done = true;
			}
		}
		Play mine = p;
		Task.Delay((int)Math.Min(900000.0, Math.Max(0.0, (p.Expect - DateTime.Now).TotalMilliseconds) + 20000.0)).ContinueWith((Task _) =>
		{
			if (!mine.Done && mine.Wo != null)
			{
				Program.Log(new Exception("播放超时未收到结束通知，强制结束"));
				Finish(mine, cut: false, user: false);
			}
		});
		return p;
	}

	public static Play PlayWav(byte[] wav)
	{
		return Start(wav, Kind.Broadcast);
	}

	internal static Play PlayQueue(byte[] wav)
	{
		return Start(wav, Kind.Queue);
	}

	public static Play PlayChimeWav(byte[] wav)
	{
		Play result = Start(wav, Kind.Chime);
		ChimeEnd = DateTime.Now.AddSeconds(Audio.Seconds(wav));
		return result;
	}

	public static void WaitChime(CancellationToken ct = default(CancellationToken))
	{
		DateTime dateTime = DateTime.Now.AddSeconds(90.0);
		while (DateTime.Now < dateTime && !ct.IsCancellationRequested && ChimeBusy)
		{
			Thread.Sleep(100);
		}
	}

	public static void WaitIdle(CancellationToken ct = default(CancellationToken), int maxSec = 300)
	{
		DateTime dateTime = DateTime.Now.AddSeconds(maxSec);
		int num = 0;
		while (DateTime.Now < dateTime && !ct.IsCancellationRequested)
		{
			if (Busy)
			{
				num = 0;
			}
			else if (++num >= 3)
			{
				break;
			}
			Thread.Sleep(100);
		}
	}

	public static void WaitForBroadcast(int maxSec = 60)
	{
		DateTime dateTime = DateTime.Now.AddSeconds(maxSec);
		while (DateTime.Now < dateTime && (ChimeBusy || CurIs(Kind.Queue) || _syncSapi > 0))
		{
			Thread.Sleep(100);
		}
	}

	private static void WaitBroadcast(int maxSec)
	{
		DateTime dateTime = DateTime.Now.AddSeconds(maxSec);
		while (DateTime.Now < dateTime && BroadcastBusy)
		{
			Thread.Sleep(100);
		}
	}

	public static void StopPlay(Play p, bool user = false)
	{
		if (p != null)
		{
			Finish(p, cut: true, user);
		}
	}

	public static void StopPlayback()
	{
		Play cur = _cur;
		if (cur != null && cur.Kind == Kind.Queue)
		{
			Finish(cur, cut: true, user: true);
		}
	}

	public static void SpeakSync(string text, CancellationToken ct)
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Expected Obj, but got Unknown
		for (int i = 0; i < 3; i++)
		{
			if (ct.IsCancellationRequested)
			{
				break;
			}
			bool flag = false;
			WaitChime(ct);
			Interlocked.Increment(ref _syncSapi);
			try
			{
				SpeechSynthesizer val = new SpeechSynthesizer();
				try
				{
					val.SetOutputToDefaultAudioDevice();
					InstalledVoice val2 = val.GetInstalledVoices().FirstOrDefault((InstalledVoice v) => v.Enabled && v.VoiceInfo.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
					if (val2 != null)
					{
						val.SelectVoice(val2.VoiceInfo.Name);
					}
					Prompt val3 = val.SpeakAsync(text);
					while (!val3.IsCompleted && !ct.IsCancellationRequested)
					{
						if (ChimeBusy)
						{
							flag = true;
							break;
						}
						Thread.Sleep(100);
					}
					if (!val3.IsCompleted)
					{
						val.SpeakAsyncCancelAll();
						DateTime dateTime = DateTime.Now.AddSeconds(2.0);
						while (!val3.IsCompleted && DateTime.Now < dateTime)
						{
							Thread.Sleep(50);
						}
					}
				}
				finally
				{
					((IDisposable)val)?.Dispose();
				}
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
			finally
			{
				Interlocked.Decrement(ref _syncSapi);
			}
			if (!flag)
			{
				break;
			}
		}
	}

	// ===== 提醒循环提示音（2026-12-25 修订）：语音播完后若用户未操作，循环播放提示音直到关闭窗口 =====
	//
	// 旧实现用 SystemSounds.Asterisk.Play()，问题有三：
	//   1) SystemSounds 走的是 winmm PlaySound 通道，与 Chime 的 PlaySound 备用路径共享同一句柄；
	//      Chime.Finish 在释放缓冲区时会调用 PlaySound(IntPtr.Zero, ...) 停掉当前系统声音，
	//      语音刚播完的那一瞬间恰好把循环提示音一并掐断（听感就是「没有循环」）。
	//   2) 旧实现把「语音是否还在播」的判断写成了 Chime.Busy || SoundQueue.Busy，
	//      Chime.Busy 在 ChimePending>0、SAPI 忙、LiveBgm 忙时都返回 true，而这些状态可能长期挂着
	//      （例如在线 EdgeTTS 失败后走离线 SAPI 的路径、或 LiveBusy 未清），循环就一直被门控住。
	//   3) 每次循环都重新 Play 系统声音，与漏进来的其它提示音（报警声、倒计时提示音、秒嘀声）互相抢占、
	//      互相打断，听不到连续节奏。
	//
	// 新实现：提示音由本类自己合成一段 WAV（两声清脆短音），用独立的 WaveOutEvent 在专属线程上播放，
	// 完全不经过 Chime._cur / PlaySound / SystemSounds，因此不会被 Chime.Finish 掐断，
	// 也不会打断正在进行的语音/报时/闹钟（它们各自用自己的播放通道）。

	private static CancellationTokenSource _loopCts;

	private static readonly object _loopLock = new object();

	private static int _loopBusy;

	private static Func<bool> _loopGate;

	/// <summary>循环提示音是否正在响（正在等待下一次发声或正在发声都算 true）。</summary>
	public static bool LoopActive
	{
		get
		{
			lock (_loopLock)
			{
				return _loopBusy > 0;
			}
		}
	}

	/// <summary>设置循环提示音的放行条件（返回 false 时暂不发提示音，例如语音仍在播放）。</summary>
	public static void SetLoopGate(Func<bool> gate)
	{
		_loopGate = gate;
	}

	/// <summary>生成循环提示音（两声短促的「叮叮」，约 0.5 秒），避免每次播放都读磁盘/解系统声音。</summary>
	private static byte[] BuildLoopBeepWav()
	{
		const int rate = 22050;
		const int toneMs = 120;
		const int gapMs = 90;
		const int tailMs = 60;
		int totalMs = toneMs * 2 + gapMs + tailMs;
		int total = rate * totalMs / 1000;
		short[] pcm = new short[total];
		void AddTone(int startMs, double freq, double amp)
		{
			int start = rate * startMs / 1000;
			int n = rate * toneMs / 1000;
			for (int i = 0; i < n && start + i < total; i++)
			{
				// 衰减包络（前 8ms 起音，随后线性衰减到 0），稍微柔和不刺耳
				double t = (double)i / n;
				double env = (t < 0.1 ? t / 0.1 : 1.0 - (t - 0.1) / 0.9);
				if (env < 0) env = 0;
				double s = Math.Sin(2 * Math.PI * freq * i / rate) * amp * env;
				pcm[start + i] = (short)Math.Clamp((int)(s * 32767), -32768, 32767);
			}
		}
		AddTone(0, 1318.5, 0.55);          // E6
		AddTone(toneMs + gapMs, 1760.0, 0.55); // A6
		MemoryStream ms = new MemoryStream();
		BinaryWriter writer = new BinaryWriter(ms);
		writer.Write("RIFF"u8.ToArray());
		writer.Write(36 + total * 2);
		writer.Write("WAVEfmt "u8.ToArray());
		writer.Write(16);
		writer.Write((short)1);
		writer.Write((short)1);
		writer.Write(rate);
		writer.Write(rate * 2);
		writer.Write((short)2);
		writer.Write((short)16);
		writer.Write("data"u8.ToArray());
		writer.Write(total * 2);
		foreach (short v in pcm) writer.Write(v);
		writer.Flush();
		return ms.ToArray();
	}

	private static byte[] _loopWav;

	/// <summary>
	/// 循环播放提示音，直到 shouldStop 返回 true（或 _loopGate 返回 false）或调用 StopLoopBeep。
	/// 每次发声都在独立的 WaveOutEvent 上同步播完（约 0.5 秒），间隔约 1.6 秒一次，
	/// 不依赖 Chime._cur / PlaySound / SystemSounds，避免与语音、报时、闹钟互相打断。
	/// </summary>
	public static void StartLoopBeep(Func<bool> shouldStop)
	{
		// 幂等：若上一代循环线程仍在跑（同一弹窗 Rebuild 会重复 Arm），不重启、只保留现有线程，
		// 避免「线程已启动」重复、旧的 PlayLoopToneOnce 未结束就叠加第二路声音。
		lock (_loopLock)
		{
			if (_loopCts != null && !_loopCts.IsCancellationRequested)
			{
				return;
			}
		}
		// 只停旧的循环线程，不清 _loopGate（调用方一般已先 SetLoopGate；这里清掉会让门控丢失、循环立刻放行）
		StopLoopThread();
		if (_loopWav == null)
		{
			try { _loopWav = BuildLoopBeepWav(); } catch { _loopWav = null; }
		}
		Paths.Log("提醒循环提示音：线程已启动（语音播完后开始循环，每次间隔约 1.6 秒，直到用户操作或关闭窗口）");
		CancellationTokenSource cts = new CancellationTokenSource();
		lock (_loopLock)
		{
			_loopCts = cts;
		}
		Thread t = new Thread(() =>
		{
			if (!cts.IsCancellationRequested)
			{
				Interlocked.Exchange(ref _loopBusy, 1);
			}
			try
			{
				int beepCount = 0;
				while (!cts.IsCancellationRequested)
				{
					if (shouldStop != null && !shouldStop())
					{
						break;
					}
					bool gate = true;
					try
					{
						Func<bool> g = _loopGate;
						if (g != null) gate = g();
					}
					catch
					{
					}
					if (gate && !cts.IsCancellationRequested)
					{
						PlayLoopToneOnce(cts.Token);
						beepCount++;
						if (beepCount <= 3 || beepCount % 10 == 0)
						{
							Paths.Log($"提醒循环提示音：第 {beepCount} 次发声");
						}
					}
					// 语音还没播完时每 150ms 复查一次（一播完马上开始）；正常节奏每 1.6 秒响一次
					int steps = gate ? 16 : 3;
					for (int i = 0; i < steps && !cts.IsCancellationRequested; i++)
					{
						Thread.Sleep(gate ? 100 : 50);
					}
				}
			}
			catch
			{
			}
			finally
			{
				// 只有当前这一代线程结束时才把 busy 清掉（防止旧线程 finally 把新线程的 busy 清零）
				lock (_loopLock)
				{
					if (_loopCts == cts)
					{
						_loopCts = null;
						Interlocked.Exchange(ref _loopBusy, 0);
					}
				}
			}
		})
		{
			IsBackground = true,
			Name = "LoopBeep"
		};
		t.Start();
	}

	/// <summary>在当前线程同步播一遍循环提示音（独立 WaveOut，可被 ct 立刻打断）。</summary>
	private static void PlayLoopToneOnce(CancellationToken ct)
	{
		byte[] wav = _loopWav;
		if (wav == null) return;
		WaveOutEvent wo = null;
		WaveFileReader rd = null;
		try
		{
			rd = new WaveFileReader(new MemoryStream(wav, writable: false));
			wo = new WaveOutEvent { DesiredLatency = 120, NumberOfBuffers = 2 };
			wo.Init(rd);
			using (ct.Register(() =>
			{
				try { wo.Stop(); } catch { }
			}))
			{
				wo.Play();
				DateTime end = DateTime.Now.AddMilliseconds(Audio.Seconds(wav) * 1000.0 + 500.0);
				while (wo.PlaybackState == PlaybackState.Playing && DateTime.Now < end && !ct.IsCancellationRequested)
				{
					Thread.Sleep(30);
				}
			}
		}
		catch
		{
		}
		finally
		{
			try { wo?.Dispose(); } catch { }
			try { rd?.Dispose(); } catch { }
		}
	}

	/// <summary>只停掉当前的循环线程（不清门控条件），供 StartLoopBeep 重新开始时调用。</summary>
	private static void StopLoopThread()
	{
		CancellationTokenSource cts;
		lock (_loopLock)
		{
			cts = _loopCts;
			_loopCts = null;
		}
		try { cts?.Cancel(); } catch { }
		Interlocked.Exchange(ref _loopBusy, 0);
	}

	public static void StopLoopBeep()
	{
		_loopGate = null;
		StopLoopThread();
	}

	public static void Stop()
	{
		ChimeEnd = DateTime.MinValue;
		try
		{
			LiveStop?.Invoke();
		}
		catch
		{
		}
		Play cur = _cur;
		if (cur != null)
		{
			Finish(cur, cut: true, user: true);
		}
		lock (_sapiLock)
		{
			try
			{
				SpeechSynthesizer tts = _tts;
				if (tts != null)
				{
					tts.SpeakAsyncCancelAll();
				}
			}
			catch
			{
			}
		}
	}

	public static void StopBroadcast()
	{
		try
		{
			LiveStop?.Invoke();
		}
		catch
		{
		}
		Play cur = _cur;
		if (cur != null && cur.Kind == Kind.Broadcast)
		{
			Finish(cur, cut: true, user: true);
		}
		if (_sapiChime)
		{
			return;
		}
		lock (_sapiLock)
		{
			try
			{
				SpeechSynthesizer tts = _tts;
				if (tts != null)
				{
					tts.SpeakAsyncCancelAll();
				}
			}
			catch
			{
			}
		}
	}

	public static void Speak(string text, bool chime = false)
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Expected Obj, but got Unknown
		try
		{
			lock (_sapiLock)
			{
				if (_tts == null)
				{
					_tts = new SpeechSynthesizer();
					_tts.SetOutputToDefaultAudioDevice();
					InstalledVoice val = _tts.GetInstalledVoices().FirstOrDefault((InstalledVoice v) => v.Enabled && v.VoiceInfo.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
					if (val != null)
					{
						_tts.SelectVoice(val.VoiceInfo.Name);
					}
					_tts.SpeakCompleted += (object? _, SpeakCompletedEventArgs e2) =>
					{
						if (Interlocked.Decrement(ref _sapiBusy) < 0)
						{
							Interlocked.Exchange(ref _sapiBusy, 0);
						}
						if (((PromptEventArgs)e2).Prompt == _chimePrompt)
						{
							_chimePrompt = null;
							_sapiChime = false;
						}
						if (_sapiBusy == 0)
						{
							_sapiChime = false;
							ScheduleSapiRelease();
						}
					};
				}
				_sapiGen++;
				Interlocked.Increment(ref _sapiBusy);
				Prompt chimePrompt = _tts.SpeakAsync(text);
				if (chime)
				{
					_chimePrompt = chimePrompt;
					_sapiChime = true;
				}
			}
		}
		catch (Exception e)
		{
			Program.Log(e);
			Interlocked.Exchange(ref _sapiBusy, 0);
			_sapiChime = false;
		}
	}

	private static void ScheduleSapiRelease()
	{
		int g = _sapiGen;
		Task.Delay(30000).ContinueWith((Task _) =>
		{
			lock (_sapiLock)
			{
				if (g == _sapiGen && _sapiBusy <= 0 && _tts != null)
				{
					try
					{
						_tts.Dispose();
					}
					catch
					{
					}
					_tts = null;
				}
			}
		});
	}
}
