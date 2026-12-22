using System;
using System.Collections.Generic;
using System.Diagnostics;
using QudEvolutionBenchmark;
using XRL;
using XRL.World;
using XRL.World.Parts;

// v0.8.0 Cultivation Sects: the two zone builders. Both are registered by QebSects.EnsureSeats on zones that are unbuilt and plain.
//   QebSectSeatBuilder  a POST builder on the centre zone of a sect's parasang: the native wilderness builds first, then this stamps the sect compound
//                       onto it (additive: only a clearing of the compound and its margin; no settlement or story zone is ever chosen).
//   QebRealmBuilder     the ONLY builder of a realm's own underground zone (native terrain builders are skipped by the SkipTerrainBuilders zone property);
//                       it draws the generated map: walls, floors, the arrival and return gate, guardians, caches and the realm boss.
#if !VERSION_1_0
namespace XRL.World.ZoneBuilders
{
    public class QebSectSeatBuilder
    {
        public string Sect;

        static GameObject Put(Cell c, string bp)
        {
            if (c == null) return null;
            try { var o = GameObject.Create(bp); if (o == null) return null; c.AddObject(o); return o; }
            catch (Exception ex) { MetricsManager.LogError("QebSectSeatBuilder put " + bp + ": " + ex); return null; }
        }

