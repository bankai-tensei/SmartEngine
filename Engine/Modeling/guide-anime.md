# アニメ調の見た目を作る

影の境目がはっきりした2色の塗り、輪郭線、縁の光、顔だけ別に描く影で、最近のアニメ調のゲームのように見せる。`Daylight` の `Anime` と `ToonLook` を一緒に使う。写実的な景色に人物だけを立たせるなら「写実的な景色に立たせる」を見る。

## 骨の入った人のモデルを使う（ToonCharacter）
AI のモデル生成（Meshy など）や配布モデルの `.fbx` / `.glb` を `assets/models/` に置き、View で読む。**顔・髪・服が1つのメッシュと1枚のテクスチャになっていてもよい。** 使ってよい条件はモデルごとに確かめる。
```csharp
var daylight = new Daylight(world, new DaylightOptions { Anime = true, SunHeight = 46, SunDirection = 60 }, runner.Settings);
var hero = world.Add(new Node3D());
var character = ToonCharacter.Add(hero, "res://models/traveler.fbx", new ToonCharacterOptions
{
    Hair = ToonLook.Hair with { Tint = new Color(1.05f, 1.04f, 1.03f) },     // 部位ごとに色や影を変える
    Cloth = ToonLook.Cloth with { Tint = new Color(1.2f, 1.2f, 1.4f) },
});
var motion = new HumanMotion(character.Rig);
// Render の中で毎フレーム
hero.Position = ...; hero.Rotation = new Vector3(0, facing, 0);
motion.Update(seconds, speed, onGround, risingSpeed, facing);
character.Update(seconds);                                                    // 揺れと表情。必ず motion のあと
```
**モデルの隣に `traveler.toon.json` を置く**（中身は `{}` でよい）。下の仕分けを `smart` が前もって済ませ、結果を `traveler.toon.res` に書く（自動で作り直されるので、コミットしない）。置かないと、最初に登場する瞬間にゲームが止まる（約28万三角形で 1.5 秒）。
途中で登場する人物は、数秒前に `ToonCharacter.Preload("res://models/traveler.fbx")` を呼ぶと、モデルの読み込みも裏で済む。

自動ですること:
- 向きを -Z にそろえ、色と場所から **顔・肌・髪・服** に分ける
- 法線をならし、影の境目をきれいにする。テクスチャの切れ端の色の汚れは、周りの色で埋める
- 顔の影を頭の骨の向きに合わせて描く
- 左右の足の骨に引っぱられて伸びる靴や脚を直す

`HumanMotion` は、アニメーションの無いモデルを骨から計算して動かす（立つ・歩く・走る・跳ぶ・落ちる）。歩幅は脚の長さと速さに合う。走りは人の動きから起こした軽い走りで、3.5〜4.5 m/s が自然に見える（速すぎると、足だけがせかせか動く）。ポーズを自分で作るときは `character.Rig.Pose(...)`。
- **ひざをつく**: `Rig.Kneeling`（ももを上げる角度。脚の長さから計算する）を使うと、ひざが浮いたり地面に埋まったりしない。使い方は `HumanRig.Kneeling` の説明にある。
- **腕を真上へ上げると肩がつぶれるモデル**: 腕の骨と同じ親の下に `LeftArmHalf` / `RightArmHalf` という骨を足し、肩の付け根の頂点を割り当てる。腕の半分だけ自動で回る。

モデルにアニメーションが入っているなら、`AnimationPlayer` を再生して `HumanMotion` は使わない。

## 身ぶり・視線・指・揺れ・表情
```csharp
float takes = motion.Play(HumanGesture.Wave);   // 1回だけ身ぶりをする。かかる秒数を返す
motion.LookAt = camera.GlobalPosition;           // 目線の先。首と胸が回る。null で正面。背中側は無視される
motion.Idle = HumanIdle.CrossedArms;             // 何もしていないときの立ち方・座り方
if (character.Face is { } face) face.Mood = HumanMood.Smile;     // 絵が無いモデルでは Face は null
motion.Talking = face.Talking = true;            // 話す間だけ。首が少し動き、口がぱくぱくする
character.Sway.Wind = new Vector3(0.3f, 0, 0);   // 風（1 で強い風）
```
どれもアニメーションのデータは要らない。使う例は `Games/SampleAnime/View/Sena.cs`。

