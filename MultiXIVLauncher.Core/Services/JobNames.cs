using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// Recognizes the job of a character in config.json. It is now stored as a key ("WhiteMage"), but versions up to
/// 3.0.2 stored the name shown on screen, in the language of that moment.
/// </summary>
public static class JobNames
{
	/// <summary>
	/// Names of older versions that were corrected since.
	/// </summary>
	private static readonly Dictionary<string, string> CorrectedNames = new(StringComparer.OrdinalIgnoreCase)
	{
		["White Mahe"] = "WhiteMage",
		["Erudit"] = "Scholar",
	};

	/// <summary>
	/// Returns the key of a stored job, or null when it is not known.
	/// </summary>
	/// <param name="stored">Text read from the configuration.</param>
	/// <param name="keys">Every known job key.</param>
	/// <param name="namesOf">Names of a job in all languages.</param>
	public static string? FindKey(string? stored, IReadOnlyCollection<string> keys, Func<string, IEnumerable<string>> namesOf)
	{
		if (string.IsNullOrWhiteSpace(stored))
			return null;

		string job = stored.Trim();

		// A job without a name was stored as "[Job_Monk]".
		if (job.StartsWith("[Job_", StringComparison.Ordinal) && job.EndsWith(']'))
			job = job["[Job_".Length..^1];
		else if (CorrectedNames.TryGetValue(job, out string? corrected))
			job = corrected;

		// The keys first: a key always wins over a name that looks like it.
		return keys.FirstOrDefault(key => key.Equals(job, StringComparison.OrdinalIgnoreCase))
			?? keys.FirstOrDefault(key => namesOf(key).Contains(job, StringComparer.OrdinalIgnoreCase));
	}
}
