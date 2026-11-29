# Contributing to Zone Asphalt

## Report a problem

Open an [issue](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/issues/new/choose). Include the game version, the mod version, a short reproduction and the relevant screenshot or log. Remove private paths, save names and account information from anything you attach.

## Check a change locally

Build the mod with the Windows commands in [README.md](README.md). The build uses assemblies from your installed copy of Cities: Skylines. Test gameplay on a copied save.

Run `./Build-ProjectSite.ps1` to build and check the bilingual Pages site. Open `.build/site/index.html` to preview it. The Pages workflow deploys from `main`.

If you update an in-game screenshot, update its entry in [screenshots/manifest.json](screenshots/manifest.json). Mark any development-build, cropped or composite image in its caption or manifest. Run `./tests/Test-Repository.ps1` to validate the documentation and media checks.

[日本語の導入・ビルド手順](README.ja.md)
