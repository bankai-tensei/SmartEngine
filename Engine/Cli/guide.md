# SmartEngine でゲームを作る

描画・入力・音・UI・アセット・書き出しは Godot 4 .NET がそのまま担当し、その上に「書く → 自動で検証 → 直す」を速く回す層が載っている。
エディタは使わず、コードとデータだけで作る。
.NET 10 の SDK が要る。遊ぶ人には要らない（書き出したゲームに .NET が入る）。

## フォルダ
```
game.json                  名前、タイトル、画面サイズ、追加の Godot 設定
.config/dotnet-tools.json  使うエンジンのバージョン
Core/      ルール（純粋 C#。Godot は参照できない。数学型は System.Numerics）
View/      表示と入力（Godot のコード）
models/    3D モデルの元（Three.js）。3D を使うゲームだけ
textures/  表面の質感の元（計算で描く）。写実的な 3D だけ
Tests/     xUnit テスト。assets/data が出力先の data/ にコピーされる
assets/    Godot の res://。画像・音（sounds/）・データ
  shaders/*.gdshader       自作のシェーダー
  data/scenarios/*.json    シナリオ。テストと Godot の検証が同じファイルを読む
```
- 必須のクラスは `<Name>.Core.<Name>Module`（`GameModule<TState>`）と `<Name>.View.<Name>View`（`IGameView<TState>`）。
- project.godot、boot.tscn、Main.cs、csproj、sln、export_presets.cfg は `smart` が毎回生成する。**編集・コミットしない。** IDE で開くのは `.smart/<Name>.sln`。
- Godot が画像や音の横に作る `*.import` はコミットする。

### game.json
```json
{
  "name": "Tactics",
  "title": "Tactics",
  "window": { "width": 960, "height": 540 },
  "godot": { "display/window/stretch/mode": "canvas_items" }
}
```
`godot` には project.godot の設定を「セクション/名前」で書く（値は文字列・数値・真偽値）。
描画の重い 3D ゲームで verify が時間切れになるときは、`"verify": { "seconds": 400, "parallel": 2 }` を足す。`seconds` は1つのシナリオにかけてよい時間（既定 180。film・photo・pace・export にも効く）、`parallel` は同時に動かす本数（既定は CPU に合わせて最大 4）。まず `parallel` を減らす。同時に描くほど1本ずつが遅くなる。
NuGet パッケージの追加やコンパイラ設定の変更は、game.json の隣に `Directory.Build.props` を置いて行う。

