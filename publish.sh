#!/bin/bash
# publish.sh — 配布する Windows の exe を publish/ に作る（.NET を入れていない PC でも動く単一ファイル）。
# VERSION（例 1.2.0）を渡すと、その版にして、配布用の zip と SHA-256 の一覧も作る。
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
rm -rf publish
for project in KeybindEditor.App KeybindEditor.Cli; do
  dotnet publish "$project" -c Release -r win-x64 --self-contained -o publish --nologo -v quiet --disable-build-servers \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none \
    ${VERSION:+-p:Version="$VERSION"}
done
./third-party-notices.sh > publish/THIRD-PARTY-NOTICES.txt
cp LICENSE publish/LICENSE.txt

if [ -n "${VERSION:-}" ]; then
  cd publish
  zip -q "BpsrKeybindEditor-$VERSION-win-x64.zip" BpsrKeybindEditor.exe LICENSE.txt THIRD-PARTY-NOTICES.txt
  zip -q "keybind-editor-cli-$VERSION-win-x64.zip" keybind-editor.exe LICENSE.txt THIRD-PARTY-NOTICES.txt
  sha256sum ./*.zip | sed 's# \./# #' > SHA256SUMS.txt
fi
ls -l
