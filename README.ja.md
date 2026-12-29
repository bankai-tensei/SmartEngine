<p align="center">
  <img src="Engine/Logo/smart-engine.svg" alt="SmartEngine" width="420">
</p>

<h3 align="center">AI エージェントと、コードとデータだけでゲームを作る。</h3>

<p align="center">
  <a href="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml"><img src="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/platform-Windows-555" alt="Windows">
</p>

<p align="center"><a href="README.md">English</a></p>

SmartEngine は、AI のコーディングエージェントとゲームを作るための基盤です。描画・入力・音・UI・書き出しは、[Godot 4 .NET](https://godotengine.org) の公式バイナリに任せます。その上に、エージェントが「書く → 自動で検証 → 直す」を速く回せる層を載せています。エディタは一度も開きません。

使うのは `smart` というコマンド 1 つです。ゲームはそれぞれ独立したフォルダに置き、使うエンジンのバージョンをゲームごとに固定します。

| | |
|---|---|
| ![草原に立つ、薄紫の髪の少女。アニメ調](docs/images/anime.jpg) | ![夏の海辺にある木造の駅](docs/images/realistic.jpg) |
| **SampleAnime**: アニメ調。表情、身ぶり、揺れる髪 | **SampleReal**: 写実的な景色。空、海、草木 |
| ![ロボットが主役の 3D アクションのタイトル画面](docs/images/platformer.jpg) | ![景色の上にブロックで組まれた SMART ENGINE の文字](docs/images/opening.jpg) |
| **Sample3D**: 3D アクション。モデルはコードで書いたもの | エンジンの起動アニメーション。ゲームが選んだときだけ流れる |

## 仕組み

- **ルールと表示を分ける。** ゲームのルールは、Godot を参照できない純粋な C# で書きます。固定の刻みとシード付きの乱数で進むので、同じ命令からは必ず同じ結果になり、Godot なしでテストできます。
- **検証はコマンド 1 つ。** `smart verify` が、ビルド、テスト、Godot での全シナリオの実行、ルールだけを動かした結果との照合、スクリーンショットの撮影まで行います。ウィンドウは出ません。
- **エージェントが、作ったものを目で確かめられる。** `smart film` は動きを 1 枚の一覧にし、`smart photo` は決めた視点から写真を撮って描画の重さを測り、`smart pace` は画面が止まる所を探します。
- **エディタのファイルが無い。** 場面はコードで組み立てます。Godot のプロジェクトファイルは自動で生成され、コミットしません。
- **3D モデルと質感もコードで書ける。** モデルは Three.js で書き、質感は計算で描きます。変換と下見の画像は `smart` が作ります。
- **よく使う部品がある。** タイトル・ポーズ・設定・セーブの画面、3D の音、キャラクターの移動、カメラ、昼の光、水、アニメ調の見た目、歩いて走って表情を変える人物。

## 必要なもの

- Windows。ほかの OS にはまだ対応していません。
- [.NET 10 の SDK](https://dotnet.microsoft.com/ja-jp/download) と [PowerShell 7](https://learn.microsoft.com/ja-jp/powershell/scripting/install/installing-powershell-on-windows)
- [Node.js](https://nodejs.org) 22.15 以降。コードで書いたモデルと質感に使います（3D の雛形で要ります）
- [ffmpeg](https://ffmpeg.org)。コードで書いた質感と、m4a など Godot が読めない音を使うときだけ要ります

書き出したゲームを遊ぶ人には、どれも要りません。

## 始め方

パッケージは nuget.org にはありません。このリポジトリから作ると、手元のフォルダ（`%LOCALAPPDATA%\SmartEngine\feed`）に入ります。

```powershell
git clone https://github.com/bankai-tensei/SmartEngine.git
```

```powershell
cd SmartEngine
```

```powershell
pwsh tools/pack.ps1
```

```powershell
dotnet tool install -g SmartEngine.Tool --add-source "$env:LOCALAPPDATA\SmartEngine\feed"
```

Godot 本体と書き出しテンプレートを取得します。PC ごとに 1 回だけです。

```powershell
smart setup --templates
```

あとは好きな場所にゲームを作ります（2D なら `--3d` を外します）。

```powershell
smart new MyGame --3d
```

```powershell
cd MyGame
```

```powershell
dotnet tool restore
```

```powershell
dotnet smart verify
```

```powershell
dotnet smart run
```

このフォルダをコーディングエージェントで開き、作りたいものを伝えてください。中の `CLAUDE.md` が、最初に `dotnet smart guide` を読むようエージェントに伝えます。ゲームの作り方は、すべてこのガイドにあります。

## コマンド

| コマンド | 内容 |
|---|---|
| `smart new <Name> [--3d]` | ゲームを作る |
| `smart verify` | ビルドとテストをし、全シナリオを動かしてスクリーンショットを撮る |
| `smart film [scenario]` | 動きを一覧の画像と、コマ送りできるページにする |
| `smart photo [view...]` | 決めた視点から写真を撮り、描画の重さを測る |
| `smart pace [scenario]` | 本物の速さで動かし、時間のかかったコマを挙げる |
| `smart models` / `textures` / `shaders` | モデル・質感・シェーダーを作り、下見の画像を出す |
| `smart run` | 人が遊ぶためにウィンドウを開く |
| `smart export` | Windows 向けに書き出し、結果を確かめる |
| `smart guide [topic]` | そのバージョンでのゲームの作り方 |

ゲームのフォルダの中では `dotnet smart` と書くと、そのゲームが固定したバージョンが使われます。

## ドキュメント

- [Engine/Cli/guide.md](Engine/Cli/guide.md): ゲームの作り方
- [Engine/Modeling](Engine/Modeling): モデル、質感、シェーダー、アニメ調、人物のガイド
- [CLAUDE.md](CLAUDE.md): エンジン自体の構成と、開発の進め方
- [CONTRIBUTING.ja.md](CONTRIBUTING.ja.md): 参加の仕方
- [CHANGELOG.md](CHANGELOG.md)（英語）

SmartEngine は 1.0 より前なので、新しいバージョンで API が変わることがあります。ゲームは、自分で上げるまで、固定したバージョンのまま動きます。

## ライセンス

サンプルと、SampleAnime の少女「星名（せな）」も含めて、[MIT](LICENSE) です。他の人の素材と、生成 AI で作ったものは [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) に挙げています。

書き出したゲームには Godot と .NET が入るので、[それぞれのライセンス文を添えて配ってください](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html)。
