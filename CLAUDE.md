# SmartEngine — AI時代向けゲームエンジン基盤

## 目的
特定のゲーム用ではなく、**複数のゲームを作るための汎用基盤**。
重い部分（描画・入力・音・UI・アセット・エクスポート）は Godot 4 .NET 公式バイナリをそのまま使い、
その上に AI エージェントが「書く → 自動で検証 → 直す」を高速に回せる層を載せる。
エディタ（GUI）を前提にせず、**コードとデータだけで完結**させる。

エンジンは .NET ツール `smart`（パッケージ名 `SmartEngine.Tool`）として配る。**ゲームはこのリポジトリの外の独立したフォルダに置き**、使うエンジンのバージョンをゲームごとに固定する。

**ゲームの作り方・決まり・Core と View の要点・ハマりどころは [Engine/Cli/guide.md](Engine/Cli/guide.md) に書く**（`smart guide` で表示される。ゲーム側の AI はこれだけを読む）。このファイルにはエンジン自体の開発に要ることだけを書く。

## 判断基準（迷ったらこの順）
1. エディタ操作なしで、コードとデータだけで完結するか
2. Core が単体でテストできるか（Godot に依存していないか）
3. Godot が既に持つ機能を再実装していないか

## 役割分担
| 区分 | 内容 |
|---|---|
| Godot に任せる | 描画、カメラ、アニメーション、パーティクル、入力、オーディオ、UI（Control をコードで生成）、アセット読み込み、エクスポート。大量描画は RenderingServer 等の Server API を直接使ってよい |
| 自分で書く（Engine/Core） | 固定 tick ループ（実時間／ターン制の両モード）、命令キュー＋記録＋リプレイ、イベント配信、セーブ/ロードと設定の保存（System.Text.Json）、3D キャラクターの移動と箱の衝突（Spatial3D/）、シード付き RNG、定義データ（JSON）読み込み、シナリオ |
| Godot から借りる | 空間の重い計算。Core には `IPathfinder` / `ISpatialQuery` だけを置く。2D はグリッド A*・空間ハッシュを Core に自前実装（テストしやすいため）。3D は将来、同じインターフェースの裏で NavigationServer / PhysicsServer を呼ぶ実装を Runtime 側に置く |

