using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace YunCal;

internal static class GcTuning
{
	private const string Gen0 = "400000";

	private const string Gen0Max = "1000000";

	public static bool RelaunchIfNeeded(string[] args)
	{
		try
		{
			if (Environment.GetEnvironmentVariable("DOTNET_GCgen0size") != null)
			{
				return false;
			}
			if (Enumerable.Contains(args, "--no-gc-tuning"))
			{
				return false;
			}
			try
			{
				using (EventWaitHandle.OpenExisting("YunCal_Local_ShowPanel"))
				{
					return false;
				}
			}
			catch
			{
			}
			string processPath = Environment.ProcessPath;
			if (string.IsNullOrEmpty(processPath))
			{
				return false;
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(processPath, string.Join(" ", args.Select(Quote)))
			{
				UseShellExecute = false,
				WorkingDirectory = Environment.CurrentDirectory
			};
			string[] array = new string[2] { "DOTNET_", "COMPlus_" };
			foreach (string text in array)
			{
				processStartInfo.EnvironmentVariables[text + "GCgen0size"] = "400000";
				processStartInfo.EnvironmentVariables[text + "GCGen0MaxBudget"] = "1000000";
			}
			using Process process = Process.Start(processStartInfo);
			return process != null;
		}
		catch
		{
			return false;
		}
	}

	private static string Quote(string a)
	{
		if (a.Length <= 0 || a.IndexOfAny(new char[3] { ' ', '\t', '"' }) >= 0)
		{
			return "\"" + a.Replace("\"", "\\\"") + "\"";
		}
		return a;
	}
}
