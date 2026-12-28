using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

public static class CommandLine
{
	/// <summary>
	/// Reads what to launch. An error is given as the key of its text, translated by the launcher.
	/// </summary>
	public static LaunchRequest Parse(IReadOnlyList<string> args)
	{
		LaunchKind launchKind = LaunchKind.None;
		string value = "";
		bool quitAfterLaunch = false;
		string error = null;
		for (int i = 0; i < args.Count; i++)
		{
			string text = args[i];
			if (text.Length < 2 || (text[0] != '-' && text[0] != '/'))
			{
				continue;
			}
			string text2 = text.TrimStart('-', '/');
			string text3 = null;
			int num = text2.IndexOf('=');
			if (num >= 0)
			{
				text3 = text2.Substring(num + 1);
				text2 = text2.Substring(0, num);
			}
			switch (text2.ToLowerInvariant())
			{
			case "launchcharacter":
			case "launchgroup":
			{
				LaunchKind launchKind2 = (text2.Equals("launchcharacter", StringComparison.OrdinalIgnoreCase) ? LaunchKind.Character : LaunchKind.Group);
				string text4 = text3 ?? ((i + 1 < args.Count && !IsFlag(args[i + 1])) ? args[++i] : null);
				if (string.IsNullOrWhiteSpace(text4))
				{
					error = "CommandLine_Error_MissingValue";
					break;
				}
				if (launchKind != LaunchKind.None)
				{
					error = "CommandLine_Error_TwoTargets";
					break;
				}
				launchKind = launchKind2;
				value = text4.Trim();
				break;
			}
			case "quit":
			case "exit":
				quitAfterLaunch = true;
				break;
			}
		}
		return new LaunchRequest(launchKind, value, quitAfterLaunch, error);
	}

	private static bool IsFlag(string s)
	{
		if (s.Length > 1 && (s[0] == '-' || s[0] == '/'))
		{
			return char.IsLetter(s.TrimStart('-', '/').FirstOrDefault());
		}
		return false;
	}
}
