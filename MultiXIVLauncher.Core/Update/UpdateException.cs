using System;

namespace MultiXIVLauncher.Core.Update;

public enum UpdateProblem
{
	/// <summary>The package is damaged, or is not the expected version. Nothing was changed.</summary>
	BadPackage,

	/// <summary>A program uses a file of the launcher. Nothing was changed.</summary>
	FileInUse,

	/// <summary>Another failure before the first file was replaced. Nothing was changed.</summary>
	NotInstalled,

	/// <summary>A file could not be replaced. The previous version is back.</summary>
	RolledBack,

	/// <summary>The previous version could not be put back completely. Its files are kept.</summary>
	RestoreFailed
}

/// <param name="file">The file in use, or the folder of the files that could not be put back.</param>
public sealed class UpdateException(UpdateProblem problem, string message, string? file = null, Exception? cause = null) : Exception(message, cause)
{
	public UpdateProblem Problem { get; } = problem;

	public string? File { get; } = file;
}
