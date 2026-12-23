// v0.9.6 Ancient Inheritances - the two zone builders, registered by QebInh.EnsurePlaces on zones that were never built.
//   QebInhGateBuilder   a POST builder on the surface: the wilderness is built first, then a clearing of 7 by 5 cells with the gate. It also runs with the option off:
//                       the zone is built only once, and a gate that refuses is better than an inheritance without a gate.
//   QebInhRealmBuilder  the ONLY builder of the realm. The way out is placed before anything that could fail.
using System;
using System.Diagnostics;
using System.Linq;
using QudEvolutionBenchmark;
using XRL.World.Parts;

#if !VERSION_1_0
namespace XRL.World.ZoneBuilders
{
    public class QebInhGateBuilder
    {
        public string Inheritance;
        public bool BuildZone(Zone Z)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                if (QebInh.Get(Inheritance) == null) return true;
                for (int x = QebInh.GateX - 3; x <= QebInh.GateX + 3; x++) for (int y = QebInh.GateY - 2; y <= QebInh.GateY + 2; y++) Z.GetCell(x, y).Clear(null, true, true, true, null);
                Z.GetCell(QebInh.GateX, QebInh.GateY).AddObject("QEB_Inh_Gate_" + Inheritance);
                try { ZoneBuilderSandbox.EnsureAllVoidsConnected(Z); } catch (Exception ex) { MetricsManager.LogError("QebInhGateBuilder connect: " + ex); }
                Z.BuildReachableMap(QebInh.GateX, QebInh.GateY, false);      // the clearing may have been rock when the game drew its map of reachable cells
                QebInh.GatesBuilt++; QebInh.LastBuild = "gate:" + Inheritance;
            }
            catch (Exception ex) { MetricsManager.LogError("QebInhGateBuilder: " + ex); }
            QebInh.LastGateMs = sw.ElapsedMilliseconds; return true;
        }
    }

    public class QebInhRealmBuilder
    {
        public string Inheritance;

        static GameObject Put(Cell c, string bp)
        {
            try { return c.AddObject(bp); } catch (Exception ex) { MetricsManager.LogError("QebInhRealmBuilder put " + bp + ": " + ex); return null; }
        }

        /// <summary>One table of strength (design rule 4): opened by a cultivator, the inhabitants carry the realm that is asked; opened by anybody else they are ordinary creatures of their level.
        /// One company: hostile to every visitor whatever the visitor's fame with their kind, and never to each other.</summary>
        static void Settle(GameObject o, QebInhDef d, bool byRealm, bool keeper)
        {
            if (o.Brain != null) { var a = o.Brain.Allegiance; a.Clear(); a[QebInh.Faction] = 100; a.Calm = false; a.Hostile = true; }
            if (byRealm) o.SetIntProperty(QebCv.RealmProperty, QebInh.StageOf(d, keeper));
        }

        public bool BuildZone(Zone Z)
        {
            var sw = Stopwatch.StartNew(); int guards = 0, coffers = 0;
            var d = QebInh.Get(Inheritance); if (d == null) return true;
            string i = d.Id; bool byRealm = QebInh.ByRealm(The.Player);
            for (int y = 0; y < 25; y++) for (int x = 0; x < 80; x++) { var c = Z.GetCell(x, y); c.Clear(null, true, true, true, null); Put(c, (d.Rows[y][x] == '#' ? "QEB_Inh_Wall_" : "QEB_Inh_Floor_") + i); }
            Put(Z.GetCell(d.ExitX, d.ExitY), "QEB_Inh_Exit_" + i); Put(Z.GetCell(0, 0), "AmbientLight");
            for (int y = 0; y < 25; y++)
                for (int x = 0; x < 80; x++)
                {
                    var c = Z.GetCell(x, y);
                    switch (d.Rows[y][x])
                    {
                        case 'p': Put(c, "QEB_SectPillar"); break;
                        case 'm': Put(c, "QEB_Inh_Mark_" + i); break;
                        case 'c': if (Put(c, "QEB_Inh_Cache_" + i) != null) coffers++; break;
                        case 'g': { var o = Put(c, d.Guardians[guards % d.Guardians.Length]); if (o != null) { Settle(o, d, byRealm, false); guards++; } break; }
                        case 'k': Keeper(Put(c, d.Keeper), d, byRealm); break;
                    }
                }
            QebInh.RealmsBuilt++; QebInh.LastBuild = "realm:" + i + " guardians=" + guards + " coffers=" + coffers + " byRealm=" + byRealm; QebInh.LastRealmMs = sw.ElapsedMilliseconds;
            return true;
        }

        static void Keeper(GameObject o, QebInhDef d, bool byRealm)
        {
            if (o == null) return;
            try
            {
                o.AddPart(new QebInhKeeper { Inheritance = d.Id }); Settle(o, d, byRealm, true);
                o.Render.DisplayName = d.KeeperName; o.HasProperName = true; o.Render.Tile = d.KeeperTile; if (d.KeeperColors.Length == 2) { o.Render.ColorString = "&" + d.KeeperColors[0]; o.Render.TileColor = ""; o.Render.DetailColor = d.KeeperColors.Substring(1); } var t = o.GetPart<Description>(); if (t != null) t.Short = d.KeeperText;
                foreach (var bp in new[] { d.Relic, d.Teaching, "QEB_Inh_Seal_" + d.Id }.Concat(d.Leads.Select(l => "QEB_Inh_Rubbing_" + l)).Where(x => !string.IsNullOrEmpty(x))) { var g = GameObject.Create(bp); if (g != null) o.ReceiveObject(g); }
            }
            catch (Exception ex) { MetricsManager.LogError("QebInhRealmBuilder keeper: " + ex); }
        }
    }
}
#else
// 2.0.211: inert, like the sects (their placement code is not built on the old default branch).
namespace XRL.World.ZoneBuilders
{
    public class QebInhGateBuilder { public string Inheritance; public bool BuildZone(XRL.World.Zone Z) { return true; } }
    public class QebInhRealmBuilder { public string Inheritance; public bool BuildZone(XRL.World.Zone Z) { return true; } }
}
#endif