- **身ぶり** `HumanGesture`: Talk, Nod, Shake, Bow, Point, Think, Surprise, Laugh, Cheer, Wave, Sad, Angry, Kneel, Pet, Throw。**立ち方** `HumanIdle`: Stand, CrossedArms, Hold（両手で物を持つ）, Sit（ひざの高さの椅子）。
- **指**: 指の骨（Mixamo・Unreal・VRM の名前）があれば、身ぶりに合わせて動く。自分で決めるなら `Rig.Hands(HandShape.Grip, HandShape.Rest)`。握ったときに指先が手のひらを突き抜けるモデルは、`.toon.json` の `hands` に、その形の角度を 17 個書いて直す（`{ "hands": { "fist": [...] } }`。順番は `HandBones.cs` の説明にある）。
- **揺れ**: 骨の名前に Hair か Tail、Skirt・Coat・Cape、Sleeve が入っていれば、髪・布・袖として揺れる。頭や腰から下へつなげた列にする（`Hair1x1` → `Hair1x2` → …）。スカートは 2〜4 本、腰までの長い髪は 6〜7 本。髪の骨が少ないと、途中で折れて下半分だけが揺れて見える。いちばん上の骨は、肩ではなく後頭部に置く。髪は背中に、スカートは脚にめり込まない。座らせるときは `Sway.Seat` に座面の高さを入れる。

### 表情の絵を作る
モデルにモーフや顔の骨が無くてもよい。目・眉・口だけを描いた絵を、正面から顔に重ねる。まばたきと口の動きは自動。
1. モデルの隣に `<名前>.toon.json` を置いて `smart photo` か `smart verify` を実行すると、`out/characters/<名前>_face.png` に、髪を外した顔の正面の絵（1700×1360）ができる。
2. その絵の上に描き、**変えた所だけを残して、残りを透明にする**。大きさは変えない。透明へは 10〜20 画素かけてぼかす。
3. ゲームのフォルダ（`assets` の外）に `faces/<名前>/<部品>_<形>.png` として置く。次の `smart` の実行で 1 枚にまとまる。

| 部品 | 形 |
|---|---|
| `eyes` | `half`（半目）と `shut`（閉じた目）がまばたき。`smile` `laugh` `serious` `surprise` `sad` `angry` `pain` |
| `brows` | `smile` `laugh` `serious` `surprise` `sad` `angry` `pain` |
| `mouth` | `a` `i` `o` `grin` が話すとき。`smile` `laugh` `serious` `surprise` `sad` `angry` `pain` |

- 無い形は、いつもの顔のままになる。最低限なら `eyes_half`、`eyes_shut`、`mouth_a`、`mouth_i`、`mouth_o` だけでも、まばたきと会話ができる。
- **眉を動かすなら、`brows_calm` も要る。** モデルに描かれた眉を、同じ場所の絵で毎回覆うため。どの眉の絵も、元の眉を肌の色で消した上に描き、不透明な範囲を全部の眉で同じにする（切り替えたとき、前の眉がはみ出して残るのを防ぐ）。
- `eyes_calm` と `mouth_calm` も置くと、いつもの目と口が、モデルのテクスチャより高い解像度になる。
- 絵を AI に描かせるとき: 「目・眉・口だけを変えて、ほかは1画素も変えない」と頼み、返ってきた絵を元の絵に重ね直してから（数画素ずれる）、差のある所だけを切り抜く。

