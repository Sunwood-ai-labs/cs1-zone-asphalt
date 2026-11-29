# Troubleshooting

[日本語](troubleshooting.ja.md) · [Back to README](../README.md)

## Zone Asphalt does not appear

Check that `ZoneAsphalt.dll` and `CitiesHarmony.API.dll` are directly inside the `ZoneAsphalt` mod folder. Enable Harmony 2 and restart the game. Remove duplicate copies of the mod from other folders.

## Grass remains around the pavement

The game samples detailed terrain about every 4 m. Thin slivers can remain at diagonal boundaries. Check that the zone is assigned and that the area has detailed terrain. Gap filling skips water and field-covered ground.

## Remove automatic pavement

Disable Zone Asphalt in the Content Manager and reload the city. The game calculates the surface again from the existing terrain and zoning.
