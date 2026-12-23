# ゲームのキー設定の形式と動作

このアプリが前提にしている、ゲーム（ASIA 1.0.47615.176）の動作。「確認済み」は、書き換えた設定でゲームを動かして確かめたもの。
規則を変えるときは、先にゲームで確かめてからこの文書を直し、`InputRulesTests` の期待値にする。

## 保存

- 置き場は `%USERPROFILE%\AppData\LocalLow\bokura\<クライアント>\localsave\Env*\<アカウント>\localsave.bytes`。全体が brotli で圧縮されている
- 中は、文字列・数値・バイト列の 3 つの辞書。キー設定はバイト列の辞書の `BKRAccountInputConfigData`（MemoryPack の version tolerant 形式の `InputConfiguration`）
- `InputConfiguration.Version` がゲームの既定と同じなら、ゲームは保存の内容を検証なしに使う。既定より小さければ、起動時に利用者の変更（`PlayerBindingOverrides` にある枠）だけを新しい既定へ移して保存し直す。
  同じボタンの重複・固定（`Lock`）の枠・足した枠は、このとき失われる見込み
- 画面で変更しなければ、ゲームが保存し直してもキー設定は 1 バイトも変わらない（確認済み）

## 割り当て

- 割り当ては、場面（`ControlSchemes`）→ 操作（`ActionBindings`）→ 枠（`BindingGroup`）→ キー（`Binding`）の木で持つ
- `ElementId` の −1 は割り当て無し。0 はマウスの左ボタンなので、割り当て無しには使えない。`ModifierElementId` の 0 は修飾キー無し
- `PlaceholderFlag` は、その場面でその装置の操作を無効にする旗。既定は、メニュー画面のジャンプのように割り当てを持たせたまま立てている
- `ActionGroups` は、ゲームの設定画面で 1 つを変えると一緒に変わる操作の組。組を消すと連動も外れる（確認済み）

## 読み取るキー

- キーボードは 83 キー（英数字・F1〜F12・テンキーの数字・矢印・左右の Shift / Ctrl / Alt・Space・Esc・Tab・Enter・主な記号）。
  Insert・Delete・Home・End・PageUp・PageDown・Backspace・CapsLock・テンキーの記号は、割り当てに書いても動かない（確認済み）
- マウスのボタンと、ゲームパッドのボタンはすべて読み取る

## 発動の規則

- 同じボタンに置いた操作は、すべて発動する（確認済み）。例外は、優先度（`Priority`）の高い操作が `IsBlocking` で、その時に使える状態のとき。それより優先度の低い操作は止まる
- 修飾キー付きの割り当ては、その修飾キーが場面の組（`SchemeGroups`）で有効なときだけ発動する。有効にすれば、どのキー・ボタンでも修飾キーにできる（確認済み）
- 押している修飾キーとの組み合わせが同じボタンにあるときは、そのボタンの修飾キー無しの操作は出ない。組み合わせが無ければ、修飾キーを押していても出る（確認済み）
- 修飾キーに単独の操作もあると、組み合わせを使うたびにその操作も発動する（確認済み）
- 1 つの割り当てに付けられる修飾キーは 1 つ
- 押す操作（`InputType` が Button）に、スティックやホイールは使えない
- 通常攻撃（`ComAttack`）は、キーボードのキーでは発動しない（確認済み）。「カーソルの表示/非表示」（`MouseShowJoystick`）はゲームパッドだけで発動する

## 使われない設定

`BehaviorSettings`（デッドゾーン・長押しや 2 回押しの判定時間など）は保存に入っているが、ゲームは起動時の値を使い続け、保存の値を変えても動作は変わらない（デッドゾーンで確認済み）。

## ゲームのファイル

既定のキー設定と操作の名前は、`<ゲーム>\<クライアント>_Data\StreamingAssets\container` から読む。

- `meta.pkg` が項目の番号ごとの位置を持ち、中身は `m<番号>.pkg` にある。更新で変わった項目は `Patch\<番号>.*` に丸ごと置かれ、そちらが優先される。番号は名前から計算する（`GameContainer.Key`）
- 既定のキー設定は、Unity のアセットバンドルの中の TextAsset `inputdata`（brotli で圧縮した `InputConfiguration`）
- 操作の名前は、設定画面の表 `SetKeyboardTable` と、各言語の文 `<言語>.bytes`・`config_<言語>_pc.bytes` から作る
- インストール先は、`LocalLow\bokura\<クライアント>\Player.log` の先頭付近に Unity が書くパスから見つける
