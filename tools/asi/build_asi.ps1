# DLL（TombRaiderUnderworld_JP.asi）をビルドする。zig（toolchain フォルダ）を使う
# 先に tools/build_data.py で build/asi/subs_data.h を作っておく
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$zig = Join-Path $root 'toolchain\zig-x86_64-windows-0.17.1\zig.exe'
$out = Join-Path $root 'build\dist\data\TombRaiderUnderworld_JP.asi'
$env:ZIG_GLOBAL_CACHE_DIR = Join-Path $root 'build\zig-cache'
$env:ZIG_LOCAL_CACHE_DIR = Join-Path $root 'build\zig-cache'
& $zig cc -target x86-windows-gnu -shared -O2 -s -Wall -Wextra `
    -fno-stack-protector `
    -I (Join-Path $root 'build\asi') `
    -o $out (Join-Path $PSScriptRoot 'TombRaiderUnderworld_JP.c') `
    -lkernel32
if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました' }
Remove-Item ($out -replace '\.asi$', '.lib') -ErrorAction SilentlyContinue
Get-Item $out | Select-Object Name, Length
