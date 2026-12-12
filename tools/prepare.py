# ゲームのデータから、ビルドに使う英語の元データを取り出す
#   text/src/all_en.json : 英語の locals.bin の文字列（id と英語。ボタン記号は {Bxx}、改行は \n）
#   orig/prevontr.sch    : 「前回までのあらすじ」ムービーの字幕（bigfile から）
# locals.bin は patch.000 から取り出す。日本語化パッチを当てたあとは、ゲームのフォルダの
# 「日本語化バックアップ\patch.000」（元の patch.000）を使う。
import sys, os, json, re, struct
sys.path.insert(0, os.path.dirname(__file__))
from bigindex import GAME, index

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
HASH_LOCALS = 0x7cd333d3        # pc-w\local\locals.bin
HASH_PREVONTR_SCH = 0xa58f6e5c  # \tr8\local\localization\movies\prevontr.sch
MASK_EN_LOCALS = 0xfffff7e1

src = os.path.join(GAME, '日本語化バックアップ', 'patch.000')
if not os.path.exists(src):
    src = os.path.join(GAME, 'patch.000')
f = open(src, 'rb')
n = struct.unpack('<I', f.read(4))[0]
hashes = struct.unpack('<%dI' % n, f.read(4 * n))
entries = [struct.unpack('<4I', f.read(16)) for _ in range(n)]

def get(h, mask=None):
    for hh, (size, off, m, _) in zip(hashes, entries):
        if hh == h and (mask is None or m == mask):
            f.seek(off * 0x800)
            return f.read(size)
    raise SystemExit('%s に %08x が見つかりません' % (src, h))

def conv(t):
    t = t.replace('\\', '\\\\').replace('\r', '\\r').replace('\n', '\\n')
    return re.sub('[\u1800-\u18ff]', lambda m: '{B%02X}' % (ord(m.group()) - 0x1800), t)

loc = get(HASH_LOCALS, MASK_EN_LOCALS)
count = struct.unpack_from('<I', loc, 4)[0]
out = []
for i in range(count):
    o = struct.unpack_from('<I', loc, 8 + 4 * i)[0]
    if o == 0:
        continue
    s = loc[o:loc.index(b'\0', o)].decode('utf-8')
    if s:
        out.append({'id': i, 'en': conv(s)})
os.makedirs(os.path.join(ROOT, 'text', 'src'), exist_ok=True)
json.dump(out, open(os.path.join(ROOT, 'text', 'src', 'all_en.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=0)

# prevontr.sch は bigfile.000〜 にある（0x7FF00000 バイトごとに分割）
sch = None
for h, (size, off, m, _) in index('bigfile.000'):
    if h == HASH_PREVONTR_SCH:
        g = off * 0x800
        with open(os.path.join(GAME, 'bigfile.%03d' % (g // 0x7FF00000)), 'rb') as b:
            b.seek(g % 0x7FF00000)
            sch = b.read(size)
        break
if sch is None:
    raise SystemExit('bigfile に prevontr.sch が見つかりません')
os.makedirs(os.path.join(ROOT, 'orig'), exist_ok=True)
open(os.path.join(ROOT, 'orig', 'prevontr.sch'), 'wb').write(sch)
print('all_en.json:', len(out), '件 / prevontr.sch を書き出しました（%s から）' % src)
