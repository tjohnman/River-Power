# River Power

River Power brings the mills in **Grain to Loaf** to life. The machinery turns while grinding and stops when it loses power. The production queue tells you why. Exposed sails can speed up grinding by up to 25%.

**River Power 0.6.1** targets Grain to Loaf 0.6.1. It tries to load on any Going Medieval version. The reference build is 1.3.01. Other versions are unverified.

## Installation

1. Subscribe to **Grain to Loaf** on Steam Workshop.
2. Install [BepInEx 5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip) once if you don't already have it.
3. In the game, open **Mods → Grain to Loaf**, enable it and click the **folder icon**. Leave the folder open and quit the game.
4. Copy the **BepInEx** folder from that window into your game folder. Merge the folders.
5. Launch the game and start a fresh settlement.

<details>
<summary>Finding the game folder, installing BepInEx and checking the plugin</summary>

In Steam, right-click Going Medieval and choose **Manage → Browse local files**. With the game closed, extract the BepInEx ZIP beside `Going Medieval.exe`. Check for an existing loader before replacing `winhttp.dll`.

On Proton, add `WINEDLLOVERRIDES="winhttp=n,b" %command%` to the game's Steam launch options, preserving any other options.

After step 4, check for `BepInEx/plugins/RiverPower.dll`. Keep one copy. After launch, look for **River Power active** in `BepInEx/LogOutput.log`. River Power loads separately and has no Mods toggle.

</details>

## Power your first mill

Research Oil Press. Mount a drive opposite the centre of the Millstones on the other side of the same wall. Queue **Grind barley**. Look for **Wind** or **Waterwheel** during grinding. The wheel needs five deep, connected river tiles one level below the axle. Sails need two clear storeys below the hub and a clear 12-tile sweep.

**Updates and removal** — Close the game. If you have 0.6.0, replace the installed DLL once to remove the version restriction. Steam updates the Workshop download only. Repeat the copy when the plugin changes. Delete the installed DLL to return to unpowered milling. Keep Grain to Loaf enabled for settlements using it.

## Inspect or build

[RiverPower.cs](RiverPower.cs) contains the four Harmony patches for placement, the queue, grinding and visual updates. [MillMotion.cs](MillMotion.cs) animates the machinery. The plugin does not fetch updates or write save files. [RiverPower.csproj](RiverPower.csproj) builds against your local game assemblies and BepInEx. Neither is included in this source tree.

Install the [.NET SDK](https://dotnet.microsoft.com/download) (tested with 11.0.101). Clone this repository or use **Code → Download ZIP** and extract it. Extract BepInEx as above. Open a terminal in the folder containing RiverPower.csproj and use your own Steam path.

**Windows PowerShell**

```powershell
dotnet build RiverPower.csproj -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Going Medieval"
```

**Linux with Proton**

```sh
dotnet build RiverPower.csproj -c Release -p:GameDir="$HOME/.local/share/Steam/steamapps/common/Going Medieval"
```

To build without installing BepInEx into the game, extract the loader archive anywhere and append `"-p:BepInExDir=FULL_PATH_TO_BepInEx"` pointing to the folder containing `core`. No game launch, Python, Blender or mod repository is required.

The output is `bin/Release/netstandard2.1/RiverPower.dll`. For step 4, copy your DLL into the game’s `BepInEx/plugins/` folder. For a byte comparison use the same SDK, game and BepInEx versions as the release. On Windows run `Get-FileHash .\bin\Release\netstandard2.1\RiverPower.dll`. On Linux run `sha256sum bin/Release/netstandard2.1/RiverPower.dll`. Compare the DLL digest with the DLL entry in the release checksums.

## Reporting issues

Game updates can change the methods and fields River Power uses. If setup fails, check `BepInEx/LogOutput.log` for “River Power failed to initialise”. Please include the game and plugin versions, relevant log lines and a screenshot of the mill layout in bug reports.
