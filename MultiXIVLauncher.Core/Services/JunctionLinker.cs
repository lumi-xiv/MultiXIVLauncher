using System.Diagnostics;
using System.IO;

namespace MultiXIVLauncher.Core.Services;

public sealed class JunctionLinker : IDirectoryLinker
{
	public void Create(string linkPath, string targetPath)
	{
		// The paths go through variables: written in the command, a "&" or a "%" would be read by cmd.
		ProcessStartInfo startInfo = new ProcessStartInfo("cmd.exe")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			Arguments = "/d /v:off /c mklink /J \"%MXL_LINK%\" \"%MXL_TARGET%\""
		};
		startInfo.Environment["MXL_LINK"] = linkPath;
		startInfo.Environment["MXL_TARGET"] = targetPath;
		using Process process = Process.Start(startInfo) ?? throw new IOException("cmd.exe could not be started");
		string text = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
		process.WaitForExit();
		if (process.ExitCode != 0)
		{
			throw new IOException("mklink /J failed for '" + linkPath + "': " + text.Trim());
		}
	}
}
