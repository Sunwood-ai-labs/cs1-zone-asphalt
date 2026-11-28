# CS1 Zone Mods

[日本語](README.ja.md) · [Releases](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases) · [Quick start](docs/quick-start.md) · [Troubleshooting](docs/troubleshooting.md)

Two independently installable mods for Cities: Skylines (2015).

| Mod | What it does | Download |
| --- | --- | --- |
| **Zone Asphalt** | Paves zoned ground and fills narrow gaps using the surrounding pavement and elevated road geometry. | `ZoneAsphalt.zip` |
| **Dual Road Access** | Lets buildings use streets on both sides and lets pedestrians cross continuous zoned ground. Includes adjustable zoning depth. | `DualRoadAccess.zip` |

Install either mod or both. Each ZIP contains its own mod and the CitiesHarmony API. You can use the pedestrian crossing feature on asphalt, grass or other terrain as long as the zoning and route allow it.

## Install on Windows

1. Subscribe to [Harmony 2 for Cities: Skylines](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) and enable it in the Content Manager.
2. Open [Releases](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases) and download the ZIP for each mod you want.
3. Extract each ZIP into its own folder inside `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\`. Name the folders `ZoneAsphalt` and `DualRoadAccess` respectively.
4. Restart the game, enable the mods in the Content Manager and open a test copy of your city.

## How they work

**Zone Asphalt** uses the game's 4 m terrain grid. It paves the six standard residential, commercial, industrial and office zone types. Gap filling uses nearby pavement as a boundary and skips water and field-covered ground. Clearing a zone updates the surface. To remove automatic pavement, disable the mod and reload your city.

**Dual Road Access** considers both existing ground-level streets for buildings with suitable frontage. Pedestrians can use continuous zoned ground between streets when an unobstructed route is available. The entrance and exit use existing street lanes, and the crossing uses the ground itself. Vehicles use the roads to reach buildings.

In **Options → Dual Road Access**, choose **32 m (default)**, **64 m** or **96 m** for the next city load. Previously saved extensions are retained. Land availability and the game's zone-block pool determine which roads can reach the requested depth. The same menu has separate switches for rear access and pedestrian crossings. The 64 m and 96 m modes are experimental in this preview.

See the [troubleshooting guide](docs/troubleshooting.md) for save handling and compatibility.

## Build and test

Enable .NET Framework 3.5 in Windows Features. In Steam, use **Browse local files** to find your Cities: Skylines install folder. From this repository, run:

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
.\build.ps1 -GamePath $game
.\tests\Test-GapDetection.ps1 -GamePath $game
```

The build creates both ZIPs in `dist/`. Use `-Mod ZoneAsphalt` or `-Mod DualRoadAccess` to build only one mod. Build references come from your game installation. See [verification](docs/verification.md) for what was tested.

## License

[MIT](LICENSE). The [third-party notices](THIRD-PARTY-NOTICES.txt) cover the bundled CitiesHarmony API.
