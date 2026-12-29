# 本物らしい質感と屋外の景色を作る

写真のような 3D に要るもの: 表面の質感（テクスチャ）、日差しと空、地面・水・草木、そして確かめる方法。どれもコードだけで作れる。

## 質感を作る
`textures/*.mjs` に計算で書き、`smart` が `assets/textures/` に3枚の画像（色・凹凸・陰と粗さ）と、1枚が何メートル分かの JSON を作る。必要なのは Node.js 22.15 以降と ffmpeg。
1. 書く: `textures/surfaces.mjs`
   ```js
   import { blend, fbm, field, noise, step, surface } from 'smartengine/paint';

   export default {
     plaster() {
       const n = 1024;
       const h = field(n, (u, v) => 0.002 * fbm(u, v, 7, 5) + 0.0006 * noise(u, v, 200));    // 高さ。単位はメートル
       return surface({ metres: 2, height: h, shade: (u, v, i, height, cavity) => ({
         c: blend([0.89, 0.87, 0.83], [0.75, 0.72, 0.66], step(0, 0.6, fbm(u, v, 12, 5, 3, 3))),   // 画面で見える色
         r: 0.9,                                                                               // 粗さ。0 = 鏡、1 = つや消し
       }) });
     },
   };
   ```
2. 変換して下見: `dotnet smart textures plaster`（名前を省くと全部。`_all.png` に一覧も出る）
3. `out/textures/plaster.png` を**画像として開いて見る**。2×2 に並べて光を当てた画像なので、継ぎ目と繰り返しが分かる。
- 変わったファイルだけが作り直される。`verify` でも自動で作られる。`textures/built.json` と、できた画像・`.import` はコミットする。
- 配布されている写真素材も使える。`assets/textures/` に `名前_color`・`名前_normal`・`名前_orm`（赤 = 陰、緑 = 粗さ、青 = 高さ）の名前で置き、`名前.json` に `{"metres": 実寸}` を書く。
  - **近くで見る木・漆喰・床・道路・地面は、計算で作るより写真素材のほうがずっと本物らしい。** Poly Haven（CC0）なら `Diffuse` → `_color`、`nor_gl` → `_normal`、`arm` → `_orm` にそのまま使える（木目は縦向きのものを選ぶ）。地面に混ぜる素材は、`_orm` の青に `Displacement`（高さ）を入れると、石が草の間から頭を出す。ダウンロードは人の許可を得てから行い、出どころを `CREDITS.md` に残す。
  - 色は `SurfaceLook.Tint`（地面は `TerrainOptions.Tints`）で合わせる。1 より大きくすると明るくなる。

| 名前（`smartengine/paint`） | 用途 |
|---|---|
| `noise(u, v, 細かさ)` `fbm(u, v, 細かさ, 重ねる数)` | 継ぎ目のない揺らぎ。約 -1〜1。縦の細かさを別に渡すと筋になる |
| `cells` `cracks` | 粒・石の並び、ひび割れ |
| `field(n, f)` `blur` | 1画素ずつの計算、ぼかし |
| `surface({ metres, height, shade, ao, radius })` | 高さと色から3枚を作る |
| `twig({...})` | 透明な背景に描いた葉の付いた小枝。木や茂みの板に貼る。`side` で枝分かれ、`gather: 1` で松のように枝先へ葉を集める |
| `clamp` `lerp` `step` `blend` `random` | 数値と色の補助 |

コツ: 大きなむら（数十 cm）・中くらい・細かい粒の**3段階を重ねる**。色の差は控えめにし、違いは粗さで付ける。目立つ傷やひびは繰り返しがすぐ分かるので、弱く、少なく。

## モデルに貼る
モデルでは `surface('concrete')` のように**材質の名前だけ**を付ける（`smartengine/kit`）。頂点の色は掛け合わされる。貼るのは View。
```csharp
var surfaces = new Surfaces()
    .Add("concrete", new SurfaceLook("concrete"))
    .Add("wood_x", new SurfaceLook("wood") { Grain = Grain.X })                       // 木目の向き
    .Add("leaf", new FoliageLook("leaves"))                                           // 光を透かし、風で揺れる
    .Add("glass", new StandardMaterial3D { ... });                                    // 普通の材質も混ぜられる
surfaces.Apply(root.AddModel("res://models/station.glb", position));
```
- 模様は前後左右から投影するので、モデルに UV は要らない。大きさは実寸になり、離れた場所には別の部分が出る。動く物は `Moving = true`。
- 大きなむら（`Patches`）、下からの泥はね（`Grime`）は、テクスチャを増やさずに付けられる。長い壁・道・床は `Endless = true` にすると、模様の繰り返しが見えなくなる。

