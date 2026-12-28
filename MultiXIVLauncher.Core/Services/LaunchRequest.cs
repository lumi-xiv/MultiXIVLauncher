using System.Runtime.CompilerServices;

namespace MultiXIVLauncher.Core.Services;

public sealed record LaunchRequest(LaunchKind Kind, string Value, bool QuitAfterLaunch, string? Error)
{
	public static readonly LaunchRequest Empty = new LaunchRequest(LaunchKind.None, "", QuitAfterLaunch: false, null);

	[CompilerGenerated]
	private LaunchRequest(LaunchRequest original)
	{
		Kind = original.Kind;
		Value = original.Value;
		QuitAfterLaunch = original.QuitAfterLaunch;
		Error = original.Error;
	}
}
