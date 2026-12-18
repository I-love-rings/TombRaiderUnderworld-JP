Tomb Raider: Underworld 日本語化パッチ
==========================================

PC 版「Tomb Raider: Underworld」（GOG 版）を日本語で遊べるようにする非公式パッチです。
メニュー、ヒント、日誌、装備の説明、ムービー（カットシーン）の字幕を日本語にします。
日本語は新しい言語として追加されるので、英語・フランス語・ドイツ語・イタリア語・
スペイン語・オランダ語もそのまま選べます。


■ 対応版
  PC 版「Tomb Raider: Underworld」（GOG 版）
  ※ GOG 版に入っている ASI Loader（binkw32.dll）を使います。Steam 版などほかの版では使えません。


■ 使い方
  1. このフォルダ（bat ファイルと data フォルダ）を、ゲームのフォルダ
     （tru.exe がある場所。例: C:\GOG Games\Tomb Raider Underworld）の中に置きます。
     ※ ゲームのフォルダは自動で探すので、ほかの場所に置いても動くことがあります。
       見つからないときはパスを聞かれるので、tru.exe があるフォルダを入力してください。
  2. ゲームを終了した状態で「日本語化パッチを当てる.bat」をダブルクリックします。
     最後に「日本語化パッチを当てました。」と出たら完了です。
  3. ゲームを起動すると日本語で表示されます。

  ※ ゲームのフォルダに新しい patch.000（約 21MB）と TombRaiderUnderworld_JP.asi を置きます。
     元の patch.000 は「日本語化バックアップ」フォルダに保存されます。
  ※ 以前の版（v1.0.x）を当てている場合も、そのまま「日本語化パッチを当てる.bat」を
     実行すれば新しい版に置き換わります。


■ 言語の選び方
  ・ゲーム内のオプションの AUDIO/VISUAL OPTIONS にある LANGUAGE（言語）で
    「日本語」を選べます（Nederlands の次、ENGLISH の手前）。
    日本語を選ぶと、音声は英語、メニューと字幕は日本語になります。
  ・オプションの SUBTITLES（字幕）のオン／オフもそのまま使えます。


■ 元に戻す（アンインストール）
  ゲームを終了した状態で「元に戻す.bat」をダブルクリックします。
  バックアップの patch.000 を戻し、TombRaiderUnderworld_JP.asi を削除し、
  言語の設定を元に戻します。
  ※ GOG Galaxy の「ファイルの検証/修復」で patch.000 を元に戻した場合は、
    TombRaiderUnderworld_JP.asi を手で削除し、ゲーム内で言語を選び直してください。


■ しくみ
  ・patch.000 に、日本語のテキスト、日本語の文字を足したフォント、オプション画面の
    言語の選択肢（日本語）を追加します。ゲームのデータは配布物に含めていません。
    日本語のデータは、パッチを当てるときにお使いのゲームのファイルから作ります。
  ・TombRaiderUnderworld_JP.asi（GOG 版に入っている ASI Loader が読み込む DLL）が、
    ゲームの動作を次のように変えます。tru.exe のファイルは書き換えません。
      - 字幕の言語が日本語のとき、起動時に字幕がオフに戻らないようにする
      - 日本語の文の途中で改行できるようにする（禁則処理つき）
      - ムービーの字幕に日本語を足す（音声のファイルは書き換えません）
  ・パッチを当てると、レジストリの
    HKEY_CURRENT_USER\Software\Crystal Dynamics\Tomb Raider: Underworld の
    Language と SubtitleLanguage を 5（日本語）にします。


■ 注意
  ・ゲームの設定画面（tru.exe -setup）やエラーのダイアログは英語のままです。
  ・ゲームのアップデートや「ファイルの検証/修復」で patch.000 が元に戻ったときは、
    もう一度「日本語化パッチを当てる.bat」を実行してください。
  ・一部の画像に描かれた英語の文字（タイトルロゴなど）はそのままです。
  ・tru.exe が想定と違う版のときは、TombRaiderUnderworld_JP.asi は何もせず、
    ゲームのフォルダに TombRaiderUnderworld_JP.log を書き出します。


■ フォント
  BIZ UDPゴシック Bold（株式会社モリサワ、OFL 版 Version 1.051）を
  ゲーム用の画像に変換して使っています。
  BIZ UDPゴシックは SIL Open Font License 1.1 で公開されています。
  ライセンスの全文は data\OFL.txt にあります。
  Copyright 2022 The BIZ UDGothic Project Authors
  (https://github.com/googlefonts/morisawa-biz-ud-gothic)


■ 免責
  このパッチは非公式のファンメイドです。ゲームの開発元・販売元や GOG とは
  関係ありません。使用は自己責任でお願いします。
  パッチを当てる前に、念のためセーブデータのバックアップをおすすめします。
