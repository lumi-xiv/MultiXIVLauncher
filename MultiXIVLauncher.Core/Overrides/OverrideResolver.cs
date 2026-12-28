using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiXIVLauncher.Core.Overrides;

public static class OverrideResolver
{
	public static ISet<string>? ResolvePlugins(CharacterSettings c)
	{
		if (c.Plugins != null)
		{
			return new HashSet<string>(c.Plugins, StringComparer.Ordinal);
		}
		List<GroupSettings> list = c.Groups.Where((GroupSettings g) => g.Plugins != null).ToList();
		if (list.Count == 0)
		{
			return null;
		}
		return new HashSet<string>(list.SelectMany((GroupSettings g) => g.Plugins), StringComparer.Ordinal);
	}

	public static GroupSettings? GameConfigSource(CharacterSettings c)
	{
		if (!c.OwnGameConfig)
		{
			return c.Groups.FirstOrDefault((GroupSettings g) => g.UseGameConfig);
		}
		return null;
	}

	public static GroupSettings? DalamudConfigSource(CharacterSettings c)
	{
		if (!c.OwnDalamudConfig)
		{
			return c.Groups.FirstOrDefault((GroupSettings g) => g.UseDalamudConfig);
		}
		return null;
	}
}
