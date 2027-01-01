// 嘉豪工具箱 安装程序外壳（Prism UI 风格，原生 Win32，无运行时依赖）
//
// 与嘉豪Clash 的 PC 安装器同架构：本程序只负责界面与路径选择，真正的文件复制
// 由内嵌的 Inno Setup 核心（静默模式）完成。核心作为 payload 追加在本 exe 末尾：
//   [本程序代码与资源][payload 字节][8 字节 payload 长度(LE, u64)][8 字节 magic "JTBINNER"]
// 启动时读自身尾部，定位 payload 写到 %TEMP%，再以
//   /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG=<日志> /DIR=<用户选择> [/updatefrom=<pid>]
// 运行并等待结束，最后以安装目录里的主程序是否存在决定「完成」或「失败」。
//
// 界面：单窗口三态（欢迎 → 安装中 → 完成/失败），配色取自嘉豪Clash PC 实机
// （页面 #131315、输入框 #323235、主色 #2F83FF、文字 #F5F6FF / #C1C6D7 / #8B90A0）。

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <commctrl.h>
#include <shellapi.h>
#include <shobjidl.h>
#include <shlobj.h>
#include <tlhelp32.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#define APP_NAME      L"嘉豪工具箱"
#define APP_VERSION   L"1.9.2"
#define APP_EXE       L"JiaHaoToolBox.exe"
#define PAYLOAD_MAGIC 0x52454E4E4942544AULL /* "JTBINNER" little-endian */
#define WM_APP_TICK   (WM_APP + 1)

static const COLORREF C_PAGE    = 0x00151313;
static const COLORREF C_CARD    = 0x00282525;
static const COLORREF C_FIELD   = 0x00353232;
static const COLORREF C_PRIMARY = 0x00FF832F;
static const COLORREF C_PRIMARY_HOVER = 0x00FF6F1F;
static const COLORREF C_TEXT    = 0x00FFF6F5;
static const COLORREF C_SUB     = 0x00D7C6C1;
static const COLORREF C_DIM     = 0x00A0908B;
static const COLORREF C_OK      = 0x0053AE37;
static const COLORREF C_BAD     = 0x0027D800;

enum { PAGE_WELCOME = 0, PAGE_INSTALLING, PAGE_DONE, PAGE_FAILED };
enum { BTN_NONE = 0, BTN_PRIMARY, BTN_BROWSE, BTN_CLOSE, BTN_SECOND };

static HWND gWnd, gPathEdit;
static HFONT fTitle, fBig, fBody, fSmall, fBtn;
static HBRUSH bField;
static int  gPage = PAGE_WELCOME;
static int  gHoverBtn = BTN_NONE;
static wchar_t gInstallDir[MAX_PATH];
static wchar_t gCorePath[MAX_PATH];
static wchar_t gTempDir[MAX_PATH];
static HANDLE  gCoreProcHandle;
static DWORD   gWaitPid = 0;

static LRESULT CALLBACK WndProc(HWND, UINT, WPARAM, LPARAM);
static void Log(const wchar_t *line);
static void SetPage(int page);
static void PaintPage(HDC dc);
static void StartInstall(void);
static DWORD WINAPI InstallThread(LPVOID);
static BOOL ExtractPayload(void);
static BOOL DetectExisting(PWSTR out, DWORD cch);
static void DoBrowse(HWND hwnd);

static void FillRc(HDC dc, int x, int y, int w, int h, COLORREF c) {
    RECT r = { x, y, x + w, y + h };
    HBRUSH b = CreateSolidBrush(c);
    FillRect(dc, &r, b);
    DeleteObject(b);
}
static void FillRoundRc(HDC dc, int x, int y, int w, int h, int rad, COLORREF c) {
    (void)rad;
    FillRc(dc, x, y, w, h, c); /* 8px 以下直接矩形，视觉差异可忽略 */
}
static void DrawTextC(HDC dc, const wchar_t *s, RECT *r, UINT fmt, COLORREF c, HFONT f) {
    HFONT old = (HFONT)SelectObject(dc, f);
    SetTextColor(dc, c);
    SetBkMode(dc, TRANSPARENT);
    DrawTextW(dc, s, -1, r, fmt | DT_NOPREFIX);
    SelectObject(dc, old);
}

