// Tomb Raider: Underworld 日本語化パッチ 適用処理
// 元の patch.000（バックアップ）と bigfile から日本語用データを作り、新しい patch.000 を書き出す。
// Windows PowerShell 5.1 の Add-Type（C# 5）でコンパイルできる書き方にしている。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

public static class TruJpPatch
{
    // ゲーム内メニューで選べるのは、自分専用の locals.bin がある言語（英・仏・独・伊・西・蘭）だけ。
    // そこで「ENGLISH」の枠（言語 0）に日本語を入れ、英語は「Nederlands」の枠（言語 11）に移す。
    const int JA_LANG = 0;                   // 日本語を入れる言語番号（字幕のタグ）
    const int EN_LANG = 11;                  // 英語を移す言語番号（字幕のタグ）
    const uint MASK_NL_LOCALS = 0xffffffe0;  // 「Nederlands」の枠の locals.bin
    const int LABEL_EN_ID = 110;             // メニューの言語名（英語の枠）
    const int LABEL_NL_ID = 119;             // メニューの言語名（オランダ語の枠）
    const uint HASH_LOCALS = 0x7cd333d3;    // pc-w\local\locals.bin
    const uint HASH_GENERALBANK = 0xb3aaafd6; // pc-w\generalbank.drm
    const uint HASH_PREVONTR_SCH = 0xa58f6e5c; // \tr8\local\localization\movies\prevontr.sch
    const uint MASK_EN_LOCALS = 0xfffff7e1;
    const uint MASK_EN_VOICE = 0xffffffe1;
    const int FONT_DTP_SECTION_ID = 0x2e;
    const int FONT_TEX_SECTION_ID = 0x6d;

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

