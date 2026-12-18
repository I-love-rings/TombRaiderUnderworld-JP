// Tomb Raider: Underworld 日本語化パッチ 適用処理（v2）
// 元の patch.000（バックアップ）と bigfile から日本語用データを作り、新しい patch.000 を書き出す。
// 日本語は言語 5 として追加する（英語・オランダ語などの既存の言語はそのまま残す）。
// Windows PowerShell 5.1 の Add-Type（C# 5）でコンパイルできる書き方にしている。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

public static class TruJpPatch
{
    const int JA_LANG = 5;                     // 日本語の言語番号（エンジンにもともとある番号）
    const uint JA_BIT = 1u << JA_LANG;
    const uint MASK_JA = 0xffffe020;           // 日本語専用のファイル（仏・独などの専用ファイルと同じ上位ビット）
    const int LABEL_JA_ID = 118;               // メニューの言語名（使われていない「Hungarian」の枠を使う）
    const string LABEL_JA = "日本語";
    const uint HASH_LOCALS = 0x7cd333d3;       // pc-w\local\locals.bin
    const uint HASH_GENERALBANK = 0xb3aaafd6;  // pc-w\generalbank.drm
    const uint HASH_PREVONTR_SCH = 0xa58f6e5c; // \tr8\local\localization\movies\prevontr.sch
    const uint MASK_EN_LOCALS = 0xfffff7e1;
    const int FONT_DTP_SECTION_ID = 0x2e;
    const int FONT_TEX_SECTION_ID = 0x6d;
    const int OPTIONS_SCRIPT_ID = 130;         // オプション＞オーディオ/ビジュアル画面のスクリプト
    const int ORIG_AREA_H = 152;               // 新しいフォントテクスチャの上端の、元のグリフを並べ直す領域
    const int ROW_H = 49, CELL_H = 46, GAP = 2;
    const int ORIG_SPACING = 4;                // 元フォントの字間（グリフ幅に焼き込む）

    public delegate void Logger(string s);
    static Logger log;

    class Entry
    {
        public uint Hash;
        public uint Size;
        public uint Offset; // 0x800 単位
        public uint Mask;
        public uint Zero;
    }

    class NewEntry
    {
        public uint Hash;
        public uint Mask;
        public byte[] Data;       // メモリ上のデータ
        public string SrcFile;    // または元ファイルからのコピー
        public long SrcPos;
        public uint SrcSize;
    }

