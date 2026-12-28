using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MultiXIVLauncher.Core.Update;

/// <summary>
/// A published version of the launcher, as GitHub describes it.
/// </summary>
/// <param name="Page">Its page, which says what is new.</param>
public sealed record LauncherRelease(Version Version, Uri Zip, string Sha256, Uri Page)
{
	/// <summary>
	/// Describes the latest version, without drafts and pre-releases.
	/// </summary>
	public const string LatestUrl = "https://api.github.com/repos/lumi-xiv/MultiXIVLauncher/releases/latest";

	private const string Releases = "https://github.com/lumi-xiv/MultiXIVLauncher/releases/";

	private const string ZipName = "MultiXIVLauncher.zip";

	private const string HashPrefix = "sha256:";

	/// <summary>
	/// Reads the answer of GitHub. Only our own zip is accepted, and only when its content can be checked.
	/// </summary>
	/// <param name="problem">What is wrong, for the log. Null when a release is returned.</param>
	public static LauncherRelease? Parse(string json, out string? problem)
	{
		problem = null;
		try
		{
			using JsonDocument document = JsonDocument.Parse(json);
			string? tag = Text(document.RootElement, "tag_name");
			if (tag == null || !Regex.IsMatch(tag, @"\Av[0-9]{1,9}\.[0-9]{1,9}\.[0-9]{1,9}\z"))
			{
				problem = "the tag is not a version";
				return null;
			}
			JsonElement zip = document.RootElement.GetProperty("assets").EnumerateArray().FirstOrDefault((JsonElement a) => Text(a, "name") == ZipName);
			if (zip.ValueKind != JsonValueKind.Object)
			{
				problem = tag + " has no " + ZipName;
				return null;
			}
			string address = Releases + "download/" + tag + "/" + ZipName;
			if (Text(zip, "browser_download_url") != address)
			{
				problem = "unexpected address for the zip of " + tag;
				return null;
			}
			string digest = Text(zip, "digest") ?? "";
			if (!digest.StartsWith(HashPrefix, StringComparison.Ordinal) || !IsSha256(digest[HashPrefix.Length..]))
			{
				problem = "no SHA-256 for the zip of " + tag;
				return null;
			}
			return new LauncherRelease(Version.Parse(tag[1..]), new Uri(address), digest[HashPrefix.Length..], new Uri(Releases + "tag/" + tag));
		}
		catch (Exception ex) when (ex is JsonException or InvalidOperationException or System.Collections.Generic.KeyNotFoundException)
		{
			problem = "unexpected answer: " + ex.Message;
			return null;
		}
	}

	public bool IsNewerThan(Version installed)
	{
		return ThreeParts(Version) > ThreeParts(installed);
	}

	internal static Version ThreeParts(Version v)
	{
		return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
	}

	internal static bool IsSha256(string text)
	{
		return text.Length == 64 && text.All(char.IsAsciiHexDigit);
	}

	private static string? Text(JsonElement element, string name)
	{
		return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}
}
