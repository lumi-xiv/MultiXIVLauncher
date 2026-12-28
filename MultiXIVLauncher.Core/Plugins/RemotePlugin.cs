using System;
using MultiXIVLauncher.Core.Dalamud;

namespace MultiXIVLauncher.Core.Plugins;

public sealed record RemotePlugin(string InternalName, string Name, string Version, string? Author, string? Punchline, int DalamudApiLevel, string DownloadUrl, string? Dip17Channel, string RepoUrl)
{
	/// <summary>Oldest Dalamud that loads the plugin, or null when the repository does not tell.</summary>
	public Version? MinimumDalamudVersion { get; init; }

	/// <summary>Version of the testing build, or null when there is none.</summary>
	public string? TestingVersion { get; init; }

	/// <summary>Dalamud API level of the testing build, or null when the repository does not tell.</summary>
	public int? TestingApiLevel { get; init; }

	public string? TestingDownloadUrl { get; init; }

	/// <summary>True for a plugin that only exists as a testing build.</summary>
	public bool IsTestingExclusive { get; init; }

	/// <summary>True when this is the testing build itself, see <see cref="TestingRelease"/>.</summary>
	public bool IsTesting { get; init; }

	/// <summary>
	/// The testing build as a plugin to download, or null when Dalamud would not use it: it must be newer than the normal
	/// version and made for the Dalamud in use. A plugin that only exists for testing always gives it, whatever its level.
	/// </summary>
	public RemotePlugin? TestingRelease(int? dalamudLevel)
	{
		if (TestingApiLevel is not int level || string.IsNullOrEmpty(TestingDownloadUrl) || !System.Version.TryParse(TestingVersion, out Version? testing))
		{
			return null;
		}
		bool newer = !System.Version.TryParse(Version, out Version? normal) || testing > normal;
		if (!IsTestingExclusive && !(newer && DalamudApi.CanLoad(level, dalamudLevel)))
		{
			return null;
		}
		return this with { Version = TestingVersion, DalamudApiLevel = level, DownloadUrl = TestingDownloadUrl, IsTesting = true };
	}
}
