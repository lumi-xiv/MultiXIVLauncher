using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Dalamud;

public static class DalamudConfigEditor
{
	private const string ConfigType = "Dalamud.Configuration.Internal.DalamudConfiguration, Dalamud";

	private const string ProfileType = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1, Dalamud";

	private const string PluginEntryType = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud";

	private const string PluginListType = "System.Collections.Generic.List`1[[Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud]], System.Private.CoreLib";

	private const string TestingEntryType = "Dalamud.Configuration.Internal.PluginTestingOptIn, Dalamud";

	private const string TestingListType = "System.Collections.Generic.List`1[[Dalamud.Configuration.Internal.PluginTestingOptIn, Dalamud]], System.Private.CoreLib";

	/// <summary>"Never update this plugin", in the update preferences of Dalamud. The only other kind is "always".</summary>
	private const int NeverUpdate = 0;

	/// <summary>Values of "AutoUpdateBehavior". The higher ones install the updates, from the official repository or from all.</summary>
	private const int NoUpdate = 0;

	private const int TellAboutUpdates = 1;

	public static readonly IReadOnlySet<string> ProtectedKeys = new HashSet<string>(StringComparer.Ordinal) { "DefaultProfile", "SavedProfiles", "ProfilesEnabled", "ProfilesHasSeenTutorial" };

	/// <summary>
	/// Copies the Dalamud settings of a group over those of a character, but for the plugins. The previous file is kept as ".mxl.bak".
	/// </summary>
	/// <returns>False when the group has no such settings.</returns>
	public static bool ApplyTemplate(string templatePath, string configPath)
	{
		if (!File.Exists(templatePath))
		{
			return false;
		}
		JsonObject jsonObject = JsonNode.Parse(File.ReadAllText(templatePath)).AsObject();
		JsonObject jsonObject2 = (File.Exists(configPath) ? JsonNode.Parse(File.ReadAllText(configPath)).AsObject() : new JsonObject());
		foreach (var (text2, jsonNode2) in jsonObject)
		{
			if (!ProtectedKeys.Contains(text2))
			{
				jsonObject2[text2] = jsonNode2?.DeepClone();
			}
		}
		Backup(configPath);
		Write(configPath, jsonObject2);
		return true;
	}

