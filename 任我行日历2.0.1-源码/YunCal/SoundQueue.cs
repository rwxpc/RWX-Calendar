using System;
using System.Collections.Concurrent;
using System.Media;
using System.Threading;

namespace YunCal;

public static class SoundQueue
{
	private static readonly BlockingCollection<(Action<CancellationToken> job, CancellationToken ct)> Q = new BlockingCollection<(Action<CancellationToken>, CancellationToken)>();

	private static Thread _worker;

	private static readonly object _lk = new object();

	/// <summary>队列里还有待执行的语音/提示音任务数（用于判断「语音提醒已完成」）。</summary>
	private static int _pending;

	public static bool Busy => System.Threading.Volatile.Read(ref _pending) > 0;

	public static void Add(Action<CancellationToken> job, CancellationToken ct = default(CancellationToken))
	{
		lock (_lk)
		{
			if (_worker == null)
			{
				_worker = new Thread(Run)
				{
					IsBackground = true,
					Name = "SoundQueue"
				};
				_worker.Start();
			}
		}
		Interlocked.Increment(ref _pending);
		Q.Add((job, ct));
	}

	private static void Run()
	{
		foreach (var (action, cancellationToken) in Q.GetConsumingEnumerable())
		{
			try
			{
				if (!cancellationToken.IsCancellationRequested)
				{
					Chime.WaitChime(cancellationToken);
					Chime.WaitIdle(cancellationToken);
					if (!cancellationToken.IsCancellationRequested)
					{
						action(cancellationToken);
					}
				}
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
			finally
			{
				Interlocked.Decrement(ref _pending);
			}
		}
	}

	public static void PlayBlocking(byte[] wav, CancellationToken ct)
	{
		if (wav == null || ct.IsCancellationRequested)
		{
			return;
		}
		for (int i = 0; i < 3; i++)
		{
			Chime.WaitChime(ct);
			Chime.WaitIdle(ct);
			if (ct.IsCancellationRequested)
			{
				break;
			}
			Chime.Play play = Chime.PlayQueue(wav);
			if (play == null)
			{
				break;
			}
			while (!play.Done)
			{
				if (ct.IsCancellationRequested)
				{
					Chime.StopPlay(play, user: true);
					return;
				}
				Thread.Sleep(60);
			}
			if (!play.Cut || play.ByUser)
			{
				break;
			}
		}
	}

	public static void Speak(AppSettings s, string text, CancellationToken ct = default(CancellationToken))
	{
		if (Quiet.Active)
		{
			Quiet.Defer(() =>
			{
				Speak(s, text, ct);
			});
			return;
		}
		Add((CancellationToken c) =>
		{
			byte[] array = WeatherVoice.RenderSpeech(s, text);
			if (array != null)
			{
				PlayBlocking(array, c);
			}
			else
			{
				Chime.SpeakSync(text, c);
			}
		}, ct);
	}

	public static void Beep(SystemSound snd)
	{
		if (!Quiet.Active)
		{
			BeepNow(snd);
		}
	}

	private static void BeepNow(SystemSound snd)
	{
		Add((CancellationToken _) =>
		{
			try
			{
				snd.Play();
			}
			catch
			{
			}
			Thread.Sleep(600);
		});
	}
}