## コマンド
```
dotnet tool restore             clone した直後に1回
dotnet smart verify             ★変更のたびに実行。ビルド → テスト → 全シナリオを Godot で実行 + スクリーンショット
dotnet smart verify --skip-screenshots    描画なし
dotnet smart verify --skip-godot          ビルドとテストだけ
dotnet smart film [scenario]    動きの確認。コマを並べた画像と、コマ送りできるページを作る（out/film/）
dotnet smart export             Windows 向けに書き出し、書き出した exe も検証する（out/export/）
dotnet smart export --bake-shaders        シェーダーを前もって変換して入れる。配布するときに付ける（下の説明）
dotnet smart models [名前]      3D モデルを変換して下見の画像を作る（out/models/）
dotnet smart textures [名前]    表面の質感（色・凹凸・粗さ）を作って下見の画像を作る（out/textures/）
dotnet smart shaders [名前]     シェーダーの間違いを行番号付きで出し、下見の画像を作る（out/shaders/）
dotnet smart photo [視点]       決めた視点から写真を撮り、描画の重さも測る（out/photo/）
dotnet smart pace [scenario]    シナリオを本物の速さで動かし、画面が止まった所を探す（out/pace/）
dotnet smart run                人が遊ぶ用にウィンドウを開く（タイトル画面から）。AI は実行しない
dotnet smart run <scenario>     同上。タイトルを出さず、そのシナリオから始める
dotnet smart setup --templates  Godot 本体と書き出しテンプレートを取得（PC ごとに1回）
dotnet tool update SmartEngine.Tool       エンジンのバージョンを上げる
```
- verify は失敗したステップを理由付きで表示し、失敗があれば exit 1。スクリーンショットは `out/verify/<scenario>.png`。画像を開いて見た目も確認する。
- メニューのあるゲームでは、タイトル・ポーズ・設定・セーブの画面も `out/verify/screen-*.png` に写り、セーブして読み直した状態で View を作れるかも検査される。
- スクリーンショットはシナリオの最後の1枚。実時間のシナリオは終わりの3秒だけを描画するので、長くても遅くならない。途中の絵は `film` で見る。
- `warning:` の行は、失敗ではないが見てほしいこと。画面が1色だけの絵（スクリーンショット・メニュー・写真・フィルム）に付く。暗転のように意図したものなら、そのままでよい。そうでなければ、何も表示できていない。
- 検証中にウィンドウは出ず、音も鳴らない（描画は見えない別デスクトップで行う）。
- `export --bake-shaders` は、遊ぶ人が初めて起動したときのシェーダーの変換を、書き出すときに済ませる。書き出しに時間がかかり、ファイルも大きくなる（自作のシェーダーが無いサンプルで 2〜3 MB、約 80 個ある 3D ゲームで約 40 MB）。グラフィックボードが要る。
  - 入るもの: Godot 自身のシェーダー、`assets/shaders/` の全部の `.gdshader`、取り込んだモデル（.glb など）のマテリアル。
  - 入らないもの: コードで作った `StandardMaterial3D` と、エンジンのシェーダー（`Surfaces`・`Toon`・`Water`・`ComputedSky` など）。これらは今までどおり初回に変換される。
  - 効くのは主に、初回の起動で最初の絵が出るまで。自作のシェーダーが無い Sample3D で 6.9 → 6.4 秒、大きな 3D ゲームで約 8〜9 → 6〜7 秒（後者は Godot 自身のシェーダーだけを焼いた場合。1回ずつの測定なので目安）。自作のシェーダーも焼くとさらに何秒縮むかは、測れていない。
  - **遊んでいる途中の停止は、これだけでは無くならない。** 初めて描くときに、グラフィックドライバーの処理が残るため。止まる物は `runner.Warm` で先に描いておく（「画面が止まるのを防ぐ」）。
  - 自分のゲームでの効果は、付けた場合と付けない場合を `smart pace --exported --cold` で3回ずつ測って比べる。

## 守ること
- **View にルールを書かない。** View は状態を読んで描き、入力を命令に変換して `sim.Submit` するだけ。状態を直接書き換えない。
- **`.tscn` / `.tres` / `.gd` を作らない。** ノードや UI はコードかデータから生成する（verify が検査する）。
- **ルール内の乱数は `SimContext.Rng` だけ。** `System.Random`・時刻・`Dictionary` の列挙順など、再現性を壊すものに結果を依存させない。
- **状態に `Dictionary` / `HashSet` を入れない。** JSON の並び順が変わり、ダイジェストが一致しなくなる。`List` か `SortedDictionary` を使う。
- 状態は `TState` にだけ持つ。ルールのオブジェクトに持たせるとセーブされない。
- 不正な命令は例外にせず、拒否イベントを出して無視する。
- ルールの中から命令を `Submit` する場合は `Tick + 1` 以降を指定する。

## 機能追加の手順
1. **命令**: `Core/` に `record XxxCommand(...) : ICommand` を追加し、`GameModule.RegisterTypes` で `types.Command<XxxCommand>("xxx")` と登録する。
2. **ルール**: `IGameRules.Apply` で命令を解釈し、`Step` で時間経過を進める。
3. **イベント**: 起きたことを `record XxxHappened(...) : IGameEvent` として `ctx.Emit` し、`types.Event<...>("...")` で登録する。
4. **テスト**: 命令列を流して N tick 後の状態とイベントを確かめる。シナリオを `assets/data/scenarios/` に置けば、テストと Godot の検証の両方で使える。決定性・セーブ/ロード・リプレイは `SimTest.Assert*` で確かめる。
5. **表示**: View で状態を読んで描き、イベントを購読して演出や音を出す。
6. **検証**: `dotnet smart verify` を通し、スクリーンショットを見てから報告する。動きを変えたら `dotnet smart film` の `sheet.png` も見る。

