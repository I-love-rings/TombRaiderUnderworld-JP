# Tomb Raider: Underworld 日本語化パッチ（GOG 版）
# 使い方: bat から呼ばれます。 -Mode apply / revert
param([string]$Mode = 'apply')
$ErrorActionPreference = 'Stop'
$dataDir = $PSScriptRoot
$regKey = 'HKCU:\Software\Crystal Dynamics\Tomb Raider: Underworld'

function Say($s) { Write-Host $s }

function Find-GameDir {
    $cands = @()
    $cands += (Split-Path $dataDir -Parent)
    $cands += (Split-Path (Split-Path $dataDir -Parent) -Parent)
    foreach ($k in @('HKLM:\SOFTWARE\WOW6432Node\Crystal Dynamics\Tomb Raider: Underworld', 'HKLM:\SOFTWARE\Crystal Dynamics\Tomb Raider: Underworld')) {
        try { $p = (Get-ItemProperty -Path $k -ErrorAction Stop).InstallPath; if ($p) { $cands += $p } } catch {}
    }
    foreach ($c in $cands) {
        if ($c -and (Test-Path (Join-Path $c 'tru.exe')) -and (Test-Path (Join-Path $c 'bigfile.000')) -and (Test-Path (Join-Path $c 'patch.000'))) {
            return (Resolve-Path $c).Path
        }
    }
    Say 'ゲームのフォルダが見つかりませんでした。'
    $p = Read-Host 'tru.exe があるフォルダのパスを入力してください'
    $p = $p.Trim('"', ' ')
    if (-not (Test-Path (Join-Path $p 'tru.exe'))) { throw 'そのフォルダに tru.exe がありません。' }
    return (Resolve-Path $p).Path
}

function Test-GameRunning {
    $p = Get-Process -Name 'tru' -ErrorAction SilentlyContinue
    if ($p) { throw 'ゲームが起動しています。ゲームを終了してからもう一度実行してください。' }
}

function Get-RegDword($name) {
    try { return (Get-ItemProperty -Path $regKey -Name $name -ErrorAction Stop).$name } catch { return $null }
}

function Set-RegDword($name, [int]$value) {
    if (-not (Test-Path $regKey)) { New-Item -Path $regKey -Force | Out-Null }
    New-ItemProperty -Path $regKey -Name $name -Value $value -PropertyType DWord -Force | Out-Null
}

$asiName = 'TombRaiderUnderworld_JP.asi'
$JA = 5

function Test-AsiLoader($game) {
    # GOG 版の binkw32.dll は Ultimate ASI Loader（.asi を読み込む）
    $p = Join-Path $game 'binkw32.dll'
    if (-not (Test-Path $p)) { return $false }
    $t = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($p))
    return $t.Contains('ultimate-asi-loader')
}

function Save-Registry($backupDir) {
    $saved = Join-Path $backupDir 'registry.txt'
    if (-not (Test-Path $saved)) {
        $lang = Get-RegDword 'Language'
        $sub = Get-RegDword 'SubtitleLanguage'
        "Language=$lang`r`nSubtitleLanguage=$sub" | Set-Content -Path $saved -Encoding UTF8
    }
}

function ConvertTo-Int32($v) {
    $v = [int64]$v
    if ($v -gt [int]::MaxValue) { $v = $v - 4294967296 }
    return [int]$v
}

function Restore-Registry($backupDir) {
    # 日本語（5）になっている設定だけを、パッチを当てる前の値（なければ英語）に戻す
    $saved = Join-Path $backupDir 'registry.txt'
    $lang0 = 0; $sub0 = 0
    if (Test-Path $saved) {
        foreach ($l in Get-Content $saved) {
            if ($l -match '^Language=(-?\d+)$') { $lang0 = ConvertTo-Int32 $matches[1] }
            if ($l -match '^SubtitleLanguage=(-?\d+)$') { $sub0 = ConvertTo-Int32 $matches[1] }
        }
    }
    if ($lang0 -eq $JA -or $lang0 -eq 12) { $lang0 = 0 }
    if ($sub0 -eq $JA -or $sub0 -eq 12) { $sub0 = 0 }
    $lang = Get-RegDword 'Language'
    $sub = Get-RegDword 'SubtitleLanguage'
    if ($null -ne $lang -and (ConvertTo-Int32 $lang) -eq $JA) { Set-RegDword 'Language' $lang0 }
    if ($null -ne $sub -and (ConvertTo-Int32 $sub) -eq $JA) { Set-RegDword 'SubtitleLanguage' $sub0 }
}