## 構成
```
Engine/
  Core/        純粋C#の骨格（Godot参照禁止）。Spatial/ はインターフェース、Spatial2D/ はグリッド実装（GridMap / GridPathfinder / SpatialHash）、Spatial3D/ は走る・跳ぶキャラクター
  TestKit/     ゲームのテスト用ヘルパー（シナリオ実行、決定性・セーブ/ロード・リプレイ検証、偽の空間実装）
  Runtime/     Godot側の共通コード。ソースのままゲームに取り込まれる（サブフォルダは作らない）
               進行: GameRunner（開始・ロード・毎フレームの処理）, TurnPlayback（ターンの再生）, Harness・HarnessReport（検証モード）, ErrorLog, Film, Photos, Pace・PaceReport（実時間で動かして遅いコマを探す。Godot を使わない。Pace.cs は Tests、PaceReport.cs は Cli でもコンパイルする）, BlankPicture（一色だけの絵を見つける）, Warmup（`runner.Warm`。使う物を覆いの裏で先に描く）, RunOptions
               ロゴ: EngineSplash（起動アニメーション。ゲームが選んだときだけ）, SplashScene（中身。時刻だけで絵が決まる）, SplashLetters（字形。ロゴ画像の元でもある）
               画面: IGameView, ViewKit, Menu（機能）, StandardLook（標準の見た目）, MenuScreen（ゲームが見た目を作るための API）, MenuOptions・GameSetting・MenuTexts, ScreenEffect, PictureSheet（下見やフィルムの一覧画像）
               3D: Audio, FollowCamera / FirstPerson / ActionControls（共通の入力は LookInput）, Effects, MeshArrays
               屋外: Daylight（空は ComputedSky か PhotoSky）, Surfaces, TerrainMesh, Water, Scatter
               アニメ調: Toon, ToonCharacter（部位の分割は ToonParts・ToonSurface、前もって済ませるのは ToonPreparation・ToonFile）
               人の動き: HumanRig（骨）, HumanMotion（歩く・立ち方・視線）, HumanRun（走り。Tripo で作った人の動きのデータを1周期の曲線にしたもの。角度を手で決めると不自然になる）, HumanGestures（身ぶり）, HumanHand・HandBones（指）, HumanSway（髪・布の揺れ）, HumanFace・FaceSheet（まばたき・表情・口。絵を顔に重ねる）
  Modeling/    3D モデル作りの道具。kit.mjs（部品）、build.mjs・convert.mjs（.glb への変換と検査）、sources.mjs・png.mjs（質感と共通）、ModelViewer.cs（下見用の Godot プログラム）、guide-models.md
               質感の道具。paint.mjs（部品）、build-textures.mjs（画像への変換と下見）、guide-textures.md
               シェーダーの道具。ShaderViewer.cs（検査と下見用の Godot プログラム）、guide-shaders.md。アニメ調の説明は guide-anime.md、AI に人物を作らせるこつは guide-characters.md、ロゴの説明は guide-logo.md
    three/     同梱する Three.js（MIT）。必要な部分だけ。手で直さない。更新は tools/update-three.mjs
  Logo/        エンジンのロゴ（SVG、png/、起動アニメーションの動画）。パッケージの logo/ に入る。SVG と PNG は tools/make-logo.mjs が作るので手で直さない
  Cli/         `smart` ツール。Core・TestKit の dll、Runtime のソース、Modeling、Logo、template/、guide.md を同梱する
    Commands/        コマンド 1 つにつき 1 ファイル。オプションとの対応は Program.cs の表（GameCommands）
    GameAssets.cs    ビルド、モデル・質感・音の変換、Godot への取り込み。run / film / photo / pace / export は `Prepare`、verify は同じ部品を並列に使う
    Characters.cs    `assets/models/<名前>.toon.json` のある人物の部位を、前もって仕分ける（ゲーム自身を `--characters` で動かし、`<名前>.toon.res` を書かせる）
    Viewer.cs        モデルとシェーダーの下見用プロジェクト（.smart/viewer, .smart/shaders）
    ShaderBaker.cs   `export --bake-shaders`。書き出しの間だけ `assets/baked_shaders.tres`（全 .gdshader のマテリアル）を置き、Godot の shader baker に見つけさせる
    ProjectFiles.cs  ゲームの project.godot / boot.tscn / Main.cs / csproj / sln などを生成する。生成物の一覧はここを見る
    template/        `smart new` の雛形（__NAME__ / __LOWER__ を置換）。template3d/ は `--3d` 用
    film.html        `smart film` のページの元
    guide.md         ゲームを作る人・AI 向けのガイド
  Tests/       Engine 自身のテスト（xUnit）。層の分離の検査と Cli のテストを含む
    RuntimeCheck/  音・操作・メニュー・セーブ・水・アニメ調・画面効果を Godot の中で確かめる検証用ゲーム（起動アニメーションも）。verify.ps1 が一時フォルダにコピーして動かす
Games/         エンジンの検証用サンプル。独立したゲームと同じ形（game.json, Core, View, Tests, assets）。バージョンは固定せず、常に手元のソースを使う
  Sample/      2D。仕組みを確かめるための最小のもの
  Sample2D/    2D のタワーディフェンス「星の花園」。経路探索と空間検索を Core で使う。絵は SVG と、SampleAnime の星名・草原を撮影した画像（assets/images/CREDITS.md）
  Sample3D/    3D アクション。衝突とジャンプは Core で計算する。models/ は 3D モデルの元
  SampleReal/  写実的な屋外の景色（夏の海辺の駅、一人称）。textures/ は質感の元、`photo_` で始まるテクスチャは Poly Haven（CC0、CREDITS.md）、assets/data/views.json は写真を撮る視点
  SampleAnime/ アニメ調の草原。主役は SmartEngine の看板キャラクター「星名（せな）」assets/models/sena.glb（表情の絵は faces/sena/）。身ぶりと表情は View/Sena.cs
tools/         verify / smart / pack / make-logo（エンジン開発用のスクリプト）
README.md / README.ja.md        リポジトリの入口。英語と日本語は同じ内容にそろえる（CONTRIBUTING も同じ）
THIRD_PARTY_NOTICES.md          他の人の素材と、AI で作った素材の一覧。素材を足したら、ここと、その隣の CREDITS.md に書く
CHANGELOG.md                    バージョンごとの変更（英語）
docs/images/   README の絵。サンプルの `smart film` と `smart photo` の出力から作ったもの
.github/       CI（ビルドとテストだけ。Godot での検証は手元の verify.ps1）、issue と PR の雛形
```
Godot 本体・エクスポートテンプレート・配布用フォルダ（feed）は `%LOCALAPPDATA%\SmartEngine` に置き、全ゲームで共有する（環境変数 `SMARTENGINE_HOME` で変更可）。

