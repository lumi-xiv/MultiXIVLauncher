using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// How the games share the meshes of MappingTheRealm.
/// </summary>
/// <param name="Share">The box of the settings.</param>
/// <param name="MainXivDir">Folder of the XIVLauncher used outside this launcher.</param>
/// <param name="Games">Games open once the launch is over, this one included.</param>
/// <param name="Processors">Logical processors of the computer.</param>
public sealed record MeshSettings(bool Share, string MainXivDir, int Games, int Processors);

public enum MeshState
{
	Ready,
	/// <summary>MappingTheRealm never ran for this character: it has no settings to change.</summary>
	NeverOpened,
	Unreadable
}

/// <summary>
/// What <see cref="MeshSharing.Reset"/> would change for a character.
/// </summary>
public sealed record MeshReset(MeshState State, bool Folder, bool Speed);

/// <summary>
/// MappingTheRealm builds a mesh of each zone, with half of the processors. Games with a folder of their own all build the
/// same ones. Its settings accept one folder for all. Its locks are named after the path of the files, so a link in each
/// profile would not do: two games could write the same file. They do not cover the build either: games that enter an
/// unknown zone together all build it, hence the share of the processors.
/// </summary>
public static class MeshSharing
{
	private const int Balanced = 1;

	private const int Custom = 3;

	/// <summary>In the memory of the launcher: the player chose another speed since.</summary>
	private const int ChosenByPlayer = 0;

	private static readonly string MeshesInProfile = Path.Combine("pluginConfigs", "MappingTheRealm", "Navigation", "meshcache");

	// A folder that this launcher writes, here or on another computer.
	private static readonly Regex OfTheLauncher = new(
		@"\\Shared\\MappingTheRealm\\meshcache\\?$|^(?!.*\\Characters\\\d+\\).*\\AppData\\Roaming\\XIVLauncher\\pluginConfigs\\MappingTheRealm\\Navigation\\meshcache\\?$",
		RegexOptions.IgnoreCase);

	/// <summary>
	/// Build tasks of each game when several are open. Together they use a quarter of the processors: the games need the
	/// rest, and half was still too much for five of them.
	/// </summary>
	public static int TasksFor(int games, int processors)
	{
		return Math.Max(1, processors / 4 / Math.Max(1, games));
	}

	/// <summary>
	/// Gives a character the common folder. A folder chosen by the player is kept.
	/// </summary>
	/// <returns>What was changed, or null.</returns>
	public static string? ShareFolder(DataLayout layout, int id, MeshSettings settings)
	{
		if (!settings.Share || ReadSettings(layout, id) is not JsonObject plugin)
		{
			return null;
		}
		string? stored = Text(plugin["MeshFolder"]);
		if (!string.IsNullOrWhiteSpace(stored) && !(OfTheLauncher.IsMatch(stored) && !Directory.Exists(stored)))
		{
			return null;
		}
		return SetFolder(layout, id, plugin, settings.MainXivDir) is string folder ? $"Meshes of MappingTheRealm shared in '{folder}'." : null;
	}

	/// <summary>
	/// Gives a character its share of the processors, or the normal speed back. A speed chosen by the player is kept.
	/// </summary>
	/// <returns>What was changed, or null.</returns>
	public static string? LimitBuild(DataLayout layout, int id, MeshSettings settings)
	{
		Memory memory = Memory.Read(layout);
		if (ReadSettings(layout, id) is null)
		{
			// The number of a deleted character can be given again.
			memory.Forget(id);
			return null;
		}
		BuildSpeed speed = BuildSpeed.Read(layout.CharacterXivDir(id));
		bool mine = speed.IsMine(memory, id);
		if (!mine && speed.Exists && memory.Tasks.TryGetValue(id, out int written) && written != ChosenByPlayer)
		{
			// Otherwise a later choice equal to the old share would be taken for it.
			memory.Tasks[id] = ChosenByPlayer;
			memory.Write();
		}

		if (!settings.Share || settings.Games <= 1)
		{
			if (!mine)
			{
				return null;
			}
			memory.Tasks.Remove(id);
			speed.Write(Balanced, 0, memory);
			return "Build speed of MappingTheRealm set back to normal.";
		}

		// Another value than the one written here, even the normal one, is a choice of the player.
		if (!mine && !(speed.IsNormal && (!speed.Exists || !memory.Tasks.ContainsKey(id))))
		{
			return null;
		}
		int tasks = TasksFor(settings.Games, settings.Processors);
		if (mine && memory.Tasks[id] == tasks)
		{
			return null;
		}
		memory.Tasks[id] = tasks;
		speed.Write(Custom, tasks, memory);
		return $"Build tasks of MappingTheRealm: {tasks}, for {settings.Games} games.";
	}

