# MultiXIVLauncher

A Windows launcher that starts several Final Fantasy XIV clients on one computer, each with its own XIVLauncher account, game settings and Dalamud plugins. It is made for people who play several characters at once, such as bards who perform as a band.

![The main window: four characters with a Launch button each, and a list to launch a whole group](docs/images/main.png)

> [!WARNING]
> Square Enix forbids third-party tools, XIVLauncher and Dalamud plugins included. Using them can get your accounts suspended or banned. Use this launcher at your own risk.

## What it does

- Launches one character, or a whole group, one client after the other
- Keeps everything separate for each character: login, game settings, window position, plugin settings
- Stores the large files (Dalamud, its runtime and the plugins) only once for all characters
- Installs, updates and removes plugins without starting the game
- Gives a group of characters the same plugins and the same settings
- Shares the zone meshes of MappingTheRealm, so that a zone built by one character is ready for all
- Takes the colors you choose, and lets you share them
- Speaks English, French and German

### Groups

![The page of the group "Bards", with the list of the plugins enabled for its members](docs/images/group.png)

A group can have its own plugin list, game settings and Dalamud settings. They replace those of its members **at every launch**. A character can keep its own instead.

### Plugins

![The Plugins page: installed plugins on the left, plugins to install on the right](docs/images/plugins.png)

The official plugins are listed, along with those of the repositories you already use, and you can add other repositories. They are searched together: each plugin tells where it comes from, and an installed one stays with its own repository. A plugin is installed for all characters, then enabled for the ones you choose. Plugins that your version of Dalamud cannot load are marked and cannot be installed.

### Characters and presets

![The page of a character, with its Lodestone ID, its preset and its folder](docs/images/character.png)

A preset is a set of game, Dalamud and plugin settings that you can reuse. Choosing one changes nothing: **Apply preset** copies it over the settings of that character, once, after asking you. A preset never holds an account. Those made with version 3.0.2 may contain `accountsList.json` and `launcherConfigV3.json`: delete both before you share such a folder.

### Settings

![The settings: path of XIVLauncher, language, longest wait for the game, version of Dalamud, plugin updates](docs/images/settings.png)

Further down, a box shares the zone meshes of MappingTheRealm between your characters. It is ticked from the start.

![The rest of the settings: the box that shares the meshes of MappingTheRealm, and the button that applies it to all characters](docs/images/settings-meshes.png)

### Themes

![The Themes page with the theme "Thavnair": six colors, the sliders that change them, and the buttons that share a theme](docs/images/themes.png)

Open **Settings**, then **Customize…**. Six themes come with the launcher. Change a color of one of them and you get your own copy; the whole launcher shows the result at once, and nothing is kept before you save. A warning tells you when a theme becomes hard to read, and **Default theme** always brings the first one back.

To share a theme, use **Copy code** and send the code in a chat. The other player copies it, then uses **Paste code**. The code of a Dalamud style, which starts with `DS1`, works too: the launcher takes six of its colors.

## Why this launcher

### Light on your computer

