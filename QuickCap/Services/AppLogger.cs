using System;
using System.IO;
using QuickCap.Models;

namespace QuickCap.Services;

public static class AppLogger
{
	private const long MaxLogBytes = 512L * 1024L;

	private static readonly object Sync = new object();

	private static string LogPath => Path.Combine(AppSettings.SettingsDirectory, "quickcap.log");

	private static string PrevLogPath => Path.Combine(AppSettings.SettingsDirectory, "quickcap.prev.log");

	public static string CurrentLogPath => LogPath;

	public static void InitSession()
	{
		try
		{
			lock (Sync)
			{
				Directory.CreateDirectory(AppSettings.SettingsDirectory);
				RotateIfNeededLocked();
				File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [INFO] === QuickCap session started ({Environment.ProcessPath}) ==={Environment.NewLine}");
			}
		}
		catch
		{
		}
	}

	public static void Info(string message)
	{
		Write("INFO", message);
	}

	public static void Warn(string message)
	{
		Write("WARN", message);
	}

	public static void Error(string message)
	{
		Write("ERROR", message);
	}

	public static void Error(string message, Exception? ex)
	{
		if (ex == null)
		{
			Write("ERROR", message);
			return;
		}
		Write("ERROR", $"{message}: {ex}");
	}

	private static void Write(string level, string message)
	{
		try
		{
			lock (Sync)
			{
				Directory.CreateDirectory(AppSettings.SettingsDirectory);
				RotateIfNeededLocked();
				File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}");
			}
		}
		catch
		{
		}
	}

	private static void RotateIfNeededLocked()
	{
		if (!File.Exists(LogPath))
		{
			return;
		}
		FileInfo info = new FileInfo(LogPath);
		if (info.Length > MaxLogBytes)
		{
			File.Move(LogPath, PrevLogPath, overwrite: true);
		}
	}
}
