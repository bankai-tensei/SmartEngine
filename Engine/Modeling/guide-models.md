# 3D モデルをコードで作る

`models/*.mjs` に Three.js でモデルを書き、`smart` が `assets/models/*.glb` に変換する。Three.js は `smart` に入っているので `npm install` は要らない。必要なのは Node.js 22.15 以降だけ。

## 進め方
1. 書く: `models/props.mjs`
   ```js
   import { Parts, box, rod, mix, clip } from 'smartengine/kit';

   function lamp() {
     const parts = new Parts();
     parts.add(rod(0.05, 0.07, 1.6), 0x5d566b, { at: [0, 0.8, 0] });
     parts.add(box(0.3, 0.3, 0.3), (p) => mix(0xffb515, 0xfff0b0, p.y - 1.5), { at: [0, 1.7, 0] });
     return parts.build('body');
   }

   export default { lamp };   // 名前 → モデルを返す関数。lamp.glb になる
   ```
2. 変換して下見: `dotnet smart models lamp`（名前を省くと全部。`_all.png` に一覧も出る）
3. `out/models/lamp.png` を**画像として開いて見る**。大きい斜め・前後左右・上下と、アニメーションを6コマずつ並べた画像。直してまた 2 へ。
4. 表示: `parent.AddModel("res://models/lamp.glb", position)`

```
smart models --try sketch.mjs    試し描き。out/models にだけ作り、assets は変えない
smart models --skip-preview      変換だけ
smart models --view              人が見る用のウィンドウ。.glb が変わると自動で読み直す。AI は実行しない
```
- 下見はゲームのコードを使わないので、ゲームがまだ動かなくても見られる。よそで手に入れた `.glb` も `assets/models/` に置けば見られる。
- `verify` も毎回モデルを変換する。Node.js が無い PC では、コミットされた `.glb` をそのまま使う。`.glb` と `.glb.import` はコミットする。
- `export default` の無いファイルは、ほかのファイルから import する部品置き場として使える。

## 決まり
- 単位はメートル、上は +Y、**正面は -Z**。
- 原点は置くときに楽な位置にする。キャラクターや小物は底の中心、足場は上面の中心、拾う物は中心。
- 当たり判定の大きさは `assets/data` の JSON に置き、ルールと `data('pieces.json')` の両方で読む。数値を2か所に書かない。
- 関数は `Object3D`、または `[Object3D, クリップの配列]` を返す。kit を使わない素の Three.js（骨入りの `SkinnedMesh` も）でもよい。マテリアルは `MeshStandardMaterial` を使う。
- 乱数は `random(seed)`。`Math.random` だと変換のたびに `.glb` が変わる。
- 次のものは失敗か警告になる: 数値でない座標、存在しない部品を動かすクリップ、面が裏返った閉じた形、同じ名前のモデル。

## kit（`smartengine/kit`）
| 名前 | 用途 |
|---|---|
| `new Parts().add(形, 色, { at, turn, scale, flat, material }).build(名前, 位置)` | 色を塗った形を、マテリアルごとに1つのメッシュへまとめる。色は数値か `(位置, 法線) => 色`。`flat` はカクカクした面。`scale: [-1, 1, 1]` で左右反転 |
| `box` `ball` `rod` `lathe` | 角の丸い箱、球、円柱・円すい台、回転体 |
| `smooth(点)` | 点を通る滑らかな曲線。`lathe(smooth([...]))` で壺・きのこ・胴体など |
| `outline` + `loft` | 角の丸い輪郭と、輪を**上から下へ**つないだ立体。島・岩・幹など |
| `blob` / `wobble` | でこぼこした塊 / 位置だけで決まる滑らかな揺らぎ（色むらや岩肌にも） |
| `matte` `glossy` `gold` `glow(色, 強さ)` | マテリアル。`glow` は View の Environment で Glow を有効にすると光って見える |
| `surface(名前, 粗さ)` | 名前だけのマテリアル。ゲームの `Surfaces` が、コンクリートや木などの本物らしい質感に差し替える（`smart guide textures`）。板張りなどは第3引数に `{ pieces: true }` を付けると、部品ごとに模様の別の場所が出る |
| `toon(名前, { map })` | アニメ調の見た目用の、名前だけのマテリアル（`smart guide anime`） |
| `strand(点, { width, thick, out })` | 曲線に沿った、先の細い帯。草の葉・リボン・髪の束 |
| `texture(幅, 高さ, (x, y) => 色)` + `textured(絵)` | ドット絵などのテクスチャ。y は上から下 |
| `clip(root, 名前, 秒, (t) => ({ 部品名: { p, r, s } }))` | 基準の姿勢からのずれで書くアニメーション。t は 0〜1。ループさせるなら t=0 と t=1 を同じ姿勢にする |
| `color` `mix(a, b, t)` `random(seed)` `data(path)` | 色、混色、乱数、`assets/data` の JSON |

中身はこのガイドの先頭に表示されるフォルダの `modeling/kit.mjs`。`three/addons/...` からは geometries・curves・modifiers・utils などを import できる。

## 見栄えのコツ
- **大きな形 → 色 → 細部**の順に作る。シルエットだけで何か分かる形にしてから細部へ進む。頭や目を大きくすると親しみやすい。
- 角は必ず少し丸める。丸みに光が乗るだけで安っぽさが消える。
- 単色で塗らない。上を明るく下を暗くする、`wobble` で色むらを付ける、の2つで画面が豊かになる。影側は黒でなく青や紫へ寄せる。
- つるつる（`glossy`）とざらざら（`matte`）を混ぜる。全部同じだと粘土に見える。
- 色数を絞り、触れるもの（コイン・敵・ゴール）は背景に無い色にする。
- 手足や頭を**別々の部品（ノード）**にすれば、骨なしで動きが付く。手足を胴体から離して浮かせると、関節を作らなくて済む。
- 動きには、伸び縮み（`s`）と、マフラーのように遅れて動く部品を足す。
- 草や花は形にまとめて入れる。三角形は小物で数百〜数千、主人公で1〜2万が目安。
- 似た物はシード違いで作る。最後に `_all.png` で並べて、大きさや色の調子がそろっているか見る。