static BOOL ExtractPayload(void) {
    wchar_t self[MAX_PATH];
    GetModuleFileNameW(NULL, self, MAX_PATH);
    HANDLE f = CreateFileW(self, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) { Log(L"pay: open self fail"); return FALSE; }
    LARGE_INTEGER size; GetFileSizeEx(f, &size);
    if (size.QuadPart < 32) { CloseHandle(f); Log(L"pay: too small"); return FALSE; }

    unsigned char tail[16];
    LARGE_INTEGER pos; pos.QuadPart = size.QuadPart - 16;
    SetFilePointerEx(f, pos, NULL, FILE_BEGIN);
    DWORD got = 0;
    if (!ReadFile(f, tail, 16, &got, NULL) || got != 16) { CloseHandle(f); return FALSE; }
    unsigned long long magic, len;
    /* 尾部布局：[payload][8 字节长度 LE][8 字节 "JTBINNER"] —— 前 8 字节是长度，后 8 字节是魔数 */
    memcpy(&len, tail, 8);
    memcpy(&magic, tail + 8, 8);
    if (magic != PAYLOAD_MAGIC || len == 0 || (unsigned long long)len > (unsigned long long)size.QuadPart - 32) { CloseHandle(f); { wchar_t m[160]; _snwprintf(m,160,L"pay: check fail magic=%llx len=%llu size=%lld",magic,len,(long long)size.QuadPart); Log(m); } return FALSE; }

    wchar_t temp[MAX_PATH];
    GetTempPathW(MAX_PATH, temp);
    wchar_t sub[64];
    _snwprintf(sub, 64, L"JiaHaoToolBox-Setup-%u", GetTickCount());
    _snwprintf(gTempDir, MAX_PATH, L"%s%s", temp, sub);
    CreateDirectoryW(gTempDir, NULL);
    Log(L"pay: dir ready");
    _snwprintf(gCorePath, MAX_PATH, L"%s\\JiaHaoToolBox-Core.exe", gTempDir);

    HANDLE out = CreateFileW(gCorePath, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
    if (out == INVALID_HANDLE_VALUE) { CloseHandle(f); Log(L"pay: create core fail"); return FALSE; }
    pos.QuadPart = size.QuadPart - 16 - (long long)len;
    SetFilePointerEx(f, pos, NULL, FILE_BEGIN);
    static unsigned char buf[1 << 20];
    unsigned long long left = len;
    while (left) {
        DWORD chunk = left > sizeof(buf) ? sizeof(buf) : (DWORD)left;
        DWORD rd = 0;
        if (!ReadFile(f, buf, chunk, &rd, NULL) || rd == 0) { Log(L"pay: read fail"); break; }
        DWORD wr = 0;
        if (!WriteFile(out, buf, rd, &wr, NULL) || wr != rd) { Log(L"pay: write fail"); break; }
        left -= rd;
    }
    CloseHandle(out);
    CloseHandle(f);
    return left == 0;
}

static void Log(const wchar_t *line) {
    wchar_t p[MAX_PATH];
    GetTempPathW(MAX_PATH, p);
    wcscat(p, L"jtb-shell-log.txt");
    HANDLE f = CreateFileW(p, FILE_APPEND_DATA, FILE_SHARE_READ, NULL, OPEN_ALWAYS, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) return;
    wchar_t buf[512];
    _snwprintf(buf, 512, L"[%u] %s\r\n", GetTickCount(), line);
    DWORD n = (DWORD)wcslen(buf) * sizeof(wchar_t);
    DWORD wr = 0;
    WriteFile(f, buf, n, &wr, NULL);
    CloseHandle(f);
}
static BOOL DetectExisting(PWSTR out, DWORD cch) {
    wchar_t p[MAX_PATH], exe[MAX_PATH];
    if (!ExpandEnvironmentStringsW(L"%LOCALAPPDATA%\\Programs\\JiaHaoToolBox", p, MAX_PATH)) return FALSE;
    _snwprintf(exe, MAX_PATH, L"%s\\%s", p, APP_EXE);
    DWORD attr = GetFileAttributesW(exe);
    if (attr == INVALID_FILE_ATTRIBUTES || (attr & FILE_ATTRIBUTE_DIRECTORY)) return FALSE;
    _snwprintf(out, cch, L"%s", p);
    return TRUE;
}

static void DoBrowse(HWND hwnd) {
    IFileOpenDialog *dlg = NULL;
    HRESULT hr = CoCreateInstance(&CLSID_FileOpenDialog, NULL, CLSCTX_INPROC_SERVER, &IID_IFileOpenDialog, (void **)&dlg);
    if (FAILED(hr)) return;
    DWORD opts = 0;
    dlg->lpVtbl->GetOptions(dlg, &opts);
    dlg->lpVtbl->SetOptions(dlg, opts | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM);
    dlg->lpVtbl->SetTitle(dlg, L"选择嘉豪工具箱的安装位置");
    IShellItem *start = NULL;
    if (SUCCEEDED(SHCreateItemFromParsingName(gInstallDir, NULL, &IID_IShellItem, (void **)&start)) && start) {
        dlg->lpVtbl->SetFolder(dlg, start);
        start->lpVtbl->Release(start);
    }
    if (SUCCEEDED(dlg->lpVtbl->Show(dlg, hwnd))) {
        IShellItem *item = NULL;
        if (SUCCEEDED(dlg->lpVtbl->GetResult(dlg, &item)) && item) {
            PWSTR chosen = NULL;
            if (SUCCEEDED(item->lpVtbl->GetDisplayName(item, SIGDN_FILESYSPATH, &chosen)) && chosen) {
                wcscpy(gInstallDir, chosen);
                CoTaskMemFree(chosen);
                SetWindowTextW(gPathEdit, gInstallDir);
            }
            item->lpVtbl->Release(item);
        }
    }
    dlg->lpVtbl->Release(dlg);
}

static void KillStale(void) {
    wchar_t dirLower[MAX_PATH];
    wcscpy(dirLower, gInstallDir);
    _wcslwr(dirLower);
    size_t dl = wcslen(dirLower);
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (snap == INVALID_HANDLE_VALUE) return;
    PROCESSENTRY32W pe; pe.dwSize = sizeof(pe);
    if (Process32FirstW(snap, &pe)) {
        do {
            if (_wcsicmp(pe.szExeFile, APP_EXE) != 0) continue;
            HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_TERMINATE, FALSE, pe.th32ProcessID);
            if (!h) continue;
            wchar_t mod[MAX_PATH * 2]; DWORD sz = MAX_PATH * 2;
            if (QueryFullProcessImageNameW(h, 0, mod, &sz)) {
                _wcslwr(mod);
                if (wcslen(mod) > dl && wcsncmp(mod, dirLower, dl) == 0 && mod[dl] == L'\\') TerminateProcess(h, 0);
            }
            CloseHandle(h);
        } while (Process32NextW(snap, &pe));
    }
    CloseHandle(snap);
}

