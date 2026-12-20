// Onteszt a kockazatos logikara (EDID parser, RTSS config atiras, registry merge, nativ felbontas). Futtatas: test.bat
// Semmit nem ir a gepre, csak memoriaban dolgozik.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

static class SelfTest {
  static int failed;
  static void Assert(bool ok, string msg) {
    Console.WriteLine((ok ? "ok    " : "HIBA  ") + msg);
    if (!ok) failed++;
  }

  // 128 byte-os EDID: 1 DTD 1920x1080@60 (148.5 MHz, 2200x1125) + range limits 48-280 Hz (max +255 flag)
  static byte[] BaseEdid() {
    var d = new byte[128];
    new byte[] { 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0 }.CopyTo(d, 0);
    for (int i = 38; i < 54; i++) d[i] = 1;  // ures standard timingok
    new byte[] { 0x02, 0x3A, 0x80, 0x18, 0x71, 0x38, 0x2D, 0x40 }.CopyTo(d, 54);
    new byte[] { 0, 0, 0, 0xFD, 0x02, 48, 25, 30, 160, 130 }.CopyTo(d, 72);
    return d;
  }

  // DRS rekord: A4 00 10 00 | id | 02 10 00 00 | ertek
  static byte[] DrsRun(params uint[] idVal) {
    var r = new List<byte>();
    for (int i = 0; i < idVal.Length; i += 2) {
      r.AddRange(new byte[] { 0xA4, 0, 0x10, 0 }); r.AddRange(BitConverter.GetBytes(idVal[i]));
      r.AddRange(new byte[] { 2, 0x10, 0, 0 }); r.AddRange(BitConverter.GetBytes(idVal[i + 1]));
    }
    return r.ToArray();
  }

  static void DrsTests() {
    var g = new Dictionary<uint, uint> { { 0x1057EB71, 1 }, { 0x00A879CF, 0x47814940 }, { 0x0064B541, 1 } };
    Func<byte[][], byte[]> file = parts => new byte[] { 9, 9, 9 }.Concat(parts.SelectMany(p => p.Concat(new byte[] { 7, 7, 7, 7, 7 }))).ToArray();
    var other = DrsRun(0x1057EB71, 1, Nv.LowLatencyCpl, 2);  // jatekprofil Ultra-val, de nem illeszkedik a globalisra
    Assert(Nv.LowLatency(file(new[] { other, DrsRun(0x1057EB71, 1, Nv.LowLatencyCpl, 1, 0x00A879CF, 0x47814940, 0x0064B541, 1) }), g) == 1, "DRS: globalis profil On");
    Assert(Nv.LowLatency(file(new[] { DrsRun(Nv.LowLatencyCpl, 2, 0x1057EB71, 1, 0x00A879CF, 0x47814940, 0x0064B541, 1) }), g) == 2, "DRS: Ultra");
    Assert(Nv.LowLatency(file(new[] { other, DrsRun(0x1057EB71, 1, 0x00A879CF, 0x47814940, 0x0064B541, 1) }), g) == 0, "DRS: nincs beirva = Off");
    Assert(Nv.LowLatency(file(new[] { other }), g) == null, "DRS: nincs illeszkedo profil -> null");
    var twice = DrsRun(0x1057EB71, 1, 0x00A879CF, 0x47814940, 0x0064B541, 1);
    Assert(Nv.LowLatency(file(new[] { twice, twice }), g) == null, "DRS: ket illeszkedo profil -> null");
    Assert(Nv.LowLatency(file(new[] { twice }), new Dictionary<uint, uint> { { 0x1057EB71, 1 } }) == null, "DRS: keves globalis ertek -> null");
  }

  // 128 byte-os blokk: head az elejen, tail a vegen, kozte nulla
  static byte[] Blk(string head, string tail) {
    Func<string, byte[]> hex = s => s.Split(' ').Where(x => x.Length > 0).Select(x => Convert.ToByte(x, 16)).ToArray();
    var b = new byte[128]; var h = hex(head); var t = hex(tail);
    h.CopyTo(b, 0); t.CopyTo(b, 128 - t.Length);
    return b;
  }

