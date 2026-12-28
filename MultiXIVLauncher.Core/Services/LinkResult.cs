namespace MultiXIVLauncher.Core.Services;

public sealed record LinkResult(string Folder, LinkState State, string? Error = null);
