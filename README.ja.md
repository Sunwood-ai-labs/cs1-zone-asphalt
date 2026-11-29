# Zone Asphalt

[![Zone Asphalt。ゾーン指定前の芝と指定後の舗装を同じ画角で比較。](screenshots/header.jpg)](https://sunwood-ai-labs.github.io/cs1-zone-asphalt/ja/)

[English](README.md) · [実ゲームの紹介ページ](https://sunwood-ai-labs.github.io/cs1-zone-asphalt/ja/) · [Windows版を入手](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases/download/v0.1.1/ZoneAsphalt.zip)

[![リポジトリの検査](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/actions/workflows/repo-qa.yml/badge.svg?branch=main)](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/actions/workflows/repo-qa.yml) · [リリース](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases/tag/v0.1.1) · [貢献ガイド](CONTRIBUTING.md)

Cities: Skylines 初代で、ゾーンに指定した地面を自動で舗装するMODです。周囲の舗装や高架道路の形を使って、狭い芝の隙間も埋めます。

| ゾーン指定前 | 住宅ゾーンを指定 |
| --- | --- |
| [![道路脇の4マスが芝の状態](screenshots/zone-before.jpg)](screenshots/zone-before.jpg) | [![同じ4マスが周囲と同じ舗装になった状態](screenshots/zone-after.jpg)](screenshots/zone-after.jpg) |

同じ画角で住宅ゾーン4マスを指定し、ゲーム内の舗装値がすべて0から255になったことを確認しました。解除すると4マスとも0に戻りました。 [解除後と隙間補完の比較](docs/screenshots.ja.md)

## 導入

1. [Cities: Skylines用 Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) を購読し、コンテンツマネージャーで有効にします。
2. [GitHub Releases](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases/latest) から `ZoneAsphalt.zip` を取得します。
3. `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\ZoneAsphalt\` にZIPの中身を展開します。
4. ゲームを再起動して、コンテンツマネージャーで **Zone Asphalt** を有効にします。ゾーンを塗り、ゾーン表示を閉じると地表が見えます。

自動舗装を取り除くには、MODを無効にして街を開き直します。地形や他のMODとの併用は [トラブルシューティング](docs/troubleshooting.ja.md) を参照してください。

## ビルドとテスト

Windowsの機能から.NET Framework 3.5を有効にします。Steamの **ローカルファイルを閲覧** でゲームのインストール先を確認し、このリポジトリで実行します。

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
.\build.ps1 -GamePath $game
.\tests\Test-GapDetection.ps1 -GamePath $game
.\tests\Test-Repository.ps1 -CheckPackages
```

`dist/ZoneAsphalt.zip` が生成されます。確認したゲームバージョンと動作は [検証記録](docs/verification.md) を参照してください。

## ライセンス

[MIT](LICENSE)。CitiesHarmony APIのライセンスは [第三者ライセンス](THIRD-PARTY-NOTICES.txt) を参照してください。