	/// <summary>
	/// Writes the plugin ids, the enabled plugins and the testing choices of a character, in one go: the backup is always
	/// the file from before every change.
	/// </summary>
	/// <param name="wanted">Plugins to enable, or null to keep what each character has.</param>
	/// <param name="testing">Testing version chosen (true) or given up (false). The other plugins keep the choice made in game.</param>
	/// <param name="backup">False when the file was already changed, and saved, for this launch.</param>
	/// <returns>True when the file was changed.</returns>
	public static bool SyncPlugins(string configPath, IReadOnlyList<InstalledPlugin> installed, ISet<string>? wanted, IReadOnlyDictionary<string, bool>? testing = null, bool backup = true)
	{
		if (installed.Count == 0 && wanted == null && (testing == null || testing.Count == 0))
		{
			return false;
		}
		JsonObject jsonObject;
		if (File.Exists(configPath))
		{
			jsonObject = JsonNode.Parse(File.ReadAllText(configPath)).AsObject();
		}
		else
		{
			if (installed.Count == 0)
			{
				return false;
			}
			jsonObject = new JsonObject { ["$type"] = "Dalamud.Configuration.Internal.DalamudConfiguration, Dalamud" };
		}
		string text = jsonObject.ToJsonString(PluginStore.JsonOut);
		JsonObject jsonObject2 = jsonObject["DefaultProfile"] as JsonObject;
		if (jsonObject2 == null)
		{
			jsonObject2 = (JsonObject)(jsonObject["DefaultProfile"] = new JsonObject { ["$type"] = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1, Dalamud" });
		}
		(JsonArray Entries, bool Wrapped) pluginArray = GetPluginArray(jsonObject2);
		JsonArray item = pluginArray.Entries;
		bool item2 = pluginArray.Wrapped;
		Dictionary<string, JsonObject> dictionary = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
		foreach (JsonObject item3 in item.OfType<JsonObject>())
		{
			string text2 = (string?)item3["InternalName"];
			if (text2 != null)
			{
				dictionary[text2] = item3;
			}
		}
		foreach (InstalledPlugin item4 in installed)
		{
			bool? flag = wanted?.Contains(item4.InternalName);
			if (dictionary.TryGetValue(item4.InternalName, out var value))
			{
				value["WorkingPluginId"] = item4.WorkingPluginId.ToString();
				if (flag.HasValue)
				{
					value["IsEnabled"] = flag.Value;
				}
			}
			else
			{
				item.Add(new JsonObject
				{
					["$type"] = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud",
					["InternalName"] = item4.InternalName,
					["WorkingPluginId"] = item4.WorkingPluginId.ToString(),
					["IsEnabled"] = flag == true
				});
			}
		}
		if (!item2)
		{
			jsonObject2["Plugins"] = WrapList(item);
		}
		RemapSavedProfiles(jsonObject, installed);
		ApplyTestingChoices(jsonObject, testing);
		if (File.Exists(configPath) && jsonObject.ToJsonString(PluginStore.JsonOut) == text)
		{
			return false;
		}
		if (backup)
		{
			Backup(configPath);
		}
		Write(configPath, jsonObject);
		return true;
	}

	/// <summary>
	/// Ids of the plugins that a character never wants to update. None when the file cannot be read.
	/// </summary>
	public static IReadOnlySet<Guid> NeverUpdated(string configPath)
	{
		try
		{
			return !File.Exists(configPath) ? new HashSet<Guid>() : UpdatePreferences(JsonNode.Parse(File.ReadAllText(configPath)) as JsonObject)
				.Where(IsNeverUpdate)
				.Select(p => p["WorkingPluginId"] is JsonValue id && id.TryGetValue(out string? text) && Guid.TryParse(text, out Guid guid) ? guid : Guid.Empty)
				.Where(id => id != Guid.Empty)
				.ToHashSet();
		}
		catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
		{
			return new HashSet<Guid>();
		}
	}

	/// <summary>
	/// Makes Dalamud tell about updates instead of installing them, when it would install some on its own.
	/// </summary>
	/// <param name="backup">False when the file was already changed, and saved, for this launch.</param>
	/// <returns>True when the file was changed.</returns>
	public static bool NotifyOnly(string configPath, bool backup = true)
	{
		if (!File.Exists(configPath))
		{
			// Dalamud only tells about updates by default.
			return false;
		}
		JsonObject root = JsonNode.Parse(File.ReadAllText(configPath))!.AsObject();
		bool installs = root["AutoUpdateBehavior"] switch
		{
			// Older setting, which Dalamud converts at its next start.
			null => root["AutoUpdatePlugins"] is JsonValue old && old.TryGetValue(out bool enabled) && enabled,
			JsonValue value when value.TryGetValue(out int behavior) => behavior switch
			{
				NoUpdate => UpdatePreferences(root).Any(p => !IsNeverUpdate(p)),
				TellAboutUpdates => false,
				_ => true
			},
			_ => false
		};
		if (!installs)
		{
			return false;
		}
		root["AutoUpdateBehavior"] = TellAboutUpdates;
		if (backup)
		{
			Backup(configPath);
		}
		Write(configPath, root);
		return true;
	}

	private static bool IsNeverUpdate(JsonObject preference)
	{
		return preference["Kind"] is JsonValue kind && kind.TryGetValue(out int value) && value == NeverUpdate;
	}

	private static IEnumerable<JsonObject> UpdatePreferences(JsonObject? root)
	{
		JsonNode? list = root?["PluginAutoUpdatePreferences"];
		return ((list is JsonObject wrapped ? wrapped["$values"] : list) as JsonArray ?? new JsonArray()).OfType<JsonObject>();
	}

	private static void ApplyTestingChoices(JsonObject root, IReadOnlyDictionary<string, bool>? testing)
	{
		if (testing == null || testing.Count == 0)
		{
			return;
		}
		JsonArray? optIns = root["PluginTestingOptIns"] switch
		{
			JsonArray plain => plain,
			JsonObject wrapped => wrapped["$values"] as JsonArray,
			_ => null
		};
		List<JsonNode?> entries = (optIns ?? new JsonArray()).ToList();
		bool changed = false;
		foreach (var (name, chosen) in testing)
		{
			bool present = entries.Any(e => OptInName(e) == name);
			if (chosen && !present)
			{
				entries.Add(new JsonObject { ["$type"] = TestingEntryType, ["InternalName"] = name, ["Branch"] = "testing-live" });
				changed = true;
			}
			else if (!chosen && present)
			{
				entries.RemoveAll(e => OptInName(e) == name);
				changed = true;
			}
		}
		if (changed)
		{
			root["PluginTestingOptIns"] = new JsonObject
			{
				["$type"] = TestingListType,
				["$values"] = new JsonArray(entries.Select(e => e?.DeepClone()).ToArray())
			};
		}
		// Never switched off here: the user may want it for the testing plugins shown in game.
		if (testing.Values.Any(chosen => chosen) && !(root["DoPluginTest"] is JsonValue value && value.TryGetValue(out bool enabled) && enabled))
		{
			root["DoPluginTest"] = true;
		}
	}

	private static string? OptInName(JsonNode? entry)
	{
		return entry is JsonObject optIn && optIn["InternalName"] is JsonValue value && value.TryGetValue(out string? name) ? name : null;
	}

	private static void RemapSavedProfiles(JsonObject root, IReadOnlyList<InstalledPlugin> installed)
	{
		Dictionary<string, string> dictionary = installed.ToDictionary<InstalledPlugin, string, string>((InstalledPlugin p) => p.InternalName, (InstalledPlugin p) => p.WorkingPluginId.ToString(), StringComparer.Ordinal);
		JsonNode jsonNode = root["SavedProfiles"];
		JsonArray jsonArray2;
		if (!(jsonNode is JsonObject jsonObject))
		{
			if (!(jsonNode is JsonArray jsonArray))
			{
				goto IL_0090;
			}
			jsonArray2 = jsonArray;
		}
		else
		{
			if (!(jsonObject["$values"] is JsonArray jsonArray3))
			{
				goto IL_0090;
			}
			jsonArray2 = jsonArray3;
		}
		goto IL_0093;
		IL_0090:
		jsonArray2 = null;
		goto IL_0093;
		IL_0093:
		JsonArray jsonArray4 = jsonArray2;
		if (jsonArray4 == null)
		{
			return;
		}
		foreach (JsonObject item in jsonArray4.OfType<JsonObject>())
		{
			jsonNode = item["Plugins"];
			if (!(jsonNode is JsonObject jsonObject2))
			{
				if (!(jsonNode is JsonArray jsonArray5))
				{
					goto IL_00fe;
				}
				jsonArray2 = jsonArray5;
			}
			else
			{
				if (!(jsonObject2["$values"] is JsonArray jsonArray6))
				{
					goto IL_00fe;
				}
				jsonArray2 = jsonArray6;
			}
			goto IL_0101;
			IL_00fe:
			jsonArray2 = null;
			goto IL_0101;
			IL_0101:
			JsonArray jsonArray7 = jsonArray2;
			if (jsonArray7 == null)
			{
				continue;
			}
			foreach (JsonObject item2 in jsonArray7.OfType<JsonObject>())
			{
				string text = (string?)item2["InternalName"];
				if (text != null && dictionary.TryGetValue(text, out var value))
				{
					item2["WorkingPluginId"] = value;
				}
			}
		}
	}

	private static (JsonArray Entries, bool Wrapped) GetPluginArray(JsonObject profile)
	{
		JsonNode jsonNode = profile["Plugins"];
		if (!(jsonNode is JsonObject jsonObject))
		{
			if (jsonNode is JsonArray item)
			{
				return (Entries: item, Wrapped: false);
			}
		}
		else if (jsonObject["$values"] is JsonArray item2)
		{
			return (Entries: item2, Wrapped: true);
		}
		return (Entries: new JsonArray(), Wrapped: false);
	}

	private static JsonObject WrapList(JsonArray values)
	{
		JsonArray value = new JsonArray(values.Select((JsonNode v) => v?.DeepClone()).ToArray());
		return new JsonObject
		{
			["$type"] = "System.Collections.Generic.List`1[[Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud]], System.Private.CoreLib",
			["$values"] = value
		};
	}

	private static void Backup(string path)
	{
		if (File.Exists(path))
		{
			File.Copy(path, path + ".mxl.bak", overwrite: true);
		}
	}

	private static void Write(string path, JsonObject root)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		string text = path + ".mxl.tmp";
		File.WriteAllText(text, root.ToJsonString(PluginStore.JsonOut));
		File.Move(text, path, overwrite: true);
	}
}
