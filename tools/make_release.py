# 配布用の zip を作る
#   release/（README.txt・bat・data/apply.ps1）と、tools/TruJpPatch.cs・fonts/OFL.txt・
#   tools/build_data.py の出力（build/dist/data の ja_*.txt・jp_*）・tools/asi/build_asi.ps1 の出力
#   （TombRaiderUnderworld_JP.asi）を build/dist にまとめ、
#   dist/TombRaiderUnderworld_JP_Patch_v<版>.zip に入れる。
import os, sys, shutil, zipfile

VERSION = sys.argv[1] if len(sys.argv) > 1 else '2.0.0'
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIST = os.path.join(ROOT, 'build', 'dist')
TOP = 'Tomb Raider Underworld 日本語化パッチ'
GENERATED = ['ja_locals.txt', 'ja_sch.txt', 'jp_glyphs.bin', 'jp_font.pcd', 'TombRaiderUnderworld_JP.asi']
# 以前の版の配布物にあったもの（build/dist に残っていれば消す）
OBSOLETE = ['data/ja_mul.txt', '日本語にする.bat', '英語にする.bat']

os.makedirs(os.path.join(DIST, 'data'), exist_ok=True)
for g in GENERATED:
    if not os.path.exists(os.path.join(DIST, 'data', g)):
        raise SystemExit('build/dist/data/%s がありません。先に tools/build_data.py と tools/asi/build_asi.ps1 を実行してください。' % g)

for o in OBSOLETE:
    if os.path.exists(os.path.join(DIST, o)):
        os.remove(os.path.join(DIST, o))

rel = os.path.join(ROOT, 'release')
for dp, dn, fn in os.walk(rel):
    for f in fn:
        s = os.path.join(dp, f)
        d = os.path.join(DIST, os.path.relpath(s, rel))
        os.makedirs(os.path.dirname(d), exist_ok=True)
        if f.endswith('.bat') or f.endswith('.txt'):
            # bat と README は CRLF で書く
            t = open(s, 'rb').read().replace(b'\r\n', b'\n').replace(b'\n', b'\r\n')
            open(d, 'wb').write(t)
        else:
            shutil.copyfile(s, d)
shutil.copyfile(os.path.join(ROOT, 'tools', 'TruJpPatch.cs'), os.path.join(DIST, 'data', 'TruJpPatch.cs'))
shutil.copyfile(os.path.join(ROOT, 'fonts', 'OFL.txt'), os.path.join(DIST, 'data', 'OFL.txt'))

os.makedirs(os.path.join(ROOT, 'dist'), exist_ok=True)
out = os.path.join(ROOT, 'dist', 'TombRaiderUnderworld_JP_Patch_v%s.zip' % VERSION)
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for dp, dn, fn in os.walk(DIST):
        dn.sort()
        for f in sorted(fn):
            s = os.path.join(dp, f)
            z.write(s, TOP + '/' + os.path.relpath(s, DIST).replace(os.sep, '/'))
print(out, os.path.getsize(out))
