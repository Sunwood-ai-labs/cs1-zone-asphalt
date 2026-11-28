# CS1 Zone Mods

[English](README.md) · [リリース](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases) · [はじめに](docs/quick-start.ja.md) · [トラブルシューティング](docs/troubleshooting.ja.md)

Cities: Skylines 初代向けの、個別に導入できる2つのMODです。

| MOD | できること | 配布ファイル |
| --- | --- | --- |
| **Zone Asphalt** | ゾーンをアスファルトに変え、周囲の舗装や高架道路の形から細い隙間を見つけて埋める。 | `ZoneAsphalt.zip` |
| **Dual Road Access** | 建物の両側接道、住民のゾーン内の通り抜け、ゾーン奥行きの調整。 | `DualRoadAccess.zip` |

片方だけでも、両方一緒でも導入できます。各ZIPにはMOD本体とCitiesHarmony APIが入っています。必要なゾーンと通行できる地面があれば、舗装の種類に関係なく通り抜けできます。

## Windowsでの導入

1. [Cities: Skylines用 Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) を購読し、コンテンツマネージャーで有効にします。
2. [リリース](https://github.com/Sunwood-ai-labs/cs1-zone-asphalt/releases)から使いたいMODのZIPを取得します。
3. `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\` の中に `ZoneAsphalt`、`DualRoadAccess` のフォルダーを作り、対応するZIPを展開します。
4. ゲームを再起動し、コンテンツマネージャーでMODを有効にして、複製したセーブを開きます。

## 動作

**Zone Asphalt** は4m間隔の地表データを使い、低密度・高密度の住宅と商業、工業、オフィスを舗装します。周囲の舗装をもとに隙間を補完し、水面下や農地は隙間補完から除外します。ゾーンを解除すると地表も更新されます。自動舗装を取り除くには、MODを無効にして街を開き直します。

**Dual Road Access** は、建物の表と裏が既存の地上道路に接していれば、両方を出入りに使えるか判定します。道路間に連続して塗られた区画があり、建物などに遮られていなければ、住民はその地面を歩いて反対側の道路へ出られます。車両は道路を通って建物へ向かいます。

ゲームの **オプション → Dual Road Access** で、次に街を読み込むときの奥行きを **32m（初期値）・64m・96m** から選べます。保存済みの拡張区画は引き継ぎます。地形や空き区画、ゲームの区画枠によって、指定した奥行きまで広がらない道路があります。同じ画面で両側接道と徒歩の通り抜けを別々に切り替えられます。このプレビュー版の64m・96mは、実ゲームでの確認が残っている試験機能です。

保存と他のMODとの併用は [はじめに](docs/quick-start.ja.md) · [トラブルシューティング](docs/troubleshooting.ja.md) を参照してください。

## ビルドとテスト

Windowsの機能から.NET Framework 3.5を有効にします。Steamの **ローカルファイルを閲覧** でゲームのインストール先を確認し、このリポジトリで実行します。

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
.\build.ps1 -GamePath $game
.\tests\Test-GapDetection.ps1 -GamePath $game
```

2つのZIPが `dist/` に生成されます。片方だけビルドする場合は `-Mod ZoneAsphalt` または `-Mod DualRoadAccess` を指定します。ビルドは手元にあるゲーム本体を参照します。確認した範囲は [検証記録](docs/verification.md) を参照してください。

## ライセンス

[MIT](LICENSE)。CitiesHarmony APIのライセンスは [第三者ライセンス](THIRD-PARTY-NOTICES.txt) を参照してください。
