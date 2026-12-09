/*
 * dll-bridge.asi: a VISE plugin that loads plain DLL mods (ones without VISE's vise_plugin_init, like Meritline's
 * Achievements.dll), so they load through VISE in their place in the load order and go off with it.
 *
 * VISE turns away a plugin that has no vise_plugin_init. So Ignition puts such a mod's DLL in bin\plugins\dlls\,
 * where neither VISE nor larp loads anything, and this plugin beside it: VISE loads this one from bin\plugins\, and
 * it loads every DLL in plugins\dlls\. Two mods with a copy each are fine: Windows loads a DLL once, however many
 * times it is asked for.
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

static vise_str_view_t view(const char *s) { vise_str_view_t v = { s, (size_t)lstrlenA(s) }; return v; }

static void say(vise_log_level_t level, const char *what, const WCHAR *path, DWORD err)
{
    char buf[MAX_PATH * 3 + 128], p[MAX_PATH * 3], num[16];
    if (!g_host || !g_host->log) return;
    p[0] = 0;
    if (path) WideCharToMultiByte(CP_UTF8, 0, path, -1, p, sizeof p, NULL, NULL);
    lstrcpyA(buf, "dll-bridge: ");
    lstrcatA(buf, what);
    if (path) { lstrcatA(buf, " "); lstrcatA(buf, p); }
    if (err)
    {
        int i = (int)sizeof num - 1;
        num[i] = 0;
        do { num[--i] = (char)('0' + err % 10); err /= 10; } while (err && i > 0);
        lstrcatA(buf, " (error ");
        lstrcatA(buf, num + i);
        lstrcatA(buf, ")");
    }
    g_host->log(g_host->ctx, level, view(buf));
}

/* <larp>\bin\plugins\NNN-dll-bridge.asi -> <larp>\bin\plugins\dlls, in dir (MAX_PATH wide) */
static BOOL find_dlls(WCHAR *dir)
{
    HMODULE self = NULL;
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                            (LPCWSTR)(void *)&find_dlls, &self)) return FALSE;
    DWORD n = GetModuleFileNameW(self, dir, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return FALSE;
    WCHAR *cut = NULL;
    for (WCHAR *c = dir; *c; c++) if (*c == L'\\' || *c == L'/') cut = c;
    if (!cut) return FALSE;
    *cut = 0;
    if (lstrlenW(dir) + 6 >= MAX_PATH) return FALSE;
    lstrcatW(dir, L"\\dlls");
    return TRUE;
}

/* Loads every DLL in dir. VISE calls vise_plugin_init outside the loader lock, so a DLL's own start (DllMain) runs
 * as it would at the game's start. Nothing of this plugin runs after init returns, so nothing breaks if VISE
 * unloads it, and VISE's host table is never used later. */
static void load_all(const WCHAR *dir)
{
    WCHAR pattern[MAX_PATH], path[MAX_PATH];
    WIN32_FIND_DATAW fd;
    if (lstrlenW(dir) + 7 >= MAX_PATH) return;
    lstrcpyW(pattern, dir);
    lstrcatW(pattern, L"\\*.dll");
    HANDLE h = FindFirstFileW(pattern, &fd);
    if (h == INVALID_HANDLE_VALUE) { say(VISE_LOG_WARN, "no DLLs in", dir, 0); return; }
    do
    {
        if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
        if (lstrlenW(dir) + 1 + lstrlenW(fd.cFileName) >= MAX_PATH) continue;
        lstrcpyW(path, dir);
        lstrcatW(path, L"\\");
        lstrcatW(path, fd.cFileName);
        if (LoadLibraryExW(path, NULL, LOAD_WITH_ALTERED_SEARCH_PATH)) say(VISE_LOG_INFO, "loaded", path, 0);
        else say(VISE_LOG_ERROR, "could not load", path, GetLastError());
    } while (FindNextFileW(h, &fd));
    FindClose(h);
}

__declspec(dllexport) vise_status_t __cdecl vise_plugin_init(const vise_host_api_v1 *host, vise_plugin_info_v1 *info)
{
    WCHAR dir[MAX_PATH];
    if (!host || !info || host->size < sizeof(vise_host_api_v1)) return VISE_ERR_INVALID_ARG;
    if (host->abi_major != 1) return VISE_ERR_ABI_MISMATCH;
    /* VISE zeroes this and turns away (and unloads) a plugin whose size is too small: every field is filled */
    info->size = (uint32_t)sizeof(vise_plugin_info_v1);
    info->abi_major = 1;
    info->abi_minor = 1;
    info->name = view("dll-bridge");
    info->version = view("1.0.0");
    info->author = view("Ignition");

    g_host = host;
    if (find_dlls(dir)) load_all(dir);
    else say(VISE_LOG_ERROR, "could not work out the plugins folder", NULL, 0);
    g_host = NULL; /* the host table is only used while VISE is calling in */
    return VISE_OK;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) DisableThreadLibraryCalls(h);
    return TRUE;
}