- **Storage.** The usual way to play several accounts is to copy the whole XIVLauncher folder for each of them. That folder was 15 GB on the computer we measured, so five accounts would need 75 GB. The author of the original launcher used about [300 GB](https://github.com/TheNickoos/MultiXIVLauncher/releases/tag/3.0.0) that way. Here Dalamud, its files and the plugins are stored once, and a new character starts without a copy: on the same computer, five characters take 13 GB in all. Old versions of Dalamud are removed at startup.
- **Processor and graphics card.** The launcher uses neither while it waits, and about 70 MB of memory. You can close it once the games are open: they keep running.
- **Navigation meshes.** MappingTheRealm builds a mesh of each zone, which took one to three minutes of heavy work in every game. With the launcher, a zone that one character has built loads in two to four seconds for the others. Games open together also build with fewer tasks, so the computer stays usable.
- **Download.** About 1 MB, and nothing to install apart from .NET.

The games themselves need as much as they always do. Each character also keeps its own settings and caches, and the cache of the graphics driver can reach 1 GB.

*Measured in December 2026 and January 2027 on one computer. Your numbers depend mostly on your plugins.*

### Compared with other ways to play several accounts

| | This launcher | XIVLauncher with `--roamingPath` | One Windows account per character |
| --- | --- | --- | --- |
| Dalamud and plugins | stored once | one copy each | one copy each |
| Game settings | separate | shared, unless you also set `UserPath` | separate |
| Plugins that save outside the XIVLauncher folder, such as BossMod | separate | shared | separate |
| Cache of the graphics driver | one each | shared | one each |
| Same plugins and settings for a group | yes | by hand | by hand |
| Launch a whole group | one click | with your own script | with your own script |

Another tool may suit you better:

- With two accounts and the same game settings on both, `--roamingPath` is enough and needs no other program.
- To have your password and one-time code typed for you, see [Meowbox](https://github.com/PunishXIV/Meowbox). This launcher leaves the login to XIVLauncher.

## Before you start

You need:

- Windows 10 or 11, 64-bit
- the [.NET Desktop Runtime 10](https://dotnet.microsoft.com/download/dotnet/10.0) (x64)
- [XIVLauncher](https://goatcorp.github.io/) and the game, already installed
- one game account for each character you want online at the same time

## Installation

1. Download `MultiXIVLauncher.zip` from the [latest release](../../releases/latest).
2. Extract it to a folder of its own on an NTFS drive, outside `Program Files`. Your characters are stored in that folder.
3. Start `MultiXIVLauncher.exe`, open **Settings**, choose your `XIVLauncher.exe` and save.
4. Open **Characters** and add your characters. **Edit** lets you enter their Lodestone ID, the number in the address of their Lodestone page, to show their portrait, server and job. Go **Back**, then **Save**: nothing is kept before that.
5. Launch each character once. XIVLauncher opens as if it were new: choose the folder of your game, then log in.

To launch a group without typing anything, turn on automatic login in the XIVLauncher of each character. Passwords stay in XIVLauncher: this launcher never sees them.

### Coming from version 3.0.2

1. Close every game, XIVLauncher and the launcher.
2. Make a copy of `config.json` and of the `Characters`, `Groups` and `Presets` folders.
3. Extract the new version over the old one.

Your characters, groups and presets are kept. The [changelog](CHANGELOG.md) says what is different.

## Good to know

- **More than two clients.** The game refuses to open more than two. Some plugins lift this limit, such as [Simple Tweaks](https://github.com/Caraxi/SimpleTweaksPlugin) with its option "Remove Client Limit". Enable it on every character.
- **One-time passwords.** XIVLauncher can [receive the code from your phone](https://goatcorp.github.io/faq/mobile_otp.html). Turn on "Enable XL Authenticator app/OTP macro support" in the XIVLauncher of each character that needs it, and allow it in the Windows firewall for private networks only. The launcher waits for the code as long as it takes.
- **Patch days.** Dalamud downloads its files before the game starts. Choose a longer wait in the settings.
- **Plugin updates.** The launcher installs them before the first game, and Dalamud then only tells you about new ones. Do not click an update in game while other characters are starting: it can crash them. Wait until every game is open, or better, close them all and launch the group again. A box in the settings turns this off.
- **MappingTheRealm.** This plugin builds a mesh of each zone, which keeps the processor busy for minutes when every game does it. The launcher gives all characters the same mesh folder: the one of your usual XIVLauncher if it already holds meshes, otherwise `Shared\MappingTheRealm`. Games open together also share a quarter of the processors, so the first visit of a zone takes longer: about ten minutes with five games on a processor with 24 threads. Send one character ahead to a new zone: the others then read its mesh instead of building it too. A folder or a speed you chose in the plugin is kept, but its "Use default" button counts as no choice. A new character is set from its second launch. A box in the settings turns this off: the speed is normal again at the next launch of each character, and the common folder stays.
- **Testing versions.** An unstable version of Dalamud or of a plugin applies to all characters.
- **Deleted characters.** Their folder stays in `Characters`, in case you want it back. Delete it yourself.
- **Updates.** Each time it opens, the launcher asks GitHub whether a new version is out, and offers it on the main page. Nothing is installed without your click, and a box in the settings turns this off. Your characters and settings are kept. If an update is interrupted, for example by a power cut, the previous version is put back the next time you open the launcher. If the launcher no longer opens, start `MultiXIVUpdater.exe`, next to it. If that fails too, delete the `.update` folder, then extract the latest zip over the launcher.
- **Going back to an older version.** Versions before 4.2.0 do not know the themes, and erase yours the first time they save. Keep their codes if you want them back. Versions before 4.3.0 do not give MappingTheRealm its normal speed back: clear its box, then launch each character once before you go back.
- **Coming from 4.0.0 or 4.0.1.** These versions do not look for updates. Extract the new zip over them, one last time.

## Shortcuts

Create a shortcut to `MultiXIVLauncher.exe` and add one of these options after its path:

| Option | |
| --- | --- |
| `-launchcharacter "Bard One"` | launch a character, by name or by the number of its folder |
| `-launchgroup "Bards"` | launch every member of a group |
| `-quit` | with one of the above, close the launcher once every game has started; it stays open if one fails |

## If it fails

| What you see | What to do |
| --- | --- |
| "The game took too long to start" | Choose a longer wait in **Settings** |
| "XIVLauncher.exe was not found" | Choose its path again in **Settings** |
| "The configuration file was damaged" | The launcher put its last backup back. Check your characters and groups. The damaged file is kept next to it |
| A plugin marked "Incompatible" | Wait for its update, which often takes a few days after a game patch |
| Settings that come back at every launch | They come from a group: change them there, or tick "Keep its own…" on the page of the character |

If you report a problem, these files help. `<N>` is the number of the character. Read them before sharing: they can contain the names of your characters and folders.

- `MultiXIVLauncher.log`, next to the launcher
- `output.log` and `dalamud.log`, in `Characters\<N>\AppData\Roaming\XIVLauncher`

## How it works

Each character has a folder in `Characters`, and XIVLauncher is started with that folder as its Windows profile. XIVLauncher, the game and the plugins therefore read and write there, without knowing it.

Four folders are the same for everyone, so they are kept once in `Shared` and linked to each character: `addon` (Dalamud), `dalamudAssets`, `runtime` and `installedPlugins`. Plugin settings are not shared, because some plugins store data about each account there.

## Building it

With the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```powershell
dotnet test --solution MultiXIVLauncher.sln -c Release
pwsh .github/package.ps1    # writes artifacts\MultiXIVLauncher.zip
```

| Folder | |
| --- | --- |
| `MultiXIVLauncher` | the interface (WPF) |
| `MultiXIVLauncher.Core` | everything that does not need the interface: folders, links, plugins, Dalamud settings |
| `Updater` | the program that installs a new version, or puts the previous one back |
| `tests` | the tests of `MultiXIVLauncher.Core` |

## Support

MultiXIVLauncher is free. If you like it, you can [leave a tip on Ko-fi](https://ko-fi.com/lumi_xiv). Tips go to Lumi, who maintains this version, and unlock nothing: everyone gets the same launcher.

## Credits and license

MultiXIVLauncher was created by [TheNickoos](https://github.com/TheNickoos/MultiXIVLauncher). This version continues their work. The source of the 3.x versions was never published, so it was rebuilt from the released 3.0.2 program, as its license allows.

It uses [NetStone](https://github.com/xivapi/NetStone) to read the Lodestone, and [Json.NET](https://www.newtonsoft.com/json). Two themes, "Broken Mountain" and "Coral", take their colors from [Artisan](https://github.com/PunishXIV/Artisan). The licenses are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

License: [GPL-3.0](LICENSE.txt).

FINAL FANTASY XIV © SQUARE ENIX CO., LTD. This project is not affiliated with Square Enix, XIVLauncher or Dalamud.
