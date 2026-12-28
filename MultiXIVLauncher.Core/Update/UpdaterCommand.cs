using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MultiXIVLauncher.Core.Update;

public enum UpdaterMode
{
	/// <summary>Opened by hand, or by something that is not the launcher.</summary>
	None,
	Install,
	Repair
}

/// <summary>
/// What the launcher asks of the updater. The folders are not given: the updater finds them from its own place.
/// </summary>
/// <param name="LauncherId">Process to wait for.</param>
public sealed record UpdaterCommand(UpdaterMode Mode, int LauncherId, string Sha256, Version? Version, string? Language)
{
	private const string LanguageOption = "--lang=";

	public static UpdaterCommand Parse(IReadOnlyList<string> args)
	{
		string? language = args.FirstOrDefault((string a) => a.StartsWith(LanguageOption, StringComparison.Ordinal))?[LanguageOption.Length..];
		List<string> values = args.Where((string a) => !a.StartsWith(LanguageOption, StringComparison.Ordinal)).ToList();
		if (values.Count > 1 && int.TryParse(values[1], NumberStyles.None, CultureInfo.InvariantCulture, out int id))
		{
			if (values[0] == "--repair" && values.Count == 2)
			{
				return new UpdaterCommand(UpdaterMode.Repair, id, "", null, language);
			}
			if (values[0] == "--install" && values.Count == 4 && LauncherRelease.IsSha256(values[2]) && Version.TryParse(values[3], out Version? version))
			{
				return new UpdaterCommand(UpdaterMode.Install, id, values[2], version, language);
			}
		}
		return new UpdaterCommand(UpdaterMode.None, 0, "", null, language);
	}

	public IReadOnlyList<string> ToArguments()
	{
		string id = LauncherId.ToString(CultureInfo.InvariantCulture);
		List<string> args = Mode switch
		{
			UpdaterMode.Install => ["--install", id, Sha256, Version!.ToString()],
			UpdaterMode.Repair => ["--repair", id],
			_ => []
		};
		if (Language != null)
		{
			args.Add(LanguageOption + Language);
		}
		return args;
	}
}
