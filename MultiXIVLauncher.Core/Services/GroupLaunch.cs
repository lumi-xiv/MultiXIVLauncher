using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Core.Services;

public enum LaunchOutcome
{
	Started,
	/// <summary>The game did not start; the next ones can still be launched.</summary>
	Failed,
	/// <summary>The user does not want the next ones either.</summary>
	Stopped
}

/// <summary>
/// Launches several characters, one after the other.
/// </summary>
public static class GroupLaunch
{
	/// <param name="launch">Launches one member. Also receives how many come after it.</param>
	/// <returns>True when every game has started.</returns>
	public static async Task<bool> RunAsync<T>(IReadOnlyList<T> members, Func<T, int, Task<LaunchOutcome>> launch)
	{
		bool all = true;
		for (int i = 0; i < members.Count; i++)
		{
			LaunchOutcome outcome = await launch(members[i], members.Count - i - 1);
			if (outcome == LaunchOutcome.Stopped)
			{
				return false;
			}
			all &= outcome == LaunchOutcome.Started;
		}
		return all;
	}
}
