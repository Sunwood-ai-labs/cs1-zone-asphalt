# Zone Asphalt

[日本語](README.ja.md)

Zone Asphalt is a Cities: Skylines (2015) mod that automatically paves zoned ground and fills narrow grass strips between nearby paved surfaces. It uses the game's terrain and zoning data.

## What it does

- Adds asphalt to residential, commercial, industrial and office zones, including plots waiting for buildings.
- Fills narrow gaps connected to zoned pavement, using nearby paving and the footprint of elevated roads as boundaries. Gap filling skips underwater and field-covered ground.
- Rebuilds the surface when zones change or a city loads. Clearing a zone removes its automatic paving wherever other pavement or gap rules no longer apply.

This is a terrain appearance mod. Road access, zoning depth and simulation behavior are outside its scope. Gap detection uses a 4 m terrain grid, so some thin strips can remain. Compatibility with other mods that change terrain rendering varies. Use one automatic zoning pavement mod at a time.

## Install on Windows

1. Subscribe to [Harmony 2 for Cities: Skylines](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) and enable it in the Content Manager.
2. Download `ZoneAsphalt.zip` from GitHub Releases or build it below.
3. Extract its contents into `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\ZoneAsphalt\`.
4. Restart the game, enable **Zone Asphalt** in the Content Manager and open a city.

To remove the automatic paving, disable Zone Asphalt and reload the city. The mod derives its changes from the city's existing data and uses no custom save data.

## Build from source

Enable .NET Framework 3.5 in Windows Features. In Steam, use **Browse local files** to find the game's install folder, then run the following from this repository.

```powershell
.\build.ps1 -GamePath 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
```

The script builds `dist/ZoneAsphalt.zip` with the mod and the [CitiesHarmony API](https://github.com/boformer/CitiesHarmony). Build references come from your installed copy of the game. The ZIP contains the mod, the API and license notices.

## Testing

Run `tests/Test-GapDetection.ps1` with the same `-GamePath` after building. The test checks the gap decision on the compiled mod. In-game verification of this standalone build is pending.

## License

[MIT](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.txt) for the bundled CitiesHarmony API.
