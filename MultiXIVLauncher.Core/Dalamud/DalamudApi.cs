using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Dalamud;

/// <summary>
/// Dalamud only loads the plugins made for its own API level, which is its major version.
/// After a big game patch, plugins stay out of use until their authors update them.
/// </summary>
public static class DalamudApi
{
	/// <summary>
	/// API level of the Dalamud used at the last launch, or null when it is not known.
	/// </summary>
	public static int? InstalledLevel(DataLayout layout)
	{
		return Installed(layout)?.Level;
	}

	/// <summary>
	/// Dalamud used at the last launch, or null when it is not known. XIVLauncher writes version.json again at each launch,
	/// and the folder name does not tell the level: a preview of version 16 can be in a folder named 15.0.5.0-85-g2585433d0.
	/// </summary>
	public static InstalledDalamud? Installed(DataLayout layout)
	{
		string? last = LastUsedFolder(layout);
		if (last == null)
		{
			return null;
		}
		try
		{
			Version? version = AssemblyName.GetAssemblyName(Path.Combine(last, "Dalamud.dll")).Version;
			return version == null ? null : new InstalledDalamud(version, ReadTrack(Path.Combine(last, "version.json")));
		}
		catch (Exception ex) when (ex is BadImageFormatException or IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>
	/// Folder of the Dalamud used at the last launch, or null when it is not known.
	/// </summary>
	internal static string? LastUsedFolder(DataLayout layout)
	{
		string hooks = Path.Combine(layout.SharedXivDir, "addon", "Hooks");
		if (!Directory.Exists(hooks))
		{
			return null;
		}
		return Directory.EnumerateDirectories(hooks)
			.Where(d => !Path.GetFileName(d).Equals("dev", StringComparison.OrdinalIgnoreCase)
				&& File.Exists(Path.Combine(d, "Dalamud.dll"))
				&& File.Exists(Path.Combine(d, "version.json")))
			.MaxBy(d => File.GetLastWriteTimeUtc(Path.Combine(d, "version.json")));
	}

	private static string? ReadTrack(string versionPath)
	{
		try
		{
			return JsonNode.Parse(File.ReadAllText(versionPath)) is JsonObject info
				&& info["Track"] is JsonValue track && track.TryGetValue(out string? name) ? name : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <summary>
	/// True when Dalamud can load a plugin. A plugin without a level (0) or an unknown Dalamud gets the benefit of the doubt.
	/// </summary>
	public static bool CanLoad(int pluginLevel, int? dalamudLevel)
	{
		return pluginLevel == 0 || dalamudLevel == null || pluginLevel == dalamudLevel;
	}
}

/// <param name="Track">Branch it comes from, "release" for the stable one, or null when it is not known.</param>
public sealed record InstalledDalamud(Version Version, string? Track)
{
	/// <summary>API level, the major version of Dalamud.</summary>
	public int Level => Version.Major;
}