## コマンド
```powershell
pwsh tools/verify.ps1                             # ★変更のたびにこれだけ実行: エンジンのテスト + Games/ の全サンプルの smart verify
                                                  #   + 2つの雛形から作った使い捨てゲーム + RuntimeCheck の smart verify（並列）
pwsh tools/smart.ps1 verify --game Games/Sample   # smart を手元のソースから実行する（verify / export / gen など）
pwsh tools/smart.ps1 verify --game <ゲームのパス>  # 未公開のエンジンの変更を、外のゲームで試す（固定バージョンを無視する）
pwsh tools/pack.ps1                               # パッケージを作って feed に公開する
```
- .NET 10 の SDK が要る（ゲームを作る側も同じ）。
- エンジンの開発には Node.js 22.15 以降（モデルと質感の変換のテスト）と ffmpeg（m4a と質感の変換のテスト）も要る。
- 描画に関わる変更は `pwsh tools/smart.ps1 photo --game Games/SampleReal` の写真と、出力される描画時間で確かめる（基準: RTX 3050 Ti Laptop、1600x900、標準の画質で gpu 17 ms 前後）。
- 初回だけ `pwsh tools/smart.ps1 setup --templates` で Godot 4.7.2 .NET とテンプレートを取得する。
- スクリーンショット（`Games/Sample/out/verify/*.png`）は Read で開いて見た目を確認する。
- **AI は `smart run` を実行しない**（画面にウィンドウが出る。人が遊ぶ用）。検証は headless か、見えない別デスクトップ（`HiddenDesktop.cs`）で行う。

## バージョンの上げ方
1. `Directory.Build.props` の `<Version>` を上げる。公開済みのバージョンは上書きしない（ゲームが固定していて、NuGet もキャッシュするため。pack.ps1 が拒否する）。
2. `CHANGELOG.md` に変更を書く。
3. `pwsh tools/verify.ps1` → `pwsh tools/pack.ps1`。
4. ゲーム側は、上げたいものだけ `dotnet tool update SmartEngine.Tool`。

ゲームのフォルダで別バージョンの `smart` を実行すると、固定されたバージョンに処理を引き継ぐ（`Program.OnGame`）。

