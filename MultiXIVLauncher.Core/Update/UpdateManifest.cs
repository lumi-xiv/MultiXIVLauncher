using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiXIVLauncher.Core.Update;

public sealed class UpdateManifest
{
	[JsonPropertyName("version")]
	public string Version { get; set; } = "";

	[JsonPropertyName("url")]
	public string Url { get; set; } = "";

	[JsonPropertyName("sha256")]
	public string Sha256 { get; set; } = "";

	[JsonPropertyName("releaseNotes")]
	public string ReleaseNotes { get; set; } = "";

	public static UpdateManifest? Parse(string json)
	{
		try
		{
			return JsonSerializer.Deserialize<UpdateManifest>(json);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static bool IsNewer(Version local, string remoteText)
	{
		if (!System.Version.TryParse(remoteText, out Version result))
		{
			return false;
		}
		return Normalize(result) > Normalize(local);
	}

	private static Version Normalize(Version v)
	{
		return new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
	}
}
