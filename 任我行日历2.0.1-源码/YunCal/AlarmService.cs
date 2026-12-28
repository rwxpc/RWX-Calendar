using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace YunCal;

public static class AlarmService
{
	private static readonly Dictionary<string, AlarmRingForm> Ringing = new Dictionary<string, AlarmRingForm>();

	private static byte[] _tickLo;

	private static byte[] _tickHi;

	private static int _lastTickSec = -1;

	private static byte[] _bright;

	private static byte[] _soft;

	public static event Action Changed;

	public static event Action OpenRequested;

	public static void NotifyChanged()
	{
		try
		{
			Changed?.Invoke();
		}
		catch
		{
		}
	}

	public static void RequestOpen()
	{
		try
		{
			OpenRequested?.Invoke();
		}
		catch
		{
		}
	}

	public static void Tick(AppSettings s, DateTime now)
	{
		if (!s.AlarmEnabled || s.Alarms.Count == 0)
		{
			return;
		}
		bool flag = false;
		foreach (AlarmItem item in s.Alarms.ToList())
		{
			if (!item.Enabled)
			{
				continue;
			}
			if (item.SnoozeUntil.HasValue)
			{
				DateTime value = item.SnoozeUntil.Value;
				if (now >= value)
				{
					item.SnoozeUntil = null;
					flag = true;
					if ((now - value).TotalMinutes < 30.0)
					{
						Ring(s, item, snoozed: true);
					}
				}
				continue;
			}
			DateTime dateTime = now.Date.AddHours(item.Hour).AddMinutes(item.Minute);
			string text = dateTime.ToString("yyyy-MM-dd HH:mm");
			if (item.LastFired == text || now < dateTime || now - dateTime > TimeSpan.FromMinutes(3.0))
			{
				continue;
			}
			DateTime? dateTime2 = item.Next(dateTime);
			if (dateTime2.HasValue && !(dateTime2.Value != dateTime))
			{
				item.LastFired = text;
				flag = true;
				if (item.Days == 0 && !item.Workday && !item.Holiday)
				{
					item.Enabled = false;
				}
				Ring(s, item, snoozed: false);
			}
		}
		if (flag)
		{
			s.Save();
			NotifyChanged();
		}
	}

