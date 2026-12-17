using System;
using System.IO;

namespace QuickCap.Services;

public static class FfmpegLocator
{
	public static string FindFfmpeg()
	{
		return FindExecutable("ffmpeg.exe");
	}

	public static string FindFfprobe()
	{
		return FindExecutable("ffprobe.exe");
	}

	private static string FindExecutable(string fileName)
	{
		string baseDirectory = AppContext.BaseDirectory;
		string text = Path.GetDirectoryName(Environment.ProcessPath) ?? baseDirectory;
		string[] array = new string[8]
		{
			Path.Combine(text, "ffmpeg", fileName),
			Path.Combine(text, fileName),
			Path.Combine(baseDirectory, "ffmpeg", fileName),
			Path.Combine(baseDirectory, fileName),
			Path.GetFullPath(Path.Combine(text, "..", "ffmpeg", fileName)),
			Path.GetFullPath(Path.Combine(text, "..", "..", "ffmpeg", fileName)),
			Path.GetFullPath(Path.Combine(text, "..", "..", "..", "ffmpeg", fileName)),
			Path.Combine(Environment.CurrentDirectory, "ffmpeg", fileName)
		};
		foreach (string text2 in array)
		{
			if (File.Exists(text2))
			{
				return text2;
			}
		}
		array = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text3 in array)
		{
			try
			{
				string text4 = Path.Combine(text3.Trim(), fileName);
				if (File.Exists(text4))
				{
					return text4;
				}
			}
			catch
			{
			}
		}
		return Path.Combine(text, "ffmpeg", fileName);
	}

	public static bool IsAvailable()
	{
		return File.Exists(FindFfmpeg());
	}
}
