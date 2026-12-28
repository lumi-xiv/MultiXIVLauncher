using System;
using System.IO;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// Portraits kept on disk, with the Lodestone ID they were downloaded for.
/// </summary>
public sealed class LodestoneCache
{
	/// <summary>
	/// A character updated more recently than this is not downloaded again.
	/// </summary>
	public static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(15);

	private readonly string _dir;

	public LodestoneCache(string dir)
	{
		_dir = dir;
	}

	public string PortraitPath(int characterId)
	{
		return Path.Combine(_dir, characterId.ToString(), "portrait.jpg");
	}

	private string IdPath(int characterId)
	{
		return Path.Combine(_dir, characterId.ToString(), "lodestone-id.txt");
	}

	/// <summary>
	/// True when the portrait was downloaded in the last minutes, for this same Lodestone ID.
	/// </summary>
	public bool IsFresh(int characterId, int lodestoneId)
	{
		string portrait = PortraitPath(characterId);
		string idFile = IdPath(characterId);
		return File.Exists(portrait)
			&& DateTime.UtcNow - File.GetLastWriteTimeUtc(portrait) < FreshFor
			&& File.Exists(idFile)
			&& File.ReadAllText(idFile) == lodestoneId.ToString();
	}

	/// <summary>
	/// Records the Lodestone ID of the portrait just written.
	/// </summary>
	public void MarkUpdated(int characterId, int lodestoneId)
	{
		string idFile = IdPath(characterId);
		Directory.CreateDirectory(Path.GetDirectoryName(idFile)!);
		File.WriteAllText(idFile, lodestoneId.ToString());
	}
}
