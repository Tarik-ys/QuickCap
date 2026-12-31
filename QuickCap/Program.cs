using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickCap.Models;
using QuickCap.Services;

namespace QuickCap;

internal static class Program
{
	private const string SingleInstanceMutexName = "Local\\QuickCap_SingleInstance_Mutex_v1";
	private const int AttachParentProcess = -1;

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool AttachConsole(int dwProcessId);

	[STAThread]
	private static int Main(string[] args)
	{
		CliOptions options = CliArguments.Parse(args);
		if (options.ForcePortable)
		{
			AppSettings.ForcePortableMode = true;
		}
		if (!string.IsNullOrEmpty(options.LanguageOverride))
		{
			LocalizationService.SetLanguage(options.LanguageOverride);
		}

		if (options.ShowVersion)
		{
			WriteConsoleLine(CliArguments.FormatVersion());
			return 0;
		}
		if (options.ShowHelp)
		{
			WriteConsoleLine(CliArguments.FormatHelp());
			return 0;
		}
		if (options.ListProfiles)
		{
			WriteConsoleLine(CliArguments.FormatProfileList(LoadSettingsForDiagnostics(options.LanguageOverride)));
			return 0;
		}
		if (options.ShowDiagnostics)
		{
			AppSettings diagSettings = LoadSettingsForDiagnostics(options.LanguageOverride);
			if (string.IsNullOrEmpty(options.LanguageOverride))
			{
				LocalizationService.SetLanguage(diagSettings.Language);
			}
			EncoderDetector detector = new EncoderDetector();
			try
			{
				using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
				detector.DetectAsync(cts.Token).GetAwaiter().GetResult();
			}
			catch
			{
			}
			WriteConsoleLine(CliArguments.BuildDiagnosticsReport(diagSettings, detector.AvailableEncoders));
			return 0;
		}

		bool createdNew = false;
		using Mutex singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out createdNew);
		if (!createdNew)
		{
			if (string.IsNullOrEmpty(options.LanguageOverride))
			{
				LocalizationService.SetLanguage(TryReadPersistedLanguage());
			}
			MessageBox.Show(LocalizationService.T("app.already_running"), "QuickCap", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			return 0;
		}
		try
		{
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(defaultValue: false);
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

			QuickCapApplicationContext? contextRef = null;
			Application.ThreadException += (_, e) =>
			{
				AppLogger.Error("Unhandled UI thread exception", e.Exception);
			};
			AppDomain.CurrentDomain.UnhandledException += (_, e) =>
			{
				AppLogger.Error($"Unhandled domain exception (isTerminating={e.IsTerminating})", e.ExceptionObject as Exception);
				if (e.IsTerminating)
				{
					contextRef?.ForceEmergencyCleanup();
				}
			};
			TaskScheduler.UnobservedTaskException += (_, e) =>
			{
				AppLogger.Error("Unobserved task exception", e.Exception);
				e.SetObserved();
			};

			using QuickCapApplicationContext context = new QuickCapApplicationContext(options.LanguageOverride, options.ProfileName, options.DurationSeconds);
			contextRef = context;
			Application.Run(context);
			return 0;
		}
		finally
		{
			if (createdNew)
			{
				try
				{
					singleInstanceMutex.ReleaseMutex();
				}
				catch
				{
				}
			}
		}
	}

	private static AppSettings LoadSettingsForDiagnostics(string? languageOverride)
	{
		AppSettings settings;
		if (File.Exists(AppSettings.SettingsFilePath))
		{
			settings = AppSettings.Load();
		}
		else
		{
			settings = new AppSettings();
			settings.EnsureDefaults();
		}
		if (!string.IsNullOrEmpty(languageOverride))
		{
			settings.Language = LocalizationService.NormalizeLanguage(languageOverride);
		}
		return settings;
	}

	private static string TryReadPersistedLanguage()
	{
		try
		{
			if (File.Exists(AppSettings.SettingsFilePath))
			{
				using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(AppSettings.SettingsFilePath));
				if (doc.RootElement.TryGetProperty("Language", out JsonElement langProp) && langProp.ValueKind == JsonValueKind.String)
				{
					return LocalizationService.NormalizeLanguage(langProp.GetString());
				}
			}
		}
		catch
		{
		}
		return LocalizationService.AutoLanguage;
	}

	private static void WriteConsoleLine(string text)
	{
		try
		{
			if (!Console.IsOutputRedirected && OperatingSystem.IsWindows())
			{
				if (AttachConsole(AttachParentProcess))
				{
					Stream stdOut = Console.OpenStandardOutput();
					if (stdOut != Stream.Null)
					{
						Console.SetOut(new StreamWriter(stdOut, System.Text.Encoding.UTF8) { AutoFlush = true });
					}
				}
			}
			try
			{
				Console.OutputEncoding = System.Text.Encoding.UTF8;
			}
			catch
			{
			}
			Console.WriteLine(text);
			Console.Out.Flush();
		}
		catch
		{
		}
	}
}