## Core の要点
- 1 tick の順序: BeforeTick → 命令ソース(AI)の Poll → その tick の命令を (Tick, Seq) 順に Apply → rules.Step → Tick++ → イベント配信。`Simulation<TState>.Tick` は完了した tick 数＝次に実行する tick 番号。
- 実時間モード: `Advance(秒)` で tick を進め、表示は前 tick と現 tick を `Alpha` で補間する。
- ターン制モード: 命令を `Submit` して `RunUntilIdle()`。ルールが `IsBusy` の間は tick が進む。
- AI は `ICommandSource` として命令を出す（状態を書き換えない）。AI 用乱数は `CommandSink.Rng`。
- 経路探索・空間検索は `IPathfinder` / `ISpatialQuery`。2D グリッド用の実装（`GridMap`、`GridPathfinder`、`SpatialHash`）がある。

## View の要点
- View は、新しく始めるたび・ロードするたびに**新しいインスタンスが作られ**、前のものは `Build` に渡された `root` ごと消える。`Build` はゲームの途中の状態からも呼ばれるので、取ったコインを隠すなど、今の状態のとおりに表示する。
- `Build` でノードを作り、`Render(sim, alpha)` で毎フレーム描き、`HandleInput` で入力を命令に変える。`Build` に渡される `runner` から、シナリオ・起動オプション・データファイル・モジュールを参照できる。
- 補間: `BeforeTick` で前 tick の値を控え、`lerp(前, 現, alpha)` で描く。何も進んでいないとき alpha は 1。
- `Node` を継承したクラスは `View/` に `partial` で書き、`new` して使う。
- ターン制では、命令が入ると runner が tick レートで 1 tick ずつ再生する。結果は `RunUntilIdle` と同じ。
- シナリオの命令は、先の tick の分も最初から全部 `sim.Queue.Pending` に入っている。ターン制で「いま命令が出たか」を View が調べるときは、`Pending` や `Count` ではなく `sim.Queue.HasDue(sim.Tick)`（次に実行する tick の命令があるか）を使う。`Pending` を見ると、まだ先の命令まで「出た」ことになり、いつまでも待ち続けることがある。`HasDue` はその tick が実行されると false に戻るので、逃さず調べるなら `BeforeTick` の中で見る。
- 検証中は 1 フレーム = 固定 1/60 秒で、入力は無視される。アニメーション・Tween・`GetProcessDeltaTime()` も同じ固定時間で進むので、スクリーンショットは毎回同じになる（パーティクルは `UseFixedSeed` を付ける）。
- 入力を `Godot.Input` で直接読む場合（移動キーの押しっぱなしなど）は、`runner.Options.Harness` のときは読まない。

## 音
ファイルを `assets/sounds/` などに置き、`assets/` からの相対パスで鳴らす。形式は wav・ogg・mp3 と、m4a・aac・flac・opus・wma・aiff。
```csharp
runner.Audio.Play("sounds/coin.wav");                    // 1回。音量や高さも指定できる: volume: 0.5f, pitch: 1.1f
var wind = runner.Audio.Loop("sounds/wind.ogg", 0.4f);   // 止めるまで繰り返す
wind.Volume = 0.2f;  wind.FadeTo(0.6f, 2);  wind.Stop(fadeSeconds: 1);
runner.Audio.PlayMusic("sounds/stage1.m4a");             // 音楽。前の曲から滑らかに切り替わる。同じ曲ならそのまま続く
runner.Audio.StopMusic();

// 3D: 場所のある音。カメラから遠いほど小さく、右にあれば右から聞こえる
runner.Audio.PlayAt("sounds/explosion.wav", position);   // その場所で1回
runner.Audio.PlayOn("sounds/step.wav", enemyNode);       // 物体に付いて動く。1回
runner.Audio.LoopOn("sounds/engine.ogg", enemyNode, range: 30);   // 物体が消えるまで繰り返す。30 m で聞こえなくなる
```
- 音はルールではなく View で、イベントを購読して鳴らす: `sim.Events.Subscribe<Jumped>(e => runner.Audio.PlayAt("sounds/jump.wav", ...))`。
- 主人公自身の音・UI・音楽は場所なし（`Play`）、敵・仕掛け・環境の音は場所あり、が目安。消える物の最後の音は、物体と一緒に消えないよう `PlayAt` にする。
- 場所のある音は、タイトル画面やポーズ中は鳴らず、ゲームが動き出すと続きから鳴る。
- 音量は 0〜1。プレイヤーが設定画面で変える音量は、これとは別に自動で掛かる。
- m4a など Godot が読めない形式は、`smart` が隣に `○○.m4a.ogg` を作る。コードには元の名前（`○○.m4a`）を書き、**両方コミットする**。変換には ffmpeg が要る（`winget install Gyan.FFmpeg`）。
- mp3 は形式の都合で前後に短い無音が入ることがある。継ぎ目なく繰り返したい曲は ogg・wav・m4a にする。
- 検証では音を聴けない代わりに、鳴らしたファイルと回数が `out/verify/<scenario>.headless.json` の `sounds` に出る。ファイルが無ければ verify が失敗する。

