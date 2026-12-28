namespace MultiXIVLauncher.Core.Plugins;

public sealed record RemotePlugin(string InternalName, string Name, string Version, string? Author, string? Punchline, int DalamudApiLevel, string DownloadUrl, string? Dip17Channel, string RepoUrl);
