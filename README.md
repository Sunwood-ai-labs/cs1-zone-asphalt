# Zone Asphalt

[![Zone Asphalt logo beside matching before and after game captures](screenshots/header.jpg)](https://sunwood-ai-labs.github.io/cs1-zone-asphalt/)

[日本語](README.ja.md) · [Gameplay and installation](https://sunwood-ai-labs.github.io/cs1-zone-asphalt/) · [Download for Windows](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases/download/v0.1.1/ZoneAsphalt.zip)

[![Repository checks](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/actions/workflows/repo-qa.yml/badge.svg?branch=main)](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/actions/workflows/repo-qa.yml) · [Release notes](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases/tag/v0.1.1) · [Contributing](CONTRIBUTING.md)

Zone Asphalt automatically paves zoned ground in Cities: Skylines (2015). It also uses existing paving and elevated road geometry to fill narrow grassy gaps.

| Before zoning | After zoning |
| --- | --- |
| [![Four unzoned squares with grass](screenshots/zone-before.jpg)](screenshots/zone-before.jpg) | [![The same four squares paved after zoning](screenshots/zone-after.jpg)](screenshots/zone-after.jpg) |

The screenshots use the same game camera. Painting four residential squares changed the asphalt samples from 0 to 255. Clearing the zoning returned all four samples to 0. See the [full comparison and gap-fill examples](docs/screenshots.md).

## Install

1. Subscribe to [Harmony 2 for Cities: Skylines](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) and enable it in the Content Manager.
2. Download `ZoneAsphalt.zip` from [GitHub Releases](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases/latest).
3. Extract the ZIP inside `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\ZoneAsphalt\`.
4. Restart the game and enable **Zone Asphalt** in the Content Manager. Paint a standard zone and switch away from the zoning view to see the surface.

To remove the automatic paving, disable the mod and reload the city. See [troubleshooting](docs/troubleshooting.md) for terrain and compatibility details.

## Build and test

Enable .NET Framework 3.5 in Windows Features. In Steam, use **Browse local files** to find the game folder. Run these commands from the repository.

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
.\build.ps1 -GamePath $game
.\tests\Test-GapDetection.ps1 -GamePath $game
.\tests\Test-Repository.ps1 -CheckPackages
```

The ZIP is written to `dist/ZoneAsphalt.zip`. See the [verification record](docs/verification.md) for the game version and tested behavior.

## License

[MIT](LICENSE). See the [third-party notices](THIRD-PARTY-NOTICES.txt) for CitiesHarmony API.