static HANDLE RunCore(void) {
    wchar_t cmd[MAX_PATH * 2 + 640];
    _snwprintf(cmd, _countof(cmd),
        L"\"%s\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /LOG=\"%s\\jtb-setup.log\" /DIR=\"%s\"",
        gCorePath, gTempDir, gInstallDir);
    STARTUPINFOW si; memset(&si, 0, sizeof(si)); si.cb = sizeof(si);
    PROCESS_INFORMATION pi; memset(&pi, 0, sizeof(pi));
    if (!CreateProcessW(NULL, cmd, NULL, NULL, FALSE, CREATE_NO_WINDOW, NULL, NULL, &si, &pi)) return NULL;
    CloseHandle(pi.hThread);
    return pi.hProcess;
}

static void WaitPidExit(DWORD pid) {
    HANDLE h = OpenProcess(SYNCHRONIZE, FALSE, pid);
    if (h) { WaitForSingleObject(h, 20000); CloseHandle(h); }
}

static void StartInstall(void) {
    GetWindowTextW(gPathEdit, gInstallDir, MAX_PATH);
    size_t n = wcslen(gInstallDir);
    while (n > 3 && (gInstallDir[n - 1] == L'\\' || gInstallDir[n - 1] == L'/')) gInstallDir[--n] = 0;
    if (n < 3 || gInstallDir[1] != L':') { SetPage(PAGE_FAILED); return; }
    SetPage(PAGE_INSTALLING);
    CloseHandle(CreateThread(NULL, 0, InstallThread, NULL, 0, NULL));
}

static void LaunchInstalled(void) {
    wchar_t exe[MAX_PATH];
    _snwprintf(exe, MAX_PATH, L"%s\\%s", gInstallDir, APP_EXE);
    SHELLEXECUTEINFOW sei; memset(&sei, 0, sizeof(sei));
    sei.cbSize = sizeof(sei); sei.lpFile = exe; sei.nShow = SW_SHOWNORMAL;
    ShellExecuteExW(&sei);
}