  // valodi EDID (AOC AG276QZD2): base DTD 2560x1440@60 + range + nev, CTA: VCDB / Colorimetry / HDR / FreeSync, DisplayID: 2560x1440@280
  static byte[] AocEdid() {
    return Blk("00 FF FF FF FF FF FF 00 05 E3 10 A6 CD 03 00 00 1D 23 01 04 B5 3B 21 78 3F B9 F5 AF 4D 3D B6 24 0E 50 54 00 00 00 01 01 01 01 01 01 01 01 01 01 01 01 01 01 01 01 " +
               "83 66 00 A0 A0 A0 A8 50 30 20 35 00 80 68 21 00 00 1E 00 00 00 FD 0E 30 19 C8 C8 82 01 0A 20 20 20 20 20 20 00 00 00 FC 00 41 47 32 37 36 51 5A 44 32 0A 20 20 20 " +
               "00 00 00 10 00 00 00 00 00 00 00 00 00 00 00 00 00 00 02", "AA")
      .Concat(Blk("02 03 27 80 E2 00 EA E3 05 E3 01 E6 06 07 01 8B 4B 02 74 1A 00 00 03 01 30 F0 00 00 00 00 00 00 18 01", "25"))
      .Concat(Blk("70 12 79 00 00 03 01 14 84 FA 01 00 FF 09 3F 01 2F 80 1F 00 9F 05 A7 00 02 00 04", "77 90")).ToArray();
  }

  static void CruTests() {
    var aoc = AocEdid();
    var ae = Edid.Parse(aoc);
    Assert(ae.Error == null && ae.Has(2560, 1440, 60) && ae.Timings.Any(t => t.W == 2560 && t.H == 1440 && Math.Abs(t.Hz - 280) < 1), "CRU: valodi EDID 1440p 60 + 280 Hz");
    string what;
    Assert(Cru.Clean(aoc, out what) == null, "CRU: a mar tiszta valodi EDID-en nincs mit torolni");

    // ugyanez teleszemetelve: established + standard, base DTD 1080p60, CTA Video + Audio + CTA DTD 1080p60
    var dirty = (byte[])aoc.Clone();
    dirty[35] = 0x21; dirty[38] = 0xD1; dirty[39] = 0xC0;
    var dtd1080 = new byte[] { 0x02, 0x3A, 0x80, 0x18, 0x71, 0x38, 0x2D, 0x40, 0x58, 0x2C, 0x45, 0, 0x80, 0x68, 0x21, 0, 0, 0x1E };
    dtd1080.CopyTo(dirty, 108);
    var cta = new byte[] { 0x42, 0x10, 0x04, 0x23, 0x09, 0x07, 0x07 }.Concat(aoc.Skip(132).Take(35)).ToArray();
    for (int i = 128; i < 256; i++) dirty[i] = 0;
    dirty[128] = 2; dirty[129] = 3; dirty[130] = (byte)(4 + cta.Length); dirty[131] = 0x80;
    cta.CopyTo(dirty, 132); dtd1080.CopyTo(dirty, 132 + cta.Length);
    var clean = Cru.Clean(dirty, out what);
    Assert(clean != null && clean.SequenceEqual(aoc), "CRU: a szemetes EDID-bol pontosan a tiszta lesz (byte-ra, checksummal)");
    Assert(what.Contains("Established ×2") && what.Contains("Standard") && what.Contains("DTD 1920x1080@60") && what.Contains("CTA Audio") && what.Contains("CTA Video"),
           "CRU: felsorolja, mi kerult ki: " + what);

    // HDMI VSDB marad (kulonben HDMI-n DVI mod), a nativ max Hz CTA DTD-ben is megmarad
    var hd = (byte[])aoc.Clone();
    for (int i = 128; i < 256; i++) hd[i] = 0;
    var vsdb = new byte[] { 0x65, 0x03, 0x0C, 0x00, 0x10, 0x00 };
    var dtd144 = new byte[] { 0x53, 0xE9, 0x00, 0xA0, 0xA0, 0xA0, 0x55, 0x50, 0x30, 0x20, 0x35, 0, 0x80, 0x68, 0x21, 0, 0, 0x1A };  // 2560x1440, 2720x1525, 597.31 MHz -> 144 Hz
    hd[128] = 2; hd[129] = 3; hd[130] = (byte)(4 + vsdb.Length); vsdb.CopyTo(hd, 132); dtd144.CopyTo(hd, 132 + vsdb.Length);
    hd[126] = 1; hd = hd.Take(256).ToArray();
    hd[35] = 0x21;
    var hc = Cru.Clean(hd, out what);
    var he = hc == null ? null : Edid.Parse(hc);
    Assert(he != null && he.Has(2560, 1440, 60) && he.Timings.Any(t => t.Src == "CTA DTD" && t.W == 2560 && Math.Abs(t.Hz - 144) < 1) && hc.Skip(132).Take(6).SequenceEqual(vsdb),
           "CRU: HDMI VSDB es a CTA DTD-ben levo nativ max Hz marad");
  }

