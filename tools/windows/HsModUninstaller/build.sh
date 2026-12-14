#!/bin/bash
# 构建 dist/HsModUninstaller.exe（macOS 用 ~/.dotnet，Windows 用 Git Bash 也可以）
set -euo pipefail
cd "$(dirname "$0")"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
ARGS=(-c Release)
[ -d "$HOME/.dotnet/refasm-net48/build" ] && ARGS+=("-p:TargetFrameworkRootPath=$HOME/.dotnet/refasm-net48/build")
"$DOTNET" build HsModUninstaller.csproj "${ARGS[@]}" -v q -nologo
mkdir -p dist
cp bin/Release/net48/HsModUninstaller.exe dist/HsModUninstaller.exe
ls -la dist/HsModUninstaller.exe