## タイトル・ポーズ・設定・セーブ
View で `Menu` を返すと、これらの画面が付く。キーボード・マウス・ゲームパッドで操作でき、ポーズは Esc / Start。
```csharp
public MenuOptions Menu => new()
{
    Subtitle = "...", Help = "操作方法", Accent = new Color(1, 0.8f, 0.3f), Music = "sounds/title.ogg",
    Settings = { GameSetting.Slider("textSpeed", "文字の速さ"), GameSetting.Toggle("shake", "画面の揺れ", true) },   // ゲーム独自の設定
};
public string Summary(Simulation<GameState> sim) => $"ステージ {sim.State.Stage}";   // セーブ一覧に出る1行
```
背景に重ねる色は `Shade`。明るい色にすると、文字は自動で濃い色になる。3択などは `GameSetting.Choice("speed", "速さ", 1, "遅い", "普通", "速い")`（値は 0 から始まる番号）。

**見た目はゲームごとに作り込む。** 標準の画面は、何も書かなくても使えるようにした質素なもの。`Look` に「画面 → Control」の関数を渡すと、見た目だけが差し替わる。
```csharp
Look = screen => screen.Kind == MenuScreenKind.Title ? BuildTitle(screen) : null,   // null を返した画面は標準のまま

private static Control BuildTitle(MenuScreen screen)
{
    var root = new Control();                                        // 窓いっぱいに広がる。中身は自由（画像、SubViewport の 3D、演出）
    var list = root.Add(new VBoxContainer());
    foreach (var item in screen.Items)
        list.AddChild(item.Bind(new Button { Text = item.Text }));   // Bind した Control が、その項目として働く
    return root;
}
```
- **機能はエンジンが受け持つ**: ポーズ、開始、セーブとロード、設定の保存と反映、確認の質問、Esc・キー・ゲームパッドの操作、選択の移動、効果音。ゲーム側で書き直さない。
- 画面は `Title` `Pause` `Settings` `Save` `Load` `Question` `Message`。`screen.Heading` が見出しや質問の文、`screen.Items` が項目。
- `Bind` には Button のほか、自分で描く Control も渡せる。選ばれた項目 = フォーカスのある Control なので、見た目は `FocusEntered` / `FocusExited` で変える。
- 設定の項目は `item.Setting`・`item.Value`・`item.ValueText`・`item.Changed`、スライダーなら `Bind(new HSlider())`。セーブの項目は `item.Slot`・`item.Save`（空きなら null）。
- 大きさは `screen.Size(26)`（高さ 720 の画面での大きさ）で書くと、窓の大きさに合う。窓の大きさが変わると作り直されるので、登場の演出は `screen.Appearing` が true のときだけにする。
- 選べる項目に Control が無いと verify が失敗する（遊んでいるときは標準の見た目に切り替わる）。画面の外にはみ出した項目も verify で見つかる。
- 作り込んだ例: エンジンのリポジトリの `Games/Sample3D/View/MenuLook.cs`。

- ゲーム独自の設定は `runner.Settings.Get("textSpeed", 1)` / `IsOn("shake", true)` で読む。表示や操作のためのもので、ルールの結果に使わない。
- 表示の文章は、PC の言語に合わせて日本語か英語になる。変えるときは `Texts = MenuTexts.Japanese with { Start = "出発" }`。
- コードからは `runner.NewGame("stage2")`、`SaveGame("auto")`、`LoadGame("auto")`、`ShowTitle()`、`ShowPauseMenu()`、`Paused`。スロット 1〜3 が画面に並び、それ以外の名前はゲームが自由に使える。
- ポーズ中は tick が進まず、`Render` も呼ばれず、`root` の下のアニメーションや Tween も止まる。`AddHud` で作った HUD はメニューの間だけ隠れる。
- セーブと設定はプレイヤーごとのフォルダ（Godot の `user://`）に入る。検証中は一時フォルダを使い、本物には触らない。

