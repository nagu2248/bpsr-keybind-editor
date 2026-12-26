# CLAUDE.md — bpsr-keybind-editor

**公開リポジトリ。** 手元の環境のパス・アカウント番号・個人情報・ゲーム由来のデータを、ファイルにもコミットメッセージにも書かない（ファイルは `check.sh` が検査する）。

## プロジェクトの概要

ゲームの設定画面ではできないキー設定（同じボタンに複数の操作・画面に出ない操作・枠の追加・任意の補助キー）を、アカウントの保存 `localsave.bytes` の編集で行う Windows アプリ。C# / .NET 10。
保存の形式とゲームの側の規則は [GAME-BEHAVIOR.md](GAME-BEHAVIOR.md)。

| ディレクトリ | 内容 |
|---|---|
| `KeybindEditor.Core/` | 保存の読み書き（`LocalSave`・`InputConfigurationFormat`）・ゲームの規則（`InputRules`・`InputElements`）・プロファイル（`Profile`・`ProfileApplier`・`BindingSlots`・`ProfileStore`）・編集の状態（`EditSession`）・警告（`ConfigurationCheck`）・書き込みとバックアップ（`SaveStore`）・既定のキー設定と操作の名前（`GameData`）・表示の文（`Descriptions`）・表示の言語（`Localization`） |
| `KeybindEditor.Cli/` | `keybind-editor show / diff / apply / restore` |
| `KeybindEditor.App/` | Avalonia の画面（`MainWindow`・`EditorView`）と ViewModel。パッドは XInput で読む（`Input/`） |
| `KeybindEditor.Core/GameFiles/` | インストールされているゲームのファイルの読み取り（場所の特定 `InstalledGames`・コンテナ `GameContainer`・Unity のバンドル `UnityBundle`・設定画面の表 `KeySettingTable`・各言語の文 `GameTexts`） |
| `tests/` | xunit。ゲームの代わりに、手で書いた小さな `SampleGame` を使う。環境変数 `BPSR_GAME_FOLDER` があれば、そこにあるゲーム（ASIA）の既定で同じテストを行い、`InstalledGamesTests` も動く |

## 設計原則（変更しないこと）

- **形式を決め打ちしない** — 設定は木として全部読み、木から書き戻す。知らない欄はバイト列のまま残し、キー設定のほかの保存は 1 バイトも変えない
- **読んで書き戻した結果が元とバイト単位で一致しない保存には書き込まない**。書き込みはゲームが起動していないときだけで、必ずバックアップしてから行う
- **ゲーム由来のデータをリポジトリと exe に入れない** — 既定のキー設定と操作の名前は、利用者の PC のゲームから起動のたびに読む。表の形が変わって名前を読めないときは内部名で表示し、編集は続けられる
- **正はプロファイル**（既定との差の JSON）。ゲームの更新は重複・固定の枠・足した枠を落とすので、保存ファイルの側を正にしない
- **`PlaceholderFlag` は変えない** — その場面でそのデバイスの操作を無効にするフラグで、既定は割り当てを持たせたまま立てている。下ろすとメニュー画面でジャンプ等が動く
- **`InputRules` には GAME-BEHAVIOR.md の規則だけを書く**。規則を足すときは先にゲームで確かめて同文書に書き、テストの期待値にする
- **アプリの画面に出る文は日本語と英語を並べて書く** — C# は `Localize("…", "…")`、AXAML は `{app:Text '…', '…'}`。操作の名前はゲームの各言語の名前を使い、英語名が無いものだけ `KeybindCatalog.EnglishNames` に足す。CLI は日本語だけ
- 先行事例 BPSRControllerHelper は GPL v3 なので、コードも画像も流用しない

## 画面と README の用語

ゲーム内のキー設定画面と公式のお知らせの語を優先し、無いものは Windows アプリで一般的な語にする。説明的な言い回しを自作しない。画面の文は「です・ます」で書き、句点を付ける（ボタン・見出し・状態は体言止めで、句点を付けない）。エラーは「〜できませんでした」に原因と次の操作を続ける。英語の大文字は文頭とゲーム用語だけにする（"Discard changes"）。日本語の README は体言止めと常体で簡潔に書き、「です・ます」の説明文にしない。

| 日本語 | 英語 | 使わない語 |
|---|---|---|
| キー設定・割り当て・割り当てを解除・未割り当て | key settings・binding・unassign・unassigned | 外す・置く・空き |
| 補助キー | modifier | 修飾キー・押しながら |
| ゲームパッド・デバイス | controller・device | コントローラー・装置 |
| システム（基本・撮影・クイックホイール・釣り ほか） | context | 場面 |
| デフォルト・バージョン・アップデート | default・version・update | 既定・版・更新 |
| セーブデータ・バックアップ | save file・backup | 保存・退避 |
| 適用・再適用・復元・エクスポート・インポート・キャンセル・変更を破棄 | apply・reapply・restore・export・import・cancel・discard changes | 適用し直す・書き出す・取り込む・やめる |

## 検証ゲート（完了条件）

**`./check.sh` 通過が完了条件**（警告をエラーにした Release ビルド・`dotnet format` の差分なし・テスト）。
画面のテスト（`tests/KeybindEditor.App.Tests`）は実際のウィンドウを描画せずに操作する。`SCREENSHOT_DIR` を渡すと各場面の PNG を書くので、画面を変えたら目で見る。
ゲームのファイルの読み取りを変えたら `BPSR_GAME_FOLDER=<ゲームのフォルダー> ./check.sh` も通す。
配布する exe は `./publish.sh` が `publish/` に作る。`v1.2.0` の形のタグを送ると、GitHub Actions がテスト・ビルドして Releases に zip を置く。ゲームの中での動作はこのゲートでは確かめられない。
README は英語（`README.md`）と日本語（`README.ja.md`）を同じ内容に保つ。画面を変えたら `docs/images/` の画像も撮り直す（`BPSR_GAME_FOLDER` を渡してテストしたときの `set.png`・`en-main.png`）。
