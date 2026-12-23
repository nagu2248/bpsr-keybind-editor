# CLAUDE.md — bpsr-keybind-editor

**公開リポジトリ。** 手元の環境のパス・アカウント番号・個人情報・ゲーム由来のデータを、ファイルにもコミットメッセージにも書かない（ファイルは `check.sh` が検査する）。

## プロジェクトの概要

ゲームの設定画面ではできないキー設定（同じボタンに複数の操作・画面に出ない操作・枠の追加・任意の修飾キー）を、アカウントの保存 `localsave.bytes` の編集で行う Windows アプリ。C# / .NET 10。
保存の形式とゲームの側の規則は [GAME-BEHAVIOR.md](GAME-BEHAVIOR.md)。

| ディレクトリ | 内容 |
|---|---|
| `KeybindEditor.Core/` | 保存の読み書き（`LocalSave`・`InputConfigurationFormat`）・ゲームの規則（`InputRules`・`InputElements`）・プロファイル（`Profile`・`ProfileApplier`・`BindingSlots`・`ProfileStore`）・編集の状態（`EditSession`）・警告（`ConfigurationCheck`）・書き込みと退避（`SaveStore`）・既定のキー設定と操作の名前（`GameData`）・表示の文（`Descriptions`）・表示の言語（`Localization`） |
| `KeybindEditor.Cli/` | `keybind-editor show / diff / apply / restore` |
| `KeybindEditor.App/` | Avalonia の画面（`MainWindow`・`EditorView`）と ViewModel。パッドは XInput で読む（`Input/`） |
| `KeybindEditor.Core/GameFiles/` | インストールされているゲームのファイルの読み取り（場所の特定 `InstalledGames`・コンテナ `GameContainer`・Unity のバンドル `UnityBundle`・設定画面の表 `KeySettingTable`・各言語の文 `GameTexts`） |
| `tests/` | xunit。ゲームの代わりに、手で書いた小さな `SampleGame` を使う。環境変数 `BPSR_GAME_FOLDER` があれば、そこにあるゲーム（ASIA）の既定で同じ試験を行い、`InstalledGamesTests` も動く |

## 設計原則（変更しないこと）

- **形式を決め打ちしない** — 設定は木として全部読み、木から書き戻す。知らない欄はバイト列のまま残し、キー設定のほかの保存は 1 バイトも変えない
- **読んで書き戻した結果が元とバイト単位で一致しない保存には書き込まない**。書き込みはゲームが起動していないときだけで、必ず退避してから行う
- **ゲーム由来のデータをリポジトリと exe に入れない** — 既定のキー設定と操作の名前は、利用者の PC のゲームから起動のたびに読む。表の形が変わって名前を読めないときは内部名で表示し、編集は続けられる
- **正はプロファイル**（既定との差の JSON）。ゲームの更新は重複・固定の枠・足した枠を落とすので、保存ファイルの側を正にしない
- **`PlaceholderFlag` は変えない** — その場面でその装置の操作を無効にする旗で、既定は割り当てを持たせたまま立てている。下ろすとメニュー画面でジャンプ等が動く
- **`InputRules` には GAME-BEHAVIOR.md の規則だけを書く**。規則を足すときは先にゲームで確かめて同文書に書き、試験の期待値にする
- **アプリの画面に出る文は日本語と英語を並べて書く** — C# は `Localize("…", "…")`、AXAML は `{app:Text '…', '…'}`。操作の名前はゲームの各言語の名前を使い、英語名が無いものだけ `KeybindCatalog.EnglishNames` に足す。CLI は日本語だけ
- 先行事例 BPSRControllerHelper は GPL v3 なので、コードも画像も流用しない

## 検証ゲート（完了条件）

**`./check.sh` 通過が完了条件**（警告をエラーにした Release ビルド・`dotnet format` の差分なし・試験）。
画面の試験（`tests/KeybindEditor.App.Tests`）は実際のウィンドウを描画せずに操作する。`SCREENSHOT_DIR` を渡すと各場面の PNG を書くので、画面を変えたら目で見る。
ゲームのファイルの読み取りを変えたら `BPSR_GAME_FOLDER=<ゲームのフォルダー> ./check.sh` も通す。
配布する exe は `./publish.sh` が `publish/` に作る。`v1.2.0` の形のタグを送ると、GitHub Actions が試験・ビルドして Releases に zip を置く。ゲームの中での動作はこのゲートでは確かめられない。
README は英語（`README.md`）と日本語（`README.ja.md`）を同じ内容に保つ。画面を変えたら `docs/images/` の画像も撮り直す（`BPSR_GAME_FOLDER` を渡して試験したときの `set.png`・`en-main.png`）。
