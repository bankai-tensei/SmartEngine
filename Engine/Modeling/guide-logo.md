# エンジンのロゴと起動アニメーション

SmartEngine のロゴ画像と、ロゴが出来上がるまでの4.6秒のアニメーション。**何もしなければゲームには出ない。** 出したいゲームだけが、下の1行を書く。

## 場所
このガイドの先頭に表示されるフォルダの中の `logo/`。バージョンごとにフォルダが変わるので、パスをコードに書かず、要るファイルをゲームの `assets/` にコピーして使う。

| ファイル | 用途 |
|---|---|
| `smart-engine.svg` | 立体のロゴ（基本）。明るい背景にも暗い背景にも置ける |
| `smart-engine-flat.svg` / `smart-engine-flat-on-dark.svg` | 平面。小さく使うとき（明るい背景用 / 暗い背景用） |
| `smart-engine-line.svg` / `smart-engine-line-on-dark.svg` | 1行。縦に余裕がないとき（明るい背景用 / 暗い背景用） |
| `smart-engine-black.svg` / `smart-engine-white.svg` | 1色だけで印刷・表示するとき |
| `png/` | 上と同じ名前の PNG（幅 2400、背景は透過）と、アニメーションの最後の絵 `splash-title.png`（1920x1080） |
| `splash.mp4` | アニメーションの動画（1080p、60 fps、音なし）。紹介用。Godot は mp4 を再生できないので、ゲームでは下の方法で流す |

## ゲームの始まりに流す
アニメーションは動画ではなく、その場で描く 3D。ファイルのコピーは要らない。2D のゲームでも使える。

タイトル画面のあるゲームは、View の `Menu` に1行足す。起動したときに流れ、終わるとタイトル画面が出る。
```csharp
public MenuOptions Menu => new()
{
    EngineSplash = true,
};
```
タイトル画面の無いゲームや、別の場面で流すとき:
```csharp
EngineSplash.Show(root, finished: () => { ... });   // root はツリーに入っているノード。終わるか飛ばされると finished が1回呼ばれる
```
- キー・クリック・ゲームパッドのボタンで飛ばせる。その入力はゲームに届かない。
- `Show` はゲームを止めない。止めたいときは `runner.Paused = true` にし、`finished` で戻す。
- 検証（verify / film / photo）と、シナリオを指定した `smart run <scenario>` では、`EngineSplash = true` でも流れない。見るときは人が `smart run` を実行する。
- 音は付いていない。
- 最初に打たれる「make a game」の文字は、PC にある等幅フォント（Cascadia Mono、無ければ Consolas）で描く。

## ゲームの画面にロゴを置く
```powershell
Copy-Item "<先頭に表示されたフォルダ>/logo/smart-engine.svg" assets/images/
```
```csharp
root.Add(new TextureRect { Texture = GD.Load<Texture2D>("res://images/smart-engine.svg") });
```
