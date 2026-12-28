using System.Linq;
using System.Net.NetworkInformation;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// The one-time code XIVLauncher can receive from a phone app. It opens a port only while it asks for the code.
/// </summary>
public static class OneTimeCode
{
	public const int Port = 4646;

	/// <summary>
	/// Only looks at the open ports: nothing is sent to XIVLauncher. False when they cannot be read.
	/// </summary>
	public static bool IsAwaited(int port = Port)
	{
		try
		{
			return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port);
		}
		catch (NetworkInformationException)
		{
			return false;
		}
	}
}

/// <summary>
/// Follows the port during a launch. A port that was open before XIVLauncher started belongs to another program,
/// until it is closed.
/// </summary>
public sealed class CodeWatch
{
	private bool _notOurs;

	public CodeWatch(bool openBeforeLaunch)
	{
		_notOurs = openBeforeLaunch;
	}

	public bool IsAwaited(bool open)
	{
		_notOurs &= open;
		return open && !_notOurs;
	}
}
