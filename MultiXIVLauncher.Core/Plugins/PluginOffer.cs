using System;
using MultiXIVLauncher.Core.Dalamud;

namespace MultiXIVLauncher.Core.Plugins;

public enum PluginAction
{
	Install,
	Update,
	UpToDate,

	/// <summary>A testing build is installed, and the user no longer wants it.</summary>
	ReturnToNormal,

	/// <summary>Dalamud would not load this version.</summary>
	Incompatible
}

/// <summary>What the Plugins page offers for a plugin.</summary>
/// <param name="Release">Version to show and to download.</param>
/// <param name="ShowTestingChoice">True when the user can choose between the normal version and the testing build.</param>
public sealed record PluginOffer(RemotePlugin Release, PluginAction Action, bool ShowTestingChoice, bool TestingChosen)
{
	/// <param name="choice">Choice made on the page, or null: a testing build installed in game then counts as a choice.</param>
	public static PluginOffer For(RemotePlugin plugin, InstalledPlugin? installed, bool? choice, int? dalamudLevel)
	{
		bool chosen = choice ?? installed?.IsTesting ?? false;
		RemotePlugin? testing = plugin.TestingRelease(dalamudLevel);
		RemotePlugin release = testing != null && (chosen || plugin.IsTestingExclusive) ? testing : plugin;
		bool showChoice = !plugin.IsTestingExclusive && (testing != null || chosen);
		return new PluginOffer(release, ActionFor(release, installed, chosen, dalamudLevel), showChoice, chosen);
	}

	private static PluginAction ActionFor(RemotePlugin release, InstalledPlugin? installed, bool chosen, int? dalamudLevel)
	{
		if (!DalamudApi.CanLoad(release.DalamudApiLevel, dalamudLevel))
		{
			return PluginAction.Incompatible;
		}
		if (installed == null)
		{
			return PluginAction.Install;
		}
		if (!Version.TryParse(installed.Version, out Version? current) || !Version.TryParse(release.Version, out Version? offered) || offered == current)
		{
			return PluginAction.UpToDate;
		}
		if (offered > current)
		{
			return PluginAction.Update;
		}
		return installed.IsTesting && !release.IsTesting && !chosen ? PluginAction.ReturnToNormal : PluginAction.UpToDate;
	}
}
