# Verification

[Back to README](../README.md) · [導入手順](../README.ja.md)

## Zone Asphalt

- The packaged Windows build was loaded in Cities: Skylines 1.21.2-f5 (Steam, Windows). On a separate city save, four previously unzoned squares were painted low-density residential and then cleared. The game's asphalt samples changed from 0 to 255 and back to 0 in all four squares. Three captures at the same camera position showed the change.
- The compiled gap decision passes seven checks covering straight and diagonal gaps, elevated roads, unbounded grass, wide separations and existing paving with no zones.

## Dual Road Access

- The packaged Dual Road Access build was loaded on the same game version with the default 32 m setting. Two test pedestrians crossed an existing zoned strip in opposite directions and rejoined their destination streets, about 104 m apart. The node, segment and lane counts were identical before and after.
- A previous depth implementation in a city-specific build successfully saved and reloaded extended zoning. The packaged public build loaded with the default 32 m setting. Its 64 m and 96 m settings, native growth in the added rows and save/reload of extended rows have not been verified in game. Treat these settings as experimental. Compatibility with other game builds or mods that patch zoning and paths has not been established.

## Repeat the checks

1. Build both ZIPs using the commands in [the README](../README.md).
2. Run `./tests/Test-Repository.ps1 -CheckPackages` to inspect the archive contents and confirm that the enclosed DLLs match the build.
3. Install each ZIP separately and open separate copies of a test city.
4. For paving, paint and clear an empty patch. Look for the pavement and the return of the original terrain. Test with another paved area next to it to inspect gap filling.
5. For a crossing, use two ground-level streets and continuous zoning on unobstructed ground. Create a trip with an origin and destination that make the crossing useful. Follow the resident until they reach the other street.
6. When using deeper zoning, test a road built after changing the depth. Paint the last column, allow a building to grow, and compare after saving and reloading.
