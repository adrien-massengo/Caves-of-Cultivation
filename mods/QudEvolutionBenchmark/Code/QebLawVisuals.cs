using System;
using System.Collections.Generic;
using System.Linq;
using ConsoleLib.Console;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Parts.Mutation;

// v0.5.0 (K2): sequences are scheduled through the non-blocking QebFx (no RenderDelay, no particle snapshots,
// budgeted per owner); the overlay paints whole sovereign discs (Body ground tinted), the passive rim at
// radius 5, and runs without LINQ or closures per frame.
// v0.4.0 law presentation. Strictly cosmetic and resolved AFTER the game state:
// damage, saves, movement and wards never depend on this file. A persistent overlay
// tints live law Domains, gathering fronts and the passive ring via the native
// after-render callback (no world objects or saved state). Seven-phase sequences
// (anticipation, manifestation, expansion, impact, secondary law, resolve,
// dissipation) reuse the owned-particle frame pattern; with text animation effects or
// particle VFX disabled every sequence is skipped and the overlay is static.
namespace QudEvolutionBenchmark
{
    public static class QebLawVisuals
    {
        static readonly List<QebLawOrgan> tracked = new List<QebLawOrgan>();
        static bool registered;
        public const int MaxTracked = 16, MaxStageCells = QebFx.MaxStageCells, Phases = 7;
        public static int TrackedCount { get { return tracked.Count; } }
        public static int PaintedLastFrame { get; private set; }
        public static int StagesPlayed { get; private set; }

        struct Palette { public char Main, Second, Body, Node, Cross; }
        static readonly Palette holy = new Palette { Main = 'W', Second = 'C', Body = 'b', Node = 'Y', Cross = 'y' },
            demonic = new Palette { Main = 'r', Second = 'm', Body = 'K', Node = 'R', Cross = 'M' },
            primary = new Palette { Main = 'w', Second = 'g', Body = 'K', Node = 'W', Cross = 'G' };
        static Palette For(LawProfile p) { return p != null && p.Holy ? holy : p != null && p.Demonic ? demonic : primary; }
        // Safe (legacy) and Body share the territory's quiet ground colour.
        static char Code(Palette p, byte role) { return role == ApexShape.Second ? p.Second : role == ApexShape.Body || role == ApexShape.Safe ? p.Body : role == ApexShape.Node ? p.Node : role == ApexShape.Cross ? p.Cross : p.Main; }

