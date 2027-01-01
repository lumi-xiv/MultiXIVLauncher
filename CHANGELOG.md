# Changelog

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

For the versions up to 3.0.2, see the [releases of the original project](https://github.com/TheNickoos/MultiXIVLauncher/releases).

## [4.3.0] - Unreleased

### Added

- The characters share the meshes of MappingTheRealm. Each game used to build the same zones on its own, with half of the processors. Now a zone built by one character is used by all, and games open together share a quarter of the processors. This applies to existing characters at their next launch, and to a new one from its second launch. A box in the settings turns this off: the speed is normal again at the next launch of each character, and the common folder stays.
- A folder or a speed you chose in MappingTheRealm is kept. To replace it for everyone, use **Apply to all characters…** in the settings, with every game closed.

## [4.2.0] - 2026-12-29

### Added

- Themes: six come with the launcher, and you can make your own from six colors. Open **Settings**, then **Customize…**. The launcher shows each change at once, and nothing is kept before you save.
- A theme can be shared as a code to paste in a chat. The codes of Dalamud styles can be pasted too.
- Names of the two jobs of Evercold, Bastion and Zephyr

### Changed

- Scroll bars, tick boxes, lists and progress bars have the colors of the launcher, instead of the light ones of Windows

### Fixed

- The text of a button was hard to read while the mouse was over it

## [4.1.0] - 2026-12-29

Versions 4.0.0 and 4.0.1 do not look for updates: extract this one over them, one last time.

### Added

- New versions of the launcher are offered on the main page, and installed in one click. The launcher asks GitHub each time it opens; a box in the settings turns this off.
- The previous version is put back when an update fails or is interrupted. If the launcher no longer opens, start `MultiXIVUpdater.exe`, next to it.

## [4.0.1] - 2026-12-28

### Changed

- The launcher updates the plugins before the first game starts, each from its own repository. It never does while a game that may use them is open, and a repository that does not answer never stops a launch. A box in the settings turns this off.
- With this box ticked, Dalamud is set to only tell about plugin updates, for each character at its next launch. After clearing the box, turn automatic updates on again in game if you want them.

### Fixed

- **A game crashing while a group starts**, when another one had just updated the plugins they share
- XIVLauncher started all the same when the launch was cancelled just before

## [4.0.0] - 2026-12-28

First version after 3.0.2, by a new maintainer. The source of the 3.x versions was never published, so it was rebuilt from the released program. Your `config.json`, characters, groups and presets are kept.

### Added

- "Apply preset" button on the page of a character
- Choice of the Dalamud version, for all characters: stable, beta or a preview of the next one
- Choice of the testing version of a plugin, which in-game updates follow too
- Choice of how long to wait for the game, up to 10 minutes; it was always 90 seconds
- One-time codes: while XIVLauncher waits for a code, the launch window says so and the time limit is paused
- Old versions of Dalamud and its assets are removed when the launcher starts, unless a game it launched is open
- The Plugins page also knows the repositories of the plugins already installed, and searches all repositories at once. An installed plugin then stays with its own.
- After downloading a preset, list of the plugins it needs and that are not installed
- German names of the jobs, and nine jobs that had no name at all

### Changed

- **The .NET Desktop Runtime 10 is now required**, instead of 8
- Saving the Characters page no longer copies presets over the settings of your characters. Use "Apply preset".
- Plugins made for another version of Dalamud can no longer be installed, and are marked when they already are
- "Copy from a character" takes only the settings of the game, Dalamud and the plugins, and "Apply preset" gives nothing else. XIVLauncher settings and logs are no longer copied.
- Launching a group skips the characters already in game, and stops when you cancel. When one fails, you choose whether to go on.
- `-quit` leaves the launcher open when a game did not start
- A new language is applied at once, without a restart
- All texts now follow the chosen language; many were always in French or always in English

### Fixed

- **All characters, groups and presets lost** when `config.json` was damaged, by a power cut for example. The backup is now used, and the damaged file is kept.
- A configuration that could not be saved without any message
- Two presets using the same folder, such as "My Bards" and "My_Bards": deleting or renaming one changed the other
- Clicks going through the "please wait" screen, and characters saved only after the Lodestone had answered
- The game of another launcher, opened during a launch, taken for the one of the character
- Dalamud updating another installation when a link to the shared folders could not be repaired; the launch is now refused
- Game updates downloaded to another installation, after the launcher folder was copied
- A read-only `FFXIV.cfg` stopping the settings and plugins of a group from being applied
- No backup of the Dalamud settings of a character before those of its group replaced them
- The time limit paused for ever when another program used the port of the one-time codes
- The first of two characters or groups with the same name always chosen
- Dalamud failing to download its files after the launcher folder was renamed, moved or copied
- Plugins lost when duplicated folders were merged, or when a preset was renamed
- Presets of another copy of the launcher changed by mistake
- "Done" shown after an incomplete merge of the shared folders; what is left is now listed
- New characters and groups starting with the files of a deleted one
- Shared folders when the path of the launcher contains `&` or `%`
- Preset downloads that could not be tried again after a failure
- Changes made after saving that were applied without saving them
- Lodestone updates stuck until a restart after a slow connection, and new Lodestone IDs ignored for 15 minutes
- Wrong or missing job names and icons, "White Mahe" among them
- Dropdown lists written in white on white
- Text of the "Remove" button cut off in the list of members of a group

### Removed

- The two Dalamud beta fields of the settings, which had no effect
- Automatic updates, for now: they would have installed the original 3.0.2 over this version

### Security

- A plugin repository can no longer make the launcher write or delete files outside the plugins folder
- The XIVLauncher account of a character is no longer copied to presets, nor given to other characters by them
- Plugin repositories, plugin downloads and preset downloads must use `https://`
