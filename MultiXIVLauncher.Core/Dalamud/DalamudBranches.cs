using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Core.Dalamud;

/// <summary>A version of Dalamud offered by its server: stable, beta, preview of the next one.</summary>
/// <param name="Track">Name used by XIVLauncher, such as "release" or "stg".</param>
/// <param name="Key">Public key that XIVLauncher asks for, empty for the stable version.</param>
public sealed record DalamudBranch(string Track, string Key, string Name, string Description, bool Hidden)
{
	/// <summary>
	/// Version of Dalamud, or null when it is not certain: a preview of version 16 can be numbered 15.0.5.0-85-g2585433d0.
	/// </summary>
	public Version? Version { get; init; }
}

/// <param name="Retired">True when the chosen branch no longer exists, and the stable one replaces it.</param>
public sealed record BranchChoice(string Track, string Key, bool Retired);

public static class DalamudBranches
{
	public const string Release = "release";

	public const string MetaUrl = "https://kamori.goats.dev/Dalamud/Release/Meta";

	private const string ProfileKind = "DalamudBetaKind";

	private const string ProfileKey = "DalamudBetaKey";

	/// <summary>
	/// Reads the answer of the server, the stable branch first.
	/// </summary>
	/// <exception cref="FormatException">This is not a list of branches, for example an error page.</exception>
	public static IReadOnlyList<DalamudBranch> Parse(string json)
	{
		JsonObject? root;
		try
		{
			root = JsonNode.Parse(json) as JsonObject;
		}
		catch (JsonException ex)
		{
			throw new FormatException("The list of Dalamud versions cannot be read.", ex);
		}
		List<DalamudBranch> branches = new List<DalamudBranch>();
		foreach (JsonObject branch in (root ?? new JsonObject()).Select(entry => entry.Value).OfType<JsonObject>())
		{
			string track = Text(branch, "track") ?? "";
			string key = Text(branch, "key") ?? "";
			// XIVLauncher ignores a branch without a key and takes the stable one without a word.
			if (track.Length > 0 && (key.Length > 0 || track == Release))
			{
				bool hidden = branch["hidden"] is JsonValue value && value.TryGetValue(out bool isHidden) && isHidden;
				branches.Add(new DalamudBranch(track, key, Text(branch, "displayName") ?? track, Text(branch, "description") ?? "", hidden)
				{
					Version = Version.TryParse(Text(branch, "assemblyVersion"), out Version? version) ? version : null
				});
			}
		}
		if (branches.All(b => b.Track != Release))
		{
			throw new FormatException("The list of Dalamud versions has no stable version.");
		}
		return branches.OrderByDescending(b => b.Track == Release).ToList();
	}

	public static async Task<IReadOnlyList<DalamudBranch>> FetchAsync(HttpClient http, CancellationToken ct)
	{
		using HttpResponseMessage response = await http.GetAsync(MetaUrl, ct);
		response.EnsureSuccessStatusCode();
		return Parse(await response.Content.ReadAsStringAsync(ct));
	}

	/// <summary>
	/// Branch to use for a launch.
	/// </summary>
	/// <param name="known">Branches of the server, or null when it did not answer: the last known key is used.</param>
	public static BranchChoice Resolve(string? track, string? lastKey, IReadOnlyList<DalamudBranch>? known)
	{
		if (string.IsNullOrEmpty(track) || track == Release)
		{
			return new BranchChoice(Release, "", false);
		}
		if (known == null)
		{
			return new BranchChoice(track, lastKey ?? "", false);
		}
		DalamudBranch? branch = known.FirstOrDefault(b => b.Track == track);
		return branch == null ? new BranchChoice(Release, "", true) : new BranchChoice(track, branch.Key, false);
	}

	/// <summary>
	/// Dalamud of the next launch, or null when it cannot be told. XIVLauncher downloads the stable version of the server,
	/// so this is known before a launch, even on a patch day.
	/// </summary>
	/// <param name="known">Branches of the server, or null when it did not answer: the last launch is used if it was the same branch.</param>
	public static Version? Upcoming(BranchChoice choice, IReadOnlyList<DalamudBranch>? known, InstalledDalamud? installed)
	{
		// As in LaunchOptions, a branch without a key is the stable one.
		string track = choice.Key.Length > 0 ? choice.Track : Release;
		Version? released = track == Release ? known?.FirstOrDefault(b => b.Track == Release)?.Version : null;
		return released ?? (installed?.Track == track ? installed.Version : null);
	}

	/// <summary>
	/// Branch kept by XIVLauncher in the profile of a character, or null for the stable one.
	/// </summary>
	public static string? ProfileTrack(string launcherConfigPath)
	{
		try
		{
			if (!File.Exists(launcherConfigPath) || JsonNode.Parse(File.ReadAllText(launcherConfigPath)) is not JsonObject profile)
			{
				return null;
			}
			string? track = Text(profile, ProfileKind);
			return string.IsNullOrEmpty(track) || track == Release || string.IsNullOrEmpty(Text(profile, ProfileKey)) ? null : track;
		}
		catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>
	/// Options for XIVLauncher. It keeps the branch in the profile and ignores empty options,
	/// so going back to the stable version takes a real value.
	/// </summary>
	public static IReadOnlyList<string> LaunchOptions(BranchChoice choice, string? profileTrack)
	{
		if (choice.Track != Release && choice.Key.Length > 0)
		{
			return Options(choice.Track, choice.Key);
		}
		return profileTrack == null ? [] : Options(Release, "none");
	}

	private static string[] Options(string track, string key)
	{
		return ["--dalamud-beta-kind=" + track, "--dalamud-beta-key=" + key];
	}

	private static string? Text(JsonObject item, string name)
	{
		return item[name] is JsonValue value && value.TryGetValue(out string? text) && text.Length > 0 ? text : null;
	}
}