        public static void Track(QebLawOrgan organ)
        {
            if (organ == null) return;
            if (!registered) { XRLCore.RegisterAfterRenderCallback(Paint); registered = true; }
            for (int i = tracked.Count - 1; i >= 0; i--) { var o = tracked[i]; if (o == null || o == organ || !o.HasPresentation) tracked.RemoveAt(i); }
            if (tracked.Count >= MaxTracked) tracked.RemoveAt(0);
            tracked.Add(organ);
        }
        public static void Forget(QebLawOrgan organ) { for (int i = tracked.Count - 1; i >= 0; i--) { var o = tracked[i]; if (o == null || (o == organ && !o.HasPresentation)) tracked.RemoveAt(i); } }
        public static void ClearAll() { tracked.Clear(); }
        static bool Live(QebLawOrgan o, Zone zone)
        {
            var owner = o == null ? null : o.ParentObject;
            if (owner == null || !o.HasPresentation || !ApexCombat.Alive(owner) || owner.CurrentCell == null || owner.CurrentCell.ParentZone != zone) return false;
            var m = owner.GetPart<XRL.World.Parts.Mutations>(); return m != null && m.MutationList.Contains(o);
        }
        static void Paint(XRLCore core, ScreenBuffer buffer)
        {
            int painted = 0;
            try
            {
                var zone = The.ZoneManager == null ? null : The.ZoneManager.ActiveZone;
                for (int i = tracked.Count - 1; i >= 0; i--) if (!Live(tracked[i], zone)) tracked.RemoveAt(i);
                bool pulse = !Options.DisableTextAnimationEffects && XRLCore.GetCurrentFrameAtFPS(60, 1f) % 50 < 25;
                for (int k = 0; k < tracked.Count; k++)
                {
                    var o = tracked[k]; var pal = For(o.Profile);
                    var f = o.Field;
                    // v0.5.2: a record is skipped only while a renderer that took its overlay keeps renewing the
                    // ownership stamp (QebFxBus.OverlayHeld; token 0 = never taken). Tracking above is unchanged.
                    if (f != null && f.Zone == zone && !QebFxBus.OverlayHeld(f.FxOverlay))
                    {
                        var cells = f.Shape.Cells; bool fading = f.BeatsLeft <= 1 && f.Manifested && pulse;
                        for (int i = 0; i < cells.Count; i++)
                        {
                            var c = cells[i]; if (!c.IsVisible()) continue; byte r = f.Shape.Role(c);
                            Tint(buffer, c, fading ? 'k' : f.Enhanced && pulse && r == ApexShape.Main ? pal.Cross : Code(pal, r)); painted++;
                        }
                    }
                    else if (f != null && f.FxOverlay != 0 && f.Zone == zone) QebFxBus.See(f.Shape.Cells);   // held: what the player sees of it, for the renderer
                    var w = o.Windup;
                    if (w != null && w.Shape.Zone == zone && !QebFxBus.OverlayHeld(w.FxOverlay))
                        for (int i = w.Front; i < w.Fronts.Count; i++)
                        {
                            var front = w.Fronts[i];
                            for (int j = 0; j < front.Count; j++) { var c = front[j]; if (c.IsVisible()) { Tint(buffer, c, i == w.Front && pulse ? 'R' : i == w.Front ? 'r' : 'K'); painted++; } }
                        }
                    else if (w != null && w.FxOverlay != 0 && w.Shape.Zone == zone) QebFxBus.See(w.Shape.Cells);
                    if (o.PassiveShown && !QebFxBus.OverlayHeld(o.FxPassive))
                    {
                        var aura = o.PassiveAura(); var center = o.ParentObject.CurrentCell; int r = o.PassiveRadius;
                        if (aura != null && aura.Zone == zone)
                        {
                            var cells = aura.Cells;
                            for (int i = 0; i < cells.Count; i++) { var c = cells[i]; if (QebDomain.OnRim(c.X - center.X, c.Y - center.Y, r) && c.IsVisible()) { Tint(buffer, c, pulse ? pal.Body : pal.Second); painted++; } }
                        }
                    }
                    // held rim: the aura is still re-centred on every frame, exactly as when it is tinted
                    else if (o.FxPassive != 0 && o.PassiveShown) { var aura = o.PassiveAura(); if (aura != null && aura.Zone == zone) QebFxBus.See(aura.Cells, o.ParentObject.CurrentCell, o.PassiveRadius); }
                }
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB law overlay skipped: " + e.Message); tracked.Clear(); }
            PaintedLastFrame = painted;
        }
        static void Tint(ScreenBuffer buffer, Cell c, char code)
        {
            if (c.X < 0 || c.Y < 0 || c.X >= buffer.Width || c.Y >= buffer.Height) return;
            var ch = buffer[c.X, c.Y]; if (ch == null) return;
            ch.SetBackground(code); ch.TileBackground = ColorUtility.ColorMap[code];
        }

        // ---------- sequences (non-blocking, QebFx) ----------
        public static bool Enabled { get { return QebFx.Enabled; } }
        static bool Frames(string owner, out string[] f, out string color, out string detail)
        {
            f = null; color = detail = null;
            return QebFx.Enabled && QebVisuals.TryFrames(owner, out f, out color, out detail) && f != null && f.Length >= Phases;
        }
        static readonly List<Cell> one = new List<Cell>(1);
        const int NodeMask = (1 << ApexShape.Node) | (1 << ApexShape.Cross);

        // Seven phases over the cast's own cells (about 0.5 s in all); phase 3 (impact) touches struck foes only.
        static void Seven(object owner, string[] f, string color, string detail, Cell origin, List<Cell> cells, ApexShape roles, List<GameObject> hits, bool enhanced)
        {
            if (origin == null) return;
            int t = QebFx.Open(owner, 7);
            QebFx.Around(owner, origin, false, f[0], "&Y", detail, t, 60); t += 60;                                      // 0 anticipation
            QebFx.Around(owner, origin, true, f[1], color, detail, t, 60); t += 60;                                       // 1 manifestation
            t = QebFx.Waves(owner, cells, origin, enhanced ? 3 : 2, f[2], color, detail, t, 50);                          // 2 expansion
            if (QebFx.Hits(owner, hits, f[3], "&W", "Y", t, 80) > 0) t += 80;                                            // 3 impact
            if (roles != null && QebFx.Cells(owner, cells, roles, NodeMask, 0, 1, f[4], color, "Y", t, 60) > 0) t += 60;  // 4 secondary law
            QebFx.Cells(owner, cells, null, 0, 0, 3, f[5], color, detail, t, 50); t += 50;                                // 5 resolve
            QebFx.Cells(owner, cells, null, 0, 0, 5, f[6], "&K", "y", t, 50);                                            // 6 dissipation
            StagesPlayed++;
        }
        public static void Play(QebLawOrgan o, LawTechnique t, LawOutcome outcome)
        {
            string[] f; string color, detail; if (o == null || !Frames(t.Id, out f, out color, out detail)) return;
            var origin = o.ParentObject.CurrentCell; var shape = outcome.Shape;
            try
            {
                List<Cell> cells; ApexShape roles = shape;
                if (t.Slot == "p" || shape == null) { one.Clear(); one.Add(origin); cells = one; roles = null; } else cells = shape.Cells;
                Seven(o, f, color, detail, origin, cells, roles, outcome.Hit, o.Field != null && o.Field.Enhanced);
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB law sequence skipped: " + e.Message); }
        }
        // Beat shimmer: a third of the pattern cells and a sparse ninth of the Body ground, then the struck foes.
        public static void Beat(QebLawOrgan o, LawField field, List<GameObject> hit)
        {
            string[] f; string color, detail; if (o == null || !Frames(o.Profile.Techniques[2].Id, out f, out color, out detail)) return;
            try
            {
                int t = QebFx.Open(o, 2), b = field.Beat;
                QebFx.Cells(o, field.Shape.Cells, field.Shape, ApexShape.PatternRoles, b, 3, f[2 + b % 3], color, detail, t, 60);
                QebFx.Cells(o, field.Shape.Cells, field.Shape, ApexShape.Bit(ApexShape.Body), b, 9, f[2 + b % 3], "&K", "y", t, 60);
                QebFx.Hits(o, hit, f[3], "&W", "Y", t + 60, 70);
                StagesPlayed++;
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB law sequence skipped: " + e.Message); }
        }
        public static void Front(QebLawOrgan o, LawWindup w, List<Cell> front, List<GameObject> hit)
        {
            string[] f; string color, detail; if (o == null || !Frames(o.Profile.Techniques[3].Id, out f, out color, out detail)) return;
            try
            {
                int t = QebFx.Open(o, 4);
                QebFx.Cells(o, front, null, 0, 0, 2, f[1 + w.Front], color, detail, t, 80); t += 80;
                QebFx.Hits(o, hit, f[3], "&W", "Y", t, 110); t += 110;
                if (w.Front == 2) { QebFx.Cells(o, w.Shape.Cells, null, 0, 0, 4, f[5], color, detail, t, 80); t += 80; QebFx.Cells(o, w.Shape.Cells, null, 0, 0, 6, f[6], "&K", "y", t, 70); }
                StagesPlayed++;
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB law sequence skipped: " + e.Message); }
        }
        public static void Pulse(QebLawOrgan o, List<GameObject> hit)
        {
            string[] f; string color, detail; if (o == null || !Frames(o.Profile.Techniques[4].Id, out f, out color, out detail)) return;
            QebFx.Hits(o, hit, f[3], color, detail, QebFx.Open(o, hit == null ? 0 : hit.Count), 45);
        }
        // Single-target law fire (lineage rules): one blip, no list.
        public static void Pulse(QebLawOrgan o, GameObject h)
        {
            string[] f; string color, detail; if (o == null || h == null || h.CurrentCell == null || !Frames(o.Profile.Techniques[4].Id, out f, out color, out detail)) return;
            QebFx.Blip(h.CurrentCell, f[3], color, detail, QebFx.Open(o, 1), 45, o);
        }
        public static void Starter(string ability, GameObject actor, ApexShape shape, List<GameObject> hit)
        {
            string[] f; string color, detail; if (!Frames(ability, out f, out color, out detail) || actor == null || actor.CurrentCell == null) return;
            var origin = actor.CurrentCell;
            try
            {
                List<Cell> cells; if (shape == null) { one.Clear(); one.Add(origin); cells = one; } else cells = shape.Cells;
                Seven(actor, f, color, detail, origin, cells, null, hit, false);
            }
            catch (Exception e) { MetricsManager.LogInfo("QEB law sequence skipped: " + e.Message); }
        }
    }
}
