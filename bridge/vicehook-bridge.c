/*
 * vicehook-bridge.asi: a VISE plugin that starts ViceHook (the script hook Kerosene and other ViceHook mods run
 * on), so ViceHook mods load beside VISE's own.
 *
 * ViceHook mods come with their own bin\xinput1_4.dll, which only loads <larp>\mods\ViceHook.dll. VISE's loader
 * needs that same file name, so Ignition installs this plugin in its place: VISE loads it from bin\plugins\, and
 * it loads <larp>\mods\ViceHook.dll the way that xinput1_4.dll did. ViceHook then loads the .asi files beside it.
 *
 * Only the few pieces of VISE's C ABI (sdk/include/vise.h, ABI 1.x, MIT) this needs are declared here.
 * Build: build.cmd beside this file (MSVC, x64).
 */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stddef.h>

typedef enum { VISE_OK = 0, VISE_ERR_INVALID_ARG = 1, VISE_ERR_ABI_MISMATCH = 2 } vise_status_t;
typedef struct { const char *data; size_t len; } vise_str_view_t;
typedef struct { uint32_t id, generation; } vise_handle_t;
typedef enum { VISE_LOG_INFO = 2, VISE_LOG_WARN = 3, VISE_LOG_ERROR = 4 } vise_log_level_t;

typedef struct vise_host_api_v1 {
    uint32_t size;
    uint16_t abi_major;
    uint16_t abi_minor;
    void *ctx;
    void (__cdecl *log)(void *ctx, vise_log_level_t level, vise_str_view_t message);
    /* the rest of the table isn't used */
} vise_host_api_v1;

typedef struct vise_plugin_info_v1 {
    uint32_t size;
    uint16_t abi_major;
    uint16_t abi_minor;
    vise_str_view_t name, version, author;
} vise_plugin_info_v1;

static const vise_host_api_v1 *g_host;
static WCHAR g_path[MAX_PATH * 2];

static vise_str_view_t view(const char *s) { vise_str_view_t v = { s, (size_t)lstrlenA(s) }; return v; }

static void say(vise_log_level_t level, const char *s)
{
    if (g_host && g_host->log) g_host->log(g_host->ctx, level, view(s));
}

static void say_path(vise_log_level_t level, const char *what, const WCHAR *path, DWORD err)
{
    char buf[MAX_PATH * 3 + 128], p[MAX_PATH * 3], num[16];
    WideCharToMultiByte(CP_UTF8, 0, path, -1, p, sizeof p, NULL, NULL);
    lstrcpyA(buf, "vicehook-bridge: ");
    lstrcatA(buf, what);
    lstrcatA(buf, " ");
    lstrcatA(buf, p);
    if (err)
    {
        int i = (int)sizeof num - 1;
        num[i] = 0;
        do { num[--i] = (char)('0' + err % 10); err /= 10; } while (err && i > 0);
        lstrcatA(buf, " (error ");
        lstrcatA(buf, num + i);
        lstrcatA(buf, ")");
    }
    say(level, buf);
}

/* ViceHook is loaded right inside vise_plugin_init: VISE calls that after loading this plugin, outside the loader
 * lock, and ViceHook's own start only starts its thread. Nothing of this plugin runs after init returns, so nothing
 * breaks if VISE unloads it, and VISE's host table, which belongs to the plugin, is never used later. */
static void start_vicehook(void)
{
    if (GetModuleHandleW(L"ViceHook.dll")) { say(VISE_LOG_INFO, "vicehook-bridge: ViceHook is already loaded"); return; }
    HMODULE m = LoadLibraryExW(g_path, NULL, LOAD_WITH_ALTERED_SEARCH_PATH);
    if (m) say_path(VISE_LOG_INFO, "loaded", g_path, 0);
    else say_path(VISE_LOG_ERROR, "could not load", g_path, GetLastError());
}

/* <larp>\bin\plugins\vicehook-bridge.asi -> <larp>\mods\ViceHook.dll */
static BOOL find_vicehook(void)
{
    HMODULE self = NULL;
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                            (LPCWSTR)(void *)&find_vicehook, &self)) return FALSE;
    DWORD n = GetModuleFileNameW(self, g_path, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return FALSE;
    for (int up = 0; up < 3; up++) /* the file name, plugins, bin */
    {
        WCHAR *cut = NULL;
        for (WCHAR *c = g_path; *c; c++) if (*c == L'\\' || *c == L'/') cut = c;
        if (!cut) return FALSE;
        *cut = 0;
    }
    return lstrlenW(g_path) + 20 < (int)(sizeof g_path / sizeof g_path[0]) && lstrcatW(g_path, L"\\mods\\ViceHook.dll") != NULL;
}

__declspec(dllexport) vise_status_t __cdecl vise_plugin_init(const vise_host_api_v1 *host, vise_plugin_info_v1 *info)
{
    if (!host || !info || host->size < sizeof(vise_host_api_v1)) return VISE_ERR_INVALID_ARG;
    if (host->abi_major != 1) return VISE_ERR_ABI_MISMATCH;
    /* VISE zeroes this and turns away (and unloads) a plugin whose size is too small: every field is filled */
    info->size = (uint32_t)sizeof(vise_plugin_info_v1);
    info->abi_major = 1;
    info->abi_minor = 1;
    info->name = view("vicehook-bridge");
    info->version = view("1.1.0");
    info->author = view("Ignition");

    g_host = host;
    if (!find_vicehook()) say(VISE_LOG_ERROR, "vicehook-bridge: could not work out larp's folder");
    else if (GetFileAttributesW(g_path) == INVALID_FILE_ATTRIBUTES) say_path(VISE_LOG_WARN, "no ViceHook at", g_path, 0);
    else start_vicehook();
    g_host = NULL; /* the host table is only used while VISE is calling in */
    return VISE_OK;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) DisableThreadLibraryCalls(h);
    return TRUE;
}
