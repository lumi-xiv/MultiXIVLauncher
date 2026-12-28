using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Plugins;

public sealed class PluginStore
{
	public const string FolderName = "installedPlugins";

	public const string OfficialMarker = "OFFICIAL";

	internal static readonly JsonSerializerOptions JsonOut = new JsonSerializerOptions
	{
		WriteIndented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	private readonly DataLayout _layout;

	public string Dir => Path.Combine(_layout.SharedXivDir, "installedPlugins");

	public PluginStore(DataLayout layout)
	{
		_layout = layout;
	}

	public IReadOnlyList<InstalledPlugin> ListInstalled()
	{
		return ListIn(Dir);
	}

	private static IReadOnlyList<InstalledPlugin> ListIn(string dir)
	{
		List<InstalledPlugin> list = new List<InstalledPlugin>();
		if (!Directory.Exists(dir))
		{
			return list;
		}
		foreach (string item in Directory.EnumerateDirectories(dir))
		{
			string name = Path.GetFileName(item);
			Version result2;
			string text = (from d in Directory.EnumerateDirectories(item)
				select (Dir: d, Ver: Version.TryParse(Path.GetFileName(d), out result2) ? result2 : new Version(0, 0)) into x
				orderby x.Ver descending
				select x.Dir).FirstOrDefault((string d) => File.Exists(Path.Combine(d, name + ".json")));
			if (text != null)
			{
				try
				{
					JsonObject jsonObject = JsonNode.Parse(File.ReadAllText(Path.Combine(text, name + ".json"))).AsObject();
					Guid.TryParse((string?)jsonObject["WorkingPluginId"], out var result);
					list.Add(new InstalledPlugin(name, ((string?)jsonObject["Name"]) ?? name, ((string?)jsonObject["AssemblyVersion"]) ?? Path.GetFileName(text), result, (string?)jsonObject["Author"])
					{
						DalamudApiLevel = int.TryParse(jsonObject["DalamudApiLevel"]?.ToString(), out int level) ? level : 0,
						IsTesting = jsonObject["Testing"] is JsonValue testing && testing.TryGetValue(out bool isTesting) && isTesting,
						Repository = RepositoryIn(jsonObject),
						ScheduledForDeletion = jsonObject["ScheduledForDeletion"] is JsonValue scheduled && scheduled.TryGetValue(out bool isScheduled) && isScheduled
					});
				}
				catch (JsonException)
				{
				}
			}
		}
		return list.OrderBy<InstalledPlugin, string>((InstalledPlugin p) => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	private static string? RepositoryIn(JsonObject manifest)
	{
		return manifest["InstalledFromUrl"] is JsonValue value && value.TryGetValue(out string? url) ? url : null;
	}

	/// <summary>
	/// Names of the plugins that come with a preset and are not installed here.
	/// </summary>
	public IReadOnlyList<string> MissingPlugins(string presetDir)
	{
		HashSet<string> installed = ListInstalled().Select(p => p.InternalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
		return ListIn(Path.Combine(presetDir, "AppData", "Roaming", DataLayout.XivFolderName, FolderName))
			.Concat(ListIn(Path.Combine(presetDir, "AppData", DataLayout.XivFolderName, FolderName)))
			.Where(p => !installed.Contains(p.InternalName))
			.DistinctBy(p => p.InternalName, StringComparer.OrdinalIgnoreCase)
			.Select(p => p.Name)
			.ToList();
	}

	public InstalledPlugin InstallFromZip(Stream zip, RemotePlugin meta)
	{
		// The name comes from the repository and the version from the archive: both become folder names.
		if (!FsUtil.IsPlainFolderName(meta.InternalName))
		{
			throw new IOException("Invalid plugin name: '" + meta.InternalName + "'.");
		}
		string text = Path.Combine(Path.GetDirectoryName(_layout.SharedXivDir), ".tmp-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text);
		try
		{
			using (ZipArchive zipArchive = new ZipArchive(zip))
			{
				string value = Path.GetFullPath(text) + Path.DirectorySeparatorChar;
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					string fullPath = Path.GetFullPath(Path.Combine(text, entry.FullName));
					if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
					{
						throw new IOException("Invalid archive (path outside the destination folder).");
					}
					if (string.IsNullOrEmpty(entry.Name))
					{
						Directory.CreateDirectory(fullPath);
						continue;
					}
					Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
					entry.ExtractToFile(fullPath, overwrite: true);
				}
			}
			string path = Path.Combine(text, meta.InternalName + ".json");
			if (!File.Exists(path))
			{
				throw new IOException("Manifest " + meta.InternalName + ".json is missing from the archive.");
			}
			JsonObject jsonObject = JsonNode.Parse(File.ReadAllText(path)).AsObject();
			if ((string?)jsonObject["InternalName"] != meta.InternalName)
			{
				throw new IOException("The internal name of the plugin does not match the repository.");
			}
			string text2 = ((string?)jsonObject["AssemblyVersion"]) ?? meta.Version;
			if (!FsUtil.IsPlainFolderName(text2) || !Version.TryParse(text2, out _))
			{
				throw new IOException("Invalid plugin version: '" + text2 + "'.");
			}
			InstalledPlugin installedPlugin = ListInstalled().FirstOrDefault((InstalledPlugin p) => p.InternalName == meta.InternalName);
			Guid guid;
			if ((object)installedPlugin != null)
			{
				Guid workingPluginId = installedPlugin.WorkingPluginId;
				if (workingPluginId != Guid.Empty)
				{
					guid = workingPluginId;
					goto IL_01f7;
				}
			}
			guid = Guid.NewGuid();
			goto IL_01f7;
			IL_01f7:
			Guid workingPluginId2 = guid;
			jsonObject["WorkingPluginId"] = workingPluginId2.ToString();
			jsonObject["InstalledFromUrl"] = ((meta.RepoUrl == "https://kamori.goats.dev/Plugin/PluginMaster") ? "OFFICIAL" : meta.RepoUrl);
			if (meta.Dip17Channel != null)
			{
				jsonObject["_Dip17Channel"] = meta.Dip17Channel;
			}
			if (meta.IsTesting)
			{
				jsonObject["Testing"] = true;
			}
			else
			{
				jsonObject.Remove("Testing");
			}
			File.WriteAllText(path, jsonObject.ToJsonString(JsonOut));
			string text3 = Path.Combine(Dir, meta.InternalName, text2);
			FsUtil.DeleteDirectorySafe(text3);
			Directory.CreateDirectory(Path.GetDirectoryName(text3));
			FsUtil.MoveDirectory(text, text3);
			return new InstalledPlugin(meta.InternalName, ((string?)jsonObject["Name"]) ?? meta.Name, text2, workingPluginId2, (string?)jsonObject["Author"])
			{
				IsTesting = meta.IsTesting,
				Repository = RepositoryIn(jsonObject)
			};
		}
		finally
		{
			FsUtil.DeleteDirectorySafe(text);
		}
	}

	/// <summary>
	/// Installs the normal version of a plugin in place of a higher testing build. Dalamud loads the highest version it finds,
	/// so the higher ones are removed, but only once the normal one is there.
	/// </summary>
	/// <exception cref="IOException">The download is not valid, or the testing build is in use: it stays as it was.</exception>
	public InstalledPlugin ReturnToNormal(Stream zip, RemotePlugin normal)
	{
		InstalledPlugin installed = InstallFromZip(zip, normal);
		Version version = Version.Parse(installed.Version);
		foreach (string dir in Directory.GetDirectories(Path.Combine(Dir, normal.InternalName)))
		{
			if (Version.TryParse(Path.GetFileName(dir), out Version? other) && other > version)
			{
				// Moving fails as a whole when a file is in use. Deleting at once could leave half a plugin.
				string removed = Path.Combine(Path.GetDirectoryName(_layout.SharedXivDir), ".tmp-" + Guid.NewGuid().ToString("N"));
				FsUtil.MoveDirectory(dir, removed);
				FsUtil.DeleteDirectorySafe(removed);
			}
		}
		return installed;
	}

	public void Uninstall(string internalName)
	{
		if (FsUtil.IsPlainFolderName(internalName))
		{
			FsUtil.DeleteDirectorySafe(Path.Combine(Dir, internalName));
		}
	}
}