  static int Main() {
    DrsTests();
    var e = Edid.Parse(BaseEdid());
    Assert(e.Error == null, "EDID: ervenyes EDID hiba nelkul");
    var t = e.Timings.Single();
    Assert(t.W == 1920 && t.H == 1080 && Math.Abs(t.Hz - 60) < 1e-9 && t.HTotal == 2200 && t.VTotal == 1125, "EDID: DTD 1920x1080@60");
    Assert(e.Preferred == t, "EDID: az elso DTD a preferalt");
    Assert(e.MinV == 48 && e.MaxV == 280, "EDID: range 48-280 Hz (+255 flag)");
    Assert(e.Has(1920, 1080, 60) && !e.Has(1920, 1080, 144), "EDID: Has()");
    Assert(Edid.Parse(new byte[10]).Error != null, "EDID: tul rovid -> Error");

    // H tartomany +255 flag (0x0E = V max, H min+max): nyers 200-200 -> 455-455 kHz
    var hr = BaseEdid(); hr[76] = 0x0E; hr[79] = 200; hr[80] = 200;
    Assert(Edid.Parse(hr).Range.Contains("H 455-455 kHz"), "EDID: H range +255 flag");

    // interlaced DTD (CTA 1080i60): a field 540 soros, a mod 1920x1080i @ 60
    var il = BaseEdid();
    new byte[] { 0x01, 0x1D, 0x80, 0x18, 0x71, 0x1C, 0x16, 0x20, 0x58, 0x2C, 0x25, 0, 0, 0, 0, 0, 0, 0x9E }.CopyTo(il, 54);
    var it = Edid.Parse(il).Timings[0];
    Assert(it.W == 1920 && it.H == 1080 && it.Interlaced && Math.Abs(it.Hz - 60) < 1e-9 && it.VTotal == 1125, "EDID: interlaced DTD 1920x1080i@60");

    // csak DisplayID-ben van VRR tartomany (0x25 blokk, 48-240 Hz) -> MinV/MaxV abbol jon
    var di = new byte[256];
    BaseEdid().CopyTo(di, 0);
    for (int i = 72; i < 82; i++) di[i] = 0;  // nincs base range limits
    di[126] = 1; di[128] = 0x70; di[130] = 12; di[133] = 0x25; di[135] = 9; di[142] = 48; di[143] = 240;
    var de = Edid.Parse(di);
    Assert(de.Error == null && de.MinV == 48 && de.MaxV == 240, "EDID: DisplayID VRR range -> MinV/MaxV");

    // HDMI: a VRR tartomany a CTA blokk gyartoi adatblokkjaiban van (nincs base range limits)
    Func<byte[], Edid> cta = block => {
      var x = new byte[256];
      BaseEdid().CopyTo(x, 0);
      for (int i = 72; i < 82; i++) x[i] = 0;
      x[126] = 1; x[128] = 0x02; x[129] = 3; x[130] = (byte)(4 + block.Length);
      block.CopyTo(x, 132);
      return Edid.Parse(x);
    };
    var fs = cta(new byte[] { (3 << 5) | 7, 0x1A, 0, 0, 1, 1, 48, 144 });
    Assert(fs.Error == null && fs.MinV == 48 && fs.MaxV == 144 && fs.Range.Contains("FreeSync 48-144 Hz"), "EDID: FreeSync VSDB tartomany");
    // valodi v3 blokk (AOC AG276QZD2): a regi max mezo 240, a 10 bites 280
    var fs3 = cta(new byte[] { (3 << 5) | 20, 0x1A, 0, 0, 3, 1, 0x30, 0xF0, 0, 0, 0, 0, 0, 0, 0x18, 0x01, 0, 0, 0, 0, 0 });
    Assert(fs3.MinV == 48 && fs3.MaxV == 280, "EDID: FreeSync v3 10 bites max (48-280)");
    var hf = cta(new byte[] { (3 << 5) | 10, 0xD8, 0x5D, 0xC4, 1, 0, 0, 0, 0, 40, 0 });
    Assert(hf.Error == null && hf.MinV == 40 && hf.MaxV == 60, "EDID: HDMI VRR min 40, max nincs megadva -> a leggyorsabb mod (60)");
    var hf2 = cta(new byte[] { (3 << 5) | 10, 0xD8, 0x5D, 0xC4, 1, 0, 0, 0, 0, 0x40 | 48, 44 });
    Assert(hf2.MinV == 48 && hf2.MaxV == 300, "EDID: HDMI VRR 10 bites max (48-300)");

    // elo monitor: eloter > mostani app > legfrissebb; a regen nem frissult app kiesik
    Func<uint, uint, RtssLive.Sample> smp = (pid, t1) => new RtssLive.Sample { Pid = pid, T1 = t1 };
    var two = new List<RtssLive.Sample> { smp(1, 5000), smp(2, 5400) };
    Assert(RtssLive.Pick(two, 0, 0).Pid == 2 && RtssLive.Pick(two, 0, 1).Pid == 1 && RtssLive.Pick(two, 1, 2).Pid == 1, "RTSS live: nem ugral ket app kozott");
    Assert(RtssLive.Pick(new List<RtssLive.Sample> { smp(1, 1000), smp(2, 5400) }, 1, 1).Pid == 2 && RtssLive.Pick(new List<RtssLive.Sample>(), 1, 1) == null,
           "RTSS live: megallt app helyett a futo; ures lista -> null");

    // serult CTA blokk: a data block offset (200) tulmutat a tombon -> Error, nem kivetel
    var bad = new byte[256];
    BaseEdid().CopyTo(bad, 0);
    bad[126] = 1; bad[128] = 0x02; bad[130] = 200; bad[132] = (2 << 5) | 31;
    Assert(Edid.Parse(bad).Error != null, "EDID: serult extension block -> Error, nem crash");

    // DLDSR: a Windows listaban van nagyobb mod, mint a panel -> a nativ az EDID-bol jon
    var m = new Mon {
      WinEdid = e,
      Modes = new List<KeyValuePair<Size, SortedSet<int>>> {
        new KeyValuePair<Size, SortedSet<int>>(new Size(3840, 2160), new SortedSet<int> { 60 }),
        new KeyValuePair<Size, SortedSet<int>>(new Size(1920, 1080), new SortedSet<int> { 60 }) }
    };
    Assert(m.NativeRes == new Size(1920, 1080), "NativeRes: DLDSR mod nem szamit nativnak");

    var ini = new[] { "[OSD]", "X=1", "[Framerate]", "Limit=60", "LimitDenominator=1", "LimitTime=0", "LimitTimeDenominator=1", "SyncLimiter=1", "[Other]", "Y=2" };
    Assert(string.Join("|", Rtss.WithLimit(ini, 258.22)) == "[OSD]|X=1|[Framerate]|Limit=258220|LimitDenominator=1000|LimitTime=0|LimitTimeDenominator=1|SyncLimiter=1|[Other]|Y=2",
           "RTSS: csak a Limit/LimitDenominator sor valtozik");
    Assert(string.Join("|", Rtss.WithLimit(new[] { "[OSD]" }, 100)) == "[OSD]|[Framerate]|Limit=100000|LimitDenominator=1000", "RTSS: hianyzo [Framerate] szekcio letrejon");
    var pw = new[] { "[Framerate]", "Limit=60", "PassiveWait=1", "[OSD]", "PassiveWait=1" };
    Assert(string.Join("|", Rtss.WithFramerate(pw, "PassiveWait=0")) == "[Framerate]|PassiveWait=0|Limit=60|[OSD]|PassiveWait=1", "RTSS: PassiveWait csak a [Framerate]-ben valtozik");
    Assert(Rtss.Get(pw, "PassiveWait") == "1" && Rtss.Get(ini, "SyncLimiter") == "1" && Rtss.Get(ini, "X") == null, "RTSS: Get csak a [Framerate]-bol olvas");

    CruTests();

    Assert(Win.DxMerge(null, "VRROptimizeEnable", "1") == "VRROptimizeEnable=1;", "DX: ures ertekbol");
    Assert(Win.DxMerge("VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", "VRROptimizeEnable", "1") == "SwapEffectUpgradeEnable=1;VRROptimizeEnable=1;", "DX: meglevo kulcs csere, a tobbi marad");

    Console.WriteLine(failed == 0 ? "\nMinden teszt atment." : "\n" + failed + " teszt HIBAS.");
    return failed == 0 ? 0 : 1;
  }
}