	/// <summary>
	/// Tells what <see cref="Reset"/> would change. Writes nothing.
	/// </summary>
	public static MeshReset Preview(DataLayout layout, int id, string mainXivDir)
	{
		try
		{
			if (ReadSettings(layout, id) is not JsonObject plugin)
			{
				return new MeshReset(MeshState.NeverOpened, false, false);
			}
			Memory memory = Memory.Read(layout);
			BuildSpeed speed = BuildSpeed.Read(layout.CharacterXivDir(id));
			string? folder = SharedFolder(layout, mainXivDir, memory.MainProfile);
			return new MeshReset(MeshState.Ready,
				folder != null && !IsFolder(Text(plugin["MeshFolder"]), folder),
				!speed.IsMine(memory, id) && (!speed.IsNormal || (speed.Exists && memory.Tasks.ContainsKey(id))));
		}
		catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
		{
			return new MeshReset(MeshState.Unreadable, false, false);
		}
	}

	/// <summary>
	/// Gives a character the common folder and the normal speed, whatever the player chose. The next launch shares the
	/// processors again. Only while its game is closed: MappingTheRealm may write its settings back.
	/// </summary>
	/// <exception cref="IOException">The settings cannot be read, or are not there yet.</exception>
	public static void Reset(DataLayout layout, int id, string mainXivDir)
	{
		MeshReset change = Preview(layout, id, mainXivDir);
		if (change.State != MeshState.Ready)
		{
			throw new IOException($"The settings of MappingTheRealm are not ready ({change.State}).");
		}
		if (change.Folder)
		{
			SetFolder(layout, id, ReadSettings(layout, id)!, mainXivDir);
		}
		if (change.Speed)
		{
			Memory memory = Memory.Read(layout);
			memory.Tasks.Remove(id);
			BuildSpeed.Read(layout.CharacterXivDir(id)).Write(Balanced, 0, memory);
		}
	}

