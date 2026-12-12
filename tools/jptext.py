# 日本語テキストの整形: 表示用スペースの置き換えと、改行可能位置への半角スペース挿入
# ゲームの折り返しは半角スペース(0x20)の位置でしか改行しない。日本語フォントでは
# 0x20 を幅 0 のグリフにしてあるので、改行してよい位置すべてに 0x20 を入れる。
# 見える空白は U+2002（半角幅）/ U+3000（全角幅）で表す。
import re

VIS_SPACE = ' '
# 行頭に来てはいけない文字（この文字の前では改行しない）
NO_START = set('、。，．,.・:;：；!?！？)]}）］｝」』】〉》〕"\'’”ーぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ々ゝゞヽヾ…‥〜～%％')
# 行末に来てはいけない文字（この文字の後では改行しない）
NO_END = set('([{（［｛「『【〈《〔"‘“')

def is_wordchar(c):
    # 英数字の単語の途中では改行しない
    return c.isascii() and (c.isalnum() or c in "'-_/%$#@&*+=<>")

BTN = re.compile(r'[᠀-᢯]')

def insert_breaks(s):
    # s: 改行(\n)とボタン記号(U+18xx)を含む日本語文字列（ASCII スペースは事前に VIS_SPACE に置き換え済み）
    out = []
    n = len(s)
    for i, c in enumerate(s):
        out.append(c)
        if i == n - 1:
            break
        nx = s[i + 1]
        if c == '\n' or nx == '\n':
            continue
        if nx in NO_START or nx == VIS_SPACE or c in NO_END:
            continue
        if is_wordchar(c) and is_wordchar(nx):
            continue
        # ボタン記号の直後に句読点などが来る場合は上で除外済み
        out.append(' ')
    return ''.join(out)

def format_ja(s):
    """翻訳文字列（{Bxx} 形式・\\n 形式）をゲーム用の Unicode 文字列にする"""
    s = s.replace('\\n', '\n')
    s = s.replace(' ', VIS_SPACE)
    s = re.sub(r'\{B([0-9A-Fa-f]{2})\}', lambda m: chr(0x1800 + int(m.group(1), 16)), s)
    return insert_breaks(s)

def plain_chars(s):
    """フォントに必要な文字（改行・0x20・ボタン記号を除く）"""
    return set(c for c in s if c not in '\n ' and not BTN.match(c))
