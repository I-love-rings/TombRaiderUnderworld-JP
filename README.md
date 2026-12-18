# Tomb Raider: Underworld 日本語化パッチ（非公式）

PC 版「Tomb Raider: Underworld」（GOG 版）を日本語で遊べるようにする非公式パッチと、その翻訳・ビルド用のツールです。
メニュー・ヒント・日誌・装備の説明などの画面の文字（UI 1,372 項目）と、ムービー（カットシーン）の字幕と「前回までのあらすじ」を日本語で表示します。音声は英語のままです。

- 配布物: [Releases](https://github.com/I-love-rings/TombRaiderUnderworld-JP/releases) の `TombRaiderUnderworld_JP_Patch_v*.zip`
- 利用者向けの説明: [release/README.txt](release/README.txt)（配布 zip の README.txt の元）

## 使い方（要約）

1. ゲームを終了し、zip を展開して、出てきた `Tomb Raider Underworld 日本語化パッチ` フォルダをゲームのフォルダ（`tru.exe` がある場所）の中に置く
2. `日本語化パッチを当てる.bat` を実行する
3. ゲームを起動する。言語は日本語に設定済み

日本語は新しい言語（言語 5）として追加されるので、英語・フランス語・ドイツ語・イタリア語・スペイン語・オランダ語もそのまま選べます。
オプションの AUDIO/VISUAL OPTIONS → LANGUAGE で「日本語」（Nederlands の次）とほかの言語を、ゲーム中でも再起動なしで切り替えられます。日本語を選ぶと音声は英語、メニューと字幕は日本語になります。

元に戻すときは `元に戻す.bat`。元の `patch.000` とレジストリの値は、ゲームのフォルダの `日本語化バックアップ` に保存されます。

## しくみ

| 項目 | 内容 |
|---|---|
| ゲーム | Crystal Dynamics の cdc エンジン。データは `bigfile.000`〜（0x7FF00000 バイトごとに分割）と、それより優先される `patch.000`。どちらも先頭に目次（ハッシュ・大きさ・位置・言語マスク）があり、言語 n のときはマスクにビット n が立ったデータが使われる |
| 言語 | `patch.000` に日本語の `locals.bin`（マスク 0xffffe020＝言語 5 用）を足し、ほかの言語の `locals.bin` からは言語 5 のビットを外す。オプション画面のスクリプト（`generalbank.drm` のスクリプト 130）の言語の選択肢に 5 を加え、言語名の表示（id 118）を「日本語」にする |
| 字幕 | ムービーの字幕データ（`番号\r本文\r` の並び）は書き換えず、DLL が表示の直前に言語 5 の行（日本語）を足す。訳は字幕データのハッシュで引く。「前回までのあらすじ」（`prevontr.sch`）には `lang_japanese` の行を足す |
| フォント | `generalbank.drm` のフォント（グリフ表 DTP id 0x2e、文字の画像 PCD9 id 0x6d）を 2048×2048 DXT5 に広げ、元の英字を上に、BIZ UDPゴシック Bold から作った日本語の文字をその下に並べる（[tools/mkfont.py](tools/mkfont.py)・[tools/TruJpPatch.cs](tools/TruJpPatch.cs)） |
| 禁則処理 | 行の折り返しは空白の位置でしか起きないため、改行してよい位置に幅 0 の目印（0x1E）を入れ、DLL で 0x1E でも折り返すようにする。句読点・閉じかっこ・小さい「っ」などの前と、開きかっこの後には入れない（[tools/jptext.py](tools/jptext.py)） |
| tru.exe | ファイルは変更しない。GOG 版に入っている Ultimate ASI Loader（`binkw32.dll`）が読み込む `TombRaiderUnderworld_JP.asi`（[tools/asi/TombRaiderUnderworld_JP.c](tools/asi/TombRaiderUnderworld_JP.c)）が、起動時に字幕言語 5 がリセットされる処理を止め、0x1E での折り返しと字幕への日本語の追加を行う。書き換える場所の元のバイトを確かめ、違えば何もしない |
| レジストリ | `HKCU\Software\Crystal Dynamics\Tomb Raider: Underworld` の `Language` と `SubtitleLanguage` を 5（日本語）にする |
| 配布 | 配布物にゲームのデータは入れない。適用ツール（[tools/TruJpPatch.cs](tools/TruJpPatch.cs)、PowerShell の Add-Type でコンパイル）が、利用者の元の `patch.000` と `bigfile` から日本語版の `patch.000` を組み立てる |

## フォルダ構成

```
release/
  README.txt              配布 zip の README.txt の元
  *.bat                   当てる・元に戻す
  data/apply.ps1          bat から呼ぶ適用・復元の処理（ゲームのフォルダ探し、バックアップ、レジストリ）
tools/
  prepare.py              ゲームのデータから英語の元データを取り出す（text/src/all_en.json・orig/prevontr.sch）
  build_data.py           訳文から配布用データ（build/dist/data の ja_*.txt・jp_*、build/asi/subs_data.h）を作る
  bigindex.py / mul.py / drm.py / cdrm.py / tex.py   bigfile の目次・字幕データ・DRM・CDRM・テクスチャの読み書き
  jptext.py               禁則処理（改行位置の目印の挿入）
  mkfont.py               日本語フォントのグリフ表と画像を作る
  TruJpPatch.cs           patch.000 を組み立てる処理（配布 zip の data にも入る）
  asi/                    DLL のソースとビルド用スクリプト
  make_release.py         配布 zip を作る
text/
  ja/loc_*.json           UI の訳文（locals.bin の id → 日本語。原文は含まない）
  ja/cine_*.json          ムービー字幕の訳文（「音声ファイルのハッシュ:番号」→ 日本語）
  fixes.json              UI の訳文の個別の修正
  cine_fixes.json         ムービー字幕の訳文の個別の修正
  glossary.md             用語集・人物ごとの口調
fonts/
  OFL.txt                 BIZ UDPゴシックのライセンス
```

## ビルド手順

Windows で Python 3（Pillow・NumPy）と [Zig](https://ziglang.org/)（0.17.1、DLL のビルド用）を使います。

1. ゲームのフォルダの場所を [tools/bigindex.py](tools/bigindex.py) の `GAME` に合わせる（GOG Galaxy の場所になっている）
2. [BIZ UDPGothic](https://github.com/googlefonts/morisawa-biz-ud-gothic) の `BIZUDPGothic-Bold.ttf`（OFL 版）を `fonts/` に置く
3. Zig を `toolchain/zig-x86_64-windows-0.17.1/` に展開する
4. 次を順に実行する

```
python tools/prepare.py
python tools/build_data.py
pwsh tools/asi/build_asi.ps1
python tools/make_release.py 2.0.0
```

`dist/TombRaiderUnderworld_JP_Patch_v2.0.0.zip` ができます。日本語化パッチを当てたあとに `prepare.py` を実行するときは、ゲームのフォルダの `日本語化バックアップ\patch.000`（元の patch.000）から取り出します。

翻訳は Claude で行い、人物ごとの口調（話者の性別に合っているか）、用語、表記揺れを確認しています。

非公式パッチです。ゲームの開発元・販売元とは関係ありません。
