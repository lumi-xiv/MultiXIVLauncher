using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Dalamud;

public static class DalamudConfigEditor
{
	private const string ConfigType = "Dalamud.Configuration.Internal.DalamudConfiguration, Dalamud";

	private const string ProfileType = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1, Dalamud";

	private const string PluginEntryType = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud";

	private const string PluginListType = "System.Collections.Generic.List`1[[Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud]], System.Private.CoreLib";

	public static readonly IReadOnlySet<string> ProtectedKeys = new HashSet<string>(StringComparer.Ordinal) { "DefaultProfile", "SavedProfiles", "ProfilesEnabled", "ProfilesHasSeenTutorial" };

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
		Write(configPath, jsonObject2);
		return true;
	}

	public static bool SyncPlugins(string configPath, IReadOnlyList<InstalledPlugin> installed, ISet<string>? wanted)
	{
		if (installed.Count == 0 && wanted == null)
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
		if (File.Exists(configPath) && jsonObject.ToJsonString(PluginStore.JsonOut) == text)
		{
			return false;
		}
		Backup(configPath);
		Write(configPath, jsonObject);
		return true;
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
