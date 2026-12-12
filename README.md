# Tomb Raider: Underworld 日本語化パッチ（非公式）

PC 版「Tomb Raider: Underworld」（GOG 版）を日本語で遊べるようにする非公式パッチと、その翻訳・ビルド用のツールです。
メニュー・ヒント・日誌・装備の説明などの画面の文字（UI 1,372 項目）と、ムービー（カットシーン）の字幕（835 か所と「前回までのあらすじ」）を日本語で表示します。音声は英語のままです。

- 配布物: [Releases](https://github.com/I-love-rings/TombRaiderUnderworld-JP/releases) の `TombRaiderUnderworld_JP_Patch_v*.zip`
- 利用者向けの説明: [release/README.txt](release/README.txt)（配布 zip の README.txt の元）

## 使い方（要約）

1. ゲームを終了し、zip を展開して、出てきた `Tomb Raider Underworld 日本語化パッチ` フォルダをゲームのフォルダ（`tru.exe` がある場所）の中に置く
2. `日本語化パッチを当てる.bat` を実行する
3. ゲームを起動する。言語は日本語に設定済み（オプションの AUDIO/VISUAL OPTIONS → LANGUAGE の「English」で英語に切り替えられる）

元に戻すときは `元に戻す.bat`。元の `patch.000` とレジストリの値は、ゲームのフォルダの `日本語化バックアップ` に保存されます。
言語を切り替えたあとは、ゲームを一度終了して起動し直してください。

## しくみ

| 項目 | 内容 |
|---|---|
| ゲーム | Crystal Dynamics の cdc エンジン。データは `bigfile.000`〜（0x7FF00000 バイトごとに分割）と、それより優先される `patch.000`。どちらも先頭に目次（ハッシュ・大きさ・位置・言語マスク） |
| 言語 | メニューで選べるのは、専用の `locals.bin` がある 6 言語（英・仏・独・伊・西・蘭）だけで、ほかの言語番号をレジストリに入れても起動時に英語へ戻される。そこで「ENGLISH」の枠（言語 0、マスク 0xfffff7e1）の `locals.bin` を日本語に、「Nederlands」の枠（言語 11、マスク 0xffffffe0）の `locals.bin` を英語にする。メニューの言語名は「Japanese」「English」。オランダ語は選べなくなる |
| 字幕 | 英語音声用の MUL（音声＋字幕）535 本の各字幕（`番号\r本文\r` の並び）で、言語 0 を日本語に、言語 11 を英語にする（[tools/mul.py](tools/mul.py)）。「前回までのあらすじ」（`prevontr.sch`）も `lang_english` を日本語、`lang_dutch` を英語にする |
| フォント | `generalbank.drm` のグリフ表（DTP id 0x2e）と文字の画像（PCD9 id 0x6d、2048×2048 DXT5）を、BIZ UDPゴシック Bold から作った日本語用のものに替える（[tools/mkfont.py](tools/mkfont.py)）。日本語用は英語の枠のマスクで足し、元のフォントはほかの言語で使う |
| 禁則処理 | 行の折り返しは空白の位置でしか起きない。空白の幅と字間を 0 にし、改行してよい位置にだけ空白を入れる。句読点・閉じかっこ・小さい「っ」などの前と、開きかっこの後には入れない（[tools/jptext.py](tools/jptext.py)） |
| tru.exe | 変更しない |
| レジストリ | `HKCU\Software\Crystal Dynamics\Tomb Raider: Underworld` の `Language` と `SubtitleLanguage` を 0（日本語の枠）にする。「英語にする.bat」は 11 にする |
| 配布 | 配布物にゲームのデータは入れない。適用ツール（[tools/TruJpPatch.cs](tools/TruJpPatch.cs)、PowerShell の Add-Type でコンパイル）が、利用者の元の `patch.000` と `bigfile` から日本語版の `patch.000` を組み立てる |

## フォルダ構成

```
release/
  README.txt              配布 zip の README.txt の元
  *.bat                   当てる・元に戻す・日本語にする・英語にする
  data/apply.ps1          bat から呼ぶ適用・復元の処理（ゲームのフォルダ探し、バックアップ、レジストリ）
tools/
  prepare.py              ゲームのデータから英語の元データを取り出す（text/src/all_en.json・orig/prevontr.sch）
  build_data.py           訳文から配布用データ（build/dist/data の ja_*.txt・jp_*）を作る
  bigindex.py / mul.py / drm.py / cdrm.py / tex.py   bigfile の目次・MUL・DRM・CDRM・テクスチャの読み書き
  jptext.py               禁則処理（空白の挿入）
  mkfont.py               日本語フォントのグリフ表と画像を作る
  TruJpPatch.cs           patch.000 を組み立てる処理（配布 zip の data にも入る）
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

Windows で Python 3（Pillow・NumPy）を使います。

1. ゲームのフォルダの場所を [tools/bigindex.py](tools/bigindex.py) の `GAME` に合わせる（GOG Galaxy の場所になっている）
2. [BIZ UDPGothic](https://github.com/googlefonts/morisawa-biz-ud-gothic) の `BIZUDPGothic-Bold.ttf`（OFL 版）を `fonts/` に置く
3. 次を順に実行する

```
python tools/prepare.py
python tools/build_data.py
python tools/make_release.py 1.0.0
```

`dist/TombRaiderUnderworld_JP_Patch_v1.0.0.zip` ができます。日本語化パッチを当てたあとに `prepare.py` を実行するときは、ゲームのフォルダの `日本語化バックアップ\patch.000`（元の patch.000）から取り出します。

翻訳は Claude で行い、人物ごとの口調（話者の性別に合っているか）、用語、表記揺れを確認しています。

非公式パッチです。ゲームの開発元・販売元とは関係ありません。