    static List<Entry> ReadIndex(string path)
    {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read))
        using (var r = new BinaryReader(f))
        {
            int n = r.ReadInt32();
            var hs = new uint[n];
            for (int i = 0; i < n; i++) hs[i] = r.ReadUInt32();
            var list = new List<Entry>();
            for (int i = 0; i < n; i++)
            {
                var e = new Entry();
                e.Hash = hs[i]; e.Size = r.ReadUInt32(); e.Offset = r.ReadUInt32(); e.Mask = r.ReadUInt32(); e.Zero = r.ReadUInt32();
                list.Add(e);
            }
            return list;
        }
    }

    static byte[] ReadFrom(string path, long pos, uint size)
    {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read))
        {
            f.Seek(pos, SeekOrigin.Begin);
            var b = new byte[size];
            int got = 0;
            while (got < size)
            {
                int k = f.Read(b, got, (int)size - got);
                if (k <= 0) throw new Exception("読み込みに失敗しました: " + path);
                got += k;
            }
            return b;
        }
    }

    static void BigLocate(string gameDir, Entry e, out string file, out long pos)
    {
        long g = (long)e.Offset * 0x800;
        long fn = g / 0x7FF00000L;
        pos = g % 0x7FF00000L;
        file = Path.Combine(gameDir, "bigfile." + fn.ToString("000"));
    }

    static uint U32(byte[] b, int p) { return BitConverter.ToUInt32(b, p); }
    static void W32(byte[] b, int p, uint v) { var x = BitConverter.GetBytes(v); Buffer.BlockCopy(x, 0, b, p, 4); }

    // ---------------- CDRM ----------------
    static byte[] CdrmUnpack(byte[] d)
    {
        var outp = new MemoryStream();
        int p = 0;
        while (p + 16 <= d.Length && d[p] == 'C' && d[p + 1] == 'D' && d[p + 2] == 'R' && d[p + 3] == 'M')
        {
            int cnt = (int)U32(d, p + 8);
            int q = p + 16 + 8 * cnt;
            q = (q + 15) & ~15;
            for (int i = 0; i < cnt; i++)
            {
                uint a = U32(d, p + 16 + 8 * i);
                int csize = (int)U32(d, p + 20 + 8 * i);
                int type = (int)(a & 0xff);
                int usize = (int)(a >> 8);
                if (type == 1)
                {
                    outp.Write(d, q, usize);
                }
                else if (type == 2)
                {
                    using (var ms = new MemoryStream(d, q + 2, csize - 2))
                    using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                    {
                        var buf = new byte[usize];
                        int got = 0;
                        while (got < usize)
                        {
                            int k = ds.Read(buf, got, usize - got);
                            if (k <= 0) break;
                            got += k;
                        }
                        if (got != usize) throw new Exception("CDRM の展開に失敗しました");
                        outp.Write(buf, 0, usize);
                    }
                }
                else throw new Exception("未知の CDRM ブロック形式: " + type);
                q += csize;
                q = (q + 15) & ~15;
            }
            p = q;
        }
        return outp.ToArray();
    }

    static uint Adler32(byte[] b)
    {
        uint a = 1, s = 0;
        for (int i = 0; i < b.Length; i++)
        {
            a = (a + b[i]) % 65521;
            s = (s + a) % 65521;
        }
        return (s << 16) | a;
    }

    static byte[] Zlib(byte[] raw)
    {
        var ms = new MemoryStream();
        ms.WriteByte(0x78); ms.WriteByte(0x9c);
        using (var ds = new DeflateStream(ms, CompressionMode.Compress, true))
        {
            ds.Write(raw, 0, raw.Length);
        }
        uint ad = Adler32(raw);
        ms.WriteByte((byte)(ad >> 24)); ms.WriteByte((byte)(ad >> 16)); ms.WriteByte((byte)(ad >> 8)); ms.WriteByte((byte)ad);
        return ms.ToArray();
    }

    static byte[] CdrmPack(byte[] d)
    {
        const int BLK = 0x40000;
        int cnt = (d.Length + BLK - 1) / BLK;
        var blocks = new List<byte[]>();
        var usizes = new List<int>();
        for (int i = 0; i < cnt; i++)
        {
            int n = Math.Min(BLK, d.Length - i * BLK);
            var raw = new byte[n];
            Buffer.BlockCopy(d, i * BLK, raw, 0, n);
            blocks.Add(Zlib(raw));
            usizes.Add(n);
        }
        var o = new MemoryStream();
        var w = new BinaryWriter(o);
        w.Write(Encoding.ASCII.GetBytes("CDRM")); w.Write(0); w.Write(cnt); w.Write(0);
        for (int i = 0; i < cnt; i++) { w.Write((uint)((usizes[i] << 8) | 2)); w.Write((uint)blocks[i].Length); }
        while (o.Length % 16 != 0) w.Write((byte)0);
        for (int i = 0; i < cnt; i++)
        {
            w.Write(blocks[i]);
            while (o.Length % 16 != 0) w.Write((byte)0);
        }
        w.Flush();
        return o.ToArray();
    }

    // ---------------- DRM ----------------
    class Section
    {
        public byte[] Header = new byte[20];
        public uint Size { get { return U32(Header, 0); } set { W32(Header, 0, value); } }
        public int Type { get { return Header[4]; } }
        public uint RelocSize { get { return U32(Header, 8) >> 8; } }
        public uint Id { get { return U32(Header, 12); } }
        public byte[] Reloc;
        public byte[] Data;
    }

    // ---------------- locals.bin ----------------
    static string Unescape(string s)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                char n = s[++i];
                if (n == 'n') sb.Append('\n');
                else if (n == 'r') sb.Append('\r');
                else if (n == 't') sb.Append('\t');
                else sb.Append(n);
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    static byte[] BuildLocals(byte[] en, Dictionary<int, string> ja)
    {
        int n = (int)U32(en, 4);
        var strs = new byte[n][];
        for (int i = 0; i < n; i++)
        {
            uint off = U32(en, 8 + 4 * i);
            string t;
            if (ja.TryGetValue(i, out t)) strs[i] = Encoding.UTF8.GetBytes(t);
            else if (off != 0)
            {
                int e = (int)off; while (en[e] != 0) e++;
                strs[i] = new byte[e - off]; Buffer.BlockCopy(en, (int)off, strs[i], 0, strs[i].Length);
            }
        }
        var o = new MemoryStream();
        var w = new BinaryWriter(o);
        w.Write(U32(en, 0)); w.Write(n);
        long tbl = o.Position;
        for (int i = 0; i < n; i++) w.Write(0);
        var offs = new uint[n];
        for (int i = 0; i < n; i++)
        {
            if (strs[i] == null) continue;
            offs[i] = (uint)o.Position;
            w.Write(strs[i]); w.Write((byte)0);
        }
        w.Flush();
        var b = o.ToArray();
        for (int i = 0; i < n; i++) W32(b, (int)tbl + 4 * i, offs[i]);
        return b;
    }

    // ---------------- DRM ----------------
    class Drm
    {
        public byte[] Head;       // 先頭 24 バイト
        public List<Section> Secs = new List<Section>();
        public byte[] Names;      // 名前領域と詰め物
    }

    static Drm ParseDrm(byte[] drm)
    {
        var r = new Drm();
        r.Head = new byte[24]; Buffer.BlockCopy(drm, 0, r.Head, 0, 24);
        int cnt = (int)U32(drm, 0x14);
        uint nameSize = U32(drm, 4), padSize = U32(drm, 8);
        int p = 24;
        for (int i = 0; i < cnt; i++)
        {
            var s = new Section();
            Buffer.BlockCopy(drm, p, s.Header, 0, 20);
            r.Secs.Add(s);
            p += 20;
        }
        r.Names = new byte[nameSize + padSize];
        Buffer.BlockCopy(drm, p, r.Names, 0, r.Names.Length);
        p += r.Names.Length;
        foreach (var s in r.Secs)
        {
            s.Reloc = new byte[s.RelocSize];
            Buffer.BlockCopy(drm, p, s.Reloc, 0, s.Reloc.Length); p += s.Reloc.Length;
            s.Data = new byte[s.Size];
            Buffer.BlockCopy(drm, p, s.Data, 0, s.Data.Length); p += s.Data.Length;
        }
        if (p != drm.Length) throw new Exception("generalbank の形式が想定と違います");
        return r;
    }

    static byte[] WriteDrm(Drm r)
    {
        var o = new MemoryStream();
        o.Write(r.Head, 0, 24);
        foreach (var s in r.Secs) o.Write(s.Header, 0, 20);
        o.Write(r.Names, 0, r.Names.Length);
        foreach (var s in r.Secs) { o.Write(s.Reloc, 0, s.Reloc.Length); o.Write(s.Data, 0, s.Data.Length); }
        return o.ToArray();
    }

    // ---------------- フォント ----------------
    // 元のフォント（ラテン文字など）はそのまま使い、日本語のグリフを足す。全言語で同じフォントを使う。
    // ・元の字間（4px）は各グリフの幅に焼き込み、フォントの字間は 0 にする（改行位置の目印 0x1E を幅 0 にするため）。
    //   そのため元のグリフは右に 4px の透明な列を付けて、新しいテクスチャの上端に並べ直す。
    // ・ボタン記号（U+1800～18FF）は別のテクスチャを指すので、そのまま残す。
    static void MergeFont(Drm drm, byte[] jpGlyphs, byte[] jpTex)
    {
        Section dtp = null, tx = null;
        foreach (var s in drm.Secs)
        {
            if (s.Type == 7 && s.Id == FONT_DTP_SECTION_ID && s.Data.Length > 0x30 && U32(s.Data, 0) == FONT_TEX_SECTION_ID) dtp = s;
            if (s.Type == 5 && s.Id == FONT_TEX_SECTION_ID) tx = s;
        }
        if (dtp == null || tx == null) throw new Exception("generalbank にフォントが見つかりません");
        if (dtp.Data[0x14] != ORIG_SPACING || dtp.Data[0x15] != 0) throw new Exception("フォントの字間が想定と違います");
        // 元のテクスチャ（A8R8G8B8）
        var ot = tx.Data;
        if (ot[0] != 'P' || ot[1] != 'C' || ot[2] != 'D' || ot[3] != '9' || U32(ot, 4) != 21) throw new Exception("フォントのテクスチャ形式が想定と違います");
        int ow = BitConverter.ToUInt16(ot, 16), oh = BitConverter.ToUInt16(ot, 18);
        if (24 + ow * oh * 4 > ot.Length) throw new Exception("フォントのテクスチャの大きさが想定と違います");
        // 日本語のテクスチャ（DXT5、上端 ORIG_AREA_H 行は空き）
        if (jpTex[0] != 'P' || jpTex[4] != 'D' || jpTex[7] != '5') throw new Exception("jp_font.pcd の形式が想定と違います");
        int tw = BitConverter.ToUInt16(jpTex, 16), th = BitConverter.ToUInt16(jpTex, 18);
        var tex = (byte[])jpTex.Clone();

        // 元のグリフ表（最後のエントリが 1 バイト欠けていることがある）
        int oldN = (int)U32(dtp.Data, 0x0c);
        var od = new byte[0x30 + oldN * 12];
        Buffer.BlockCopy(dtp.Data, 0, od, 0, Math.Min(dtp.Data.Length, od.Length));
        var ents = new SortedDictionary<uint, byte[]>();
        int px = 2, py = 0;
        var alpha = new byte[tw * ORIG_AREA_H];
        for (int i = 0; i < oldN; i++)
        {
            int o = 0x30 + i * 12;
            uint cp = U32(od, o);
            var e = new byte[12]; Buffer.BlockCopy(od, o, e, 0, 12);
            if (cp >= 0x1800 && cp <= 0x18ff) { ents[cp] = e; continue; }
            int w = e[4], gx = BitConverter.ToUInt16(e, 6), gy = BitConverter.ToUInt16(e, 8);
            int nw = w + ORIG_SPACING;
            if (nw > 255) throw new Exception("グリフの幅が大きすぎます");
            if (px + nw + GAP > tw) { px = 2; py += ROW_H; }
            if (py + CELL_H > ORIG_AREA_H) throw new Exception("元のグリフが領域に収まりません");
            for (int yy = 0; yy < CELL_H; yy++)
            {
                int sy = gy + yy;
                if (sy >= oh) break;
                for (int xx = 0; xx < w; xx++)
                {
                    int sx = gx + xx;
                    if (sx >= ow) break;
                    alpha[(py + yy) * tw + px + xx] = ot[24 + (sy * ow + sx) * 4 + 3];
                }
            }
            e[4] = (byte)nw;
            e[6] = (byte)px; e[7] = (byte)(px >> 8);
            e[8] = (byte)py; e[9] = (byte)(py >> 8);
            ents[cp] = e;
            px += nw + GAP;
        }
        // 日本語のグリフ（元のフォントにある文字は元のものを使う）
        for (int o = 0; o + 12 <= jpGlyphs.Length; o += 12)
        {
            uint cp = U32(jpGlyphs, o);
            if (ents.ContainsKey(cp)) continue;
            var e = new byte[12]; Buffer.BlockCopy(jpGlyphs, o, e, 0, 12); ents[cp] = e;
        }
        // 上端の領域を DXT5（白＋アルファ）にして書き込む
        EncodeDxt5White(alpha, tw, ORIG_AREA_H, tex, 24);

        var nd = new byte[0x30 + ents.Count * 12];
        Buffer.BlockCopy(od, 0, nd, 0, 0x30);
        W32(nd, 0x0c, (uint)ents.Count);
        nd[0x14] = 0; nd[0x15] = 0; // 字間 0（字間はグリフ幅に含めてある）
        int k = 0x30;
        foreach (var kv in ents) { Buffer.BlockCopy(kv.Value, 0, nd, k, 12); k += 12; }
        dtp.Data = nd; dtp.Size = (uint)nd.Length;
        tx.Data = tex; tx.Size = (uint)tex.Length;
    }

    // 白一色＋アルファの DXT5。alpha: w×h（h は 4 の倍数）。dst の pos から w/4 ブロック幅で並ぶテクスチャの上端に書く
    static void EncodeDxt5White(byte[] alpha, int w, int h, byte[] dst, int pos)
    {
        var blk = new int[16];
        var lv = new int[8];
        for (int by = 0; by < h / 4; by++)
            for (int bx = 0; bx < w / 4; bx++)
            {
                int a0 = 0, a1 = 255;
                for (int i = 0; i < 16; i++)
                {
                    int v = alpha[(by * 4 + i / 4) * w + bx * 4 + i % 4];
                    blk[i] = v;
                    if (v > a0) a0 = v;
                    if (v < a1) a1 = v;
                }
                ulong bits = 0;
                if (a0 != a1)
                {
                    lv[0] = a0; lv[1] = a1;
                    for (int t = 1; t <= 6; t++) lv[1 + t] = ((7 - t) * a0 + t * a1) / 7;
                    for (int i = 0; i < 16; i++)
                    {
                        int best = 0, bd = 1000;
                        for (int t = 0; t < 8; t++) { int dd = Math.Abs(blk[i] - lv[t]); if (dd < bd) { bd = dd; best = t; } }
                        bits |= (ulong)best << (3 * i);
                    }
                }
                int o = pos + (by * (w / 4) + bx) * 16;
                dst[o] = (byte)a0; dst[o + 1] = (byte)a1;
                for (int i = 0; i < 6; i++) dst[o + 2 + i] = (byte)(bits >> (8 * i));
                dst[o + 8] = 0xff; dst[o + 9] = 0xff; dst[o + 10] = 0xff; dst[o + 11] = 0xff;
                dst[o + 12] = 0; dst[o + 13] = 0; dst[o + 14] = 0; dst[o + 15] = 0;
            }
    }

    // ---------------- オプション画面のスクリプト ----------------
    // 言語の切り替え順に日本語（5）を入れる。使われていない言語（ポーランド語 7・ハンガリー語 12）の分岐を使う。
    //   右: … 西 4 → 蘭 11 → 日 5 → 英 0   左: 英 0 → 日 5 → 蘭 11 → 西 4 …
    //   言語名の表示: 言語 12 用のラベル（テキスト 118）を言語 5 で表示する
    static readonly int[,] SCRIPT_EDITS = {
        // 位置, 元の値, 新しい値（いずれも op03 の即値）
        { 0x2620, 0, 5 },   // 右: 蘭 11 の次 → 5
        { 0x264C, 7, 5 },   // 右: 7 の分岐 → 5 の分岐に
        { 0x266C, 10, 0 },  //     その次 → 英 0
        { 0x29F4, 11, 5 },  // 左: 英 0 の次 → 5
        { 0x28F4, 7, 5 },   // 左: 7 の分岐 → 5 の分岐に
        { 0x2914, 12, 11 }, //     その次 → 蘭 11
        { 0x0DF0, 12, 5 },  // ラベル: 12 の分岐 → 5 の分岐に
    };

    static void PatchOptionsScript(Drm drm)
    {
        Section sc = null;
        foreach (var s in drm.Secs) if (s.Type == 8 && s.Id == OPTIONS_SCRIPT_ID) sc = s;
        if (sc == null) throw new Exception("オプション画面のスクリプトが見つかりません");
        for (int i = 0; i < SCRIPT_EDITS.GetLength(0); i++)
        {
            int pos = SCRIPT_EDITS[i, 0];
            uint want = 0x03000000u | (uint)SCRIPT_EDITS[i, 1];
            if (U32(sc.Data, pos) != want) throw new Exception("オプション画面のスクリプトが想定と違います（位置 0x" + pos.ToString("x") + "）");
        }
        for (int i = 0; i < SCRIPT_EDITS.GetLength(0); i++)
            W32(sc.Data, SCRIPT_EDITS[i, 0], 0x03000000u | (uint)SCRIPT_EDITS[i, 2]);
    }

    // ---------------- メイン ----------------
    public static void Apply(string gameDir, string origPatch, string dataDir, string outPatch, Logger logger)
    {
        log = logger;
        var big0 = Path.Combine(gameDir, "bigfile.000");
        log("元の patch.000 を読み込んでいます…");
        var pidx = ReadIndex(origPatch);
        var bidx = ReadIndex(big0);
        foreach (var e in pidx) if ((e.Mask & 0xffffe000) == 0 || e.Mask == MASK_JA) throw new Exception("バックアップの patch.000 が元のものではありません（日本語化済みのファイルです）");
        var news = new List<NewEntry>();
        byte[] enLocals = null;
        NewEntry genBank = null;
        int nLocals = 0;
        var label = new Dictionary<int, string> { { LABEL_JA_ID, LABEL_JA } };
        foreach (var e in pidx)
        {
            var ne = new NewEntry();
            ne.Hash = e.Hash; ne.Mask = e.Mask; ne.SrcFile = origPatch; ne.SrcPos = (long)e.Offset * 0x800; ne.SrcSize = e.Size;
            if (e.Hash == HASH_LOCALS)
            {
                // 各言語のテキスト: 言語名 118 を「日本語」にし、日本語（ビット 5）には使わせない
                var d = ReadFrom(origPatch, ne.SrcPos, e.Size);
                if (e.Mask == MASK_EN_LOCALS) enLocals = d;
                ne.Data = BuildLocals(d, label);
                ne.Mask &= ~JA_BIT;
                nLocals++;
            }
            if (e.Hash == HASH_GENERALBANK) genBank = ne;
            news.Add(ne);
        }
        if (enLocals == null || genBank == null || nLocals < 6) throw new Exception("patch.000 に必要なファイルがありません（GOG 版の patch.000 か確認してください）");

        // 1. locals.bin（日本語、言語 5 専用）
        log("日本語テキストを作っています…");
        var ja = new Dictionary<int, string>();
        foreach (var line in File.ReadAllLines(Path.Combine(dataDir, "ja_locals.txt"), Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            ja[int.Parse(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
        }
        ja[LABEL_JA_ID] = LABEL_JA;
        var jaLocals = BuildLocals(enLocals, ja);
        W32(jaLocals, 0, (uint)JA_LANG);
        news.Add(new NewEntry { Hash = HASH_LOCALS, Mask = MASK_JA, Data = jaLocals });

        // 2. generalbank（日本語を足したフォント、言語の切り替え順）。全言語で共通
        log("フォントとオプション画面を書き換えています…");
        var drm = ParseDrm(CdrmUnpack(ReadFrom(origPatch, genBank.SrcPos, genBank.SrcSize)));
        MergeFont(drm, File.ReadAllBytes(Path.Combine(dataDir, "jp_glyphs.bin")), File.ReadAllBytes(Path.Combine(dataDir, "jp_font.pcd")));
        PatchOptionsScript(drm);
        genBank.Data = CdrmPack(WriteDrm(drm));

        // 3. あらすじムービーの字幕（prevontr.sch）に lang_japanese の行を足す
        Entry schE = null;
        foreach (var e in bidx) if (e.Hash == HASH_PREVONTR_SCH) schE = e;
        if (schE == null) throw new Exception("bigfile に prevontr.sch がありません");
        {
            string f; long pos; BigLocate(gameDir, schE, out f, out pos);
            var sch = ReadFrom(f, pos, schE.Size);
            var jaLine = File.ReadAllText(Path.Combine(dataDir, "ja_sch.txt"), Encoding.UTF8).TrimEnd('\r', '\n');
            var s = Encoding.UTF8.GetString(sch);
            var lines = new List<string>(s.TrimEnd('\r', '\n').Split(new string[] { "\r\n" }, StringSplitOptions.None));
            if (lines.Find(x => x.StartsWith("lang_english ")) == null) throw new Exception("prevontr.sch に英語の行がありません");
            lines.RemoveAll(x => x.StartsWith("lang_japanese "));
            lines.Add(jaLine);
            s = string.Join("\r\n", lines.ToArray()) + "\r\n";
            news.Add(new NewEntry { Hash = HASH_PREVONTR_SCH, Mask = schE.Mask, Data = new UTF8Encoding(false).GetBytes(s) });
        }
        // ムービーの字幕は DLL（TombRaiderUnderworld_JP.asi）が表示のときに足す（音声ファイルは書き換えない）

        // 4. patch.000 を書き出す
        log("新しい patch.000 を書き出しています…");
        news.Sort((a, b) => a.Hash.CompareTo(b.Hash)); // 同じハッシュの順番は問わない（マスクが重ならない）
        int n = news.Count;
        long hdr = 4 + 4L * n + 16L * n;
        long pos0 = (hdr + 0x7ff) & ~0x7ffL;
        var tmpOut = outPatch + ".new";
        using (var fo = new FileStream(tmpOut, FileMode.Create, FileAccess.Write))
        {
            var w = new BinaryWriter(fo);
            w.Write(new byte[pos0]);
            var offs = new uint[n];
            var sizes = new uint[n];
            for (int i = 0; i < n; i++)
            {
                var ne = news[i];
                long cur = fo.Position;
                offs[i] = (uint)(cur / 0x800);
                byte[] data = ne.Data ?? ReadFrom(ne.SrcFile, ne.SrcPos, ne.SrcSize);
                w.Write(data);
                sizes[i] = (uint)data.Length;
                long pad = ((fo.Position + 0x7ff) & ~0x7ffL) - fo.Position;
                if (pad > 0) w.Write(new byte[pad]);
            }
            fo.Seek(0, SeekOrigin.Begin);
            w.Write(n);
            for (int i = 0; i < n; i++) w.Write(news[i].Hash);
            for (int i = 0; i < n; i++) { w.Write(sizes[i]); w.Write(offs[i]); w.Write(news[i].Mask); w.Write(0); }
            w.Flush();
        }
        if (File.Exists(outPatch)) File.Delete(outPatch);
        File.Move(tmpOut, outPatch);
        log("patch.000 を書き出しました（" + n + " ファイル）");
    }
}
