/*
 * Tomb Raider: Underworld 日本語化パッチ（GOG 版）用 DLL
 * Ultimate ASI Loader（GOG 版に同梱の binkw32.dll）が読み込む。
 *
 * 1. 字幕の言語が 5（日本語）のとき、起動時に字幕がオフに戻される処理を止める
 * 2. 文字列の折り返しで、半角スペースのほか 0x1E（改行位置の目印。フォントでは幅 0）でも改行する
 * 3. ムービー・会話の字幕データに日本語（言語 5）を足す（音声ファイルは書き換えない）
 *
 * 書き換える場所の元のバイトを確かめ、1 か所でも違えば何も書き換えない（ログを残す）。
 * ビルド: tools/build_asi.ps1
 */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>

typedef struct { uint64_t key; int len; const char *ja; } SubEntry;
#include "subs_data.h"

/* ---- tru.exe（GOG 版）のアドレス ---- */
#define A_SUBRESET_LANG5   0x477E92u  /* 起動時の字幕言語リセット表（言語 5 の行） */
#define A_WRAP_SPACE       0x475CA5u  /* 折り返し: cmp edi,0x20 / jne */
#define A_WRAP_BREAK       0x475CAAu  /* 折り返し: 改行できる位置の処理 */
#define A_WRAP_OTHER       0x475CCBu  /* 折り返し: ふつうの文字の処理 */
#define A_SUB_CALL         0x4574ECu  /* call 字幕データの解析（0x4538D0） */
#define A_SUB_PARSE        0x4538D0u

#define JA_LANG 5

static const uint8_t ORIG_SUBRESET[] = {0x01};
static const uint8_t ORIG_WRAP[] = {0x83, 0xFF, 0x20, 0x75, 0x21};
static const uint8_t ORIG_SUBCALL[] = {0xE8, 0xDF, 0xC3, 0xFF, 0xFF};

/* ---- 小さな補助 ---- */
static void mem_copy(void *d, const void *s, size_t n) { uint8_t *a = d; const uint8_t *b = s; while (n--) *a++ = *b++; }
static int mem_eq(const void *d, const void *s, size_t n) { const uint8_t *a = d, *b = s; while (n--) if (*a++ != *b++) return 0; return 1; }
static size_t str_len(const char *s) { size_t n = 0; while (s[n]) n++; return n; }

static void patch_bytes(uintptr_t addr, const void *src, size_t n)
{
    DWORD old;
    VirtualProtect((void *)addr, n, PAGE_EXECUTE_READWRITE, &old);
    mem_copy((void *)addr, src, n);
    VirtualProtect((void *)addr, n, old, &old);
    FlushInstructionCache(GetCurrentProcess(), (void *)addr, n);
}

static void put_rel(uint8_t *at, uintptr_t from_next, uintptr_t to)
{
    int32_t rel = (int32_t)(to - from_next);
    mem_copy(at, &rel, 4);
}

static void write_branch(uintptr_t at, uint8_t op, void *to)
{
    uint8_t b[5];
    b[0] = op;
    put_rel(b + 1, at + 5, (uintptr_t)to);
    patch_bytes(at, b, 5);
}

