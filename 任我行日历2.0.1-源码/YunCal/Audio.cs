using System;
using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace YunCal;

public static class Audio
{
	public static double Seconds(byte[] wav)
	{
		if (wav == null || wav.Length < 44)
		{
			return 0.0;
		}
		short[] array = WeatherVoice.Pcm(wav, out var rate);
		int num = BitConverter.ToInt16(wav, 22);
		if (num <= 0)
		{
			num = 1;
		}
		if (array != null && rate > 0)
		{
			return (double)array.Length / (double)num / (double)rate;
		}
		return 0.0;
	}

	public static byte[] PadLead(byte[] wav, int ms)
	{
		if (wav == null || wav.Length < 44)
		{
			return wav;
		}
		short[] array = WeatherVoice.Pcm(wav, out var rate);
		if (array == null || rate <= 0 || BitConverter.ToInt16(wav, 34) != 16)
		{
			return wav;
		}
		int num = Math.Max((int)BitConverter.ToInt16(wav, 22), 1);
		int num2 = rate * ms / 1000 * num;
		byte[] array2 = new byte[(num2 + array.Length) * 2];
		Buffer.BlockCopy(array, 0, array2, num2 * 2, array.Length * 2);
		MemoryStream memoryStream = new MemoryStream();
		BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write("RIFF"u8.ToArray());
		binaryWriter.Write(36 + array2.Length);
		binaryWriter.Write("WAVEfmt "u8.ToArray());
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)num);
		binaryWriter.Write(rate);
		binaryWriter.Write(rate * num * 2);
		binaryWriter.Write((short)(num * 2));
		binaryWriter.Write((short)16);
		binaryWriter.Write("data"u8.ToArray());
		binaryWriter.Write(array2.Length);
		binaryWriter.Write(array2);
		binaryWriter.Flush();
		return memoryStream.ToArray();
	}

	public static byte[] Mp3ToWav(byte[] mp3, int rate)
	{
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Expected Obj, but got Unknown
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Expected Obj, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007d: Expected Obj, but got Unknown
		byte[] array = null;
		int[] array2 = new int[2] { 0, 1 };
		foreach (int num in array2)
		{
			try
			{
				using MemoryStream memoryStream = new MemoryStream(mp3);
				WaveStream val = (WaveStream)((num == 0) ? new Mp3FileReader((Stream)memoryStream) : new StreamMediaFoundationReader((Stream)memoryStream));
				WaveStream val2 = val;
				try
				{
					TimeSpan totalTime = val.TotalTime;
					ISampleProvider val3 = WaveExtensionMethods.ToSampleProvider((IWaveProvider)(object)val);
					if (val3.WaveFormat.Channels == 2)
					{
						val3 = (ISampleProvider)new StereoToMonoSampleProvider(val3);
					}
					if (val3.WaveFormat.SampleRate != rate)
					{
						val3 = (ISampleProvider)new WdlResamplingSampleProvider(val3, rate);
					}
					MemoryStream memoryStream2 = new MemoryStream();
					WaveFileWriter.WriteWavFileToStream((Stream)memoryStream2, WaveExtensionMethods.ToWaveProvider16(val3));
					byte[] array3 = memoryStream2.ToArray();
					if (array == null || array3.Length > array.Length)
					{
						array = array3;
					}
					double num2 = (double)(array3.Length - 44) / 2.0 / (double)rate;
					if (totalTime.TotalSeconds <= 0.0 || num2 >= totalTime.TotalSeconds * 0.97)
					{
						return array3;
					}
					Program.Log(new Exception($"MP3 解码不完整（{num2:F1}/{totalTime.TotalSeconds:F1} 秒），换解码器重试"));
				}
				finally
				{
					((IDisposable)val2)?.Dispose();
				}
			}
			catch (Exception e)
			{
				if (num == 1 && array == null)
				{
					Program.Log(e);
				}
			}
		}
		return array;
	}
}
