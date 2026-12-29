# シェーダーを書く

シェーダーは `assets/shaders/名前.gdshader` に Godot のシェーダー言語で書く（共通の関数は `.gdshaderinc` に分けて `#include "名前.gdshaderinc"`）。
1. 書く
2. `dotnet smart shaders 名前`: コンパイルし、間違いを `assets/shaders/water.gdshader:12: メッセージ` の形で出す。1ファイルにつき最初の1つだけ出るので、直してまた実行する
3. `out/shaders/名前.png` を**画像として開いて見る**。動きが分かるように、時刻の違うコマが並ぶ
4. View で使う。`dotnet smart verify` も、変わったシェーダーがあれば最初にコンパイルして調べる

| 1行目 | 用途 | 下見 |
|---|---|---|
| `shader_type spatial;` | 3D の表面 | 球・箱・床に貼る |
| 同上で `POSITION =` を書くもの | 3D の画面全体への効果 | 奥行きのある場面に掛ける |
| `shader_type canvas_item;` | 2D の絵や UI | 絵に貼る（市松模様が見える所は透明） |
| 同上で `hint_screen_texture` を読むもの | 画面全体への効果 | 場面の絵に掛ける |
| `shader_type sky;` `particles;` `fog;` | 空、粒の動き、霧 | 場面の中に置く |

- 下見では uniform は初期値のまま。**見栄えのする初期値を書いておく。** テクスチャは真っ白になる（見出しに `no texture here` と出る）。
- `smart shaders --skip-preview` はコンパイルだけ。グラフィックカードを使わず 1 秒ほどで終わる。
- `*.gdshader.uid` は Godot が作る。`*.import` と同じくコミットする。

## 物の表面
```glsl
shader_type spatial;
uniform vec3 color : source_color = vec3(0.1, 0.55, 0.75);
uniform vec3 rim : source_color = vec3(0.6, 0.95, 1.0);
uniform float height = 0.06; // metres
varying vec3 world;

float wave(vec2 p) { return sin(p.x * 3.0 + TIME * 2.5) * sin(p.y * 2.3 - TIME * 1.7); }

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX += NORMAL * wave(world.xz) * height;
}

void fragment() {
	ALBEDO = color * (1.0 + 0.6 * wave(world.xz));
	ROUGHNESS = 0.2;
	EMISSION = rim * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
}
```
```csharp
var jelly = new ShaderMaterial { Shader = ViewKit.LoadShader("res://shaders/jelly.gdshader") };   // GD.Load は使わない（下の「間違えやすい所」）
jelly.SetShaderParameter("height", 0.1f);        // 名前を間違えても Godot は何も言わない
mesh.MaterialOverride = jelly;
```

## 画面全体への効果: ScreenEffect
ゲームの絵全体に掛かり、HUD とメニューには掛からない。`Build` の中で作れば、ロードややり直しのときに View と一緒に消える。`smart photo` と `film` にも写る。
```csharp
var hurt = new ScreenEffect(root, "res://shaders/hurt.gdshader") { Strength = 0 };
sim.Events.Subscribe<Damaged>(_ => { hurt.Strength = 1; hurt.FadeTo(0, 0.8); });   // 秒。ポーズ中は止まる
hurt.Set("color", Colors.Purple);                // 無い名前は例外になる
hurt.Remove(fadeSeconds: 1);
```
`Strength` はシェーダーの `uniform float strength` に入る（効き目をどう弱めるかはシェーダーに書く）。0 の間は描かないので、重さも無い。

**canvas_item**: できあがった絵を読んで描き直す。色の変化・ぼかし・ゆがみ向き。2D でも 3D でも使える。
```glsl
shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
uniform float strength = 1.0;
uniform vec3 color : source_color = vec3(0.9, 0.1, 0.05);

void fragment() {
	vec2 uv = SCREEN_UV + vec2(sin(SCREEN_UV.y * 30.0 + TIME * 5.0), 0.0) * 0.004 * strength;
	float edge = smoothstep(0.35, 0.8, distance(SCREEN_UV, vec2(0.5)));
	COLOR = vec4(mix(texture(screen, uv).rgb, color, edge * strength), 1.0);
}
```