static void write_log(const char *msg)
{
    char path[MAX_PATH];
    DWORD n = GetModuleFileNameA(NULL, path, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return;
    while (n > 0 && path[n - 1] != '\\') n--;
    const char *name = "TombRaiderUnderworld_JP.log";
    size_t k = str_len(name);
    if (n + k + 1 > MAX_PATH) return;
    mem_copy(path + n, name, k + 1);
    HANDLE h = CreateFileA(path, GENERIC_WRITE, FILE_SHARE_READ, NULL, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h == INVALID_HANDLE_VALUE) return;
    DWORD w;
    WriteFile(h, msg, (DWORD)str_len(msg), &w, NULL);
    CloseHandle(h);
}

/* ---- ゲームの関数 ---- */
typedef void(__thiscall *SubParseFn)(void *, const char *);

/* ---- 3. 字幕データに日本語を足す ---- */
static char g_subbuf[0x1000 + 512];

static uint64_t fnv64(const char *s, size_t n)
{
    uint64_t h = 0xcbf29ce484222325ULL;
    for (size_t i = 0; i < n; i++) { h ^= (uint8_t)s[i]; h *= 0x100000001b3ULL; }
    return h;
}

static const SubEntry *find_sub(uint64_t key, int len)
{
    int lo = 0, hi = SUB_COUNT - 1;
    while (lo <= hi) {
        int mid = (lo + hi) / 2;
        if (g_subs[mid].key == key) return g_subs[mid].len == len ? &g_subs[mid] : NULL;
        if (g_subs[mid].key < key) lo = mid + 1; else hi = mid - 1;
    }
    return NULL;
}

static int has_tag5(const char *s, size_t n)
{
    /* "タグ\r本文\r" の繰り返し。タグ 5 があれば足さない */
    size_t i = 0;
    while (i < n) {
        size_t t = i;
        while (i < n && s[i] != '\r') i++;
        if (i - t == 1 && s[t] == '5') return 1;
        if (i < n) i++;
        while (i < n && s[i] != '\r') i++;
        if (i < n) i++;
    }
    return 0;
}

static void __fastcall hook_sub_parse(void *self, void *edx_unused, const char *text)
{
    (void)edx_unused;
    const char *use = text;
    size_t n = str_len(text);
    const SubEntry *e = find_sub(fnv64(text, n), (int)n);
    if (e && !has_tag5(text, n)) {
        size_t jn = str_len(e->ja);
        if (n + jn + 6 < sizeof(g_subbuf)) {
            size_t p = n;
            mem_copy(g_subbuf, text, n);
            if (p > 0 && g_subbuf[p - 1] != '\r') g_subbuf[p++] = '\r';
            g_subbuf[p++] = '5';
            g_subbuf[p++] = '\r';
            mem_copy(g_subbuf + p, e->ja, jn); p += jn;
            g_subbuf[p++] = '\r';
            g_subbuf[p] = 0;
            use = g_subbuf;
        }
    }
    ((SubParseFn)A_SUB_PARSE)(self, use);
}

/* ---- 取り付け ---- */
static uint8_t *alloc_code(size_t n)
{
    return (uint8_t *)VirtualAlloc(NULL, n, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
}

static int is_tru_image(void)
{
    /* 別のプログラムに読み込まれたときに、ありもしないアドレスを読まないようにする */
    const uint8_t *base = (const uint8_t *)GetModuleHandleA(NULL);
    if ((uintptr_t)base != 0x400000u) return 0;
    const IMAGE_DOS_HEADER *dos = (const IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return 0;
    const IMAGE_NT_HEADERS32 *nt = (const IMAGE_NT_HEADERS32 *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return 0;
    return nt->OptionalHeader.SizeOfImage > 0x8E0000u;
}

static void install(void)
{
    if (!is_tru_image()) return;
    if (!mem_eq((void *)A_SUBRESET_LANG5, ORIG_SUBRESET, sizeof(ORIG_SUBRESET)) ||
        !mem_eq((void *)A_WRAP_SPACE, ORIG_WRAP, sizeof(ORIG_WRAP)) ||
        !mem_eq((void *)A_SUB_CALL, ORIG_SUBCALL, sizeof(ORIG_SUBCALL))) {
        write_log("TombRaiderUnderworld_JP.asi: tru.exe is not the expected GOG version. Nothing was patched.\r\n"
                  "tru.exe \xE3\x81\x8C\xE6\x83\xB3\xE5\xAE\x9A\xE3\x81\xA8\xE9\x81\x95\xE3\x81\x86\xE3\x81\x9F\xE3\x82\x81\xE3\x80\x81\xE4\xBD\x95\xE3\x82\x82\xE6\x9B\xB8\xE3\x81\x8D\xE6\x8F\x9B\xE3\x81\x88\xE3\x81\xBE\xE3\x81\x9B\xE3\x82\x93\xE3\x81\xA7\xE3\x81\x97\xE3\x81\x9F\xE3\x80\x82\r\n");
        return;
    }
    uint8_t *code = alloc_code(64);
    if (!code) { write_log("TombRaiderUnderworld_JP.asi: VirtualAlloc failed.\r\n"); return; }

    /* 1. 字幕言語 5 を起動時にオフへ戻さない */
    static const uint8_t zero = 0;
    patch_bytes(A_SUBRESET_LANG5, &zero, 1);

    /* 2. 折り返し: 0x20 と 0x1E を改行できる位置として扱う */
    uint8_t *s = code, *p = s;
    *p++ = 0x83; *p++ = 0xFF; *p++ = 0x20;                 /* cmp edi,0x20 */
    *p++ = 0x0F; *p++ = 0x84; put_rel(p, (uintptr_t)p + 4, A_WRAP_BREAK); p += 4;  /* je break */
    *p++ = 0x83; *p++ = 0xFF; *p++ = 0x1E;                 /* cmp edi,0x1e */
    *p++ = 0x0F; *p++ = 0x84; put_rel(p, (uintptr_t)p + 4, A_WRAP_BREAK); p += 4;  /* je break */
    *p++ = 0xE9; put_rel(p, (uintptr_t)p + 4, A_WRAP_OTHER); p += 4;               /* jmp other */
    FlushInstructionCache(GetCurrentProcess(), code, 64);

    write_branch(A_WRAP_SPACE, 0xE9, s);
    write_branch(A_SUB_CALL, 0xE8, (void *)hook_sub_parse);
}

BOOL WINAPI DllMain(HINSTANCE inst, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(inst);
        install();
    }
    return TRUE;
}
