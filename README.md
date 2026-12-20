<div align="center">

# Perfect Adaptive Sync

**G-SYNC / FreeSync beállítás ellenőrzés és javítás. Egy kattintás.**

[![Release](https://img.shields.io/github/v/release/egonixaimgod/PerfectAdaptiveSync?style=flat-square&label=release)](../../releases/latest)
[![Downloads](https://img.shields.io/github/downloads/egonixaimgod/PerfectAdaptiveSync/total?style=flat-square)](../../releases)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square&logo=windows&logoColor=white)
![NVIDIA](https://img.shields.io/badge/NVIDIA-NVAPI-76B900?style=flat-square&logo=nvidia&logoColor=white)
[![License](https://img.shields.io/github/license/egonixaimgod/PerfectAdaptiveSync?style=flat-square)](LICENSE)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
  <img src="docs/screenshot-light.png" alt="Perfect Adaptive Sync" width="900">
</picture>

</div>

Új driver = minden beállítás elveszik. Ez a program megnézi mind, és ami rossz, kijavítja. Egy gomb: **Mindet javítsd**.

## Mit csinál

| Terület | Ellenőrzi és javítja |
|---|---|
| **NVIDIA driver** | G-SYNC be · V-SYNC On · Low Latency On · Power: max performance · Preferred refresh: highest |
| **RTSS** | FPS cap `Hz − Hz²/3600` (globális + játékprofilok) · passive waiting ki |
| **Kijelző** | Max Hz · natív felbontás · VRR tartomány (EDID) · Windows ACM tiltás |
| **Windows** | HAGS · Game Mode · Windows VRR · ablakos játék optimalizálás |
| **Driver extra** | GPU-skálázott felbontások törlése (mint az SRE) · HDCP ki (mint az NVCleanstall) |
| **CRU** | Felesleges felbontások és adatblokkok törlése · inaktív monitor profilok törlése |

Plusz: pontos Hz a timingból (pl. `279.9997`), CRU pixel clock kalkulátor, EDID nézet, világos / sötét téma.

## Gyors start

1. Letöltés: [`PerfectAdaptiveSync.exe`](../../releases/latest)
2. Futtatás → **Mindet javítsd** (admin jogot kér, ha kell)
3. Újraindítás

> [!TIP]
> Új NVIDIA driver után: ugyanez. 30 másodperc.

## Követelmények

- Windows 10 / 11, 64 bit. .NET Framework 4.x (a Windows része, nem kell telepíteni).
- **NVIDIA** kártya a driver-beállításokhoz. EDID, Windows és RTSS rész bármivel megy.
- [RTSS](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) az FPS limithez. Nem kötelező.

## Biztonság

Csak gombnyomásra ír. Minden eredeti érték mentve: **Visszaállítás** gomb a fejlécben, egyenként vagy mind.

> [!WARNING]
> **HDCP ki** → Netflix / Disney+ / Blu-ray HD-ban nem megy.<br>
> **CRU tisztítás** a monitor EDID override-ját írja. Fekete kép esetén: Visszaállítás, vagy CRU mappában `reset-all.exe`.

<details>
<summary><b>Pontosan mit ír át</b></summary>

| Mit | Hol |
|---|---|
| NVIDIA globális / játékprofil | NVAPI DRS (amit az NVCP „Manage 3D settings” mutat) |
| RTSS limit, passive waiting | `RTSS\Profiles\*.cfg` → `Limit`, `PassiveWait` (első íráskor `.pas-backup`) |
| Frissítési ráta | Windows kijelző mód |
| HAGS | `HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers` → `HwSchMode` |
| Game Mode | `HKCU\Software\Microsoft\GameBar` → `AutoGameModeEnabled` |
| Windows VRR, ablakos optimalizálás | `HKCU\Software\Microsoft\DirectX\UserGpuPreferences` |
| Skálázott felbontások | NVIDIA adapter kulcs → `NV_Modes` (eredeti: `NV_Modes.bak`) |
| HDCP | NVIDIA adapter kulcs → `RMHdcpKeyglobZero` = 1 |
| CRU override | `HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\…\EDID_OVERRIDE` |
| Undo napló | `HKCU\Software\PerfectAdaptiveSync\Undo` |

CRU után ami marad: natív felbontás max Hz-en és 60 Hz-en, range limits, név, CTA Video capability / Colorimetry / HDR / FreeSync, DisplayID.
HAGS, skálázott felbontások, HDCP, CRU: újraindítás után él.

</details>

## Build

Nem kell SDK. Windows beépített C# fordító.

```bat
build.bat        :: PerfectAdaptiveSync.exe
test.bat         :: önteszt, semmit nem ír a gépre
verify.bat       :: minden javítás valódi írás + visszaolvasás + visszaállítás (admin)
```

## Köszönet

[Blur Busters G-SYNC 101](https://blurbusters.com/gsync/gsync101-input-lag-tests-and-settings/) · [ToastyX CRU / SRE](https://www.monitortests.com/) · [Inter font](https://github.com/rsms/inter) (OFL)

## Licenc

[MIT](LICENSE)
