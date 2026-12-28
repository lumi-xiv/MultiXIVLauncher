using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Core.Plugins;

public sealed class PluginCatalog
{
	public const string OfficialRepoUrl = "https://kamori.goats.dev/Plugin/PluginMaster";

	private readonly HttpClient _http;

	public PluginCatalog(HttpClient? http = null)
	{
		_http = http ?? new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(60.0)
		};
		if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
		{
			_http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MultiXIVLauncher", "3.0"));
		}
	}

	public async Task<IReadOnlyList<RemotePlugin>> FetchAsync(string repoUrl, CancellationToken ct = default(CancellationToken))
	{
		RequireSecureUrl(repoUrl);
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, repoUrl);
		req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
		using HttpResponseMessage resp = await _http.SendAsync(req, ct);
		resp.EnsureSuccessStatusCode();
		return Parse(await resp.Content.ReadAsStringAsync(ct), repoUrl);
	}

	public static IReadOnlyList<RemotePlugin> Parse(string json, string repoUrl)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		List<RemotePlugin> list = new List<RemotePlugin>();
		foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
		{
			try
			{
				string text = Str(item, "InternalName");
				string text2 = Str(item, "AssemblyVersion");
				string text3 = Str(item, "DownloadLinkInstall");
				if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(text2) && !string.IsNullOrEmpty(text3))
				{
					list.Add(new RemotePlugin(text, Str(item, "Name") ?? text, text2, Str(item, "Author"), Str(item, "Punchline"), Int(item, "DalamudApiLevel"), text3, Str(item, "_Dip17Channel"), repoUrl)
					{
						MinimumDalamudVersion = Version.TryParse(Str(item, "MinimumDalamudVersion"), out Version? minimum) ? minimum : null,
						TestingVersion = Str(item, "TestingAssemblyVersion"),
						TestingApiLevel = Int(item, "TestingDalamudApiLevel") is int level and > 0 ? level : null,
						TestingDownloadUrl = Str(item, "DownloadLinkTesting"),
						IsTestingExclusive = item.TryGetProperty("IsTestingExclusive", out JsonElement exclusive) && exclusive.ValueKind == JsonValueKind.True
					});
				}
			}
			catch (Exception ex) when (((ex is InvalidOperationException || ex is FormatException) ? 1 : 0) != 0)
			{
			}
		}
		return list.OrderBy<RemotePlugin, string>((RemotePlugin p) => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
	}

	public async Task<MemoryStream> DownloadAsync(RemotePlugin plugin, CancellationToken ct = default(CancellationToken))
	{
		RequireSecureUrl(plugin.DownloadUrl);
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, plugin.DownloadUrl);
		req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/zip"));
		using HttpResponseMessage resp = await _http.SendAsync(req, ct);
		resp.EnsureSuccessStatusCode();
		MemoryStream ms = new MemoryStream();
		await resp.Content.CopyToAsync(ms, ct);
		ms.Position = 0L;
		return ms;
	}

	/// <summary>
	/// Repositories to choose from: the official one, those the player added, then those the installed plugins come from.
	/// </summary>
	public static IReadOnlyList<string> Repositories(IEnumerable<string> added, IEnumerable<InstalledPlugin> installed)
	{
		// "OFFICIAL" in the manifest of an official plugin is not an address either.
		IEnumerable<string> known = installed.Select(p => p.Repository).OfType<string>().Where(IsSecureUrl);
		return new[] { OfficialRepoUrl }.Concat(added).Concat(known).Distinct(StringComparer.Ordinal).ToList();
	}

	/// <summary>
	/// True for an https address. Plugins run inside the game: over plain http, anyone on the network could replace them.
	/// </summary>
	public static bool IsSecureUrl(string? url)
	{
		return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps;
	}

	private static void RequireSecureUrl(string url)
	{
		if (!IsSecureUrl(url))
		{
			throw new IOException("Refused, the address is not https: " + url);
		}
	}

	private static int Int(JsonElement e, string name)
	{
		if (!e.TryGetProperty(name, out var value))
		{
			return 0;
		}
		switch (value.ValueKind)
		{
		case JsonValueKind.Number:
		{
			if (value.TryGetInt32(out var value2))
			{
				return value2;
			}
			break;
		}
		case JsonValueKind.String:
		{
			if (int.TryParse(value.GetString(), out var result))
			{
				return result;
			}
			break;
		}
		}
		return 0;
	}

	private static string? Str(JsonElement e, string name)
	{
		if (!e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return null;
		}
		return value.GetString();
	}
}