        public bool BuildZone(Zone Z)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var s = QebSects.Get(Sect); if (s == null) return true;
                if (!QebSects.Enabled()) { QebSects.SeatSkipped(s.Id, true); return true; }     // this zone is built only once: EnsureSeats finds the house another place
                QebSects.SeatSkipped(s.Id, false);
                var rows = QebSects.SeatRows; int H = rows.Count, W = rows[0].Length;
                int ox = QebSects.SeatOriginX, oy = QebSects.SeatOriginY;
                // clear the compound and a margin of open ground around it
                for (int x = Math.Max(0, ox - 4); x < Math.Min(Z.Width, ox + W + 4); x++)
                    for (int y = Math.Max(0, oy - 2); y < Math.Min(Z.Height, oy + H + 2); y++) Z.GetCell(x, y).Clear(null, true, true, true, null);
                var realm = string.IsNullOrEmpty(s.Realm) ? null : QebSects.Realm(s.Realm);
                int discN = 0;   // v0.9.3: the disciple cells of the layout are filled with the sect's disciple roles in turn (the layout itself is unchanged)
                for (int ry = 0; ry < H; ry++)
                    for (int rx = 0; rx < W; rx++)
                    {
                        char ch = rows[ry][rx]; var cell = Z.GetCell(ox + rx, oy + ry); if (cell == null) continue;
                        switch (ch)
                        {
                            case '#': Put(cell, "Shale"); break;
                            case '.': case ',': case '+': Put(cell, "DirtPath"); break;
                            case 'G': Put(cell, "DirtPath"); Put(cell, "QEB_SectGate_" + s.Orientation); break;
                            case 'B': Put(cell, "DirtPath"); Put(cell, "QEB_SectBanner_" + s.Id); break;
                            case 'W': Put(cell, "DirtPath"); Put(cell, "QEB_Sect_" + s.Id + "_warden"); break;
                            case 'D': Put(cell, "DirtPath"); Put(cell, QebCvNpcWorld.DiscipleBlueprint(s.Id, discN++)); break;
                            case 'S': Put(cell, "DirtPath"); Put(cell, "QEB_Sect_" + s.Id + "_steward"); break;
                            case 'E': Put(cell, "DirtPath"); Put(cell, "QEB_Sect_" + s.Id + "_elder"); break;
                            case 'M': Put(cell, "DirtPath"); Put(cell, "QEB_Sect_" + s.Id + "_master"); break;
                            case 'R': Put(cell, "DirtPath"); Put(cell, realm != null ? "QEB_RealmGate_" + realm.Id : "QEB_SectStele"); break;
                            case 'P': Put(cell, "DirtPath"); Put(cell, "QEB_SectPillar"); break;
                            case 's': Put(cell, "DirtPath"); Put(cell, "QEB_SectStele"); break;
                            case 'T': Put(cell, "DirtPath"); Put(cell, "QEB_SectBoard"); break;
                        }
                    }
                // keep the compound reachable from the rest of the zone (the native helper tunnels between separated open regions)
                try { ZoneBuilderSandbox.EnsureAllVoidsConnected(Z); } catch (Exception ex) { MetricsManager.LogError("QebSectSeatBuilder connect: " + ex); }
                QebSects.SeatsBuilt++; QebSects.LastBuild = "seat:" + Sect;
            }
            catch (Exception ex) { MetricsManager.LogError("QebSectSeatBuilder: " + ex); }
            QebSects.LastSeatBuildMs = sw.ElapsedMilliseconds;
            return true;
        }
    }

    public class QebRealmBuilder
    {
        public string Realm;

        static GameObject Put(Cell c, string bp)
        {
            if (c == null) return null;
            try { var o = GameObject.Create(bp); if (o == null) return null; c.AddObject(o); return o; }
            catch (Exception ex) { MetricsManager.LogError("QebRealmBuilder put " + bp + ": " + ex); return null; }
        }

        public bool BuildZone(Zone Z)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var r = QebSects.Realm(Realm); if (r == null || r.Rows.Count < 25) return true;
                string wall = string.IsNullOrEmpty(r.Wall) ? "Shale" : r.Wall, floor = string.IsNullOrEmpty(r.Floor) ? "DirtPath" : r.Floor;
                int gi = 0, ci = 0;
                for (int y = 0; y < 25; y++)
                    for (int x = 0; x < 80; x++)
                    {
                        var cell = Z.GetCell(x, y); if (cell == null) continue;
                        cell.Clear(null, true, true, true, null);
                        char ch = x < r.Rows[y].Length ? r.Rows[y][x] : '#';
                        if (ch == '#') { Put(cell, wall); continue; }
                        Put(cell, floor);
                        switch (ch)
                        {
                            case 'R': Put(cell, "QEB_RealmReturn_" + r.Id); break;
                            case 'p': Put(cell, "QEB_SectPillar"); break;
                            case 'x': Put(cell, "QEB_SectStele"); break;
                            case 'c': QebCvAcquire.StockCache(Put(cell, "QEB_RealmCache_" + r.Id), r.Id); ci++; break;
                            case 'g':
                                if (r.Guardians.Count > 0) { Put(cell, r.Guardians[gi % r.Guardians.Count]); gi++; }
                                break;
                            case 'b':
                                {
                                    var boss = Put(cell, r.Boss);
                                    if (boss != null)
                                    {
                                        boss.AddPart(new QebRealmBoss { Realm = r.Id }); QebCvAcquire.StockBoss(boss, r.Id);
                                        if (!string.IsNullOrEmpty(r.BossName)) { boss.Render.DisplayName = r.BossName; boss.HasProperName = true; }
                                        if (!string.IsNullOrEmpty(r.Relic)) { var relic = GameObject.Create(r.Relic); if (relic != null) boss.ReceiveObject(relic); }
                                    }
                                }
                                break;
                        }
                    }
                Z.GetCell(0, 0).AddObject("AmbientLight");
                QebSects.RealmsBuilt++; QebSects.LastBuild = "realm:" + Realm + " guardians=" + gi + " caches=" + ci;
            }
            catch (Exception ex) { MetricsManager.LogError("QebRealmBuilder: " + ex); }
            QebSects.LastRealmBuildMs = sw.ElapsedMilliseconds;
            return true;
        }
    }
}
#else
namespace XRL.World.ZoneBuilders
{
    public class QebSectSeatBuilder { public string Sect; public bool BuildZone(XRL.World.Zone Z) { return true; } }
    public class QebRealmBuilder { public string Realm; public bool BuildZone(XRL.World.Zone Z) { return true; } }
}
#endif
