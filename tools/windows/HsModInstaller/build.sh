#!/bin/bash
# 构建 dist/HsModInstaller.exe（在 macOS 上用 ~/.dotnet，Windows 上用 Git Bash 也可以）。
#
# payload/ 不进 git，里面是要装进炉石目录的文件，结构和炉石目录一致：
#   winhttp.dll、doorstop_config.ini、.doorstop_version          ← 从 Windows 的炉石目录复制
#   BepInEx/core/、BepInEx/corelib_override_full/                 ← BepInEx.HsMod\core、BepInEx\corelib_override_full
#   BepInEx/config/                                               ← BepInEx.HsMod\config 里的设置和 HsUsedCards.json（对局数据）
#     更新对局数据：python3 tools/used_cards.py --out payload/BepInEx/config/HsUsedCards.json（只会增加，按赛季月份累计）
#   BepInEx/plugins/HsMod.dll                                     ← 本脚本每次重新构建后复制进去
set -euo pipefail
cd "$(dirname "$0")"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
REPO="$(cd ../../.. && pwd)"
ARGS=(-c Release)
# macOS 上没有 .NET Framework 4.8 的 targeting pack，用 SETUP-macOS.local.md 里装好的那份
[ -d "$HOME/.dotnet/refasm-net48/build" ] && ARGS+=("-p:TargetFrameworkRootPath=$HOME/.dotnet/refasm-net48/build")

[ -f payload/winhttp.dll ] && [ -d payload/BepInEx/core ] || { echo "payload/ 不完整，见本文件开头的说明" >&2; exit 1; }

"$DOTNET" build "$REPO/HsMod/HsMod.csproj" "${ARGS[@]}" -p:PostBuildEvent= -v q -nologo
mkdir -p payload/BepInEx/plugins obj dist
cp "$REPO/HsMod/Release/HsMod.dll" payload/BepInEx/plugins/HsMod.dll

rm -f obj/payload.zip
(cd payload && zip -qrX ../obj/payload.zip . -x '.DS_Store' '*/.DS_Store')

"$DOTNET" build HsModInstaller.csproj "${ARGS[@]}" -v q -nologo
cp bin/Release/net48/HsModInstaller.exe dist/HsModInstaller.exe
ls -la dist/HsModInstaller.exe