	/// <summary>
	/// Removes from the copy of a character what this launcher wrote: the one who receives it would keep the share of this
	/// character for ever, as a choice of the player, and the folder holds the name of a Windows account.
	/// </summary>
	/// <param name="xivDir">The copy.</param>
	/// <param name="id">The character it was made from.</param>
	internal static void CleanCopy(DataLayout layout, int id, string xivDir)
	{
		try
		{
			string file = Path.Combine(xivDir, "pluginConfigs", "MappingTheRealm.json");
			if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject plugin
				&& Text(plugin["MeshFolder"]) is string folder && OfTheLauncher.IsMatch(folder))
			{
				plugin["MeshFolder"] = "";
				WriteJson(file, plugin);
			}
			BuildSpeed speed = BuildSpeed.Read(xivDir);
			if (speed.IsMine(Memory.Read(layout), id))
			{
				speed.Write(Balanced, 0);
			}
		}
		catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
		{
			// Damaged before the copy: MappingTheRealm deals with it.
		}
	}

	/// <summary>
	/// Forgets what was written for a character whose build speed comes from somewhere else.
	/// </summary>
	internal static void Forget(DataLayout layout, int id) => Memory.Read(layout).Forget(id);

	internal static bool HoldsBuildSpeed(string xivDir) => File.Exists(BuildSpeed.PathIn(xivDir));

	/// <summary>
	/// The common folder: the one of the main profile when it holds meshes, otherwise one next to the shared plugins.
	/// </summary>
	/// <param name="mainProfile">The choice made before, or null.</param>
	/// <returns>Null when MappingTheRealm would refuse the folder, because it is on the network.</returns>
	public static string? SharedFolder(DataLayout layout, string mainXivDir, bool? mainProfile)
	{
		string main = Path.Combine(mainXivDir, MeshesInProfile);
		if (mainProfile != false && !IsOnNetwork(main) && Directory.Exists(main)
			&& (mainProfile == true || Directory.EnumerateFiles(main, "*.ground").Any()))
		{
			return main;
		}
		string shared = Path.Combine(layout.Root, "Shared", "MappingTheRealm", "meshcache");
		return IsOnNetwork(shared) ? null : shared;
	}

	private static string? SetFolder(DataLayout layout, int id, JsonObject plugin, string mainXivDir)
	{
		Memory memory = Memory.Read(layout);
		string? folder = SharedFolder(layout, mainXivDir, memory.MainProfile);
		if (folder == null || IsFolder(Text(plugin["MeshFolder"]), folder))
		{
			return null;
		}
		plugin["MeshFolder"] = folder;
		WriteJson(SettingsPath(layout, id), plugin);

		bool main = FsUtil.SamePath(folder, Path.Combine(mainXivDir, MeshesInProfile));
		if (memory.MainProfile != main)
		{
			memory.MainProfile = main;
			memory.Write();
		}
		return folder;
	}

	/// <returns>Null until MappingTheRealm made its settings: it starts from nothing again when it does not find its own.</returns>
	private static JsonObject? ReadSettings(DataLayout layout, int id)
	{
		string file = SettingsPath(layout, id);
		return File.Exists(file)
			&& JsonNode.Parse(File.ReadAllText(file)) is JsonObject settings
			&& settings["SetupPending"]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False
				? settings : null;
	}

	private static string SettingsPath(DataLayout layout, int id)
	{
		return Path.Combine(layout.CharacterXivDir(id), "pluginConfigs", "MappingTheRealm.json");
	}

	private static bool IsOnNetwork(string path) => path.StartsWith(@"\\", StringComparison.Ordinal);

	private static bool IsFolder(string? stored, string folder)
	{
		return !string.IsNullOrWhiteSpace(stored) && FsUtil.SamePath(stored, folder);
	}

	private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

	private static int? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue(out int number) ? number : null;

	private static void WriteJson(string file, JsonObject content)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		string temp = file + ".mxl.tmp";
		FsUtil.Retry(() =>
		{
			File.WriteAllText(temp, content.ToJsonString(PluginStore.JsonOut));
			File.Move(temp, file, overwrite: true);
			return true;
		});
	}

	/// <summary>
	/// The build speed in the settings of a character.
	/// </summary>
	private sealed class BuildSpeed
	{
		private readonly string _file;

		private readonly string? _before;

		private readonly JsonObject _content;

		private readonly JsonObject _payload;

		private readonly int? _speed;

		private readonly int? _tasks;

		public bool Exists { get; }

		/// <summary>MappingTheRealm does not look at the number of tasks at this speed.</summary>
		public bool IsNormal => _speed == Balanced || (_speed is null && _tasks is null or 0);

		private BuildSpeed(string file, string? text)
		{
			_file = file;
			_before = text;
			JsonObject? content = text == null ? null : JsonNode.Parse(text) as JsonObject;
			Exists = content?["Payload"] is JsonObject;
			_content = content ?? new JsonObject { ["Version"] = 1 };
			if (_content["Payload"] is not JsonObject payload)
			{
				_content["Payload"] = payload = new JsonObject();
			}
			_payload = payload;
			_speed = Number(payload["BuildSpeed"]);
			_tasks = Number(payload["GroundBuildThreads"]);
		}

		public static string PathIn(string xivDir) => Path.Combine(xivDir, "pluginConfigs", "MappingTheRealm", "Navigation", "config.json");

		public static BuildSpeed Read(string xivDir)
		{
			string file = PathIn(xivDir);
			return new BuildSpeed(file, File.Exists(file) ? File.ReadAllText(file) : null);
		}

		public bool IsMine(Memory memory, int id)
		{
			return _speed == Custom && memory.Tasks.TryGetValue(id, out int tasks) && tasks != ChosenByPlayer && _tasks == tasks;
		}

		public void Write(int speed, int tasks)
		{
			_payload["BuildSpeed"] = speed;
			_payload["GroundBuildThreads"] = tasks;
			WriteJson(_file, _content);
		}

		/// <summary>
		/// Writes the speed and the memory, or neither: a speed that is not remembered would count as a choice of the player.
		/// </summary>
		public void Write(int speed, int tasks, Memory memory)
		{
			Write(speed, tasks);
			try
			{
				memory.Write();
			}
			catch
			{
				if (_before == null)
				{
					File.Delete(_file);
				}
				else
				{
					File.WriteAllText(_file, _before);
				}
				throw;
			}
		}
	}

	/// <summary>
	/// What this launcher wrote, to tell it from the choices of the player. A damaged file counts as none.
	/// </summary>
	private sealed class Memory
	{
		private readonly string _file;

		public bool? MainProfile { get; set; }

		/// <summary>Build tasks given to each character.</summary>
		public SortedDictionary<int, int> Tasks { get; } = new();

		private Memory(string file)
		{
			_file = file;
		}

		public static Memory Read(DataLayout layout)
		{
			Memory memory = new(Path.Combine(layout.Root, "Shared", "MappingTheRealm.json"));
			JsonObject? content = null;
			try
			{
				content = File.Exists(memory._file) ? JsonNode.Parse(File.ReadAllText(memory._file)) as JsonObject : null;
			}
			catch (JsonException)
			{
			}
			if (content?["MainProfile"] is JsonValue main && main.TryGetValue(out bool mainProfile))
			{
				memory.MainProfile = mainProfile;
			}
			if (content?["Tasks"] is JsonObject tasks)
			{
				foreach ((string key, JsonNode? value) in tasks)
				{
					if (int.TryParse(key, out int id) && Number(value) is int count)
					{
						memory.Tasks[id] = count;
					}
				}
			}
			return memory;
		}

		public void Forget(int id)
		{
			if (Tasks.Remove(id))
			{
				Write();
			}
		}

		public void Write()
		{
			JsonObject tasks = new();
			foreach ((int id, int count) in Tasks)
			{
				tasks[id.ToString()] = count;
			}
			JsonObject content = new();
			if (MainProfile is bool main)
			{
				content["MainProfile"] = main;
			}
			content["Tasks"] = tasks;
			WriteJson(_file, content);
		}
	}
}
