# 翻訳 JSON から配布用データを作る（v2: 日本語を言語 5 として追加する方式）
#   build/dist/data/ja_locals.txt : id<TAB>整形済み日本語（\n と \\ をエスケープ）
#   build/dist/data/ja_sch.txt    : prevontr.sch に追加する lang_japanese 行
#   build/dist/data/jp_glyphs.bin / jp_font.pcd : 日本語グリフ（元フォントに足す分だけ）
#   build/asi/subs_data.h         : ムービー字幕（DLL に埋め込む。キーは字幕データのハッシュ）
#   build/asi/ja_subs.txt         : 確認用（キー<TAB>元の長さ<TAB>日本語）
# 先に tools/prepare.py でゲームから英語の元データ（text/src/all_en.json・orig/prevontr.sch）を取り出しておく
import sys, os, json, glob, re, struct
sys.path.insert(0, os.path.dirname(__file__))
from jptext import format_ja, plain_chars
from bigindex import index, GAME
from mul import texts, parse_text
import mkfont, drm, cdrm

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
G = GAME
OUT = os.path.join(ROOT, 'build', 'dist', 'data')
ASI = os.path.join(ROOT, 'build', 'asi')
os.makedirs(OUT, exist_ok=True)
os.makedirs(ASI, exist_ok=True)
SUB_LINE_MAX = 255   # 字幕 1 行のバッファ（0xccdec0 の 0x100 バイト）

def esc(s):
    return s.replace('\\', '\\\\').replace('\n', '\\n').replace('\r', '\\r').replace('\t', '\\t')

def fnv64(b):
    h = 0xcbf29ce484222325
    for x in b:
        h ^= x
        h = (h * 0x100000001b3) & 0xffffffffffffffff
    return h

# DLL が表示するメッセージ（フォントに必要な文字を集めるため。asi/TombRaiderUnderworld_JP.c と同じ文字を含める）

# ---- locals ----
loc = json.load(open(os.path.join(ROOT, 'text/src/all_en.json'), encoding='utf-8'))
ja_by_id = {}
for f in sorted(glob.glob(os.path.join(ROOT, 'text/ja/loc_*.json'))):
    for k, v in json.load(open(f, encoding='utf-8')).items():
        ja_by_id[int(k)] = v
fx = os.path.join(ROOT, 'text/fixes.json')
if os.path.exists(fx):
    for k, v in json.load(open(fx, encoding='utf-8')).items():
        ja_by_id[int(k)] = v
ja_by_en = {}
for x in loc:
    if x['id'] in ja_by_id:
        ja_by_en[x['en']] = ja_by_id[x['id']]
chars = set()
missing = []
lines = []
final_loc = {}
for x in loc:
    i = x['id']
    if i >= 5000:
        continue  # 設定画面・エラーダイアログ（Windows 標準の表示）は英語のまま
    t = ja_by_id.get(i) or ja_by_en.get(x['en'])
    if t is None:
        missing.append(i)
        continue
    s = format_ja(t)
    final_loc[i] = s
    chars |= plain_chars(s)
    lines.append('%d\t%s' % (i, esc(s)))