**spatial**: 3D の場面の最後に描く。奥行きと面の向きも読めるので、輪郭線・もや・光の筋・水中向き。`vertex()` の1行は必ず書く。
```glsl
shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled, depth_test_disabled, depth_draw_never;
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform sampler2D normal_map : hint_normal_roughness_texture, repeat_disable, filter_nearest;
uniform float strength = 1.0;
uniform vec3 color : source_color = vec3(0.12, 0.1, 0.25);
uniform vec3 haze : source_color = vec3(0.75, 0.87, 1.0);

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0); // over the whole picture
}

float metres(vec2 uv, mat4 inverse_projection) { // distance from the camera
	vec4 p = inverse_projection * vec4(uv * 2.0 - 1.0, texture(depth_map, uv).r, 1.0);
	return -p.z / p.w;
}

void fragment() {
	vec2 px = 1.5 / VIEWPORT_SIZE;
	float here = metres(SCREEN_UV, INV_PROJECTION_MATRIX), line = 0.0;
	vec3 normal = texture(normal_map, SCREEN_UV).xyz * 2.0 - 1.0;
	for (int i = 0; i < 2; i++) {
		vec2 to = i == 0 ? vec2(px.x, 0.0) : vec2(0.0, px.y);
		float bend = abs(metres(SCREEN_UV + to, INV_PROJECTION_MATRIX) + metres(SCREEN_UV - to, INV_PROJECTION_MATRIX) - 2.0 * here);
		line = max(line, smoothstep(0.02, 0.06, bend / here));
		line = max(line, smoothstep(0.3, 0.6, distance(normal, texture(normal_map, SCREEN_UV + to).xyz * 2.0 - 1.0)));
	}
	float far = 0.8 * smoothstep(8.0, 60.0, here);
	ALBEDO = mix(haze, color, line * (1.0 - far));
	ALPHA = max(line * (1.0 - far), far) * strength;
}
```
- 掛かる順は、spatial → canvas_item。同じ種類の中では、コンストラクターの `order` が小さいものが先。canvas_item の `order` はキャンバスの層の番号で、`AddHud` の 10 より小さくする（標準は 5）。
- 同じ世界を映す別のカメラ（地図など）に掛けたくないときは、そのカメラの `CullMask` から層 `ScreenEffect.VisualLayer` を外す。

## 間違えやすい所
- **spatial の画面効果では、画面を読んで描き直さず、`ALPHA` で重ねる。** spatial の `hint_screen_texture` には不透明な物しか写っていない。描き直すと、水・ガラス・粒が消える（下見の青い玉で分かる）。描き直す効果は canvas_item で書く。
- **奥行きは逆向き**: Godot 4.3 から、近い = 1、遠い = 0。生の値で比べず、上の `metres()` のように距離に直す。古い解説にある `POSITION = vec4(VERTEX.xy, 0.0, 1.0)` は一番奥の意味になる。
- `INV_PROJECTION_MATRIX`・`SCREEN_UV`・`NORMAL` などは、自作の関数の中では使えない。引数で渡す。`TIME` はどこでも使える。
- 奥行きと面の向き（`hint_depth_texture`、`hint_normal_roughness_texture`）は spatial だけで読める。
- **色の単位が違う**: spatial は光の量（リニア。1 を超える）、canvas_item は画面の色（sRGB。0〜1）。色の uniform には必ず `: source_color` を付ける。同じ計算でも、2つで見た目が変わる。
- 小数には `.0` を付ける（`float a = 1;` はエラー）。
- 頂点を法線の向きに動かすと、箱のように角の立ったモデルは角が割れる。細かく分割した面でないと、曲がりもしない。
- `TIME` はポーズ中も進む。止めたいときは、`Render` で時間を自分の uniform に渡す。
- `#if` や `#define` の間違いは、Godot が場所を教えない。最初の `#` の行が表示される。
- シェーダーに間違いがあっても、読み込みは例外にならず、表示が崩れるだけ。必ず `smart shaders` か `verify` で確かめる。
- **遊んでいる途中で画面が止まる原因で多いのは、シェーダーのコンパイル。** 初めて描くときに起き、重いものは1秒を超える。さらに、`GD.Load` が覚えているのは使われている間だけで、使う物がすべて消えたシェーダーはやがて捨てられ、次に使うときに読み込みとコンパイルからやり直しになる（グラフィックドライバーが結果を覚えていれば 20 ms ほどで済むが、当てにできない）。**`ViewKit.LoadShader` は、一度読んだシェーダーを終了まで持ち続ける**ので、`GD.Load<Shader>` の代わりに使う（`ScreenEffect` にパスを渡したときも同じ）。初めて描くときの停止は、`runner.Warm` でロード中に済ませる（`smart guide` の「画面が止まるのを防ぐ」）。止まる所は `smart pace` で探す。
- `global uniform` は使わない。未登録でもエラーにならない。
