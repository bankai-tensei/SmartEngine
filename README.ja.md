<p align="center">
  <img src="Engine/Logo/smart-engine.svg" alt="SmartEngine" width="400">
</p>

<h3 align="center">作りたいゲームを、コーディングエージェントに伝えるだけ。<br>書いて、遊んで、目で見て、不具合を直します。</h3>

<p align="center">
  <a href="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml"><img src="https://github.com/bankai-tensei/SmartEngine/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT License"></a>
  <img src="https://img.shields.io/badge/platform-Windows-555" alt="Windows">
  <img src="https://img.shields.io/badge/Godot-4.7%20.NET-478cbf" alt="Godot 4.7 .NET">
</p>

<p align="center">
  <a href="#はじめる"><b>はじめる</b></a> ·
  <a href="#サンプル">サンプル</a> ·
  <a href="Engine/Cli/guide.md">ガイド</a> ·
  <a href="README.md">English</a>
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/images/garden.webp" alt="星名（せな）がラストウェーブを告げるカットインのあと、日当たりのいい庭の花々が暗い影の列へ魔法を放つ"></td>
    <td width="50%"><img src="docs/images/platformer.webp" alt="浮島を駆け抜け、コインを集めてリフトに乗る小さなロボット"></td>
  </tr>
</table>

<p align="center"><sub>エンジン付属の <code>smart film</code> で録画した 2 つのサンプルです。エディタもシーンファイルも使わず、シーンはコードで組み立てています。</sub></p>

コーディングエージェントはコードを書くのが得意です。しかし、ゲーム開発になると行き詰まります。作業はクリックできないエディタの上で行われ、出来上がった画面も見えないからです。その結果、コンパイルは通るのに動かないゲームを渡され、人間があとから気づくことになります。

