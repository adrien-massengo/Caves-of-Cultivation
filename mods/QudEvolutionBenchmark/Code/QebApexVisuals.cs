using System;
using System.Collections.Generic;
using System.Linq;
using ConsoleLib.Console;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Parts.Mutation;

// v0.5.0 (K2): sequences go through the non-blocking, per-owner budgeted QebFx scheduler (no RenderDelay, no
// particle snapshots, no LINQ or closures); the overlay paints the whole sovereign disc (Body ground tinted) and
// the passive rim of its radius-5 disc.
// v0.3.0 Apex presentation. Strictly cosmetic and resolved after the game state:
// - a persistent overlay tints the cells of active Dao Domains and gathering
//   ultimates through the native after-render callback (no world objects, lights,
//   particles or saved state);
// - cast, beat and ultimate sequences reuse the established owned-particle frame
//   pattern (owned TileParticle references removed after each stage).
// Damage, movement and statuses never depend on this file. With text animation
// effects or particle VFX disabled, sequences are skipped and the overlay is static.
// v0.3.1: the passive Dao Domain draws only the perimeter of its small aura around
// the player (never the player's own tile); Enhanced Domains add a crown stage.
namespace QudEvolutionBenchmark
{
    public static class QebApexVisuals
    {
        static readonly List<QebCultivationOrgan> tracked = new List<QebCultivationOrgan>();
        static bool registered;
        public const int MaxTracked = 16, MaxStageCells = QebFx.MaxStageCells;
        public static int TrackedCount { get { return tracked.Count; } }
        public static int PaintedLastFrame { get; private set; }
        public static int PassivePainted { get; private set; }

        struct Palette { public char Main, Second, Body, Node, Cross; }
        static readonly Dictionary<string, Palette> palettes = new Dictionary<string, Palette>
        {
            { "slime", new Palette { Main = 'g', Second = 'c', Body = 'K', Node = 'w', Cross = 'G' } },
            { "goblin", new Palette { Main = 'm', Second = 'K', Body = 'K', Node = 'w', Cross = 'M' } },
            { "kobold", new Palette { Main = 'r', Second = 'b', Body = 'K', Node = 'w', Cross = 'o' } },
            { "skeleton", new Palette { Main = 'K', Second = 'm', Body = 'k', Node = 'c', Cross = 'M' } },
            { "snake", new Palette { Main = 'b', Second = 'c', Body = 'K', Node = 'w', Cross = 'B' } },
            { "water", new Palette { Main = 'b', Second = 'c', Body = 'K', Node = 'c', Cross = 'B' } },
            { "wind", new Palette { Main = 'c', Second = 'K', Body = 'k', Node = 'y', Cross = 'C' } },
            { "fire", new Palette { Main = 'r', Second = 'o', Body = 'k', Node = 'O', Cross = 'R' } },
            { "earth", new Palette { Main = 'w', Second = 'K', Body = 'k', Node = 'W', Cross = 'y' } },
            { "ice", new Palette { Main = 'c', Second = 'b', Body = 'K', Node = 'C', Cross = 'B' } },
        };
        static readonly Palette fallback = new Palette { Main = 'm', Second = 'K', Body = 'k', Node = 'W', Cross = 'M' };
        static Palette For(string key) { Palette p; return key != null && palettes.TryGetValue(key, out p) ? p : fallback; }
        // Body ground (and legacy Safe) shares the territory's quiet colour.
        static char Code(Palette p, byte role) { return role == ApexShape.Second ? p.Second : role == ApexShape.Body || role == ApexShape.Safe ? p.Body : role == ApexShape.Node ? p.Node : role == ApexShape.Cross ? p.Cross : p.Main; }

        public static void Track(QebCultivationOrgan organ)
        {
            if (!registered) { XRLCore.RegisterAfterRenderCallback(Paint); registered = true; }
            for (int i = tracked.Count - 1; i >= 0; i--) { var o = tracked[i]; if (o == null || o == organ || !o.HasPresentation) tracked.RemoveAt(i); }
            if (tracked.Count >= MaxTracked) tracked.RemoveAt(0);
            tracked.Add(organ);
        }
        public static void Forget(QebCultivationOrgan organ)
        {
            for (int i = tracked.Count - 1; i >= 0; i--) { var o = tracked[i]; if (o == null || (o == organ && !o.HasPresentation)) tracked.RemoveAt(i); }
        }
        public static void ClearAll() { tracked.Clear(); }

