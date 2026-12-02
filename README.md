# Custom Start Presets

Named Custom presets in the standard new-game dialog for Kerbal Space Program
1.12.x. Development and builds are checked against KSP 1.12.5.

## Usage

1. Start a new game from the main menu and open the difficulty settings.
2. Adjust the settings on every relevant tab, including mod tabs.
3. Click **Save as…** and enter a name.
4. When creating another game, choose the preset from **My preset**.
   It immediately restores the settings and selects **Custom**.

The stock **Custom** button restores the last selected or saved preset for the
current game mode. Career, Science and Sandbox have separate libraries and each
remembers its last selection. If no presets exist, the button retains its normal
KSP behavior.

Editing settings affects only the current dialog. To save changes to an existing
preset, click **Overwrite** and confirm. Deleting a preset or saving with a name
that is already in use also requires confirmation. The stock Apply and Cancel
buttons continue to work normally. Explicitly saved presets remain in the library
even if you cancel creation of the new game.

The panel appears only when creating a new game. The mod does not change the
difficulty dialog for an existing career. English or Russian labels are selected
according to the KSP language setting.

## What is saved

The entire `GameParameters` tree is serialized: the main game settings and every
registered `CustomParameterNode`, including RP-1, Kerbalism, kOS and other mods
that use this mechanism. Settings are saved through KSP's own `Save` method,
including the fields and properties it supports. Neither the number of tabs nor
the list of mods is hardcoded.

Settings for new mods and new fields retain their current values when absent
from a preset. Missing mod sections are skipped with a notification; loading does
not change the stored preset. Explicitly overwriting a preset replaces its content
with the current set of parameters. Settings that a mod excludes from stock
serialization, external configuration files, graphics profiles and individual
window settings are not included.

## Storage and installation

Copy `GameData/CustomStartPresets` from the archive into the game's `GameData`
folder and restart KSP. The library is created when you first save a preset:

```text
GameData/CustomStartPresets/PluginData/presets.xml
```

This file contains all presets and the last selection for each game mode. It is
independent of career save folders. Copy `PluginData` to transfer the library to
another installation. The previous library is kept as `presets.xml.bak`; writes
replace the main file only after the temporary file has been written completely.
If the main file is damaged, the backup is used. If neither file can be read, or
a newer format version is detected, both are left untouched and writing is
disabled. Errors appear in the panel and in `KSP.log`.

To uninstall, remove `GameData/CustomStartPresets`. You can keep a separate copy
of the `PluginData` library.

## Building, testing and installing from source

Requirements: Python 3.8+, Mono (`mcs`, `mono`, .NET 4.8 reference assemblies)
and an installed copy of KSP. Game dependencies are not included in the repository
or release archive. Harmony and additional plugins are not required.
XML is read and written through `System.Xml`, which ships with KSP;
`System.Xml.Linq`, absent from the Windows player, is not required.

```sh
python3 build.py --ksp-root /path/to/KSP
python3 build.py --ksp-root /path/to/KSP --install
```

The script checks storage and restoration after restart, isolation between game
modes, explicit overwrites, deletion, backup recovery and write failures. It then
builds the DLL with warnings treated as errors and checks serialization against
real KSP `ConfigNode`/`GameParameters` classes. A separate check resolves DLL
dependencies and method/field references specifically against the installed KSP
libraries, so libraries available in system Mono cannot hide missing game-player
dependencies.

To run these tests outside Unity, only the Unity discovery call in the parameter
static constructor is disabled in a **test copy** of `Assembly-CSharp.dll`;
test mod sections are registered instead. Serialization methods are unchanged.
The original game DLLs are not modified.

Outputs: `dist/GameData/CustomStartPresets` and
`dist/CustomStartPresets-1.0.3.zip`. Installation copies only package files,
preserving the user's `PluginData`.

## UI integration

The mod subscribes to `GameEvents.OnDifficultySettingsShown`, adds a native
`DialogGUI` panel to `GameDifficulty` and uses the built-in `TMP_Dropdown`.
Access to private dialog fields is confined to `MenuBinding` and checked when
binding. The Custom click/submit handler is separate from programmatic Toggle
changes: moving sliders does not load a preset.

New list items inherit the Unity layer of their parent KSP UI. The expanded list
is placed alongside stock popup windows, outside parent masks, with matching
Canvas sorting layer/order. The outside-click dismissal element also receives
the UI layer. When opened, the list writes its item count and UI/template layers
to `KSP.log`, followed by its actual dimensions, parent, draw order and opacity.
If a saved preset is not visible in the list, these entries help distinguish a
rendering issue from an empty library or a different game mode. Fully restart KSP
after updating the DLL.

## Release packages and CKAN metadata

`release.json` defines version 1.0.3, KSP 1.12.5 compatibility, dependencies
and the exact list of packaged files. A successful build automatically runs
`scripts/package.py`. Its outputs are:

- `dist/CustomStartPresets-1.0.3.zip`
- `dist/CustomStartPresets-1.0.3.zip.sha256`
- `dist/CustomStartPresets-1.0.3.ckan`
- `dist/CustomStartPresets.version`

CKAN installs only `GameData/CustomStartPresets` from the ZIP. It contains this mod's DLLs,
resources, version file, README and MIT license. Game and third-party mod
libraries, working settings, saves and backups are excluded.
`NetKAN/CustomStartPresets.netkan` is prepared for GitHub Releases; its presence alone
does not add the mod to the public CKAN catalog. Metadata URLs use the
`v1.0.3` release tag and are available once that release is published.

After changing `release.json`, synchronize source metadata before building:

```sh
python3 scripts/package.py --sync-metadata
```

## CI/CD

`.github/workflows/ci.yml` runs on pushes, pull requests and manual workflow
runs. It uses GitHub-hosted Ubuntu 24.04, Python 3.12 and Mono/.NET Framework
4.8 references. Official Actions are pinned to verified commit SHAs. Public KSP
API archives, mod dependencies and CKAN schemas are pinned by SHA-256 in `ci.json`.
No private game DLLs or personal access token are required for the build.

To run the same pipeline locally, install Mono (`mcs`, `mono`, `monodis`) and run:

```sh
python3 -m pip install -r requirements-ci.txt
python3 scripts/ci.py check
```

The pipeline recreates `dist/`, runs checks that do not require a live game,
validates metadata and ZIP contents, and writes `dist/ci-report.json`. The report
separately lists integration checks that require real KSP/Unity. The Actions
artifact contains the ZIP, SHA-256 file, `.ckan`, `.version` and report.

To release, update `release.json` and assembly versions, synchronize metadata
with `python3 scripts/package.py --sync-metadata`, commit the changes and push
a matching `vX.Y.Z` tag. The tag must exactly match the manifest version.
Publication requires a successful build triggered by a tag push to this mod's
`belpyro` repository; PRs, forks and manual checks do not publish releases.
A draft is created first, all uploaded file hashes are checked, and only then
is the release made public. Retries may repair a draft but never replace files
in an existing public release.
