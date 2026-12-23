#!/bin/bash
# third-party-notices.sh — exe に含まれるライブラリのライセンス表示を標準出力に書く（publish.sh が呼ぶ。要 jq）。
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
packages="$(dotnet nuget locals global-packages --list | sed 's/^[^:]*: *//')"

echo "BPSR Keybind Editor includes the following third-party components."
{
  # Windows の exe に入らないものと、ビルドのときだけ使うものを除く
  jq -r '.libraries | to_entries[] | select(.value.type == "package") | .value.path' KeybindEditor.App/obj/project.assets.json |
    grep -viE 'linux|macos|webassembly|freedesktop|avalonia\.native/|avalonia\.x11|tmds\.dbus|buildservices|illink\.tasks'
  (cd "$packages" && ls -d microsoft.netcore.app.runtime.win-x64/* | sort -V | tail -1)
} | sort -u | while read -r package; do
  printf '\n%s\n%s\n\n' "================================================================" "$package"
  nuspec="$(ls "$packages/$package"/*.nuspec)"
  files="$(find "$packages/$package" -maxdepth 1 -type f \( -iname 'licen*' -o -iname 'third*party*' \) | sort)"
  if [ -n "$files" ]; then
    while read -r file; do cat "$file"; echo; done <<< "$files"
  elif grep -q '<license type="expression">MIT</license>' "$nuspec"; then
    grep -oP '(?<=<copyright>)[^<]+' "$nuspec" || grep -oP '(?<=<authors>)[^<]+' "$nuspec" | sed 's/^/Copyright (c) /'
    echo
    sed -n '/^Permission is hereby/,$p' LICENSE
  else
    echo "ライセンスを確認できない: $package" >&2
    exit 1
  fi
done | tr -d '\r'
