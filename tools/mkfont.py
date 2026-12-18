# 日本語フォント（グリフ表＋DXT5 テクスチャ）を作る
# 使い方: python mkfont.py <charset.txt> <出力フォルダ>
# 出力: jp_glyphs.bin（12 バイト×n のグリフ表。日本語と目印 0x1E だけ）, jp_font.pcd（PCD9 テクスチャ。上端は空き）, preview.png
import sys, os, struct
import numpy as np
from PIL import Image, ImageDraw, ImageFont

FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'fonts', 'BIZUDPGothic-Bold.ttf')  # OFL 版
FONT_INDEX = 0
SIZE = 38               # px
CELL_H = 46             # 元フォントのグリフ高さ（DTP +8）
ROW_H = 49              # 行の間隔（元フォントと同じ）
BASELINE = 36           # セル上端からのベースライン位置（元フォントの H の下端 36 行目に合わせる）
TEX_W = 2048
GAP = 2

ORIG_AREA_H = 152      # テクスチャ上端の、元フォントのグリフを並べ直す領域（適用時に作る。4 の倍数）
BREAK_CP = 0x1e        # 改行位置の目印（幅 0）

def build(chars, outdir, preview=None):
    """日本語グリフだけのテクスチャを作る。上端 ORIG_AREA_H 行は空けておく（適用時に元のグリフを置く）"""
    font = ImageFont.truetype(FONT, SIZE, index=FONT_INDEX)
    ascent, descent = font.getmetrics()
    chars = sorted(set(chars) - {' ', '\n', '\u00a0', chr(BREAK_CP)})
    cells = []
    for ch in chars:
        if ch == '\u3000':
            adv = SIZE + 1
        else:
            adv = round(font.getlength(ch)) + 1
        cells.append((ch, adv + 1))   # 送り幅 = w - 1（字間 0 のフォントとして使う）
    placed = []
    px = 2; py = ORIG_AREA_H
    # 目印（0x1E）用の透明な 1px 列
    brk = (px, py); px += 1 + GAP
    for ch, w in cells:
        if px + w + GAP > TEX_W:
            px = 2; py += ROW_H
        placed.append((ch, w, px, py))
        px += w + GAP
    total_h = py + ROW_H
    tex_h = 64
    while tex_h < total_h:
        tex_h *= 2
    img = Image.new('L', (TEX_W, tex_h), 0)
    dr = ImageDraw.Draw(img)
    for ch, w, gx, gy in placed:
        if ch == '\u3000':
            continue
        bbox = font.getbbox(ch)
        ox = gx
        if bbox[0] < 0:
            ox = gx - bbox[0]
        dr.text((ox, gy + BASELINE - ascent), ch, font=font, fill=255)
    # 隣のセルへのはみ出しを消す（各セルの外は 0 に）
    mask = np.zeros((tex_h, TEX_W), bool)
    for ch, w, gx, gy in placed:
        mask[gy:gy + CELL_H, gx:gx + w] = True
    a = np.array(img)
    a[~mask] = 0
    assert not a[:ORIG_AREA_H].any()
    entries = [(BREAK_CP, 1, brk[0], brk[1])]
    for ch, w, gx, gy in placed:
        entries.append((ord(ch), w, gx, gy))
    entries.sort()
    glyph_bin = b''
    for cp, w, gx, gy in entries:
        assert w < 256
        glyph_bin += struct.pack('<IBBHHBB', cp, w, 0, gx, gy, 0xff, 0)
    os.makedirs(outdir, exist_ok=True)
    open(os.path.join(outdir, 'jp_glyphs.bin'), 'wb').write(glyph_bin)
    dxt = dxt5_white(a)
    hdr = b'PCD9' + b'DXT5' + struct.pack('<II', len(dxt), 0) + struct.pack('<HHBBH', TEX_W, tex_h, 0, 0, 0)
    open(os.path.join(outdir, 'jp_font.pcd'), 'wb').write(hdr + dxt)
    if preview:
        Image.fromarray(a).save(preview)
    print('glyphs', len(entries), 'tex', TEX_W, tex_h, 'used rows to', total_h, 'dxt bytes', len(dxt))
    return entries

def dxt5_white(a):
    """白一色＋アルファの DXT5。a: (H,W) uint8"""
    H, W = a.shape
    b = a.reshape(H // 4, 4, W // 4, 4).transpose(0, 2, 1, 3).reshape(H // 4, W // 4, 16).astype(np.int32)
    amax = b.max(2)
    amin = b.min(2)
    # 8 段階モード（a0 > a1）。a0==a1 のときは全部 index 0
    a0 = amax.copy(); a1 = amin.copy()
    same = a0 == a1
    # 8 段階の値: a0, a1, (6a0+1a1)/7, ... (1a0+6a1)/7
    levels = np.stack([a0, a1] + [((7 - k) * a0 + k * a1) // 7 for k in range(1, 7)], 2)  # (h,w,8)
    d = np.abs(b[:, :, :, None] - levels[:, :, None, :])  # (h,w,16,8)
    idx = d.argmin(3)
    idx[same] = 0
    # 48bit のインデックスを詰める
    bits = np.zeros(idx.shape[:2], np.uint64)
    for i in range(16):
        bits |= (idx[:, :, i].astype(np.uint64) << np.uint64(3 * i))
    out = np.zeros((H // 4, W // 4, 16), np.uint8)
    out[:, :, 0] = a0
    out[:, :, 1] = a1
    for i in range(6):
        out[:, :, 2 + i] = ((bits >> np.uint64(8 * i)) & np.uint64(0xff)).astype(np.uint8)
    # カラー: c0=c1=0xFFFF（白）, インデックス 0
    out[:, :, 8] = 0xff; out[:, :, 9] = 0xff; out[:, :, 10] = 0xff; out[:, :, 11] = 0xff
    out[:, :, 12:16] = 0
    return out.reshape(-1).tobytes()

def dxt5_decode_alpha(data, W, H):
    blk = np.frombuffer(data, np.uint8).reshape(H // 4, W // 4, 16).astype(np.int32)
    a0 = blk[:, :, 0]; a1 = blk[:, :, 1]
    bits = np.zeros(a0.shape, np.uint64)
    for i in range(6):
        bits |= blk[:, :, 2 + i].astype(np.uint64) << np.uint64(8 * i)
    lv = [a0, a1] + [np.where(a0 > a1, ((7 - k) * a0 + k * a1) // 7, 0) for k in range(1, 7)]
    out = np.zeros((H // 4, W // 4, 16), np.int32)
    for i in range(16):
        ix = ((bits >> np.uint64(3 * i)) & np.uint64(7)).astype(np.int32)
        v = np.zeros(a0.shape, np.int32)
        for k in range(8):
            v = np.where(ix == k, lv[k], v)
        out[:, :, i] = v
    return out.reshape(H // 4, W // 4, 4, 4).transpose(0, 2, 1, 3).reshape(H, W).astype(np.uint8)

if __name__ == '__main__':
    chars = open(sys.argv[1], encoding='utf-8').read()
    build(chars, sys.argv[2], os.path.join(sys.argv[2], 'preview.png'))
