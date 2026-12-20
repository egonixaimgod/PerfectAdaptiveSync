# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Windows WinForms tool that checks a G-SYNC / FreeSync setup (exact refresh rate, EDID, NVIDIA driver profile, RTSS frame cap, Windows gaming settings) and fixes each red item with one click. The UI is Hungarian; talk to the user in Hungarian.

## Build and test

No SDK: everything compiles with the in-box .NET Framework compiler `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (`/codepage:65001`, x64, refs `System.Windows.Forms`, `System.Drawing`, `System.Core`).

- `build.bat` – builds `PerfectAdaptiveSync.exe` and starts it (`build.bat nostart` to only build). It kills a running instance first. It embeds `fonts\Inter-Regular.ttf` / `Inter-Bold.ttf` (`/resource:`); `MainForm.LoadFonts()` registers them (GDI `AddFontMemResourceEx` + GDI+ `PrivateFontCollection`) and `UiFont()` falls back to Segoe UI when they are missing (test / verify builds). `Main` calls `SetCompatibleTextRenderingDefault(false)`: under GDI+ text rendering the embedded Inter Bold renders as regular.
- `test.bat` – compiles `PerfectAdaptiveSync.cs` + `SelfTest.cs` with `/main:SelfTest` into `%TEMP%\pas-selftest.exe` and runs it. In-memory only, touches nothing on the machine. `test.bat nopause` for non-interactive runs; exit code = pass/fail. There is no single-test runner: all asserts run from `SelfTest.Main`.
- `verify.bat` – compiles with `VerifyFixes.cs` and **really executes every fix on this machine** (writes a bad value, runs the fix, reads back from an independent source, restores the original). Needs admin and an NVIDIA GPU; it briefly switches the display to a lower Hz and toggles ACM. Do not run it without the user asking. From a non-admin shell: compile to `%TEMP%` and `Start-Process cmd -Verb RunAs` with output redirected to a log file.
- `rebuild_es_github_push.bat` – self-test → build → `git add -A` + commit + push → GitHub Release `build-N` (N = commit count) with the exe. Publishing: only when the user explicitly asks.

**Language level is C# 5** (that compiler): no `$"..."` interpolation, `?.`, `nameof`, expression-bodied members, `out var`, tuples, or pattern matching.

## Architecture

All app code is one file, `PerfectAdaptiveSync.cs`, as a set of static classes plus the form. `SelfTest.cs` and `VerifyFixes.cs` are alternative entry points compiled together with it (`/main:`), so they call the same classes directly.

- `Native` – P/Invoke structs for the Windows display config API (`QueryDisplayConfig`, DEVMODE, advanced color, etc.).
- `Edid` / `Timing` – EDID parser: DTDs, CTA, DisplayID, range limits, FreeSync / HDMI VRR range. Reads both Windows' EDID and the CRU override.
- `Mon` / `Probe` – per-monitor state (exact Hz from timing, pixel clock, scaling, color format, HDR) and mode switching (`Probe.SetMode`).
- `Nv` – NVIDIA driver profile (what NVCP "Manage 3D settings" shows) via **NVAPI DRS**, resolved at runtime with `nvapi_QueryInterface` + function IDs and hand-laid-out `NVDRS_SETTING_V1` offsets. Setting IDs/values are constants at the top. Low Latency Mode: the fix writes `PreRender` (0x007BA09E "Maximum pre-rendered frames" = 1, which is what NVCP "On" means). NVCP's own LL switch (0x0005F543) and Ultra (0x10835000) are not in the driver's NVAPI setting list (`EnumAvailableSettingIds`; Get/Set return -160), so they can only be read by parsing the undocumented `nvdrsdb*.bin` file (`null` if the format doesn't match) and Ultra can only be changed by hand in NVCP. `Nv.Saved` tells the UI to warn that an open NVCP shows stale values.
- `Rtss` – reads/writes RTSS profile `.cfg` files (`Limit`, `PassiveWait`); first write leaves a `.pas-backup` next to the file.
- `Win` – registry settings: HAGS `HwSchMode` (HKLM), Game Mode, `DirectXUserGlobalSettings` merge for VRR / windowed optimizations, and in each NVIDIA adapter's driver key (`HKLM\...\Class\{4d36e968-...}\000N`, `ProviderName` = NVIDIA, found by `NvAdapters()`): `NV_Modes` = `{*}SHV 99999x99999=1` (what ToastyX SRE "Delete all" writes: no GPU-scaled resolutions) and `RMHdcpKeyglobZero` = 1 (HDCP off, as NVCleanstall). A driver install resets these. HAGS / NV_Modes / HDCP need a reboot: their `Check(..., reboot: true)` asks for it after a single fix.
- `Undo` – every fix records the original value **once** (first write only, after the write succeeded) under `HKCU\Software\PerfectAdaptiveSync\Undo`. Value name is `kind|what[|extra]` with kinds `nv`, `nvprofile`, `reg`, `rtss`, `rtsskey`, `mode`, `edid`; `""` means "was not set" (restore deletes it); `reg` values are prefixed `d:` DWORD, `s:` string, `m:` MULTI_SZ (lines joined by `\n`). A new kind of fix needs a matching branch in `Undo.Restore` and `MainForm.UndoLabel`.
- `Cru` – CRU (ToastyX) EDID override at `HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\<id>\<instance>\Device Parameters\EDID_OVERRIDE` (128-byte blocks `"0"`, `"1"`, … plus CRU's own `CRU_*` values; `CRU_Extensions` = extension count). `Clean(edid)` is a pure function (null = nothing to remove): keeps the native resolution at max Hz and at 60 Hz, the base preferred DTD, range limits, name / serial, CTA VCDB / Colorimetry / HDR static / FreeSync + HDMI VSDBs, and DisplayID blocks unchanged; drops everything else and refuses to return an EDID that loses the native max timing or the preferred timing. `Delete` removes the override of monitor instances that are not connected (what CRU's Delete does). Undo kind `edid` stores the whole key as `name:kind:hex;…`. `Mon.EdidKey` is the instance's `Device Parameters` path.
- `Settings` – the app's own options (`HKCU\Software\PerfectAdaptiveSync`): `BlockAcm`, `Dark` (theme; until saved, follows Windows `AppsUseLightTheme`).
- `MainForm` – builds the whole UI in code. Theme colors are static fields set by `Theme(dark)` (warm light palette; dark = GitHub "dark default" colors); `BuildUi()` makes the header + content and `Rebuild()` redoes it on theme switch. Custom-painted controls: `CardBox` (rounded bordered card), `RoundBtn` (`Btn(text, primary)`), `Pill` (OK / JAVÍTANDÓ / INFO tag), `Bar`, `Chips`. `Card("Title  ·  subtitle")` splits into a bold title and muted subtitle. Detail text that must wrap goes in a `TableLayoutPanel` cell (a `FlowLayoutPanel` clips it). `Check(table, name, ok, detail, fix)` renders one checklist row; a red row with a `fix` gets a "Javítás" button and is added to `fixes` for "Mindet javítsd". `RunFix` runs a fix and, on access-denied (incl. NVAPI -137), offers to relaunch elevated via `runas`. `RunAll` runs every fix and rethrows the first error at the end.

Adding a new check/fix typically touches: the reader/writer in the right static class (calling `Undo.Save` after a successful write), a `Check(...)` row in `MainForm`, the `Undo.Restore` / `UndoLabel` branches, a pure-logic assert in `SelfTest.cs` if there is parsing/merging, and a case in `VerifyFixes.cs` for the real write path.

## Conventions

- Code comments are Hungarian without accents; user-facing strings are Hungarian with accents (source is UTF-8).
- The checklist follows Blur Busters G-SYNC 101; FPS cap formula is `Hz − Hz²/3600`.
- NVIDIA-specific checks only work with an NVIDIA GPU; EDID, timing, Windows settings and RTSS work with any GPU.
- `*.exe` and `*.pas-backup` are git-ignored; the exe ships only through GitHub Releases.
