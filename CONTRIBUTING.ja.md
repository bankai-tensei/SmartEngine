# SmartEngine へのコントリビュート

[English](CONTRIBUTING.md)

ご協力ありがとうございます。不具合の報告、小さな修正、ドキュメントの改善はいずれも歓迎します。新しい機能の追加や公開 API の変更については、コードを書く前に issue を立て、先に設計をすり合わせてください。

## コードを書く前に

[CLAUDE.md](CLAUDE.md) を読んでください。エンジンの構成、テストが検査する決まり、ハマりどころを書いてあります。特に重要な決まりは次のとおりです。

- **`Engine/Core`、`Engine/TestKit`、`Games/*/Core` は Godot を参照しない。** 数学型は `System.Numerics` を使います。
- **エンジンは `Games/` を参照しない。**
- **`.tscn`、`.tres`、`.gd` を作らない。** すべてコードかデータから組み立てます。
- **Godot が既に持つ機能を作り直さない。**
- コードのコメントと名前は英語で書きます。

## 準備

Windows、.NET 10 の SDK、PowerShell 7、Node.js 22.15 以降、ffmpeg が要ります。絵の確認にはグラフィックボードも要ります。Godot は最初に 1 回だけ取得します。

```powershell
pwsh tools/smart.ps1 setup --templates
```

## 変更を確かめる

次のコマンド 1 つで、エンジンのテスト、全サンプル、2 つの雛形から作ったゲームをまとめて検証します。ウィンドウは出ません。

```powershell
pwsh tools/verify.ps1
```

CI のマシンにはグラフィックボードが無いので、CI はビルドとテストだけを行います。プルリクエストの前に、手元でこのコマンドを実行し、`Games/*/out/verify/` のスクリーンショットも見てください。

追加する素材（絵、音、モデル）は、MIT ライセンスか CC0 で配れるものに限ります。出どころを、素材の隣の `CREDITS.md` と [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) に書いてください。

コントリビュートしたものは、[MIT ライセンス](LICENSE)で公開されることに同意したものとします。