	public static void Ring(AppSettings s, AlarmItem a, bool snoozed, bool test = false)
	{
		if (Ringing.TryGetValue(a.Id, out AlarmRingForm value) && !value.IsDisposed)
		{
			value.StopAndClose();
		}
		AlarmRingForm f = new AlarmRingForm(s, a, snoozed, test);
		Ringing[a.Id] = f;
		f.FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			if (Ringing.TryGetValue(a.Id, out AlarmRingForm value2) && value2 == f)
			{
				Ringing.Remove(a.Id);
			}
		};
		f.Show();
		f.StartSound();
	}

	public static byte[] CountdownWav(AppSettings s)
	{
		if (s == null || !s.CdSound)
		{
			return null;
		}
		int sound = ((s.CdSoundKind != 2) ? Math.Clamp(s.CdSoundKind, 0, 1) : (File.Exists(s.CdSoundFile) ? 3 : 0));
		return RingWav(new AlarmItem
		{
			Sound = sound,
			SoundFile = (s.CdSoundFile ?? "")
		});
	}

	public static byte[] TickWav(bool high)
	{
		byte[] array = (high ? _tickHi : _tickLo);
		if (array != null)
		{
			return array;
		}
		int num = 22050;
		int num2 = num * (high ? 110 : 70) / 1000;
		double num3 = (high ? 1760 : 1320);
		short[] array2 = new short[num2];
		for (int i = 0; i < num2; i++)
		{
			double num4 = (double)i / (double)num;
			double num5 = Math.Min(1.0, (double)i / ((double)num * 0.003)) * Math.Exp((0.0 - num4) * (double)(high ? 28 : 45));
			array2[i] = (short)(Math.Sin(Math.PI * 2.0 * num3 * num4) * num5 * 0.55 * 32767.0);
		}
		array = MakeWav(array2, num, 1);
		if (high)
		{
			_tickHi = array;
		}
		else
		{
			_tickLo = array;
		}
		return array;
	}

	public static void TimerTick(AppSettings s)
	{
		if (s == null || !s.CdTick || !TimerService.Running || TimerService.Paused)
		{
			_lastTickSec = -1;
			return;
		}
		int num = (int)Math.Ceiling(TimerService.Remaining.TotalSeconds);
		int num2 = Math.Clamp(s.CdTickSec, 1, 60);
		if (num < 1 || num > num2 || num == _lastTickSec)
		{
			return;
		}
		_lastTickSec = num;
		if (Chime.Busy)
		{
			return;
		}
		try
		{
			Chime.PlayWav(TickWav(num <= 3));
		}
		catch (Exception e)
		{
			Program.Log(e);
		}
	}

	public static void PlayCountdownSound(AppSettings s)
	{
		byte[] w = CountdownWav(s);
		if (w != null)
		{
			SoundQueue.Add((CancellationToken c) =>
			{
				SoundQueue.PlayBlocking(w, c);
			});
		}
	}

	public static byte[] RingWav(AlarmItem a)
	{
		if (a.Sound == 2)
		{
			return null;
		}
		if (a.Sound == 3 && File.Exists(a.SoundFile))
		{
			try
			{
				byte[] array = File.ReadAllBytes(a.SoundFile);
				byte[] array2 = (a.SoundFile.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? array : Audio.Mp3ToWav(array, 22050));
				if (array2 != null && Audio.Seconds(array2) > 40.0)
				{
					array2 = Trim(array2, 40.0);
				}
				if (array2 != null)
				{
					return array2;
				}
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		}
		byte[] array3;
		if (a.Sound != 1)
		{
			array3 = _bright;
			if (array3 == null)
			{
				return _bright = Tone(soft: false);
			}
		}
		else
		{
			array3 = _soft ?? (_soft = Tone(soft: true));
		}
		return array3;
	}

	private static byte[] Trim(byte[] wav, double sec)
	{
		short[] array = WeatherVoice.Pcm(wav, out var rate);
		int num = Math.Max((int)BitConverter.ToInt16(wav, 22), 1);
		int num2 = (int)Math.Min(array.Length, (double)rate * sec * (double)num);
		short[] array2 = new short[num2];
		Array.Copy(array, array2, num2);
		return MakeWav(array2, rate, num);
	}

	private static byte[] Tone(bool soft)
	{
		double[] array = ((!soft) ? new double[4] { 1046.5, 1318.5, 1568.0, 2093.0 } : new double[6] { 659.25, 783.99, 987.77, 1174.66, 987.77, 783.99 });
		double num = (soft ? 0.42 : 0.14);
		double num2 = (soft ? 0.9 : 0.55);
		int num3 = (soft ? 2 : 4);
		double[] array2 = new double[(int)(((double)num3 * ((double)array.Length * num + num2) + 1.2) * 22050.0)];
		double num4 = 0.05;
		for (int i = 0; i < num3; i++)
		{
			for (int j = 0; j < array.Length; j++)
			{
				double num5 = array[j];
				double num6 = num4 + (double)j * num;
				double num7 = (soft ? 1.6 : 0.6);
				int num8 = (int)(num6 * 22050.0);
				int num9 = (int)(num7 * 22050.0);
				for (int k = 0; k < num9 && num8 + k < array2.Length; k++)
				{
					double num10 = (double)k / 22050.0;
					double num11 = Math.Exp((0.0 - num10) * (soft ? 3.2 : 7.5)) * Math.Min(1.0, num10 * 400.0);
					double num12 = Math.Sin(Math.PI * 2.0 * num5 * num10) + 0.35 * Math.Sin(Math.PI * 2.0 * num5 * 2.0 * num10) * Math.Exp((0.0 - num10) * 12.0) + (soft ? (0.2 * Math.Sin(Math.PI * 2.0 * num5 * 2.76 * num10) * Math.Exp((0.0 - num10) * 5.0)) : (0.15 * Math.Sin(Math.PI * 2.0 * num5 * 4.0 * num10) * Math.Exp((0.0 - num10) * 20.0)));
					array2[num8 + k] += num12 * num11 * (soft ? 0.32 : 0.36);
				}
			}
			num4 += (double)array.Length * num + num2;
		}
		short[] array3 = new short[array2.Length];
		for (int l = 0; l < array2.Length; l++)
		{
			array3[l] = (short)Math.Max(-32000.0, Math.Min(32000.0, array2[l] * 32767.0));
		}
		return MakeWav(array3, 22050, 1);
	}

	private static byte[] MakeWav(short[] pcm, int rate, int ch)
	{
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		int num = pcm.Length * 2;
		binaryWriter.Write(new byte[4] { 82, 73, 70, 70 });
		binaryWriter.Write(36 + num);
		binaryWriter.Write(new byte[8] { 87, 65, 86, 69, 102, 109, 116, 32 });
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)ch);
		binaryWriter.Write(rate);
		binaryWriter.Write(rate * ch * 2);
		binaryWriter.Write((short)(ch * 2));
		binaryWriter.Write((short)16);
		binaryWriter.Write(new byte[4] { 100, 97, 116, 97 });
		binaryWriter.Write(num);
		foreach (short value in pcm)
		{
			binaryWriter.Write(value);
		}
		binaryWriter.Flush();
		return memoryStream.ToArray();
	}
}