static void OpenLog(void) {
    wchar_t log[MAX_PATH];
    _snwprintf(log, MAX_PATH, L"%s\\jtb-setup.log", gTempDir);
    SHELLEXECUTEINFOW sei; memset(&sei, 0, sizeof(sei));
    sei.cbSize = sizeof(sei); sei.lpFile = log; sei.nShow = SW_SHOWNORMAL;
    ShellExecuteExW(&sei);
}

static DWORD WINAPI InstallThread(LPVOID arg) {
    (void)arg;
    if (gWaitPid) WaitPidExit(gWaitPid);
    KillStale();
    DWORD coreExit = 1;
    gCoreProcHandle = RunCore();
    if (gCoreProcHandle) {
        WaitForSingleObject(gCoreProcHandle, INFINITE);
        GetExitCodeProcess(gCoreProcHandle, &coreExit);
        CloseHandle(gCoreProcHandle);
        gCoreProcHandle = NULL;
    }
    wchar_t exe[MAX_PATH];
    _snwprintf(exe, MAX_PATH, L"%s\\%s", gInstallDir, APP_EXE);
    BOOL ok = (coreExit == 0 || coreExit == 3010) && GetFileAttributesW(exe) != INVALID_FILE_ATTRIBUTES;
    { wchar_t m[96]; _snwprintf(m, 96, L"core exit=%u ok=%d", coreExit, ok ? 1 : 0); Log(m); }
    PostMessageW(gWnd, WM_APP_TICK, ok ? 1 : 0, 0);
    return 0;
}

static void PillButton(HDC dc, int x, int y, int w, int h, COLORREF fill, const wchar_t *label, COLORREF text, HFONT font) {
    FillRc(dc, x, y, w, h, fill);
    RECT r = { x, y, x + w, y + h };
    DrawTextC(dc, label, &r, DT_CENTER | DT_VCENTER | DT_SINGLELINE, text, font);
}

