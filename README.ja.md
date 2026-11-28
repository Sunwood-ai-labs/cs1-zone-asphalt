# Zone Asphalt

[English](README.md)

Cities: Skylines 初代で、ゾーンに指定した地面をアスファルトに変え、近くの舗装の間に残る細い芝の隙間を自動で補完するMODです。ゲーム内の地形とゾーンを使って判定します。

## できること

- 住宅・商業・工業・オフィスのゾーンを舗装します。建設前の区画にも反映します。
- 周囲の舗装や高架道路の形をもとに、ゾーン舗装に接する細い隙間を埋めます。水面下と農地の地表は隙間補完の対象外です。
- ゾーンの変更や街の読み込みに合わせて地表を更新します。ゾーンを解除した箇所は、既存の舗装や隙間補完の条件に当てはまらなければ自動舗装が消えます。

地表の見た目を変えるMODです。隙間判定には4m間隔の地形データを使うため、細い芝が残る場合があります。地形描画を変える他のMODとの相性は組み合わせによって異なります。ゾーンの自動舗装MODは同時に一つだけ有効にしてください。

## Windowsでの導入

1. [Cities: Skylines用のHarmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) を購読し、コンテンツマネージャーで有効にします。
2. GitHub Releasesから `ZoneAsphalt.zip` を取得するか、下の手順でビルドします。
3. ZIPの中身を `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\ZoneAsphalt\` に展開します。
4. ゲームを再起動し、コンテンツマネージャーで **Zone Asphalt** を有効にして街を開きます。

自動舗装を取り除くには、Zone Asphaltを無効にして街を開き直します。舗装は街の既存データから毎回計算するため、MOD独自のセーブデータは使いません。

## ソースからビルド

Windowsの機能から.NET Framework 3.5を有効にします。Steamの **ローカルファイルを閲覧** からゲームのインストール先を確認し、このリポジトリで次を実行します。

```powershell
.\build.ps1 -GamePath 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines'
```

`dist/ZoneAsphalt.zip` にMOD本体、[CitiesHarmony API](https://github.com/boformer/CitiesHarmony)、ライセンス文書が入ります。ビルドは手元のゲーム本体を参照します。

## テスト

ビルド後に同じ `-GamePath` を指定して `tests/Test-GapDetection.ps1` を実行すると、ビルドしたMODの隙間判定を確認できます。独立版のゲーム内検証は未実施です。

## ライセンス

[MIT](LICENSE)。同梱するCitiesHarmony APIは [第三者ライセンス](THIRD-PARTY-NOTICES.txt) を参照してください。
