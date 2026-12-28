using System.Diagnostics;
using System.IO;

namespace MultiXIVLauncher.Core.Services;

public sealed class JunctionLinker : IDirectoryLinker
{
	public void Create(string linkPath, string targetPath)
	{
		using Process process = Process.Start(new ProcessStartInfo("cmd.exe")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			ArgumentList = { "/c", "mklink", "/J", linkPath, targetPath }
		}) ?? throw new IOException("cmd.exe could not be started");
		string text = process.StandardError.ReadToEnd() + process.StandardOutput.ReadToEnd();
		process.WaitForExit();
		if (process.ExitCode != 0)
		{
			throw new IOException("mklink /J failed for '" + linkPath + "': " + text.Trim());
		}
	}
}
