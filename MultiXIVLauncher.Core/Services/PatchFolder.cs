using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// The folder where XIVLauncher downloads the updates of the game. Its settings hold the full path, which leads to
/// another profile once the launcher, or the settings of a character, are copied. XIVLauncher only corrects a path
/// that no longer exists.
/// </summary>
public static class PatchFolder
{
	private static readonly Regex OfAProfile = new(@"\\Characters\\\d+\\AppData\\(Roaming\\)?XIVLauncher\\patches\\?$", RegexOptions.IgnoreCase);

	/// <summary>
	/// Gives a character its own folder back. A folder chosen by the player is kept.
	/// </summary>
	/// <returns>True when the settings were changed.</returns>
	public static bool Repair(DataLayout layout, int id)
	{
		string file = Path.Combine(layout.CharacterXivDir(id), "launcherConfigV3.json");
		if (!File.Exists(file)
			|| JsonNode.Parse(File.ReadAllText(file)) is not JsonObject settings
			|| settings["PatchPath"] is not JsonValue value
			|| !value.TryGetValue(out string? stored)
			|| !OfAProfile.IsMatch(stored))
		{
			return false;
		}
		string own = Path.Combine(layout.CharacterXivDir(id), "patches");
		if (FsUtil.SamePath(stored, own))
		{
			return false;
		}
		settings["PatchPath"] = own;
		string temp = file + ".mxl.tmp";
		File.WriteAllText(temp, settings.ToJsonString(PluginStore.JsonOut));
		File.Move(temp, file, overwrite: true);
		return true;
	}
}
