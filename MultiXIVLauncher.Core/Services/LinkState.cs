namespace MultiXIVLauncher.Core.Services;

public enum LinkState
{
	Linked,
	AlreadyLinked,
	NeedsMigration,
	/// <summary>The link led elsewhere (launcher folder renamed or copied) and was made again.</summary>
	Repaired
}