## 屋外の景色（View）
```csharp
var daylight = new Daylight(world, new DaylightOptions { SunHeight = 50, SunDirection = 128, Clouds = 0.6f }, runner.Settings);   // 太陽・空・雲・照り返し・空気
world.AddTerrain(Ground.Instance, new TerrainOptions { Near = ..., Far = ..., Layers = ["turf", "dirt", "sand"], Weights = ... });
world.AddWater(centre, new WaterOptions { Level = -3, Waves = 0.3f, Ground = Ground.Instance, Sky = daylight });   // 地面を渡すと、浅瀬の色・泡・波が本当の深さに従う
world.AddMany("res://models/grass.glb", surfaces, Scatter.Places(area, 40, seed: 1, Grow), new ScatterOptions { To = 30 });
```
- **明るさ**: 日なた・日陰・室内の差は `Daylight` が目の慣れのように合わせる。昼の景色はここから始め、`Exposure` は最後に触る。
- **写真の空**: `SkyPhoto = "res://textures/sky.hdr"`（.hdr / .exr のパノラマ）。太陽の高さは写真から読み、向きは `SunDirection` に合わせて回す。写真らしい色にするには `Saturation` と `Contrast` を 1 近くまで下げる。室内が暗いときは `Bounce`（照り返しの強さ）を上げる。
- **照り返しと接地の影**: `Daylight` が標準以上の画質で、部屋や日陰に回る光（SDFGI）と、近くの物どうしの照り返しと影（SSIL）を付ける。ゲーム側ですることはない。`VoxelGI` は足さない（箱の境目に線が出て、起動が約 1 秒止まり、1〜3 ms 重くなる）。
- **水の映り込み**: `WaterOptions.Sky` に `Daylight` を渡すと、水が空を自分で映す。渡さないと映り込みがぼやけ、沖に明るさの境目の線が出る。
- **映り込み**: 室内には部屋の大きさの `ReflectionProbe`（`BoxProjection = true`, `UpdateMode = Once`）を1つ置く。同時に使えるのは 8 個まで（`game.json` の `godot` で `rendering/reflections/reflection_atlas/reflection_count` を増やせるが、64 個で約 0.5 GB のビデオメモリを使う）。
- **地面**: 高さは Core の `ITerrain`（`Height(x, z)`）に書く。同じ関数を `CharacterMotor.Step(..., terrain: ...)` に渡すと、見た目どおりの場所を歩ける。`CharacterTuning.StepHeight` を付けると階段も上る。
- **砂浜と林の地面**: `TerrainOptions.WetBelow` に水面より少し上の高さを入れると、波打ち際の砂が濡れて見える。遠くの林の地面は `Brightness` で暗くすると、木の間の地面が目立たない。
- **木**: 樹冠は一つの球にせず、10 個前後の丸い塊に分けて板を並べる。塊の上は明るく、下と隙間は暗くする。
- **岩**: 頂点をつないでから（`mergeVertices`）法線を作る。つながないと面が平らに見える。
- **草木**: `AddMany` は同じモデルを何万個でもまとめて描く。近く用と遠く用のモデルを `From` / `To` で切り替え、小さい物は `Shadows = false` にする。
- **一人称の視点**: `FirstPerson`。段差で視点が跳ねず、歩くと少し揺れる。
- **画質の設定**: `Settings = { Daylight.QualitySetting }` をメニューに足すと、遊ぶ人が「軽い・標準・きれい」を選べる。

## 見て直す
`assets/data/views.json` にカメラを並べておき、`dotnet smart photo` で全部の写真を撮る。描画に掛かった時間・三角形の数・ビデオメモリも出る。
```json
[ { "name": "platform", "at": [-13, 2.6, 1.9], "to": [6, 1.8, 0.6], "fov": 60 } ]
```
```
smart photo platform sea                    選んだ視点だけ
smart photo --scenario train                シナリオの終わりの状態で撮る
smart photo --graphics 0 --size 1920x1080   画質（0 軽い、1 標準、2 きれい）と大きさを変えて測る
```
- 60 fps には `gpu` が 16 ms 以下。重いときは、草の密度と `To`、影を落とす物の数、三角形の多いモデルの順に見直す。
- 同じ設定でも `gpu` は 1 回ごとに平均で 0.5 ms ほど揺れる（温度による）。小さな差は、変更の前と後を交互に 2 回ずつ測って比べる。
- 目の慣れは前の視点の明るさを引き継ぐ。明るさを見比べるときは、同じ視点の組み合わせで撮る。
- **遠景・人の目の高さ・足元の接写**の3種類の視点を必ず入れる。写真らしさは、足元の砂利や雑草、角の丸み、汚れで決まる。
- 近くの物は角を 3〜20 mm 丸め、同じ部品も1個ずつ色と傾きを少し変える。真っ直ぐで同じ色の物が並ぶと、すぐ CG に見える。
- 作り込んだ例: エンジンのリポジトリの `Games/SampleReal`（夏の海辺の駅）。