SmartEngine は、エージェントに手と目を与えます。描画・サウンド再生・エクスポートは [Godot 4](https://godotengine.org) が担います。その上の 1 つのコマンド `smart` がゲームのビルド、プレイ、画面の撮影を行い、何が問題かをエージェントが対処できる言葉で返します。

## 人間より先に不具合に気づく

冒頭のプラットフォーマー（Sample3D）で、ジャンプ力を 11 から 9 へ少し弱めてみました。コンパイルはそのまま通ります。ところがテストの中にはステージを最後までプレイするボットが組み込まれており、`smart verify` は次のような結果を返しました（抜粋）。

```text
PASS  build                                   2.7s
FAIL  test                                    3.3s  tests failed

  Failed JumpHeightDependsOnHowLongTheButtonIsHeld
    Range:  (1.89999998 - 2.29999995)
    Actual: 1.37222183

  Failed Garden_CanBeCleared
    stuck at <10.8, 3.6, -20.4> (tick 1081, health 0)
```

数値をほんの少し変えただけで、ステージはクリアできなくなりました。1 時間後に人間が気づくのではなく、エージェントが数秒のうちにそれを知り、どこで詰まったのかまで把握します。

## 作った画面を自分の目で確かめる

ジャンプの見た目が自然かどうかまではテストで判定できないため、エージェント自身が画面を見て確かめます。`smart film` はシナリオを再生し、各コマの下に時刻と起きたことを添えて 1 枚のシートに並べます。

![プラットフォーマーの開始から「STAGE CLEAR!」までを並べた 20 枚の連続画像。各コマに時刻と、Jumped、CoinCollected、Landed などのイベントが記されている](docs/images/film.jpg)

`smart photo` は指定したカメラから画面を撮影し、描画コストを計測します。`smart pace` は実速度でプレイして、処理落ちした瞬間を一覧にします。これらはいずれもウィンドウを開かずに実行されるため、そのまま作業を続けられます。

## サンプル

<table>
  <tr>
    <td width="50%"><img src="docs/images/garden-title.jpg" alt="2D サンプル「星の花園」のタイトル画面。魔法陣の前に立つ星名と、風に舞う花びら"></td>
    <td width="50%"><img src="docs/images/platformer-title.jpg" alt="3D プラットフォーマーのタイトル画面。ロボット、コイン、浮島"></td>
  </tr>
  <tr>
    <td valign="top"><b><a href="Games/Sample2D">Sample2D</a></b><br>2D タワーディフェンス「星の花園」。魔法の花を植えると、影が別の道を探して回り込みます。4 つのウェーブとボス、アニメのようなカットイン付き。</td>
    <td valign="top"><b><a href="Games/Sample3D">Sample3D</a></b><br>敵、リフト、チェックポイントを備えた 3D プラットフォーマー。3D モデルまでコードで書かれています。</td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/sena.webp" alt="ラベンダー色の長い髪の少女、星名が草原で手を振り、話し、応援する様子"></td>
    <td width="50%"><img src="docs/images/realistic.jpg" alt="夏の海辺に建つ木造の駅舎"></td>
  </tr>
  <tr>
    <td valign="top"><b><a href="Games/SampleAnime">SampleAnime</a></b><br>2 階調シェーディング、輪郭線、ジェスチャー、表情、揺れる髪。星名（せな）はエンジン付属のキャラクターで、自分のゲームにも使えます。</td>
    <td valign="top"><b><a href="Games/SampleReal">SampleReal</a></b><br>一人称視点で歩き回れる夏の海辺の駅。空、水、植物、そして写真から作ったマテリアルを備えています。</td>
  </tr>
</table>

**[Sample](Games/Sample)** は、最初に読むために作られた最小のサンプルです。

## SmartEngine の特徴

- **ゲームに欠かせない基本機能。** タイトル・ポーズ・設定・セーブ画面、3D 空間に配置できるサウンド、キャラクター移動、カメラ、ゲームパッド。各画面の見た目は自由に差し替えられます。
- **舞台となる世界。** リアル調にもアニメ調にも対応した太陽光、雲、水、地形、植物。歩き、走り、ジェスチャーをして表情を変える人物も表現できます。
- **コードから作る 3D モデルとテクスチャ。** モデルは Three.js で書き、テクスチャは計算で生成し、エージェントが確認できるようプレビューもレンダリングします。別のツールで作ったモデルもそのまま使えます。
- **毎回同じ結果になる設計。** ゲームのルールは固定ステップとシード付き乱数を用いた素の C# で書きます。だからこそ、セーブ、リプレイ、テストが確実に再現できます。
- **中身がすべて見える。** ルール側のコードは Godot に触れられず、プロジェクトファイルは自動生成されます。リポジトリにコミットするのはコード、データ、アセットだけです。
- **アップデートは自分のタイミングで。** ゲームごとに独立したフォルダを持ち、エンジンのバージョンを固定します。バージョンが変わるのは、自分で上げると決めたときだけです。

## はじめる

必要な環境は Windows、[.NET 10 SDK](https://dotnet.microsoft.com/ja-jp/download)、[PowerShell 7](https://learn.microsoft.com/ja-jp/powershell/scripting/install/installing-powershell-on-windows)、[Node.js](https://nodejs.org) 22.15 以降です。作ったゲームを遊ぶプレイヤーには、これらはいずれも不要です。

**1. エンジンをインストールします。** PC ごとに 1 回だけで済みます。最後の行で Godot をダウンロードします。

```powershell
git clone https://github.com/bankai-tensei/SmartEngine.git
cd SmartEngine
pwsh tools/pack.ps1
dotnet tool install -g SmartEngine.Tool --add-source "$env:LOCALAPPDATA\SmartEngine\feed"
smart setup --templates
```

**2. ゲームを作ります。** フォルダの場所はどこでも構いません。最初から動く小さな 3D ゲームが作られます（2D にする場合は `--3d` を省きます）。

```powershell
smart new MyGame --3d
cd MyGame
dotnet tool restore
dotnet smart run
```

**3. コーディングエージェントで `MyGame` を開き、作りたいものを伝えます。** たとえば次のように指示します。

> プレイヤーをキツネにしてください。二段ジャンプを追加して、それを使わないと進めない雪のステージも作ってください。

フォルダ内の `CLAUDE.md` がエージェントを `dotnet smart guide` へ案内し、必要な知識はすべてそこにまとまっています。お使いのエージェントが `CLAUDE.md` を自動で読まない場合は、まずそこを読むよう伝えてください。

## コマンド

| コマンド | 内容 |
|---|---|
| `smart new <Name> [--3d]` | ゲームを作成する |
| `smart verify` | ビルド・テスト・全シナリオの再生を行い、スクリーンショットを撮る |
| `smart film [scenario]` | 動きを 1 枚のシートと、コマ送り確認用のページにまとめる |
| `smart photo [view...]` | 設定したカメラから撮影し、描画コストを計測する |
| `smart pace [scenario]` | 実速度でプレイし、処理に時間がかかったフレームを一覧にする |
| `smart models` / `textures` / `shaders` | モデル・テクスチャ・シェーダーをビルドし、プレビューをレンダリングする |
| `smart run` | ウィンドウでゲームを開き、自分でプレイする |
| `smart export` | Windows 向けにエクスポートし、結果を確認する |
| `smart guide [topic]` | このバージョンでのゲームの書き方を案内する |

ゲームフォルダの中では `dotnet smart` と書くことで、そのゲームが固定しているバージョンを使えます。

## 知っておきたいこと

- **現時点では Windows のみ対応。** 開発もエクスポートも Windows 専用です。
- **バージョン 1.0 未満。** 新しいバージョンで API が変わる可能性があります。作成したゲームは固定したバージョンのまま維持されます。
- **ガイドは日本語です。** コード内のコメントは英語で書かれています。
- [ffmpeg](https://ffmpeg.org) は、コードで生成するテクスチャや、m4a など Godot が直接読み込めない音声ファイルを扱う場合にのみ必要です。

## さらに詳しく

- [Engine/Cli/guide.md](Engine/Cli/guide.md)：ゲームの作り方
- [Engine/Modeling](Engine/Modeling)：モデル、テクスチャ、シェーダー、アニメ調表現、キャラクター
- [CLAUDE.md](CLAUDE.md)：エンジン本体の仕組み
- [CONTRIBUTING.ja.md](CONTRIBUTING.ja.md)、[CHANGELOG.md](CHANGELOG.md)、[SECURITY.md](SECURITY.md)

## ライセンス

[MIT](LICENSE) ライセンスです（サンプルと星名も含みます）。外部の素材や生成 AI で作成したものは、[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) に記載しています。

エクスポートしたゲームには Godot と .NET が含まれるため、[それぞれのライセンス文書を同梱してください](https://docs.godotengine.org/en/stable/about/complying_with_licenses.html)。