    static byte[] ReplaceFont(byte[] drm, byte[] glyphs, byte[] tex)
    {
        int cnt = (int)U32(drm, 0x14);
        uint nameSize = U32(drm, 4), padSize = U32(drm, 8);
        var secs = new List<Section>();
        int p = 24;
        for (int i = 0; i < cnt; i++)
        {
            var s = new Section();
            Buffer.BlockCopy(drm, p, s.Header, 0, 20);
            secs.Add(s);
            p += 20;
        }
        int namesPos = p;
        p += (int)(nameSize + padSize);
        foreach (var s in secs)
        {
            s.Reloc = new byte[s.RelocSize];
            Buffer.BlockCopy(drm, p, s.Reloc, 0, s.Reloc.Length); p += s.Reloc.Length;
            s.Data = new byte[s.Size];
            Buffer.BlockCopy(drm, p, s.Data, 0, s.Data.Length); p += s.Data.Length;
        }
        if (p != drm.Length) throw new Exception("generalbank の形式が想定と違います");
        Section dtp = null, tx = null;
        foreach (var s in secs)
        {
            if (s.Type == 7 && s.Id == FONT_DTP_SECTION_ID && s.Data.Length > 0x30 && U32(s.Data, 0) == FONT_TEX_SECTION_ID) dtp = s;
            if (s.Type == 5 && s.Id == FONT_TEX_SECTION_ID) tx = s;
        }
        if (dtp == null || tx == null) throw new Exception("generalbank にフォントが見つかりません");
        // グリフ表: 元のヘッダ＋ボタン記号（U+1800～18FF）の元エントリ＋日本語グリフ
        int oldN = (int)U32(dtp.Data, 0x0c);
        var ents = new SortedDictionary<uint, byte[]>();
        for (int i = 0; i < oldN; i++)
        {
            int o = 0x30 + i * 12;
            if (o + 12 > dtp.Data.Length) break;
            uint cp = U32(dtp.Data, o);
            if (cp >= 0x1800 && cp <= 0x18ff)
            {
                var e = new byte[12]; Buffer.BlockCopy(dtp.Data, o, e, 0, 12); ents[cp] = e;
            }
        }
        for (int o = 0; o + 12 <= glyphs.Length; o += 12)
        {
            uint cp = U32(glyphs, o);
            var e = new byte[12]; Buffer.BlockCopy(glyphs, o, e, 0, 12); ents[cp] = e;
        }
        var nd = new byte[0x30 + ents.Count * 12];
        Buffer.BlockCopy(dtp.Data, 0, nd, 0, 0x30);
        W32(nd, 0x0c, (uint)ents.Count);
        nd[0x14] = 0; nd[0x15] = 0; // 横の字間 0（字間はグリフ幅に含めてある）
        int k = 0x30;
        foreach (var kv in ents) { Buffer.BlockCopy(kv.Value, 0, nd, k, 12); k += 12; }
        dtp.Data = nd; dtp.Size = (uint)nd.Length;
        tx.Data = tex; tx.Size = (uint)tex.Length;
        // 書き戻し
        var o2 = new MemoryStream();
        o2.Write(drm, 0, 24);
        foreach (var s in secs) o2.Write(s.Header, 0, 20);
        o2.Write(drm, namesPos, (int)(nameSize + padSize));
        foreach (var s in secs) { o2.Write(s.Reloc, 0, s.Reloc.Length); o2.Write(s.Data, 0, s.Data.Length); }
        return o2.ToArray();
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

    // ---------------- 音声ファイル（字幕入り）----------------
    class MulMod { public int TextPos; public int OrigLen; public int FramePos; public string Ja; }

    // "lang\rtext\r" の並びから指定の言語を取り除く
    static byte[] StripLang(byte[] d, int pos, int len, int lang1, int lang2, out string en)
    {
        en = null;
        var o = new MemoryStream();
        int p = pos, end = pos + len;
        while (p < end)
        {
            int a = Array.IndexOf(d, (byte)13, p, end - p);
            if (a < 0) throw new Exception("字幕の形式が想定と違います");
            int b = Array.IndexOf(d, (byte)13, a + 1, end - a - 1);
            if (b < 0) throw new Exception("字幕の形式が想定と違います");
            string tag = Encoding.ASCII.GetString(d, p, a - p);
            if (tag == "0") en = Encoding.UTF8.GetString(d, a + 1, b - a - 1);
            if (tag != lang1.ToString() && tag != lang2.ToString()) o.Write(d, p, b + 1 - p);
            p = b + 1;
        }
        return o.ToArray();
    }

    static byte[] PatchMul(byte[] d, List<MulMod> mods)
    {
        mods.Sort((a, b) => a.TextPos.CompareTo(b.TextPos));
        var o = new MemoryStream();
        o.Write(d, 0, 0x800);
        int p = 0x800;
        int mi = 0;
        while (p + 16 <= d.Length)
        {
            uint t = U32(d, p), sz = U32(d, p + 4);
            int bodyStart = p + 16;
            int bodyEnd = bodyStart + (int)sz;
            if (mi < mods.Count && mods[mi].TextPos >= bodyStart && mods[mi].TextPos < bodyEnd)
            {
                var m = mods[mi++];
                if (mi < mods.Count && mods[mi].TextPos < bodyEnd) throw new Exception("1 ブロックに字幕が 2 つあります");
                int q = m.TextPos - bodyStart, f = m.FramePos - bodyStart;
                if (U32(d, m.TextPos - 4) != (uint)m.OrigLen) throw new Exception("字幕の長さが一致しません");
                if (U32(d, m.FramePos) != (uint)(sz - f - 4)) throw new Exception("フレームの長さが一致しません");
                var body = new MemoryStream();
                body.Write(d, bodyStart, q);
                string en;
                var txt = StripLang(d, m.TextPos, m.OrigLen, JA_LANG, EN_LANG, out en);
                if (en == null) throw new Exception("英語の字幕が見つかりません");
                var add = Encoding.UTF8.GetBytes(JA_LANG.ToString() + "\r" + m.Ja + "\r" + EN_LANG.ToString() + "\r" + en + "\r");
                body.Write(txt, 0, txt.Length);
                body.Write(add, 0, add.Length);
                // ゲームは字幕の直後を 16 バイト境界に切り上げた位置を次のフレームの先頭として読む。
                // そのため詰め物は 0〜15 バイトにする（終端の 0 は付けない。ゲームが自分で付ける）
                while (body.Length % 16 != 0) body.WriteByte(0);
                var nb = body.ToArray();
                W32(nb, q - 4, (uint)(txt.Length + add.Length));
                W32(nb, f, (uint)(nb.Length - f - 4));
                var hdr = new byte[16]; Buffer.BlockCopy(d, p, hdr, 0, 16);
                W32(hdr, 4, (uint)nb.Length);
                o.Write(hdr, 0, 16); o.Write(nb, 0, nb.Length);
            }
            else
            {
                o.Write(d, p, 16 + (int)sz);
            }
            p = bodyEnd;
        }
        if (p != d.Length) throw new Exception("音声ファイルの形式が想定と違います");
        if (mi != mods.Count) throw new Exception("字幕の位置が見つかりません");
        return o.ToArray();
    }

    // ---------------- メイン ----------------
    public static void Apply(string gameDir, string origPatch, string dataDir, string outPatch, Logger logger)
    {
        log = logger;
        var big0 = Path.Combine(gameDir, "bigfile.000");
        log("元の patch.000 を読み込んでいます…");
        var pidx = ReadIndex(origPatch);
        var bidx = ReadIndex(big0);
        var news = new List<NewEntry>();
        byte[] enLocals = null, nlLocals = null, genBank = null;
        NewEntry jaSlot = null, enSlot = null;
        foreach (var e in pidx)
        {
            var ne = new NewEntry();
            ne.Hash = e.Hash; ne.Mask = e.Mask; ne.SrcFile = origPatch; ne.SrcPos = (long)e.Offset * 0x800; ne.SrcSize = e.Size;
            if (e.Hash == HASH_LOCALS && e.Mask == MASK_EN_LOCALS) { enLocals = ReadFrom(origPatch, ne.SrcPos, e.Size); jaSlot = ne; }
            if (e.Hash == HASH_LOCALS && e.Mask == MASK_NL_LOCALS) { nlLocals = ReadFrom(origPatch, ne.SrcPos, e.Size); enSlot = ne; }
            if (e.Hash == HASH_GENERALBANK)
            {
                genBank = ReadFrom(origPatch, ne.SrcPos, e.Size);
                ne.Mask &= ~MASK_EN_LOCALS; // 英語の枠のフォントは日本語用に差し替える
            }
            news.Add(ne);
        }
        if (enLocals == null || nlLocals == null || genBank == null) throw new Exception("patch.000 に必要なファイルがありません（GOG 版の patch.000 か確認してください）");

        // 1. locals.bin（日本語）
        log("日本語テキストを作っています…");
        var ja = new Dictionary<int, string>();
        foreach (var line in File.ReadAllLines(Path.Combine(dataDir, "ja_locals.txt"), Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            ja[int.Parse(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
        }
        ja[LABEL_EN_ID] = "Japanese"; // メニューの言語名（英語用フォントでも表示できるよう英字）
        jaSlot.Data = BuildLocals(enLocals, ja);
        // 英語はオランダ語の枠へ。ファイル先頭の番号はオランダ語のものを残す
        var enMoved = BuildLocals(enLocals, new Dictionary<int, string> { { LABEL_NL_ID, "English" } });
        W32(enMoved, 0, U32(nlLocals, 0));
        enSlot.Data = enMoved;

        // 2. generalbank（日本語フォント入り）
        log("日本語フォントを組み込んでいます…");
        var drm = CdrmUnpack(genBank);
        var glyphs = File.ReadAllBytes(Path.Combine(dataDir, "jp_glyphs.bin"));
        var tex = File.ReadAllBytes(Path.Combine(dataDir, "jp_font.pcd"));
        var drm2 = ReplaceFont(drm, glyphs, tex);
        news.Add(new NewEntry { Hash = HASH_GENERALBANK, Mask = MASK_EN_LOCALS, Data = CdrmPack(drm2) });

        // 3. ムービー字幕（prevontr.sch）
        Entry schE = null;
        foreach (var e in bidx) if (e.Hash == HASH_PREVONTR_SCH) schE = e;
        if (schE != null)
        {
            string f; long pos; BigLocate(gameDir, schE, out f, out pos);
            var sch = ReadFrom(f, pos, schE.Size);
            var jaLine = File.ReadAllText(Path.Combine(dataDir, "ja_sch.txt"), Encoding.UTF8).TrimEnd('\r', '\n');
            var s = Encoding.UTF8.GetString(sch);
            var lines = new List<string>(s.TrimEnd('\r', '\n').Split(new string[] { "\r\n" }, StringSplitOptions.None));
            string enLine = lines.Find(x => x.StartsWith("lang_english "));
            if (enLine == null) throw new Exception("prevontr.sch に英語の行がありません");
            lines.RemoveAll(x => x.StartsWith("lang_english ") || x.StartsWith("lang_dutch "));
            lines.Add(jaLine.Replace("lang_japanese ", "lang_english "));
            lines.Add("lang_dutch " + enLine.Substring("lang_english ".Length));
            s = string.Join("\r\n", lines.ToArray()) + "\r\n";
            news.Add(new NewEntry { Hash = HASH_PREVONTR_SCH, Mask = 0xffffffff, Data = new UTF8Encoding(false).GetBytes(s) });
        }

        // 4. 字幕入りの音声ファイル（英語）に日本語の字幕を追加
        var mulMods = new Dictionary<uint, List<MulMod>>();
        var mulSize = new Dictionary<uint, uint>();
        foreach (var line in File.ReadAllLines(Path.Combine(dataDir, "ja_mul.txt"), Encoding.UTF8))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var c = line.Split(new char[] { '\t' }, 6);
            uint h = Convert.ToUInt32(c[0], 16);
            var m = new MulMod();
            m.TextPos = int.Parse(c[2]); m.OrigLen = int.Parse(c[3]); m.FramePos = int.Parse(c[4]);
            m.Ja = Unescape(c[5]);
            if (!mulMods.ContainsKey(h)) { mulMods[h] = new List<MulMod>(); mulSize[h] = uint.Parse(c[1]); }
            mulMods[h].Add(m);
        }
        int done = 0;
        foreach (var e in bidx)
        {
            if (e.Mask != MASK_EN_VOICE || !mulMods.ContainsKey(e.Hash)) continue;
            if (e.Size != mulSize[e.Hash]) throw new Exception("音声ファイルの大きさが想定と違います: " + e.Hash.ToString("x8"));
            string f; long pos; BigLocate(gameDir, e, out f, out pos);
            var d = ReadFrom(f, pos, e.Size);
            var nd = PatchMul(d, mulMods[e.Hash]);
            // 大きいので一時ファイルに書いておく
            var tmp = outPatch + ".tmp_" + e.Hash.ToString("x8");
            File.WriteAllBytes(tmp, nd);
            news.Add(new NewEntry { Hash = e.Hash, Mask = MASK_EN_VOICE, SrcFile = tmp, SrcPos = 0, SrcSize = (uint)nd.Length });
            done++;
            if (done % 50 == 0) log("字幕を追加しています… " + done + " / " + mulMods.Count);
        }
        if (done != mulMods.Count) throw new Exception("字幕入りの音声ファイルが一部見つかりません（" + done + " / " + mulMods.Count + "）");

        // 5. patch.000 を書き出す
        log("新しい patch.000 を書き出しています…");
        news.Sort((a, b) => a.Hash.CompareTo(b.Hash)); // List.Sort は不安定だが同じハッシュの順番は問わない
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
        foreach (var ne in news) if (ne.SrcFile != null && ne.SrcFile != origPatch) File.Delete(ne.SrcFile);
        if (File.Exists(outPatch)) File.Delete(outPatch);
        File.Move(tmpOut, outPatch);
        log("patch.000 を書き出しました（" + n + " ファイル）");
    }
}