## 動きの確認
`dotnet smart film <scenario>` は、シナリオを最後まで描画しながら撮る。
- `sheet.png`: 20 コマを時刻・tick・起きたイベント付きで並べた画像。AI はまずこれを開いて見る。
- `film.html`: 全コマをブラウザでコマ送り・スロー再生できる 1 ファイルのページ。人に見せるのにも使える。
- 速い動きは `--from 1.2 --to 1.8`（秒）で狭めると、0.05 秒ごとのコマが並ぶ。
- 1秒以上続けて1色だけの所があると、`warning:` で何秒から何秒までかを知らせる。

## 画面が止まる所の確認
verify・film・photo は、1コマに実際に何秒かかっても 1/60 秒として進める。そのため、遊ぶと 0.3 秒止まる所があっても気づけない。`dotnet smart pace <scenario>` は本物の速さ（毎秒60コマ）で全部を描き、45 ms より長くかかったコマを挙げる（シナリオが終わった1秒後まで）。演出や技を足したら、それが出るシナリオで実行する。
```
loading:  1 frame over 45 ms in the first 0.1 s, 77 ms together; the longest:
      77 ms at   0.00 s  tick 2     drawing 57 ms  MoveStarted
playing:  13.0 s, usual frame 16.7 ms, 1 frame over 45 ms, 312 ms together:
     312 ms at   4.75 s  tick 95    drawing 3 ms  UnitArrived, MoveStarted 0.90 s before
```
- 上の例は、始まって 4.75 秒、tick 95 のコマに 312 ms かかった、という意味。後ろの名前は、そのコマと直前 1 秒に起きたイベント（新しい順）。
- **`drawing` が長さのほとんど**なら、シェーダーのコンパイルか、描く物が急に増えたこと。**`drawing` が短い**なら、ゲームのコード（モデルや音の読み込み、ノードの大量生成、重い計算）。どちらも、多くは読み込み中に済ませておくと消える（下の「画面が止まるのを防ぐ」）。
- 始まりの遅いコマは `loading` に分ける。0.5 秒続けて遅いコマが無くなるまで（長くても 5 秒）。`start` は、起動してから最初の絵が出るまで。
- `--exported` は `smart export` で書き出した exe を測る。`--cold` は、コンパイル済みのシェーダーが何も無い状態で測る。遊ぶ人が初めて起動したときと同じで、いちばん厳しい。公開前に `--exported --cold` で見る。`rendering/rendering_device/driver.windows` を `d3d12` に変えたゲームでは、ドライバーの記憶を空にできず、短めに出る。
- `--over 25` のように、挙げる長さ（ms）を変えられる。全部の記録は `out/pace/<scenario>.json` の `pace`。
- 遅いコマがあっても失敗にはならない（exit 0）。失敗は、エラーやダイジェストの不一致のとき。
- **実際の時間を測るので、ほかの処理が動いていると遅いコマが混じる。** ほかの重い作業を止めて測り、2回とも同じ所に出るものを直す。

### 画面が止まるのを防ぐ
新しい材質・粒・画面効果は、初めて描くコマで止まる。重いものは1秒を超え、遊ぶ人の初回の起動でいちばん長い。`Build` の中で `runner.Warm` に「作る手順」を渡すと、始まる前に、覆いの裏で1度ずつ描いておく。
```csharp
runner.Warm("effects", [
    stage => new Effects(stage).Burst(Vector3.Zero, Colors.White, 10, 1, 0.1f, 1),   // stage はカメラの前にある Node3D。この下に作る
    stage => stage.Add(new MeshInstance3D { Mesh = new SphereMesh(), MaterialOverride = FireMaterial() }),
    stage => _ = new ScreenEffect(stage, "res://shaders/hurt.gdshader"),
]);
```
- 1コマに1つずつ描く。その間は tick が進まず、入力も届かず、タイトル画面も待つ。戦いの前など、途中で呼んでもよい。
- 同じ名前は、起動してから1回だけ行う。`Build` のたびに呼んでよい。
- 覆いは明るい無地に進みの棒。ゲームの絵にするなら `screen: () => new MyLoading(runner)` のように Control を渡し、進み具合は `runner.Warmed`（0〜1）で読む。
- 描いた物はメモリに残る（捨てるとシェーダーも忘れられるため）。同じ材質の物は1つでよい。手順の中で音は鳴らさない。
- **手順に無い物は、やはり止まる。** 足りているかは、その場面が出るシナリオを `smart pace --cold` で測って確かめる。
- verify・film・photo では、手順を一度に作って間違いだけを調べ、覆いは出ない。
- 自作のシェーダーは `ViewKit.LoadShader` で読む。`GD.Load<Shader>` で読むと、使う物が消えたときに忘れられる。