        static bool Live(QebCultivationOrgan o, Zone active)
        {
            var owner = o == null ? null : o.ParentObject;
            if (owner == null || !o.HasPresentation || !ApexCombat.Alive(owner) || owner.CurrentCell.ParentZone != active) return false;
            var m = owner.GetPart<XRL.World.Parts.Mutations>(); return m != null && m.MutationList.Contains(o);
        }
        // Native after-render hook: tint only visible cells of live, owned records (no LINQ, no closures).
        static void Paint(XRLCore core, ScreenBuffer buffer)
        {
            int painted = 0; PassivePainted = 0;
            try
            {
                var zone = The.ZoneManager == null ? null : The.ZoneManager.ActiveZone;
                for (int i = tracked.Count - 1; i >= 0; i--) if (!Live(tracked[i], zone)) tracked.RemoveAt(i);
                bool pulse = !Options.DisableTextAnimationEffects && XRLCore.GetCurrentFrameAtFPS(60, 1f) % 50 < 25;
                for (int k = 0; k < tracked.Count; k++)
                {
                    var o = tracked[k]; var p = For(o.LineageKey); var f = o.Field;
                    // v0.5.2: a record is skipped only while a renderer that took its overlay keeps renewing the
                    // ownership stamp (QebFxBus.OverlayHeld; token 0 = never taken). Tracking above is unchanged.
                    if (f != null && f.Zone == zone && !QebFxBus.OverlayHeld(f.FxOverlay))
                    {
                        bool fading = f.BeatsLeft <= 1 && f.Manifested && pulse; var cells = f.Shape.Cells;
                        for (int i = 0; i < cells.Count; i++)
                        {
                            var c = cells[i]; if (!c.IsVisible()) continue; byte r = f.Shape.Role(c);
                            Tint(buffer, c, fading ? 'k' : f.Enhanced && pulse && r == ApexShape.Main ? p.Cross : Code(p, r)); painted++;
                        }
                    }
                    else if (f != null && f.FxOverlay != 0 && f.Zone == zone) QebFxBus.See(f.Shape.Cells);   // held: what the player sees of it, for the renderer
                    var w = o.Windup;
                    if (w != null && w.Shape.Zone == zone && !QebFxBus.OverlayHeld(w.FxOverlay))
                    {
                        var cells = w.Shape.Cells;
                        for (int i = 0; i < cells.Count; i++) { var c = cells[i]; if (c.IsVisible()) { Tint(buffer, c, pulse ? 'r' : Code(p, ApexShape.Main)); painted++; } }
                    }
                    else if (w != null && w.FxOverlay != 0 && w.Shape.Zone == zone) QebFxBus.See(w.Shape.Cells);
                    if (o.PassiveShown && !QebFxBus.OverlayHeld(o.FxPassive))
                    {
                        // Restrained passive aura: the rim of its radius-5 disc only, owner tile untouched.
                        var aura = o.PassiveAura(); var center = o.ParentObject.CurrentCell;
                        if (aura != null && aura.Zone == zone)
                        {
                            var cells = aura.Cells; int r = aura.Radius;
                            for (int i = 0; i < cells.Count; i++) { var c = cells[i]; if (QebDomain.OnRim(c.X - center.X, c.Y - center.Y, r) && c.IsVisible()) { Tint(buffer, c, pulse ? p.Body : p.Second); painted++; PassivePainted++; } }
                        }
                    }
                    // held rim: the aura is still re-centred on every frame, exactly as when it is tinted
                    else if (o.FxPassive != 0 && o.PassiveShown) { var aura = o.PassiveAura(); if (aura != null && aura.Zone == zone) QebFxBus.See(aura.Cells, o.ParentObject.CurrentCell, aura.Radius); }
                }
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB apex overlay skipped: " + e.Message); tracked.Clear(); }
            PaintedLastFrame = painted;
        }
        static void Tint(ScreenBuffer buffer, Cell c, char code)
        {
            if (c.X < 0 || c.Y < 0 || c.X >= buffer.Width || c.Y >= buffer.Height) return;
            var ch = buffer[c.X, c.Y]; if (ch == null) return;
            ch.SetBackground(code);
            ch.TileBackground = ColorUtility.ColorMap[code];
        }

        // ---------- sequences (v0.5.0: non-blocking QebFx, budgeted per organ) ----------
        public static int StagesPlayed { get; private set; }
        static bool Frames(string owner, int min, out string[] f, out string color, out string detail)
        {
            f = null; color = detail = null;
            return QebFx.Enabled && QebVisuals.TryFrames(owner, out f, out color, out detail) && f != null && f.Length >= min;
        }
        static readonly List<Cell> scratch = new List<Cell>(64);
        const int NodeMask = (1 << ApexShape.Node) | (1 << ApexShape.Cross), MainMask = (1 << ApexShape.Main) | (1 << ApexShape.Cross);

        public static void Play(ApexCast c, ApexTechnique t, ApexOutcome o)
        {
            string[] f; string color, detail;
            if (c == null || !Frames(t.Id, 2, out f, out color, out detail)) return;
            var origin = c.Actor.CurrentCell; var owner = c.Organ;
            try
            {
                int at = QebFx.Open(owner, 6);
                switch (t.Slot)
                {
                    case "s":
                        scratch.Clear(); scratch.AddRange(o.Fx); if (o.Shape != null) scratch.AddRange(o.Shape.Cells);
                        at = QebFx.Waves(owner, scratch, origin, 3, f[0], color, detail, at, 70);
                        QebFx.Hits(owner, o.Hit, f[1], "&Y", detail, at, 110);
                        break;
                    case "p":
                        scratch.Clear(); scratch.AddRange(o.Fx); if (o.Shape != null) scratch.AddRange(o.Shape.Cells); scratch.Add(origin);
                        QebFx.Cells(owner, scratch, null, 0, 0, 1, f[0], color, detail, at, 90); at += 90;
                        QebFx.Around(owner, origin, false, f[1], color, "Y", at, 120); QebFx.Hits(owner, o.Hit, f[1], color, "Y", at, 120);
                        break;
                    case "d":
                        var field = o.Field;
                        if (field == null) break;
                        // The manifestation starts on the caster's own tile (the disc centre), then expands to the rim.
                        QebFx.Around(owner, field.Anchor, field.Enhanced, f[1], field.Enhanced ? "&W" : "&Y", detail, at, 100); at += 100;
                        at = QebFx.Waves(owner, field.Shape.Cells, field.Anchor, field.Enhanced ? 4 : 3, f[0], color, detail, at, 60);
                        if (QebFx.Cells(owner, field.Shape.Cells, field.Shape, NodeMask, 0, 1, f[1], "&K", "Y", at, 120) > 0) at += 120;
                        if (field.Enhanced) QebFx.Cells(owner, field.Shape.Cells, field.Shape, MainMask, 0, 2, f[0], "&W", detail, at, 100);
                        break;
                    case "u":
                        var wu = o.Windup; if (wu == null) break;
                        // Telegraph: anticipation at the caster, the warned ground outlined.
                        QebFx.Around(owner, origin, false, f[0], "&Y", detail, at, 120); at += 120;
                        QebFx.Cells(owner, wu.Shape.Cells, null, 0, 0, 2, f[0], "&r", "R", at, 140);
                        break;
                }
                StagesPlayed++;
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB apex sequence skipped: " + e.Message); }
        }
        // Passive pulse: one short blip on each affected creature only (no full-aura sequence).
        public static void PassivePulse(ApexCast c, List<GameObject> hit)
        {
            string[] f; string color, detail;
            if (c == null || hit == null || hit.Count == 0 || !Frames(c.Lineage.Domain.Id, 1, out f, out color, out detail)) return;
            QebFx.Hits(c.Organ, hit, f[0], color, detail, QebFx.Open(c.Organ, hit.Count), 45);
        }
        // Beat shimmer: a third of the pattern roles (rotating), a sparse ninth of the Body ground, the struck.
        public static void Beat(ApexCast c, QebApexField field)
        {
            string[] f; string color, detail;
            if (c == null || field == null || !Frames(c.Lineage.Domain.Id, 2, out f, out color, out detail)) return;
            try
            {
                var owner = c.Organ; int at = QebFx.Open(owner, 3), b = field.Beat;
                QebFx.Cells(owner, field.Shape.Cells, field.Shape, MainMask, b, 3, f[b % 2], color, detail, at, 60);
                QebFx.Cells(owner, field.Shape.Cells, field.Shape, ApexShape.Bit(ApexShape.Body), b, 9, f[1], "&K", "y", at, 60);
                scratch.Clear(); foreach (var h in field.BeatHit) if (GameObject.Validate(h) && h.CurrentCell != null) scratch.Add(h.CurrentCell);
                QebFx.Cells(owner, scratch, null, 0, 0, 1, f[1], "&W", "Y", at + 60, 70);
                StagesPlayed++;
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB apex sequence skipped: " + e.Message); }
        }
        // Six-beat ultimate: anticipation, manifestation, expansion, impact, secondary, dissipation.
        public static void Resolve(ApexCast c, QebApexWindup w)
        {
            string[] f; string color, detail;
            if (c == null || w == null || !Frames(c.Lineage.Ultimate.Id, 4, out f, out color, out detail)) return;
            var center = w.Center ?? w.Target; var owner = c.Organ;
            try
            {
                int at = QebFx.Open(owner, 6);
                QebFx.Around(owner, c.Actor.CurrentCell, false, f[0], "&Y", detail, at, 80); at += 80;                      // 1 anticipation
                QebFx.Around(owner, center, true, f[1], color, detail, at, 80); at += 80;                                     // 2 manifestation
                at = QebFx.Waves(owner, w.Shape.Cells, center, 3, f[2], color, detail, at, 50);                               // 3 expansion
                scratch.Clear();                                                                                              // 4 impact (creatures)
                for (int i = 0; i < w.Shape.Cells.Count; i++) { var x = w.Shape.Cells[i]; var objs = x.Objects; for (int j = 0; j < objs.Count; j++) if (objs[j].Brain != null) { scratch.Add(x); break; } }
                if (QebFx.Cells(owner, scratch, null, 0, 0, 1, f[3], "&W", "Y", at, 100) > 0) at += 100;
                if (QebFx.Cells(owner, w.Shape.Cells, w.Shape, ApexShape.AnyRole & ~ApexShape.Bit(ApexShape.Main), 0, 2, f[1], "&Y", detail, at, 70) > 0) at += 70; // 5 secondary law
                QebFx.Cells(owner, w.Shape.Cells, null, 0, 0, 4, f[0], "&K", "y", at, 70);                                     // 6 dissipation
                StagesPlayed++;
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB apex sequence skipped: " + e.Message); }
        }
    }
}
