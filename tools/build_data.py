# 翻訳 JSON から配布用データ（build/dist/data）を作る
#   ja_locals.txt  : id<TAB>整形済み日本語（\n と \\ をエスケープ）
#   ja_mul.txt     : hash<TAB>元サイズ<TAB>字幕位置<TAB>元の長さ<TAB>フレーム位置<TAB>日本語
#   ja_sch.txt     : prevontr.sch に追加する lang_japanese 行
#   jp_glyphs.bin / jp_font.pcd : フォント
# 先に tools/prepare.py でゲームから英語の元データ（text/src/all_en.json・orig/prevontr.sch）を取り出しておく
import sys, os, json, glob, re, struct, collections
sys.path.insert(0, os.path.dirname(__file__))
from jptext import format_ja, plain_chars
from bigindex import index, GAME
from mul import texts, parse_text, frame_pos
import mkfont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
G = GAME  # ゲームのフォルダ（tools/bigindex.py で設定）
OUT = os.path.join(ROOT, 'build', 'dist', 'data')
os.makedirs(OUT, exist_ok=True)

def esc(s):
    return s.replace('\\', '\\\\').replace('\n', '\\n').replace('\r', '\\r').replace('\t', '\\t')

# ---- locals ----
loc = json.load(open(os.path.join(ROOT, 'text/src/all_en.json'), encoding='utf-8'))
ja_by_id = {}
for f in sorted(glob.glob(os.path.join(ROOT, 'text/ja/loc_*.json'))):
    for k, v in json.load(open(f, encoding='utf-8')).items():
        ja_by_id[int(k)] = v
# 同じ英語は同じ訳を使う（バッチは英語の重複を除いて作ってある）
fx0 = os.path.join(ROOT, 'text/fixes.json')
if os.path.exists(fx0):
    for k, v in json.load(open(fx0, encoding='utf-8')).items():
        ja_by_id[int(k)] = v
ja_by_en = {}
for x in loc:
    if x['id'] in ja_by_id:
        ja_by_en[x['en']] = ja_by_id[x['id']]
fixes = {}
fx = os.path.join(ROOT, 'text/fixes.json')
if os.path.exists(fx):
    fixes = {int(k): v for k, v in json.load(open(fx, encoding='utf-8')).items()}
chars = set()
missing = []
lines = []
final_loc = {}
for x in loc:
    i = x['id']
    if i >= 5000:
        continue  # 設定画面・エラーダイアログ（Windows 標準の表示）は英語のまま
    t = fixes.get(i) or ja_by_id.get(i) or ja_by_en.get(x['en'])
    if t is None:
        missing.append(i)
        continue
    s = format_ja(t)
    final_loc[i] = s
    chars |= plain_chars(s)
    lines.append('%d\t%s' % (i, esc(s)))
open(os.path.join(OUT, 'ja_locals.txt'), 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')
print('locals', len(lines), 'missing', len(missing), missing[:20])

# ---- ムービー字幕 ----
cine = {}
for f in sorted(glob.glob(os.path.join(ROOT, 'text/ja/cine_*.json'))):
    cine.update(json.load(open(f, encoding='utf-8')))
cine_fix = {}
cf = os.path.join(ROOT, 'text/cine_fixes.json')
if os.path.exists(cf):
    cine_fix = json.load(open(cf, encoding='utf-8'))
cine.update(cine_fix)
# ムービー字幕の訳がある音声ファイル（キーは「ハッシュ:番号」）
src = {k.split(':')[0] for k in cine if not k.startswith('prevontr.sch')}
loc_en2ja = {}
for x in loc:
    if x['id'] in final_loc:
        loc_en2ja.setdefault(x['en'], (fixes.get(x['id']) or ja_by_id.get(x['id']) or ja_by_en.get(x['en'])))

en_entries = [(k, e) for k, e in index('bigfile.000') if e[2] == 0xffffffe1]
fh = {}
def read(e):
    g = e[1] * 0x800; fn = g // 0x7FF00000; o = g % 0x7FF00000
    if fn not in fh:
        fh[fn] = open(os.path.join(G, 'bigfile.%03d' % fn), 'rb')
    f = fh[fn]; f.seek(o); return f.read(e[0])

mul_lines = []
nomatch = []
for k, e in en_entries:
    d = read(e)
    ts = [(bp, tp, L) for bp, tp, L in texts(d)]
    ts_en = []
    for bp, tp, L in ts:
        dd = dict(parse_text(d[tp:tp + L]))
        if 0 in dd:
            ts_en.append((bp, tp, L, dd[0].decode('utf-8')))
    if not ts_en:
        continue
    key = hex(k)
    for n, (bp, tp, L, en) in enumerate(sorted(ts_en, key=lambda x: x[1])):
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
        fp = frame_pos(d, bp, tp)
        assert len(fp) == 1
        s = format_ja(ja)
        chars |= plain_chars(s)
        mul_lines.append('%08x\t%d\t%d\t%d\t%d\t%s' % (k, e[0], tp, L, fp[0], esc(s)))
open(os.path.join(OUT, 'ja_mul.txt'), 'w', encoding='utf-8', newline='\n').write('\n'.join(mul_lines) + '\n')
print('mul', len(mul_lines), 'nomatch', len(nomatch))
for x in nomatch[:20]:
    print('  ', x)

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
line = 'lang_japanese 2026-12-12 00:00:00 "' + ''.join(out) + '"'
open(os.path.join(OUT, 'ja_sch.txt'), 'w', encoding='utf-8', newline='\n').write(line + '\n')

# ---- フォント ----
base = ''.join(chr(c) for c in range(0x21, 0x7f)) + ''.join(chr(c) for c in range(0xa1, 0x100))
base += '\u2002\u3000…―–—‘’“”•™€'
allc = set(base) | chars
allc = {c for c in allc if ord(c) < 0x1800 or ord(c) > 0x18ff}
open(os.path.join(ROOT, 'build', 'charset.txt'), 'w', encoding='utf-8').write(''.join(sorted(allc)))
mkfont.build(''.join(sorted(allc)), OUT, os.path.join(ROOT, 'build', 'font_preview.png'))
nonjis = [c for c in allc if ord(c) > 0x7f]
print('chars', len(allc))
