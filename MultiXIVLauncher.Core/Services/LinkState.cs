namespace MultiXIVLauncher.Core.Services;

public enum LinkState
{
	Linked,
	AlreadyLinked,
	NeedsMigration,
	/// <summary>The link led elsewhere (launcher folder renamed or copied) and was made again.</summary>
	Repaired,
	/// <summary>No link could be made: the character uses files of its own.</summary>
	Failed,
	/// <summary>The link leads to another installation and could not be changed.</summary>
	LeadsElsewhere
}
