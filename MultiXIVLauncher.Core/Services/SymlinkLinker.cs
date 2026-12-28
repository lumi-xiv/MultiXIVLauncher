using System.IO;

namespace MultiXIVLauncher.Core.Services;

public sealed class SymlinkLinker : IDirectoryLinker
{
	public void Create(string linkPath, string targetPath)
	{
		Directory.CreateSymbolicLink(linkPath, targetPath);
	}
}
