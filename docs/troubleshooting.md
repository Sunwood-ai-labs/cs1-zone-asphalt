# Troubleshooting

[日本語](troubleshooting.ja.md) · [Back to README](../README.md)

## A mod does not appear

The game's Content Manager should show one entry per mod. Confirm each ZIP was extracted into its own folder, with the mod DLL and CitiesHarmony API at the top level. Enable Harmony 2 and restart the game after installing a ZIP. Remove a previous local copy of the same mod before installing the new one.

## The terrain still has narrow grass edges

The terrain grid samples the surface roughly every 4 m. The asphalt texture blends at cell boundaries. Small slivers can remain, especially on a diagonal boundary. Verify the zone is assigned and that the ground is inside a detailed terrain tile.

## Pedestrians take the street instead

A crossing needs connected, assigned zoning between usable ground-level street lanes. A building, water, steep terrain or a break in the zoning can block it. Residents can still prefer the street when it offers the better route to their destination.

## Before changing zoning depth

Test on a copy of your save. Deep zones can change where buildings can grow and which zones survive a road rebuild. Keep the mod enabled when reloading a save with extended zoning. If other mods also alter zone blocks, terrain or building access, test the combination on a copy.

## Reporting a bug

Include the game version, the MOD and its version, a short reproduction and the relevant part of the log. For zoning or route issues, describe the road layout and the selected depth. Remove personal paths and account details before attaching logs.
