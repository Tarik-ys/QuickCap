using System;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Threading.Tasks;

namespace QuickCap.Services;

public static class SoundFeedbackService
{
	public static void PlayRecordStart()
	{
		PlayChimeAsync(new (double, int)[2]
		{
			(587.33, 75),
			(880.0, 110)
		}, 0.16);
	}

	public static void PlayRecordStop()
	{
		PlayChimeAsync(new (double, int)[2]
		{
			(783.99, 75),
			(523.25, 120)
		}, 0.16);
	}

	public static void PlayReplaySaved()
	{
		PlayChimeAsync(new (double, int)[3]
		{
			(587.33, 65),
			(783.99, 65),
			(1046.5, 140)
		}, 0.18);
	}

	public static void PlayScreenshot()
	{
		PlayChimeAsync(new (double, int)[1] { (1174.66, 50) }, 0.14);
	}

	private static readonly object PlayLock = new object();

	private static void PlayChimeAsync((double FreqHz, int DurationMs)[] notes, double volume)
	{
		Task.Run(() =>
		{
			lock (PlayLock)
			{
				try
				{
					using MemoryStream stream = BuildWavStream(notes, volume);
					using SoundPlayer soundPlayer = new SoundPlayer(stream);
					soundPlayer.PlaySync();
				}
				catch
				{
				}
			}
		});
	}

	private static MemoryStream BuildWavStream((double FreqHz, int DurationMs)[] notes, double volume)
	{
		int num = notes.Sum(((double FreqHz, int DurationMs) n) => 24000 * n.DurationMs / 1000) * 2;
		MemoryStream memoryStream = new MemoryStream(44 + num);
		using BinaryWriter binaryWriter = new BinaryWriter(memoryStream, Encoding.ASCII, leaveOpen: true);
		binaryWriter.Write("RIFF".ToCharArray());
		binaryWriter.Write(36 + num);
		binaryWriter.Write("WAVE".ToCharArray());
		binaryWriter.Write("fmt ".ToCharArray());
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)1);
		binaryWriter.Write(24000);
		binaryWriter.Write(48000);
		binaryWriter.Write((short)2);
		binaryWriter.Write((short)16);
		binaryWriter.Write("data".ToCharArray());
		binaryWriter.Write(num);
		for (int num2 = 0; num2 < notes.Length; num2++)
		{
			(double FreqHz, int DurationMs) tuple = notes[num2];
			double item = tuple.FreqHz;
			int item2 = tuple.DurationMs;
			int num3 = 24000 * item2 / 1000;
			int num4 = Math.Min(num3 / 4, 240);
			for (int num5 = 0; num5 < num3; num5++)
			{
				double num6 = 1.0;
				if (num5 < num4)
				{
					num6 = (double)num5 / (double)num4;
				}
				else if (num5 > num3 - num4)
				{
					num6 = (double)(num3 - num5) / (double)num4;
				}
				double num7 = (double)num5 / 24000.0;
				short value = (short)(Math.Clamp((Math.Sin(Math.PI * 2.0 * item * num7) * 0.78 + Math.Sin(Math.PI * 4.0 * item * num7) * 0.22) * num6 * volume, -1.0, 1.0) * 32767.0);
				binaryWriter.Write(value);
			}
		}
		memoryStream.Position = 0L;
		return memoryStream;
	}
}
