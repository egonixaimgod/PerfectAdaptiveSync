// Minden "Javítás" gomb muveletet tenylegesen lefuttat: elotte rossz erteket ir, lefuttatja ugyanazt a javitast,
// amit a gomb, majd FUGGETLEN forrasbol (uj NVAPI session / reg.exe / fajl) visszaolvas, vegul visszaallitja az eredetit.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

static class VerifyFixes {
  static int fails;
  static void Ok(string name, bool ok, string detail) {
    if (!ok) fails++;
    Console.WriteLine((ok ? "[OK]   " : "[HIBA] ") + name + "  " + detail);
  }

  static string Reg(string key, string val) {
    var p = Process.Start(new ProcessStartInfo("reg.exe", "query \"" + key + "\" /v " + val) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true });
    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
    var line = o.Split('\n').FirstOrDefault(l => l.Trim().StartsWith(val + " "));
    return line == null ? null : line.Trim().Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries).Last().Trim();
  }

  static void NvCase(string name, uint id, uint bad, Action fix, uint want) {
    uint orig; bool had = Nv.Global(id).TryGetValue(id, out orig);
    try {
      Nv.SetGlobal(id, bad);
      fix();
      uint got; bool has = Nv.Global(id).TryGetValue(id, out got);  // uj session = a driver adatbazisbol olvas
      Ok(name, has && got == want, "rossz=" + bad + " -> javitas utan=" + (has ? got.ToString() : "nincs") + " (kell " + want + ")");
    } finally { Nv.SetGlobal(id, had ? orig : want); }
  }

  static void RegCase(string name, string key, string val, object bad, Action fix, string wantText) {
    object orig = Registry.GetValue(key, val, null);
    try {
      Registry.SetValue(key, val, bad);
      fix();
      string got = Reg(key, val);
      Ok(name, got != null && got.Contains(wantText), "reg.exe szerint: " + got);
    } finally {
      if (orig != null) Registry.SetValue(key, val, orig);
      else Win.Restore(key, val, "");  // nem volt -> torles (HKCU es HKLM)
    }
  }

  // a Visszaallitas NVIDIA agon: SetGlobal megjegyzi az eredetit, Undo.Restore visszairja
  static void NvUndoCase() {
    string what = "nv|" + Nv.Power.ToString("X8");
    if (Undo.All().ContainsKey(what)) { Console.WriteLine("[--]   Visszaallitas (NVIDIA): mar van mentett eredeti, a tesztet kihagyom, hogy ne irjam felul"); return; }
    uint orig; bool had = Nv.Global(Nv.Power).TryGetValue(Nv.Power, out orig);
    try {
      Nv.SetGlobal(Nv.Power, had && orig == 5 ? 1u : 5u);
      Undo.Restore(what);
      uint got; bool has = Nv.Global(Nv.Power).TryGetValue(Nv.Power, out got);
      Ok("Visszaallitas (NVIDIA)", has == had && (!had || got == orig) && !Undo.All().ContainsKey(what), "eredeti=" + (had ? orig.ToString() : "nincs") + " visszaallitas utan=" + (has ? got.ToString() : "nincs"));
    } finally { if (had) Nv.SetGlobal(Nv.Power, orig); else Nv.DeleteGlobal(Nv.Power); }
  }

  // a "Max Hz-en megy" javitasa: alacsonyabb Hz-re valt, a javitas visszavalt max-ra, a Windows szerint ellenorzi; a vegen az eredeti mod
  static void ModeCase() {
    var m = Probe.All().First();
    int w = m.DeskW, h = m.DeskH, cur = m.CurHz, max = m.MaxHz;
    var rates = m.Modes.Where(kv => kv.Key.Width == w && kv.Key.Height == h).SelectMany(kv => kv.Value).Where(r => r != max).ToList();
    if (rates.Count == 0) { Console.WriteLine("[--]   Max Hz: nincs masik frissitesi rata, nem tesztelheto"); return; }
    int low = rates.Contains(60) ? 60 : rates.Min();
    try {
      Probe.SetMode(m.Gdi, w, h, low);
      Probe.SetMode(m.Gdi, w, h, max);  // ugyanaz, mint a Javitas gomb
      int got = Probe.All().First(x => x.Gdi == m.Gdi).CurHz;
      Ok("Max Hz (" + m.Gdi + ")", got == max, "rossz=" + low + " Hz -> javitas utan=" + got + " Hz (kell " + max + ")");
    } finally { if (cur != max) Probe.SetMode(m.Gdi, w, h, cur); }
  }

  // ACM "mindig tiltva": bekapcsolja, az EnforceAcmOff kikapcsolja; a vegen az eredeti
  static void AcmCase() {
    Native.MODE[] modes;
    var p = Probe.Paths(out modes).FirstOrDefault(x => Probe.Acm(x.tgtAdLo, x.tgtAdHi, x.tgtId) != null);
    if (p.tgtId == 0 && p.tgtAdLo == 0) { Console.WriteLine("[--]   ACM: nem tamogatott"); return; }
    bool orig = Probe.Acm(p.tgtAdLo, p.tgtAdHi, p.tgtId) == true;
    try {
      Probe.SetAcm(p.tgtAdLo, p.tgtAdHi, p.tgtId, true);
      Probe.EnforceAcmOff();
      bool? got = Probe.Acm(p.tgtAdLo, p.tgtAdHi, p.tgtId);
      Ok("ACM tiltas", got == false, "rossz=Be -> javitas utan=" + (got == true ? "Be" : got == false ? "Ki" : "?"));
    } finally { Probe.SetAcm(p.tgtAdLo, p.tgtAdHi, p.tgtId, orig); }
  }

  // jatekprofil override torlese ("NVCP: <jatek>" sor Javitasa): sajat V-SYNC erteket ir egy letezo profilba, a javitas torli
  static void OverrideCase() {
    string prof = null;
    foreach (var name in new[] { "Counter-Strike 2", "Fortnite", "Cyberpunk 2077", "Valorant", "Apex Legends", "Minecraft" })
      try { Nv.SetOverride(name, Nv.Vsync, Nv.VsyncOff); prof = name; break; } catch { }
    if (prof == null) { Console.WriteLine("[--]   NVCP jatekprofil: nem talaltam ismert profilt"); return; }
    var before = nvBefore.FirstOrDefault(o => o.Profile == prof && o.Id == Nv.Vsync);
    try {
      Nv.DeleteOverride(prof, Nv.Vsync);
      bool gone = !Nv.UserOverrides(Nv.Vsync).Any(o => o.Profile == prof);
      Ok("NVCP jatekprofil override torles (" + prof + ")", gone, gone ? "sajat V-SYNC torolve" : "meg mindig ott van");
    } finally { if (before != null) Nv.SetOverride(prof, Nv.Vsync, before.Value); }
  }
  static List<Nv.Override> nvBefore;

  // CRU override irasa / torlese / visszaallitasa egy teszt kulcson (a monitor valodi override-ja nem valtozik)
  static void CruCase() {
    const string root = @"SOFTWARE\PerfectAdaptiveSync\VerifyTest", dp = root + @"\Device Parameters", ov = dp + @"\EDID_OVERRIDE";
    var raw = Probe.All().First().Active.Raw;
    var dirty = (byte[])raw.Clone(); dirty[35] = 0x21;  // + 2 established felbontas
    string what; var clean = Cru.Clean(dirty, out what);
    try {
      using (var o = Registry.LocalMachine.CreateSubKey(ov)) {  // mint egy CRU-s override + egy felesleges 4. blokk
        for (int i = 0; i * 128 < dirty.Length; i++) o.SetValue(i.ToString(), dirty.Skip(i * 128).Take(128).ToArray(), RegistryValueKind.Binary);
        o.SetValue("9", new byte[128], RegistryValueKind.Binary);
        o.SetValue((dirty.Length / 128).ToString(), new byte[128], RegistryValueKind.Binary);
        o.SetValue("CRU_Extensions", new byte[] { 9 }, RegistryValueKind.Binary);
      }
      Undo.On = true;
      Cru.Write(dp, clean);
      Func<byte[]> read = () => { using (var o = Registry.LocalMachine.OpenSubKey(ov)) { var r = new List<byte>(); byte[] b; for (int i = 0; (b = o.GetValue(i.ToString()) as byte[]) != null; i++) r.AddRange(b); return r.ToArray(); } };
      bool written = read().SequenceEqual(clean) && Edid.Parse(read()).Error == null;
      bool ext; using (var o = Registry.LocalMachine.OpenSubKey(ov)) ext = ((byte[])o.GetValue("CRU_Extensions"))[0] == clean.Length / 128 - 1;
      Undo.Restore("edid|" + dp);
      bool undone = read().Take(dirty.Length).SequenceEqual(dirty);
      Cru.Delete(dp);
      bool deleted; using (var o = Registry.LocalMachine.OpenSubKey(ov)) deleted = o == null;
      Ok("CRU override (iras / Undo / torles)", written && ext && undone && deleted, "kikerult: " + what + "  iras=" + written + " CRU_Extensions=" + ext + " undo=" + undone + " torles=" + deleted);
    } finally {
      Undo.On = false;
      using (var k = Registry.CurrentUser.OpenSubKey(@"Software\PerfectAdaptiveSync\Undo", true)) if (k != null) k.DeleteValue("edid|" + dp, false);
      Registry.LocalMachine.DeleteSubKeyTree(root, false);
    }
  }

  // a Visszaallitas kore a program sajat teszt kulcsan: iras -> eredeti megjegyezve -> visszaallitas -> eredeti allapot
  static void UndoCase() {
    const string key = @"HKEY_CURRENT_USER\Software\PerfectAdaptiveSync\SelfTest", what = "reg|" + key + "|x";
    Registry.SetValue(key, "x", 3);
    Win.Set(key, "x", 5); Win.Set(key, "x", 7);  // a masodik iras nem irhatja felul az eredetit
    bool saved = Undo.All().ContainsKey(what);
    Undo.Restore(what);
    bool back = (Registry.GetValue(key, "x", null) as int?) == 3 && !Undo.All().ContainsKey(what);
    Win.Set(key, "y", "a");  // elotte nem letezett -> a visszaallitas torli
    Undo.Restore("reg|" + key + "|y");
    bool gone = Registry.GetValue(key, "y", "nincs") as string == "nincs";
    Registry.SetValue(key, "m", new[] { "x 1", "y=2;" });  // MULTI_SZ, mint az NV_Modes
    Win.Set(key, "m", new[] { "z" });
    Undo.Restore("reg|" + key + "|m");
    var mv = Registry.GetValue(key, "m", null) as string[];
    bool multi = mv != null && mv.SequenceEqual(new[] { "x 1", "y=2;" });
    Registry.CurrentUser.DeleteSubKey(@"Software\PerfectAdaptiveSync\SelfTest", false);
    Ok("Visszaallitas (registry)", saved && back && gone && multi, "megjegyezve=" + saved + " visszaallt=" + back + " torolve=" + gone + " multi_sz=" + multi);
  }

  static int Main() {
    try { UndoCase(); } catch (Exception ex) { Ok("Visszaallitas (registry)", false, ex.Message); }
    try { NvUndoCase(); } catch (Exception ex) { Ok("Visszaallitas (NVIDIA)", false, ex.Message); }
    Undo.On = false;  // innentol a teszt maga allit vissza mindent
    try {
      NvCase("G-SYNC (NVCP)", Nv.GsyncGlobal, 0, () => Nv.SetGlobal(Nv.GsyncGlobal, 1), 1);
      NvCase("G-SYNC engedelyezve", Nv.GsyncApp, 1, () => Nv.SetGlobal(Nv.GsyncApp, 0), 0);
      NvCase("Preferred refresh rate", Nv.RefreshRate, 0, () => { uint rr; Nv.Global(Nv.RefreshRate).TryGetValue(Nv.RefreshRate, out rr); Nv.SetGlobal(Nv.RefreshRate, rr | 1); }, 1);
      NvCase("V-SYNC (NVCP)", Nv.Vsync, Nv.VsyncApp, () => Nv.SetGlobal(Nv.Vsync, Nv.VsyncOn), Nv.VsyncOn);
      NvCase("Power management", Nv.Power, 5, () => Nv.SetGlobal(Nv.Power, 1), 1);
      NvCase("Low Latency (max pre-rendered frames)", Nv.PreRender, 3, () => Nv.SetGlobal(Nv.PreRender, 1), 1);
    } catch (Exception ex) { Ok("NVIDIA beallitasok", false, ex.Message); }
    try { nvBefore = Nv.UserOverrides(Nv.Vsync); OverrideCase(); } catch (Exception ex) { Ok("NVCP jatekprofil override torles", false, ex.Message); }

    var nva = Win.NvAdapters();
    if (nva.Count > 0) {
      string a0 = nva[0];
      var defModes = Registry.GetValue(a0, "NV_Modes.bak", null) as string[] ?? new[] { "{*}S 640x480x32,64 1920x1080x32,64=1;" };
      RegCase("GPU-skalazott felbontasok (NV_Modes)", a0, "NV_Modes", defModes, Win.RemoveScaled, "99999x99999");
      RegCase("HDCP kikapcsolas", a0, "RMHdcpKeyglobZero", 0, Win.DisableHdcp, "0x1");
    } else Console.WriteLine("[--]   NVIDIA adapter kulcs nincs: NV_Modes / HDCP kihagyva");
    try { ModeCase(); } catch (Exception ex) { Ok("Max Hz", false, ex.Message); }
    try { AcmCase(); } catch (Exception ex) { Ok("ACM tiltas", false, ex.Message); }
    try { CruCase(); } catch (Exception ex) { Ok("CRU override", false, ex.Message); }

    const string GameBar = @"HKEY_CURRENT_USER\Software\Microsoft\GameBar", Dx = @"HKEY_CURRENT_USER\Software\Microsoft\DirectX\UserGpuPreferences";
    RegCase("Windows Game Mode", GameBar, "AutoGameModeEnabled", 0, Win.SetGameMode, "0x1");
    RegCase("Windows VRR", Dx, "DirectXUserGlobalSettings", "VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", () => Win.DxSet("VRROptimizeEnable"), "VRROptimizeEnable=1");
    RegCase("Ablakos jatek optimalizalas", Dx, "DirectXUserGlobalSettings", "VRROptimizeEnable=1;SwapEffectUpgradeEnable=0;", () => Win.DxSet("SwapEffectUpgradeEnable"), "SwapEffectUpgradeEnable=1");

    // HAGS: HKLM; ujrainditas nelkul a registry ertek nem hat, ezert irhato es visszaallithato
    RegCase("HAGS", @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 1, Win.SetHags, "0x2");

    // RTSS: a globalis profil masolatan
    if (File.Exists(Rtss.GlobalPath)) {
      string tmp = Path.Combine(Path.GetTempPath(), "pas-rtss-Global");
      File.Copy(Rtss.GlobalPath, tmp, true);
      Rtss.SetLimit(tmp, 258.22, false);  // masolaton dolgozunk: a futo RTSS-t nem kell ujrainditani
      var txt = File.ReadAllLines(tmp);
      Ok("RTSS limit", txt.Contains("Limit=258220") && txt.Contains("LimitDenominator=1000") && Math.Abs(Rtss.Parse(tmp).Cap - 258.22) < 1e-9,
         "fajlban: " + string.Join(" ", txt.Where(l => l.StartsWith("Limit"))));
      Rtss.SetKey(tmp, "PassiveWait", "1", false);
      Rtss.SetKey(tmp, "PassiveWait", "0", false);
      Ok("RTSS passive waiting", File.ReadAllLines(tmp).Contains("PassiveWait=0") && Rtss.Parse(tmp).PassiveWait == 0, "rossz=1 -> javitas utan=" + Rtss.Parse(tmp).PassiveWait);
      File.Delete(tmp); File.Delete(tmp + ".pas-backup");
    } else Console.WriteLine("[--]   RTSS nincs telepitve");

    Console.WriteLine(fails == 0 ? "MINDEN JAVITAS VALOBAN BEIRODIK" : fails + " HIBA");
    return fails;
  }
}