## 3D
- 新しく作るなら `smart new <Name> --3d`。走る・ジャンプ・動く床・コイン・カメラ・3D モデル・メニューまで動く状態から始まる。
- **部品**: Core の `CharacterMotor`（走る・ジャンプ・壁・動く床。箱 `IBox` との衝突）と `CharacterTuning`（速さや重力）、View の `FollowCamera`（後ろから追うカメラ）、`ActionControls`（キー・マウス・ゲームパッド）、`Effects`（粒の演出）、`node.LoopAnimation("walk")`。使い方はひな形のコードを見る。
- **モデルはコードで作れる。** `models/*.mjs` に Three.js で書き、`dotnet smart models` で `.glb` に変換して下見の画像を見る。作り方とコツは `dotnet smart guide models`。
- モデルは `.glb` を `assets/models/` に置き、`parent.AddModel("res://models/hero.glb", position)` で読み込む。頂点カラーもそのまま表示される。
- **写実的な景色**: 質感のテクスチャ、昼の空と雲、地面・水・草木、一人称の視点、画質の設定がある。作り方は `dotnet smart guide textures`。
- **アニメ調の見た目**: 2色の塗り・輪郭線・顔の影。骨の入った人のモデル（`.fbx` / `.glb`）を `ToonCharacter.Add` で読むと、部位を見分けて仕上げ、`HumanMotion` でアニメーション無しでも走らせられる。身ぶり・視線・指、髪とスカートの揺れ、まばたき・表情・話す口もある。写実的な景色に立たせることもできる。作り方は `dotnet smart guide anime`。
- **人物のモデルを AI に作らせる**: 質を落とさない頼み方と、大勢を順に作る進め方は `dotnet smart guide characters`。
- **自作のシェーダー**: `assets/shaders/*.gdshader` に書く。`ScreenEffect` で、HUD を除く画面全体にも掛けられる（2D でも使える）。書き方は `dotnet smart guide shaders`。
- **動かない面の絵だけを急に変えると、前の絵の細い線が残る**（まばたき、看板、画面、計器）。`Daylight` が使う FSR 2 が、前のコマの絵を足し合わせるため。変えた直後の 0.08 秒だけ、同じ面に同じ絵を**透ける材質**（`Transparency = Alpha`、少し手前）でもう1枚重ねると消える。透ける物は、新しいコマの絵が使われる。
- 正面は Godot に合わせて -Z にする。アニメーションは、モデルの中の `AnimationPlayer` を探して再生する。
- 衝突やジャンプなど**ゲームの結果に関わる計算は Core に書く**。Godot の物理を使うと、純粋な Core の実行と結果が一致せず verify が失敗する。
- 当たり判定の大きさはデータ JSON に置き、モデル生成のスクリプトにも同じファイルを読ませると、見た目と判定がずれない。
- `ViewKit` に `System.Numerics.Vector3` との変換（`ToGodot` / `ToNumerics`）と補間（`Lerp`）がある。

## エンジンのロゴ
SmartEngine のロゴ画像と起動アニメーションが付いている。何もしなければ出ない。
- **起動時に流す**: `Menu` に `EngineSplash = true` と書くと、タイトル画面の前に4.6秒流れる。
- **画像と動画の場所**: このガイドの先頭に表示されるフォルダの `logo/`。種類と使い方は `dotnet smart guide logo`。

## API の調べ方
このガイドの先頭に表示されるフォルダに、エンジンの一式がある。`SmartEngine.Core.xml` と `SmartEngine.TestKit.xml` が API の説明、`Runtime/*.cs` が Godot 側のソース。
