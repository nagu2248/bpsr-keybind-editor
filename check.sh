#!/bin/bash
# check.sh — このリポジトリの検証入口（他リポジトリの `npm run check` に相当）。
# 常駐する build server を使い回すと、並行するビルドの後に "Internal CLR error (0x80131506)" で落ちることがあるので使わない。
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
shopt -s nullglob

# 公開するリポジトリなので、手元の環境のパス・アカウント番号・メールアドレスを入れない
if git grep -nIE '/home/[a-z]|workspace/bpsr|C:\\Users\\[A-Za-z]|\b[0-9]_[0-9]{9}\b|[A-Za-z0-9._]+@[A-Za-z0-9-]+\.[a-z]+' -- . ':!check.sh'; then
  echo "公開しない情報が含まれている（上の行）" >&2
  exit 1
fi

for project in KeybindEditor.*/*.csproj tests/*/*.csproj; do
  dotnet build "$project" -c Release --nologo -v quiet --disable-build-servers
  dotnet format "$project" --verify-no-changes --no-restore
done
for project in tests/*/*.csproj; do
  dotnet test "$project" -c Release --nologo --no-build
done
