# Tomb Raider: Underworld 日本語化パッチ（GOG 版）
# 使い方: bat から呼ばれます。 -Mode apply / revert / ja / en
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

function Set-Japanese($backupDir) {
    $saved = Join-Path $backupDir 'registry.txt'
    if (-not (Test-Path $saved)) {
        $lang = Get-RegDword 'Language'
        $sub = Get-RegDword 'SubtitleLanguage'
        "Language=$lang`r`nSubtitleLanguage=$sub" | Set-Content -Path $saved -Encoding UTF8
    }
    # 日本語はゲーム内メニューの「ENGLISH」の枠（言語 0）に入っている
    Set-RegDword 'Language' 0
    Set-RegDword 'SubtitleLanguage' 0
}

function Restore-Registry($backupDir) {
    $saved = Join-Path $backupDir 'registry.txt'
    $lang = 0; $sub = -1
    if (Test-Path $saved) {
        foreach ($l in Get-Content $saved) {
            if ($l -match '^Language=(-?\d+)$') { $lang = [int64]$matches[1] }
            if ($l -match '^SubtitleLanguage=(-?\d+)$') { $sub = [int64]$matches[1] }
        }
    }
    if ($lang -eq 5 -or $lang -eq 12 -or $lang -eq 11) { $lang = 0 }
    if ($sub -eq 5 -or $sub -eq 12 -or $sub -eq 11) { $sub = -1 }
    if ($sub -gt [int]::MaxValue) { $sub = $sub - 4294967296 }
    if ($lang -gt [int]::MaxValue) { $lang = $lang - 4294967296 }
    Set-RegDword 'Language' ([int]$lang)
    Set-RegDword 'SubtitleLanguage' ([int]$sub)
}

function Test-Patched($path) {
    # 日本語フォント入りの generalbank（英語の枠のマスク）があれば日本語化済み
    $fs = [IO.File]::OpenRead($path)
    try {
        $br = New-Object IO.BinaryReader($fs)
        $n = $br.ReadInt32()
        $hashes = @()
        for ($i = 0; $i -lt $n; $i++) { $hashes += $br.ReadUInt32() }
        for ($i = 0; $i -lt $n; $i++) {
            $br.ReadUInt32() | Out-Null; $br.ReadUInt32() | Out-Null
            $m = $br.ReadUInt32(); $br.ReadUInt32() | Out-Null
            if ($hashes[$i] -eq 3014307798 -and $m -eq 4294965217) { return $true }
            if ($m -eq 0x20 -or $m -eq 0x1020) { return $true }  # 以前の版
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
            if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir | Out-Null }
            if (-not (Test-Path $backupPatch)) {
                if (Test-Patched $patch) { throw 'patch.000 はすでに日本語化されていますが、バックアップが見つかりません。GOG Galaxy の「ファイルの検証/修復」で元に戻してから実行してください。' }
                Say '元の patch.000 をバックアップしています…'
                Copy-Item $patch $backupPatch
            }
            $drive = (Get-Item $game).PSDrive
            if ($drive -and $drive.Free -lt 700MB) { throw 'ドライブの空き容量が足りません（700MB 以上必要です）。' }
            $cs = [IO.File]::ReadAllText((Join-Path $dataDir 'TruJpPatch.cs'), [Text.Encoding]::UTF8)
            Add-Type -TypeDefinition $cs -ReferencedAssemblies System.IO.Compression
            $logger = [TruJpPatch+Logger] { param($s) Write-Host $s }
            [TruJpPatch]::Apply($game, $backupPatch, $dataDir, $patch, $logger)
            Set-Japanese $backupDir
            Say ''
            Say '日本語化パッチを当てました。ゲームの言語を日本語に設定しました。'
        }
        'revert' {
            Test-GameRunning
            if (-not (Test-Path $backupPatch)) { throw 'バックアップが見つかりません（日本語化パッチは当たっていないようです）。' }
            Copy-Item $backupPatch $patch -Force
            Restore-Registry $backupDir
            Remove-Item $backupPatch
            $rs = Join-Path $backupDir 'registry.txt'
            if (Test-Path $rs) { Remove-Item $rs }
            if (-not (Get-ChildItem $backupDir)) { Remove-Item $backupDir }
            Say '元の状態に戻しました。'
        }
        'ja' {
            if (-not (Test-Path $backupPatch)) { throw '先に「日本語化パッチを当てる.bat」を実行してください。' }
            Set-Japanese $backupDir
            Say 'ゲームの言語を日本語にしました。'
        }
        'en' {
            if (-not (Test-Path $backupPatch)) { throw '日本語化パッチが当たっていません。' }
            # 英語はゲーム内メニューの「English」（元の Nederlands の枠、言語 11）に移してある
            Set-RegDword 'Language' 11
            Set-RegDword 'SubtitleLanguage' 11
            Say 'ゲームの言語を英語にしました。'
        }
        default { throw "不明なモード: $Mode" }
    }
    exit 0
} catch {
    Say ''
    Say ('エラー: ' + $_.Exception.Message)
    exit 1
}
