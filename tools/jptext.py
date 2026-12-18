# 日本語テキストの整形: 改行してよい位置に目印（0x1E）を入れる
# ゲームの折り返し処理（0x475c00）は半角スペースの位置でしか改行しない。
# DLL（TombRaiderUnderworld_JP.asi）でこの処理を書き換え、0x1E の位置でも改行するようにしてある。
# フォントでは 0x1E を幅 0 のグリフにしてあるので、改行されなかった目印は見えない。
# 半角スペースは元のフォントの幅のまま表示される（そこでも改行できる）。
import re

BREAK = '\x1e'
# 行頭に来てはいけない文字（この文字の前では改行しない）
NO_START = set('、。，．,.・:;：；!?！？)]}）］｝」』】〉》〕"\'’”ーぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ々ゝゞヽヾ…‥〜～%％')
# 行末に来てはいけない文字（この文字の後では改行しない）
NO_END = set('([{（［｛「『【〈《〔"‘“')

def is_wordchar(c):
    # 英数字の単語の途中では改行しない
    return c.isascii() and (c.isalnum() or c in "'-_/%$#@&*+=<>")

BTN = re.compile(r'[᠀-᢯]')

def insert_breaks(s):
    # s: 改行(\n)とボタン記号(U+18xx)を含む日本語文字列
    out = []
    n = len(s)
    for i, c in enumerate(s):
        out.append(c)
        if i == n - 1:
            break
        nx = s[i + 1]
        if c in '\n ' or nx in '\n ':
            continue  # 半角スペースはそれ自体が改行位置
        if nx in NO_START or c in NO_END:
            continue
        if is_wordchar(c) and is_wordchar(nx):
            continue
        out.append(BREAK)
    return ''.join(out)

def format_ja(s):
    """翻訳文字列（{Bxx} 形式・\\n 形式）をゲーム用の Unicode 文字列にする"""
    s = s.replace('\\n', '\n')
    s = re.sub(r'\{B([0-9A-Fa-f]{2})\}', lambda m: chr(0x1800 + int(m.group(1), 16)), s)
    return insert_breaks(s)

def plain_chars(s):
    """フォントに必要な文字（改行・空白・目印・ボタン記号を除く）"""
    return set(c for c in s if c not in '\n ' + BREAK and not BTN.match(c))