static void PaintPage(HDC dc) {
    RECT rc; GetClientRect(gWnd, &rc);
    int W = rc.right;
    int pad = 28;
    FillRc(dc, 0, 0, rc.right, rc.bottom, C_PAGE);

    FillRoundRc(dc, pad, 16, 34, 34, 8, C_PRIMARY);
    {
        RECT r = { pad, 14, pad + 34, 52 };
        DrawTextC(dc, L"嘉", &r, DT_CENTER | DT_VCENTER | DT_SINGLELINE, RGB(255, 255, 255), fSmall);
    }
    {
        RECT r = { pad + 44, 16, pad + 460, 50 };
        DrawTextC(dc, APP_NAME L" 安装程序 " APP_VERSION, &r, DT_LEFT | DT_VCENTER | DT_SINGLELINE, C_TEXT, fTitle);
    }
    int cx = W - 40;
    if (gHoverBtn == BTN_CLOSE) FillRc(dc, cx, 12, 26, 26, C_BAD);
    {
        RECT r = { cx, 12, cx + 26, 40 };
        DrawTextC(dc, L"×", &r, DT_CENTER | DT_VCENTER | DT_SINGLELINE,
                  gHoverBtn == BTN_CLOSE ? RGB(255, 255, 255) : C_SUB, fBody);
    }

    if (gPage == PAGE_WELCOME) {
        RECT r = { pad, 76, W - pad, 122 };
        DrawTextC(dc, L"安装 " APP_NAME, &r, DT_LEFT, C_TEXT, fBig);
        wchar_t line[512];
        wchar_t exist[MAX_PATH];
        BOOL hasOld = DetectExisting(exist, MAX_PATH);
        if (hasOld)
            _snwprintf(line, _countof(line), L"检测到已安装的 %s（%s），继续安装将覆盖原文件并保留配置。", APP_NAME, exist);
        else
            _snwprintf(line, _countof(line), L"默认安装到当前用户目录，无需管理员权限。");
        RECT r2 = { pad, 132, W - pad, 172 };
        DrawTextC(dc, line, &r2, DT_LEFT | DT_WORDBREAK, C_SUB, fBody);

        RECT r3 = { pad, 188, W - pad, 206 };
        DrawTextC(dc, L"安装位置", &r3, DT_LEFT, C_DIM, fSmall);
        FillRc(dc, pad, 210, W - pad * 2 - 74, 34, C_FIELD);
        COLORREF bc = gHoverBtn == BTN_BROWSE ? C_PRIMARY_HOVER : C_FIELD;
        PillButton(dc, W - pad - 66, 210, 66, 34, bc, L"浏览", C_TEXT, fBody);
        wchar_t *action = hasOld ? L"升级安装" : L"开始安装";
        COLORREF pc = gHoverBtn == BTN_PRIMARY ? C_PRIMARY_HOVER : C_PRIMARY;
        PillButton(dc, pad, 272, 132, 40, pc, action, RGB(255, 255, 255), fBtn);
        RECT r5 = { pad, 324, W - pad, 344 };
        DrawTextC(dc, L"安装后自动创建开始菜单与桌面快捷方式；以后可在程序内一键检查更新。", &r5, DT_LEFT, C_DIM, fSmall);
    } else if (gPage == PAGE_INSTALLING) {
        RECT r = { pad, 96, W - pad, 140 };
        DrawTextC(dc, L"正在安装…", &r, DT_LEFT, C_TEXT, fBig);
        RECT r2 = { pad, 148, W - pad, 176 };
        DrawTextC(dc, L"正在复制文件并配置开始菜单，请勿关闭窗口。", &r2, DT_LEFT, C_SUB, fBody);
        static int tick = 0;
        tick++;
        int bw = W - pad * 2, bx = pad, by = 208;
        FillRc(dc, bx, by, bw, 8, C_FIELD);
        int thumb = bw / 4;
        int range = bw - thumb;
        int x = bx + (int)((tick * 8) % range);
        FillRc(dc, x, by, thumb, 8, C_PRIMARY);
    } else if (gPage == PAGE_DONE) {
        RECT r = { pad, 96, W - pad, 140 };
        DrawTextC(dc, L"安装完成", &r, DT_LEFT, C_OK, fBig);
        wchar_t line[256];
        _snwprintf(line, _countof(line), L"%s 已安装就绪。", APP_NAME);
        RECT r2 = { pad, 148, W - pad, 176 };
        DrawTextC(dc, line, &r2, DT_LEFT, C_SUB, fBody);
        COLORREF pc = gHoverBtn == BTN_PRIMARY ? C_PRIMARY_HOVER : C_PRIMARY;
        PillButton(dc, pad, 216, 132, 40, pc, L"立即启动", RGB(255, 255, 255), fBtn);
        COLORREF sc = gHoverBtn == BTN_SECOND ? C_FIELD : C_CARD;
        PillButton(dc, pad + 148, 216, 100, 40, sc, L"完成", C_TEXT, fBtn);
    } else {
        RECT r = { pad, 96, W - pad, 140 };
        DrawTextC(dc, L"安装未完成", &r, DT_LEFT, C_BAD, fBig);
        RECT r2 = { pad, 148, W - pad, 208 };
        DrawTextC(dc, L"安装过程中出现错误。可打开安装日志查看原因，也可以直接重新运行安装程序。", &r2, DT_LEFT | DT_WORDBREAK, C_SUB, fBody);
        COLORREF pc = gHoverBtn == BTN_PRIMARY ? C_PRIMARY_HOVER : C_PRIMARY;
        PillButton(dc, pad, 224, 132, 40, pc, L"打开日志", RGB(255, 255, 255), fBtn);
        COLORREF sc = gHoverBtn == BTN_SECOND ? C_FIELD : C_CARD;
        PillButton(dc, pad + 148, 224, 100, 40, sc, L"关闭", C_TEXT, fBtn);
    }
}

static void SetPage(int page) {
    gPage = page;
    gHoverBtn = BTN_NONE;
    ShowWindow(gPathEdit, page == PAGE_WELCOME ? SW_SHOWNOACTIVATE : SW_HIDE);
    InvalidateRect(gWnd, NULL, TRUE);
    if (page == PAGE_INSTALLING) SetTimer(gWnd, 1, 30, NULL);
    else KillTimer(gWnd, 1);
}

static BOOL InRect(int x, int y, int rx, int ry, int rw, int rh) {
    return x >= rx && x <= rx + rw && y >= ry && y <= ry + rh;
}