### うまくいかないとき
- **部位の分け方を見る**: `ShowParts = true` で、顔が赤、肌が黄、髪が緑、服が青になる。髪と肌の色が近いモデルほど間違えやすい。
- **顔の影がずれる**: `Nose` と `Chin` に鼻先とあご先の位置（モデルの中の座標、m、正面は -Z）を入れる。`.toon.json` があるときは、そちらに `{ "nose": [0, 1.5, -0.12], "chin": [0, 1.43, -0.09], "roundHair": 0.45 }` と書く（要るものだけ）。
- **`has no bone for ...`**: 骨の名前が知らない形。Meshy・Mixamo・Unreal・VRM の名前に合わせる。
- **瞳がぼやけて使えない**: 瞳は元の絵のまま見せる。`Eyes = 0.9` で、くっきり描き直せる（元の絵より明るい色になる。見つけられるのは、肌より青い・灰色寄りの瞳だけ）。
- 直せないもの: 襟元などテクスチャに描かれた形の崩れ。

## 写実的な景色に立たせる
`Daylight` を `Anime` なしで使うと、映画のような色づくり（AgX）で中間の色が明るくなり、人物の肌が白く、髪の色が別の色に見える。`Drawn` を使うと、元の絵の色に近いまま見える。
```csharp
var character = ToonCharacter.Add(hero, "res://models/traveler.fbx", ToonCharacterOptions.Drawn);
```
- 光と影が描き込まれた絵のためのもの（AI のモデル生成の多く）。立体の影を付けず、1枚の絵のように全体を同じ明るさで照らす。家や木の影は落ちる。日の当たらない側は、ごく薄く色が付く（`Shade`）。
- 色は自動で補正する。`Daylight` を使わず自分で `Environment` を作ったら、`Toon.FitTo(environment)` と `Toon.ToSun` で知らせる。
- 部位ごとに変えるときは `ToonCharacterOptions.Drawn with { Hair = ToonCharacterOptions.Drawn.Hair with { ... } }`。小物は `Surfaces` に `ToonLook.Cloth with { Drawn = true, Shade = 薄い色 }`。
- 暗い部屋では周りと一緒に暗くなる。顔をもっと明るく見せたいときは `Glow` を 0.2〜0.3 にする。

## 自分で作ったモデルや小物に使う
kit で `toon('cloth')` のように名前だけのマテリアルを付け、View で見た目を決める。`toon` は、角の立った形でも輪郭線が割れないための情報をモデルに入れる。
```csharp
var surfaces = new Surfaces()
    .Add("cloth", ToonLook.Cloth).Add("metal", ToonLook.Metal)
    .Add("rock", ToonLook.Cloth with { Outline = 0, Rim = 0 })                 // 背景には線を付けない
    .Add("leaf", new FoliageLook("leafage") { Shade = new Color(0.56f, 0.78f, 0.74f) })
    .Add("*", ToonLook.Cloth);                                                // 残り全部
surfaces.Apply(node);
```
頭が独立したノードなら `ToonLook.Face` も使える（そのノードの -Z が正面）。地面は `TerrainOptions.Shade` で同じ2色の塗りになる。

| ToonLook | 意味 |
|---|---|
| `Tint` | 元の色に掛ける |
| `Shade` / `Edge` / `EdgeWidth` | 影の色 / 境目の帯の色 / その幅。灰色にせず、肌は暖色、服は青や紫へ寄せる |
| `ShadeFrom` / `Softness` | 影の始まる所 / 境目のぼかし |
| `Outline` / `OutlineColor` / `OutlineBehind` | 線の太さ（m）/ 色（元の色に掛ける）/ 大きくすると内側の細かい線が消える |
| `Rim` / `RimLight` | 縁の光の幅（m）/ 強さ |
| `Shine` / `Gloss` | 髪の天使の輪 / 金属のしま模様の反射 |
| `Drawn` | 光と影が描き込まれた絵を、そのまま見せる。縁の光・つや・顔の影は使わない |
| `HairShadow` / `FaceShade` | 前髪が顔に落とす影の長さ / 顔の影を自分で描いたテクスチャ |

## コツ
- 正面・横・後ろの3方向から光を当てて `smart photo` で見る。`FaceShade` の境目は、光が横のときに一番目立つ。
- 背景は線なし・低めのコントラスト、人物だけに線を付けると、人物が前に出る。
- 色は `Anime = true` のとき、日なたで元の色がそのまま出る。暗く見えるときは光でなく `Tint` を上げる。
- 作った例: エンジンのリポジトリの `Games/SampleAnime`。