function Test-Patched($path) {
    # 日本語化済みの patch.000 か（v2: 日本語専用のマスク / v1: 英語の枠に日本語を入れたもの）
    $fs = [IO.File]::OpenRead($path)
    try {
        $br = New-Object IO.BinaryReader($fs)
        $n = $br.ReadInt32()
        $hashes = @()
        for ($i = 0; $i -lt $n; $i++) { $hashes += $br.ReadUInt32() }
        for ($i = 0; $i -lt $n; $i++) {
            $br.ReadUInt32() | Out-Null; $br.ReadUInt32() | Out-Null
            $m = $br.ReadUInt32(); $br.ReadUInt32() | Out-Null
            if ($m -eq 4294959136) { return $true }                                 # 0xffffe020（v2）
            if ($hashes[$i] -eq 3014307798 -and $m -eq 4294965217) { return $true }  # v1
            if ($m -eq 0x20 -or $m -eq 0x1020) { return $true }                      # v1 より前の試作
        }
        return $false
    } finally { $fs.Close() }
}

try {
    $game = Find-GameDir
    Say "ゲームのフォルダ: $game"
    $backupDir = Join-Path $game '日本語化バックアップ'
    $patch = Join-Path $game 'patch.000'
    $backupPatch = Join-Path $backupDir 'patch.000'

    switch ($Mode) {
        'apply' {
            Test-GameRunning
            if (-not (Test-AsiLoader $game)) {
                throw 'ゲームのフォルダに ASI Loader（GOG 版の binkw32.dll）が見つかりません。このパッチは GOG 版専用です。'
            }
            if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir | Out-Null }
            if (-not (Test-Path $backupPatch)) {
                if (Test-Patched $patch) { throw 'patch.000 はすでに日本語化されていますが、バックアップが見つかりません。GOG Galaxy の「ファイルの検証/修復」で元に戻してから実行してください。' }
                Say '元の patch.000 をバックアップしています…'
                Copy-Item $patch $backupPatch
            }
            $drive = (Get-Item $game).PSDrive
            if ($drive -and $drive.Free -lt 100MB) { throw 'ドライブの空き容量が足りません（100MB 以上必要です）。' }
            $cs = [IO.File]::ReadAllText((Join-Path $dataDir 'TruJpPatch.cs'), [Text.Encoding]::UTF8)
            Add-Type -TypeDefinition $cs -ReferencedAssemblies System.IO.Compression
            $logger = [TruJpPatch+Logger] { param($s) Write-Host $s }
            [TruJpPatch]::Apply($game, $backupPatch, $dataDir, $patch, $logger)
            Copy-Item (Join-Path $dataDir $asiName) (Join-Path $game $asiName) -Force
            Say "$asiName を置きました。"
            Save-Registry $backupDir
            Set-RegDword 'Language' $JA
            Set-RegDword 'SubtitleLanguage' $JA
            Say ''
            Say '日本語化パッチを当てました。ゲームの言語と字幕を日本語に設定しました。'
        }
        'revert' {
            Test-GameRunning
            $asi = Join-Path $game $asiName
            if (-not (Test-Path $backupPatch)) { throw 'バックアップが見つかりません（日本語化パッチは当たっていないようです）。' }
            Copy-Item $backupPatch $patch -Force
            if (Test-Path $asi) { Remove-Item $asi }
            $log = Join-Path $game 'TombRaiderUnderworld_JP.log'
            if (Test-Path $log) { Remove-Item $log }
            Restore-Registry $backupDir
            Remove-Item $backupPatch
            $rs = Join-Path $backupDir 'registry.txt'
            if (Test-Path $rs) { Remove-Item $rs }
            if (-not (Get-ChildItem $backupDir)) { Remove-Item $backupDir }
            Say '元の状態に戻しました。'
        }
        default { throw "不明なモード: $Mode" }
    }
    exit 0
} catch {
    Say ''
    Say ('エラー: ' + $_.Exception.Message)
    exit 1
}