static int HitButton(int x, int y) {
    RECT rc; GetClientRect(gWnd, &rc);
    int pad = 28, W = rc.right;
    int cx = W - 40;
    if (InRect(x, y, cx, 12, 26, 26)) return BTN_CLOSE;
    if (gPage == PAGE_WELCOME) {
        if (InRect(x, y, pad, 272, 132, 40)) return BTN_PRIMARY;
        if (InRect(x, y, W - pad - 66, 210, 66, 34)) return BTN_BROWSE;
    } else if (gPage == PAGE_DONE) {
        if (InRect(x, y, pad, 216, 132, 40)) return BTN_PRIMARY;
        if (InRect(x, y, pad + 148, 216, 100, 40)) return BTN_SECOND;
    } else if (gPage == PAGE_FAILED) {
        if (InRect(x, y, pad, 224, 132, 40)) return BTN_PRIMARY;
        if (InRect(x, y, pad + 148, 224, 100, 40)) return BTN_SECOND;
    }
    return BTN_NONE;
}

static void ClickButton(int btn) {
    if (btn == BTN_CLOSE) { PostQuitMessage(0); return; }
    if (gPage == PAGE_WELCOME) {
        if (btn == BTN_PRIMARY) StartInstall();
        else if (btn == BTN_BROWSE) DoBrowse(gWnd);
    } else if (gPage == PAGE_DONE) {
        if (btn == BTN_PRIMARY) {
            LaunchInstalled();
            PostQuitMessage(0);
        } else if (btn == BTN_SECOND) PostQuitMessage(0);
    } else if (gPage == PAGE_FAILED) {
        if (btn == BTN_PRIMARY) OpenLog();
        else if (btn == BTN_SECOND) PostQuitMessage(0);
    }
}

static LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
    switch (msg) {
    case WM_CREATE: {
        gWnd = hwnd;
        fTitle = CreateFontW(-13, 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Microsoft YaHei UI");
        fBig   = CreateFontW(-26, 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Microsoft YaHei UI");
        fBody  = CreateFontW(-12, 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Microsoft YaHei UI");
        fSmall = CreateFontW(-11, 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Microsoft YaHei UI");
        fBtn   = CreateFontW(-12, 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Microsoft YaHei UI");
        bField = CreateSolidBrush(C_FIELD);
        gPathEdit = CreateWindowExW(0, L"EDIT", NULL, WS_CHILD | WS_VISIBLE | ES_AUTOHSCROLL,
                                    0, 0, 0, 0, hwnd, (HMENU)101, NULL, NULL);
        SendMessageW(gPathEdit, WM_SETFONT, (WPARAM)fBody, TRUE);
        if (!DetectExisting(gInstallDir, MAX_PATH))
            ExpandEnvironmentStringsW(L"%LOCALAPPDATA%\\Programs\\JiaHaoToolBox", gInstallDir, MAX_PATH);
        SetWindowTextW(gPathEdit, gInstallDir);
        int argc = 0;
        LPWSTR *argv = CommandLineToArgvW(GetCommandLineW(), &argc);
        for (int i = 1; argv && i < argc; i++)
            if (_wcsnicmp(argv[i], L"/updatefrom=", 12) == 0) gWaitPid = (DWORD)_wtoi(argv[i] + 12);
        LocalFree(argv);
        return 0;
    }
    case WM_CTLCOLOREDIT:
        SetBkColor((HDC)wp, C_FIELD);
        SetTextColor((HDC)wp, C_TEXT);
        return (LRESULT)bField;
    case WM_SIZE: {
        int w = LOWORD(lp);
        MoveWindow(gPathEdit, 28 + 10, 210 + 8, w - 28 * 2 - 74 - 20, 20, TRUE);
        HRGN rgn = CreateRoundRectRgn(0, 0, w + 1, HIWORD(lp) + 1, 14, 14);
        SetWindowRgn(hwnd, rgn, TRUE);
        InvalidateRect(hwnd, NULL, TRUE);
        return 0;
    }
    case WM_ERASEBKGND: return 1;
    case WM_PAINT: {
        PAINTSTRUCT ps;
        HDC dc = BeginPaint(hwnd, &ps);
        RECT rc; GetClientRect(hwnd, &rc);
        HDC mem = CreateCompatibleDC(dc);
        HBITMAP bm = CreateCompatibleBitmap(dc, rc.right, rc.bottom);
        HBITMAP old = (HBITMAP)SelectObject(mem, bm);
        PaintPage(mem);
        BitBlt(dc, 0, 0, rc.right, rc.bottom, mem, 0, 0, SRCCOPY);
        SelectObject(mem, old);
        DeleteObject(bm);
        DeleteDC(mem);
        EndPaint(hwnd, &ps);
        return 0;
    }
    case WM_TIMER:
        if (wp == 1) InvalidateRect(hwnd, NULL, FALSE);
        return 0;
    case WM_APP_TICK:
        SetPage(wp ? PAGE_DONE : PAGE_FAILED);
        return 0;
    case WM_NCHITTEST: {
        POINT pt; pt.x = (short)LOWORD(lp); pt.y = (short)HIWORD(lp);
        ScreenToClient(hwnd, &pt);
        RECT rc; GetClientRect(hwnd, &rc);
        int cx = rc.right - 40;
        if (InRect(pt.x, pt.y, cx, 12, 26, 26)) return HTCLIENT;
        if (pt.y < 52) return HTCAPTION;
        return HTCLIENT;
    }
    case WM_MOUSEMOVE: {
        POINT pt; pt.x = (short)LOWORD(lp); pt.y = (short)HIWORD(lp);
        int nb = HitButton(pt.x, pt.y);
        if (nb != gHoverBtn) { gHoverBtn = nb; InvalidateRect(hwnd, NULL, FALSE); }
        SetCursor(LoadCursor(NULL, nb ? IDC_HAND : IDC_ARROW));
        return 0;
    }
    case WM_LBUTTONUP: {
        POINT pt; pt.x = (short)LOWORD(lp); pt.y = (short)HIWORD(lp);
        ClickButton(HitButton(pt.x, pt.y));
        return 0;
    }
    case WM_DESTROY:
        KillTimer(hwnd, 1);
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(hwnd, msg, wp, lp);
}

int WINAPI wWinMain(HINSTANCE hInst, HINSTANCE hPrev, PWSTR cmd, int show) {
    (void)hPrev; (void)cmd;
    INITCOMMONCONTROLSEX icc = { sizeof(icc), ICC_STANDARD_CLASSES };
    InitCommonControlsEx(&icc);
    CoInitializeEx(NULL, COINIT_APARTMENTTHREADED);

    Log(L"entry");
    BOOL pay = ExtractPayload();
    Log(pay ? L"payload ok" : L"payload FAIL");
    if (!pay) {
        MessageBoxW(NULL, L"未找到内嵌安装核心，请重新下载完整的安装程序。", APP_NAME L" 安装程序", MB_ICONERROR);
        Log(L"exit payload-fail");
        return 1;
    }

    WNDCLASSW wc; memset(&wc, 0, sizeof(wc));
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hInst;
    wc.hCursor = LoadCursor(NULL, IDC_ARROW);
    wc.hbrBackground = NULL;
    wc.lpszClassName = L"JiaHaoToolBoxSetup";
    wc.style = CS_HREDRAW | CS_VREDRAW;
    RegisterClassW(&wc);

    int W = 560, H = 372;
    RECT wa; SystemParametersInfoW(SPI_GETWORKAREA, 0, &wa, 0);
    Log(L"creating window");
    HWND wmain = CreateWindowExW(WS_EX_APPWINDOW, wc.lpszClassName,
        APP_NAME L" 安装程序 " APP_VERSION,
        WS_POPUP | WS_MINIMIZEBOX,
        (wa.right - W) / 2, (wa.bottom - H) / 2, W, H, NULL, NULL, hInst, NULL);
    ShowWindow(gWnd, show);
    UpdateWindow(gWnd);

    MSG msg;
    while (GetMessageW(&msg, NULL, 0, 0)) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    if (gCoreProcHandle) { WaitForSingleObject(gCoreProcHandle, 5000); CloseHandle(gCoreProcHandle); }
    {
        wchar_t from[MAX_PATH + 2];
        _snwprintf(from, MAX_PATH + 1, L"%s", gTempDir);
        from[wcslen(from) + 1] = 0;
        SHFILEOPSTRUCTW op; memset(&op, 0, sizeof(op));
        op.wFunc = FO_DELETE; op.pFrom = from; op.fFlags = FOF_NO_UI | FOF_SILENT;
        SHFileOperationW(&op);
    }
    Log(L"msg loop ended");
    CoUninitialize();
    Log(L"exit 0");
    return 0;
}
