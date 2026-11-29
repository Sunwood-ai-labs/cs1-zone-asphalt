# Zone Asphalt verification

[Back to README](../README.md) · [Screenshots](screenshots.md)

- Build tested in Cities: Skylines 1.21.2-f5 on Steam for Windows. Four previously unzoned squares were painted low-density residential and then cleared. Asphalt samples changed from 0 to 255 and back to 0 for each square.
- The packaged gap logic passes seven cases for straight and diagonal gaps, elevated roads, unbounded grass, wide gaps and paving without zones.
- Gap-fill screenshots show the earlier development build. They document the geometry used during development. The package tests cover the shipped gap decision.

## Repeat the checks

1. Build the ZIP using the commands in [the README](../README.md).
2. Run `./tests/Test-Repository.ps1 -CheckPackages` to compare the packaged DLL against the build.
3. Install the ZIP and load a copy of a test city. Paint and clear an empty patch and compare the same camera view. Adjacent pavement provides a suitable place to try gap filling.