## 層の分離ルール（テストで機械的に検査する）
- **Engine/Core・TestKit と Games/*/Core は Godot を参照しない。** 数学型は `System.Numerics`。ゲームの Core は、生成される csproj に Godot への参照が無いのでコンパイルが通らない。
- **Engine は Games を参照しない。**
- **Engine/Runtime の内部用（internal）の型は名前空間 `SmartEngine.Runtime.Internal` に置く。** ゲームと一緒にコンパイルされるため、公開の名前空間に置くとゲーム側の同名のクラスとぶつかる。
- **`.tscn` / `.tres` / `.gd` を作らない。** 例外は `smart` が生成する `assets/boot.tscn`（ノード1個）と、`export --bake-shaders` の間だけ置く `assets/baked_shaders.tres` のみ。
- **Engine/Runtime のクラスは Node/GodotObject を継承しない**（Godot はゲーム自身のアセンブリ内の Node しかスクリプトとして扱えないため）。生成される `Main : Node` が `GameRunner` を所有して駆動する。

## 検証（ハーネス）の仕組み
- `Harness`（`--harness`）: 1 フレーム = 固定 1/60 秒、入力無視。シナリオ完了（実時間: Tick >= ticks / ターン: 待ち命令なし・idle・最後の tick の描画済み）＋ `--settle-frames N`（既定10）で終了、`--max-frames N`（既定10000）で打ち切り（エラー）。
- ハーネスでは音を Dummy ドライバーで流す（鳴らさない）。セーブと設定は一時フォルダに置く。
- `--screens`: シナリオのあとにメニューの各画面を撮り、セーブ→ロードして View を作り直せるかも調べる（verify が default シナリオで 1 回だけ付ける）。`--film`: `Film.cs` が絵とイベントを集める。
- `--pace`（`smart pace`）: これだけは固定 1/60 秒でなく実時間で進む。垂直同期なし・上限 60 fps で、全コマを描画する。1 コマは `_Process` から次の `_Process` まで（描画とシェーダーのコンパイルもそのコマに入る）。遅いコマがあっても失敗にしない。
- 一色だけの絵は、レポートの `warnings` に入れる（失敗にしない）。CLI がステップの下に `warning:` で出す。判定は `BlankPicture`（全画素が最初の画素から 3/255 以内）。フィルムは 1 秒以上続いた区間だけ（全部が一色なら短くても出す）。
- レポートの `digest` が純 Core 実行（同じ tick まで）の `referenceDigest` と一致し `errors` が空なら exit 0、それ以外は 1。フレーム中の例外は捕まえて `errors` と Godot ログに出す。
- ターン制シナリオは runner が tick レートで 1 tick ずつ再生する。実行される tick は `RunUntilIdle` と同じ。

## 注意点（ハマりどころ）
- ゲームに要る設定やファイルが増えたら、雛形ではなく `ProjectFiles.cs` に足す。雛形はゲーム作成時に一度コピーされるだけで、後から直せない。
- 生成する csproj には `TargetFramework` を直接書く。Godot は csproj 本体に無いと書き換えて `.csproj.old` を残す。
- Godot のエクスポートには `project.godot` の隣に `<assembly_name>.sln` が要る。
- データ JSON をエクスポートに含めるため、`export_presets.cfg` の `include_filter="*.json"` を消さない。
- Godot のシェーダーキャッシュが無い状態で複数の描画を同時に始めると、フォルダ作成が競合してエラーになる。そのため verify は、最初の描画だけ単独で実行する（`.smart/shaders.stamp`）。
- Godot の `--import` は、新しいファイルが多いと 0xC0000005（exit -1073741819）で落ちることがある。もう一度動かすと続きから進むので、`GodotRunner.Import` がこのときだけ 1 回やり直し、出力に書く。
- Godot の shader baker は、headless だと何も言わずに何もしない。`ShaderBaker` は見えないデスクトップで書き出し、`.pck` の中身で確かめる。Godot のバージョンを上げたら `ShaderBaker.Packed`（`.pck` の形式）も確かめる。
- エンジンのシェーダーと、コードで作った `StandardMaterial3D` は焼き込まれない。焼き込みで縮むのは主に、初回の起動で最初の絵が出るまで（自作の `.gdshader` が無い Sample3D で 6.9 → 6.4 秒。大きな 3D ゲームでは約 2 秒。これは Godot 自身の分だけを焼いた 1 回ずつの測定で、自作の 86 個を焼いた分の効果は不明）。遊んでいる途中の停止は焼き込みでは無くならない。
- 初めて描くコマの停止は `runner.Warm`（`Warmup.cs`）で消す。材質の準備は画面の設定（MSAA、FSR 2、環境）ごとに行われるので、別の SubViewport でなく、ゲーム自身のカメラの前に置いて覆いで隠す。描いた物はツリーから外して持ち続ける（捨てるとシェーダーも忘れられる）。固定 1/60 秒の検証では、描かずに作るだけ。
- ゲームのシェーダーは `ViewKit.LoadShader` で読む。`GD.Load` は、使う物が消えたシェーダーを捨て、次に使うコマで読み直す。
- 描画ありで Godot のエディターを動かすと `project.godot` が書き換わり、次のコマンドが取り込みをやり直す。`ShaderBaker` は中身も日時も元に戻す。
- `smart pace --cold` は環境変数（`APPDATA`、`LOCALAPPDATA`、`__GL_SHADER_DISK_CACHE_PATH`）で空のキャッシュを使わせる。本物のキャッシュには触らない。D3D12 のドライバーのキャッシュは空にできない。
- Sample3D の足場の大きさは `assets/data/pieces.json` にあり、Core の衝突とモデル生成の両方が読む。モデルは verify が作り直す。
- Sample3D のステージや動きの数値を変えたら、`SAMPLE3D_RECORD` に `clear.json` の絶対パスを入れて `verify --skip-godot` を実行し、クリアの記録を取り直す（その回のテストは 1 件失敗する。環境変数を外してもう一度実行する）。
- Sample2D の花・影・ウェーブの数値や庭の形を変えたら、同じように `SAMPLE2D_RECORD` に `clear.json` の絶対パスを入れて `verify --skip-godot` を実行し、記録を取り直す。
- SampleReal の配置や時間の数値を変えたら、同じように `SAMPLEREAL_RECORD` に `visit.json` の絶対パスを入れて `verify --skip-godot` を実行し、記録を取り直す。
- Runtime のシェーダーは C# の文字列で持つ（`.gdshader` は置かない）。Godot で動かすまで間違いに気づけないので、直したら `smart photo` を実行する。ゲームのシェーダーは `assets/shaders/*.gdshader` に置き、verify がコンパイルして調べる（`Shaders.cs`。描画なしの Godot でも間違いが行番号付きで出る）。
- SDFGI はカメラから約 77 m で終わる。水のように後ろの絵を読む物は、その境目を拾って線が出る。`Water` は `WaterOptions.Sky` を渡すと空を自分で映し、環境光も自分で計算して避ける。
- `ToonCharacter` のメッシュは、骨と軸が違うことがある（FBX は骨が Z 上、頂点が Y 上）。位置は bind pose を通して人物の座標（-Z 正面、足元が 0）に直してから比べる。
- アニメ調の顔は、影を法線でなく「どの光の向きまで明るいか」の絵で決める。前髪の影は深度を読む重ね描きの層で付け、鼻が影を落とさないように鼻の周りを除く。
- `ToonLook.Drawn` の色の補正（`Toon.cs` の 1.2・0.7・1.45 と `BrightestDrawn`）は、SampleReal の日なた・日陰・部屋の3か所で色見本を並べて測って決めた。`Daylight` の露出や AgX の設定を変えたら測り直す。
- `VoxelGI` は試して外した（部屋が暗くなり、箱の境目に線が出て、1〜3 ms 重い）。
- 実時間のシナリオのスクリーンショットは、終わりの 3 秒だけ描画する（`Harness.DrawnSeconds`）。描画を前提に少しずつ進める処理は `RenderingServer.RenderLoopEnabled` を見る（`ComputedSky` がその例）。
- 空と雲は `ComputedSky` が最初の 24 フレームで 1 枚の絵に焼く。それまでは明るい幕で隠す。
- `smart models` の下見は、ゲームとは別の Godot プロジェクト（`.smart/viewer`、`ProjectFiles.Viewer` が生成）で動く。`.glb` を取り込みなしで直接読むため、`GenerateScene` に `removeImmutableTracks: false` が要る（無いと、動かない部品の姿勢が前のクリップから残る）。
- View はゲームの開始・ロードのたびに作り直す（`GameRunner.Begin`）。Main 直下の `Game` ノードだけがポーズで止まり、メニューと音は動き続ける。
- メニューの機能は `Menu`、標準の見た目は `StandardLook`。標準の見た目もゲーム側と同じ公開 API（`MenuScreen` / `MenuItem.Bind`）だけで作り、機能を見た目側に書かない。
- コードで作った Control を全面に広げるときは `SetAnchorsAndOffsetsPreset` を使う（`SetAnchorsPreset` は大きさを変えない）。
- .NET のバージョンは `ProjectFiles.TargetFramework` と Engine の 4 つの csproj にあり（一致をテストで検査）、`tools/smart.ps1` と `tools/verify.ps1` のパスにも入っている。Godot 4.7.2 の C# ライブラリは net8.0 向けだが、ゲームはそれより新しくできる。書き出したゲームには、ここで選んだ .NET が同梱される。

## コード規約
- コメント・識別子は英語。ドキュメント（このファイル等）は日本語。
- Core は小さく保つ。新しい抽象は、2 つ目の使い道が出てから入れる。