open(os.path.join(OUT, 'ja_locals.txt'), 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')
print('locals', len(lines), 'missing', len(missing), missing[:20])

# ---- ムービー字幕（DLL に埋め込む）----
cine = {}
for f in sorted(glob.glob(os.path.join(ROOT, 'text/ja/cine_*.json'))):
    cine.update(json.load(open(f, encoding='utf-8')))
cf = os.path.join(ROOT, 'text/cine_fixes.json')
if os.path.exists(cf):
    cine.update(json.load(open(cf, encoding='utf-8')))
src = {k.split(':')[0] for k in cine if not k.startswith('prevontr.sch')}
loc_en2ja = {}
for x in loc:
    if x['id'] in final_loc:
        loc_en2ja.setdefault(x['en'], ja_by_id.get(x['id']) or ja_by_en.get(x['en']))

en_entries = [(k, e) for k, e in index('bigfile.000') if e[2] == 0xffffffe1]
fh = {}
def read(e):
    g = e[1] * 0x800; fn = g // 0x7FF00000; o = g % 0x7FF00000
    if fn not in fh:
        fh[fn] = open(os.path.join(G, 'bigfile.%03d' % fn), 'rb')
    f = fh[fn]; f.seek(o); return f.read(e[0])

subs = {}        # key -> (len, ja)
nomatch = []
toolong = []
for k, e in en_entries:
    d = read(e)
    ts_en = []
    for bp, tp, L in texts(d):
        dd = dict(parse_text(d[tp:tp + L]))
        if 0 in dd:
            ts_en.append((tp, L, dd[0].decode('utf-8'), dd))
    if not ts_en:
        continue
    key = hex(k)
    for n, (tp, L, en, dd) in enumerate(sorted(ts_en, key=lambda x: x[0])):
        if 5 in dd:
            raise SystemExit('字幕に言語 5 がすでにあります: %s' % key)
        ja = None
        if key in src:
            ja = cine.get('%s:%d' % (key, n))
        if ja is None:
            # ヒント音声: locals と同じ英語文（"..." 付き）
            enk = en.replace('\n', '\\n')
            ja = loc_en2ja.get(enk) or loc_en2ja.get(enk.strip())
        if ja is None:
            nomatch.append((key, n, en))
            continue
        s = format_ja(ja)
        if len(s.encode('utf-8')) > SUB_LINE_MAX:
            toolong.append((key, n, len(s.encode('utf-8')), s))
        h = fnv64(d[tp:tp + L])
        if h in subs and subs[h] != (L, s):
            raise SystemExit('同じ字幕データに別の訳があります: %s:%d' % (key, n))
        subs[h] = (L, s)
        chars |= plain_chars(s)
print('subs', len(subs), 'nomatch', len(nomatch), 'toolong', len(toolong))
for x in nomatch[:20]:
    print('  ', x)
if toolong:
    for x in toolong[:20]:
        print('  long', x[:3])
    raise SystemExit('字幕 1 行が %d バイトを超えています' % SUB_LINE_MAX)

def cstr(s):
    out = ''
    for c in s.encode('utf-8'):
        if c in (0x22, 0x5c, 0x3f) or c < 0x20 or c >= 0x7f:
            out += '\\%03o' % c   # ? も 8 進にする（トライグラフ対策）
        else:
            out += chr(c)
    return '"' + out + '"'

items = sorted(subs.items())
with open(os.path.join(ASI, 'subs_data.h'), 'w', encoding='ascii', newline='\n') as f:
    f.write('/* generated by tools/build_data.py: key = FNV-1a 64 of the subtitle block */\n')
    f.write('#define SUB_COUNT %d\n' % len(items))
    f.write('static const SubEntry g_subs[SUB_COUNT] = {\n')
    for h, (L, s) in items:
        f.write('  {0x%016xULL, %d, %s},\n' % (h, L, cstr(s)))
    f.write('};\n')
with open(os.path.join(ASI, 'ja_subs.txt'), 'w', encoding='utf-8', newline='\n') as f:
    for h, (L, s) in items:
        f.write('%016x\t%d\t%s\n' % (h, L, esc(s)))

# ---- prevontr.sch ----
sch = open(os.path.join(ROOT, 'orig/prevontr.sch'), 'rb').read().split(b'\r\n')
enl = [l for l in sch if l.startswith(b'lang_english')][0].decode()
q = enl[enl.index('"') + 1:enl.rindex('"')]
parts = re.split(r'(\\\(\d+(?:\.\d+)?\))', q)
segs = parts[0::2]; marks = parts[1::2]
out = []
for i, sg in enumerate(segs):
    ja = cine.get('prevontr.sch:%d' % i)
    if ja is None:
        raise SystemExit('prevontr.sch:%d がありません' % i)
    s = format_ja(ja)
    chars |= plain_chars(s)
    out.append(s)
    if i < len(marks):
        out.append(marks[i])
line = 'lang_japanese 2026-12-18 00:00:00 "' + ''.join(out) + '"'
open(os.path.join(OUT, 'ja_sch.txt'), 'w', encoding='utf-8', newline='\n').write(line + '\n')

# ---- フォント（元フォントにない文字だけ作る）----
def read_index(f):
    f.seek(0); n = struct.unpack('<I', f.read(4))[0]
    hs = struct.unpack('<%dI' % n, f.read(4 * n)); es = [struct.unpack('<4I', f.read(16)) for i in range(n)]
    return list(zip(hs, es))
bk = os.path.join(G, '日本語化バックアップ', 'patch.000')
pf = open(bk if os.path.exists(bk) else os.path.join(G, 'patch.000'), 'rb')
gb = None
for h, e in read_index(pf):
    if h == 0xb3aaafd6:
        pf.seek(e[1] * 0x800); gb = cdrm.decompress(pf.read(e[0]))
D = drm.parse(gb)
dtp = [s for s in D['secs'] if s['type'] == 7 and s['id'] == 0x2e][0]
dd = gb[dtp['off']:dtp['off'] + dtp['size']] + b'\0' * 12
n = struct.unpack_from('<I', dd, 12)[0]
if n > 300:
    raise SystemExit('元のフォントではない generalbank を読んでいます（日本語化済みの patch.000？）')
orig_cps = {struct.unpack_from('<I', dd, 0x30 + 12 * i)[0] for i in range(n)}
need = {c for c in chars if ord(c) not in orig_cps and not (0x1800 <= ord(c) <= 0x18ff)}
need.add('\u3000')
open(os.path.join(ROOT, 'build', 'charset.txt'), 'w', encoding='utf-8').write(''.join(sorted(need)))
mkfont.build(''.join(sorted(need)), OUT, os.path.join(ROOT, 'build', 'font_preview.png'))
print('chars (日本語フォントで作る分)', len(need), ' 元フォントの文字', len(orig_cps))
