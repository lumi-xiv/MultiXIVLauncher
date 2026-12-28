using System;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// Time left for the game to start. The time spent waiting for a one-time code does not count.
/// </summary>
public sealed class LaunchClock
{
	private readonly TimeSpan _timeout;
	private TimeSpan _counted;

	public LaunchClock(TimeSpan timeout)
	{
		_timeout = timeout;
	}

	public bool Expired => _counted > _timeout;

	public void Add(TimeSpan elapsed, bool codeAwaited)
	{
		if (!codeAwaited)
		{
			_counted += elapsed;
		}
	}
}
