using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

public enum GameOwnership
{
	/// <summary>No Dalamud in this game, or not yet, or Windows does not let us look into it.</summary>
	Unknown,
	Mine,
	Other
}

/// <summary>
/// Tells which character a game was started for. Dalamud is loaded from the folder of the character.
/// </summary>
public static class GameOwner
{
	/// <summary>Dalamud is loaded when the game starts. After this time, a game without it is taken as it is.</summary>
	private static readonly TimeSpan TimeToLoad = TimeSpan.FromSeconds(5);

	/// <param name="modules">Full paths of the libraries loaded by the game, or null when they cannot be read.</param>
	public static GameOwnership Of(DataLayout layout, int characterId, IEnumerable<string>? modules)
	{
		string? dalamud = modules?.FirstOrDefault(m => Path.GetFileName(m).Equals("Dalamud.Boot.dll", StringComparison.OrdinalIgnoreCase));
		if (dalamud == null || IsInside(dalamud, layout.SharedXivDir))
		{
			return GameOwnership.Unknown;
		}
		return IsInside(dalamud, layout.CharacterRoot(characterId)) ? GameOwnership.Mine : GameOwnership.Other;
	}

	/// <summary>
	/// True when a new game can be taken for the one being launched.
	/// </summary>
	/// <param name="seenFor">Time since this game was first seen.</param>
	public static bool CanTake(GameOwnership owner, TimeSpan seenFor)
	{
		return owner == GameOwnership.Mine || (owner == GameOwnership.Unknown && seenFor >= TimeToLoad);
	}

	private static bool IsInside(string file, string dir)
	{
		return file.StartsWith(Path.TrimEndingDirectorySeparator(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
	}
}
