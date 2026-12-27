using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using Qud.UI;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;

// v0.5.0 (K3, ARCHITECTURE 2.6, DL-08, R5 4.3): mod-owned AoE targeting loop. It is modelled line for line on the
// native modal loop XRL.UI.PickTarget.ShowPicker (decompiled build 2.0.211.57, XRL.UI/PickTarget.cs:378-991):
// PickTargetWindow.currentMode = PickCells, PushGameView("PickTarget") (WantsTileOver + Targeting layer, so the
// game sends "PointerOver" tile events), copy TextConsole.CurrentBuffer, then per frame ResetStringbuilderPool /
// ResetGameObjectListPool, RenderMapToBuffer, ParticleManager.Frame/Render, own painting, PickTarget._TextConsole
// .DrawBuffer, Keyboard.kbhit/getvk(MapDirectionToArrows), and PopGameView(bHard) + redraw of the old buffer.
// What differs from the native picker: the area painted is the EXACT resolution shape, produced by the same builder
// the organ resolves with (QebAreaRequest.Build), and every cell is classified into five classes with a distinct
// glyph AND colour (never colour alone): Guaranteed 'þ' (CP437 solid square), Secondary-risk 'ù' (CP437 bullet),
// Collateral '!', Obstructed '#', Invalid 'x'; origin '@' tint and an orientation arrow for facings.
// Zero-cost contract (native precedent BreatherBase.Cast returns before UseEnergy/Cooldown on a null pick): this
// file never calls UseEnergy, CooldownMyActivatedAbility, FireEvent, spawns or Stat.Random; builders are pure shape
// code (no RNG). Cancel returns null and the organ returns false before any cost.
// Reduced motion: Options.DisableTextAnimationEffects || Options.DisableAllIdleTileAnimations -> nothing blinks.
namespace QudEvolutionBenchmark
{
    public enum QebCellClass : byte { None = 0, Guaranteed = 1, Secondary = 2, Collateral = 3, Obstructed = 4, Invalid = 5 }

    // One preview request per aim, filled by the organ that will resolve the technique. Built once per activation
    // (a UI path, never per turn), so the two delegates are allowed to capture the cast context.
    public sealed class QebAreaRequest
    {
        public GameObject Actor; public string Label;
        public int Range = 9999;          // Chebyshev clamp around the origin (native EnforceRange)
        public bool Visible = true;       // the chosen cell must be visible (native AllowVis.OnlyVisible)
        public bool Facing;               // the cursor only orients a disc centred on the origin: draw the arrow
        public QebPolicy Policy; public int Terrain; public int Cap = 9999;
        public bool Nearest;              // target cap applied nearest-first (Domain census) instead of shape order
        public Func<GameObject, bool> Guilty;   // with FoesOnly: who counts as a foe beside the hostile ones
        public bool FoesOnly;             // friends and bystanders are spared, whatever the policy says
        public LawProfile Law;            // non-null: LawCombat.Eligible flight policy applies
        public string Timing;             // optional banner note (delayed resolution)
        public Func<Cell, ApexShape> Build;   // the resolution builder: same code path, pure
        public Func<Cell, string> Check;      // the resolution refusal text, or null when the aim is valid
        // Class of each role (index = ApexShape role byte) and its hover note.
        public readonly byte[] RoleClass = { 1, 1, 1, 1, 1, 1, 1 };
        public readonly string[] RoleNote = { "", "main pattern", "secondary pattern", "", "node", "crossing", "Domain ground" };
        public QebAreaRequest Roles(QebCellClass main, QebCellClass second, QebCellClass node, QebCellClass cross, QebCellClass body)
        {
            RoleClass[ApexShape.Main] = (byte)main; RoleClass[ApexShape.Second] = (byte)second; RoleClass[ApexShape.Node] = (byte)node;
            RoleClass[ApexShape.Cross] = (byte)cross; RoleClass[ApexShape.Body] = (byte)body; RoleClass[ApexShape.Safe] = (byte)body;
            return this;
        }
        public QebAreaRequest Notes(string main, string second, string node, string cross, string body)
        {
            RoleNote[ApexShape.Main] = main; RoleNote[ApexShape.Second] = second; RoleNote[ApexShape.Node] = node; RoleNote[ApexShape.Cross] = cross;
            RoleNote[ApexShape.Body] = body; RoleNote[ApexShape.Safe] = body; return this;
        }
    }

    public static class QebAreaPicker
    {
        // Why codes for the hover line (one byte per plan cell; the subject object is kept beside it).
        const byte WRole = 0, WHostile = 1, WCollateral = 2, WOwned = 3, WTerrain = 4, WSight = 5, WWall = 6, WCap = 7,
            WRejSolid = 8, WRejSight = 9, WRejBehind = 10, WRejCap = 11, WAim = 12, WUnexplored = 13, WAirborne = 14, WImportant = 15, WCaster = 16, WAlly = 17;
        static readonly char[] Glyph = { ' ', 'þ', 'ù', '!', '#', 'x' };      // CP437 0xFE solid square, 0xF9 bullet
        // M5-tree-aoe (I-04): Invalid draws light grey 'y' (was dark grey 'K', near-invisible on unlit black cells).
        static readonly char[] Fore = { 'y', 'R', 'W', 'M', 'c', 'y' };
        static readonly char[] Tint = { 'k', 'r', 'w', 'm', 'c', 'K' };
        // I-04 large areas: above this many plan cells, Domain-ground cells (role Body) that are Guaranteed or
        // Secondary keep the map's own glyph on every other cell (checkerboard) and carry only the class tint there,
        // so terrain, items and lighting under a radius-13 Domain stay readable. Pattern roles, collateral, obstructed
        // and invalid cells always show their class glyph; the hover line names the class of every cell exactly.
        public const int DenseArea = 48;
        static readonly string[] ClassName = { "", "GUARANTEED", "SECONDARY RISK", "COLLATERAL", "OBSTRUCTED", "INVALID" };

        // Plan (rebuilt only when the cursor moves; the lists are reused across frames and pickers).
        static readonly List<Cell> planCells = new List<Cell>(256);
        static readonly List<byte> planClass = new List<byte>(256), planWhy = new List<byte>(256), planRole = new List<byte>(256);
        static readonly List<GameObject> planWho = new List<GameObject>(256);
        static readonly Dictionary<Cell, int> planIndex = new Dictionary<Cell, int>(256);
        static readonly List<int> candidates = new List<int>(64);
        static readonly List<string> collateralNames = new List<string>(8);
        static readonly int[] counts = new int[6];
        // Friendly/neutral creatures the cast would strike (the second confirmation gate); owned terrain is Collateral
        // too but is named on the hover line and in the banner, without a dialog.
        static int creatureCollateral;
        static string planInvalid; static ApexShape planShape;
        static bool picking;

        // Test/diagnostic surface (static, transient).
        public static int Count(QebCellClass k) { return counts[(int)k]; }
        public static int CreatureCollateral { get { return creatureCollateral; } }
        public static QebCellClass ClassOf(Cell c) { int i; return c != null && planIndex.TryGetValue(c, out i) ? (QebCellClass)planClass[i] : QebCellClass.None; }
        public static string Refusal { get { return planInvalid; } }
        public static bool ReducedMotion { get { return Options.DisableTextAnimationEffects || Options.DisableAllIdleTileAnimations; } }
        // v0.5.2 QebFxBus: plain-data copy of the current plan (x, y, role, class, seen by the player). Called only while a handler listens.
        internal static QebFxCell[] FxPlan()
        {
            var a = new QebFxCell[planCells.Count];
            for (int i = 0; i < a.Length; i++) { var c = planCells[i]; a[i] = new QebFxCell(c.X, c.Y, planRole[i], planClass[i], c.IsVisible() ? QebFxCell.Visible : (byte)0); }
            return a;
        }

        // ---------------- classifier (pure: reads the world, writes only the static plan) ----------------
        // Rebuilds the plan for one cursor position from the request's own builder. Public so a harness can run it
        // without the modal loop (same code the loop uses).
        public static void Classify(QebAreaRequest q, Cell origin, Cell cursor)
        {
            planCells.Clear(); planClass.Clear(); planWhy.Clear(); planRole.Clear(); planWho.Clear(); planIndex.Clear(); candidates.Clear(); collateralNames.Clear();
            for (int i = 0; i < counts.Length; i++) counts[i] = 0;
            planShape = null; planInvalid = null; creatureCollateral = 0;
            if (q == null || origin == null || cursor == null) return;
            string invalid = q.Check == null ? null : q.Check(cursor);
            if (invalid == null && q.Visible && cursor != origin && !cursor.IsVisible()) invalid = "you may only select a visible square.";
            ApexShape s = null;
            ApexShape.Recording = true;
            try { s = q.Build == null ? null : q.Build(cursor); }
            finally { ApexShape.Recording = false; }
            if (invalid == null && (s == null || s.Cells.Count == 0)) invalid = "no open ground in reach.";
            planShape = s; planInvalid = invalid;
            var actor = q.Actor;
            if (s != null)
            {
                for (int i = 0; i < s.Cells.Count; i++)
                {
                    var c = s.Cells[i]; byte role = s.Role(c); byte cls = q.RoleClass[role]; byte why = WRole; GameObject who = null;
                    if (invalid != null) { cls = (byte)QebCellClass.Invalid; why = WAim; }
                    else if (!c.IsExplored()) why = WUnexplored;                          // contents unknown: role only
                    else if (!s.Sees(c)) { cls = (byte)QebCellClass.Obstructed; why = WSight; who = Solid(c); }
                    else
                    {
                        var terrain = q.Terrain > 0 ? TerrainOn(c, q.Terrain) : null;
                        if (terrain != null)
                        {
                            who = terrain; why = WTerrain;
                            if (q.Policy != QebPolicy.Protective && terrain.IsOwned()) { cls = (byte)QebCellClass.Collateral; why = WOwned; }
                        }
                        else if (c.IsSolid()) { cls = (byte)QebCellClass.Obstructed; why = WWall; who = Solid(c); }
                        var o = CreatureOn(actor, c);
                        if (o != null)
                        {
                            who = o;
                            // The caster is never in its own hit set (ApexCombat.Gather skips it, even under Protective).
                            if (o == actor) why = WCaster;
                            else if (!QebWorld.Affects(actor, o, q.Policy) || q.FoesOnly && !(q.Guilty != null ? q.Guilty(o) : QebWorld.Hostile(actor, o))) { who = terrain; if (terrain == null) why = WRole; }   // spared: keep the terrain note
                            else if (q.Policy != QebPolicy.Precise && o.IsImportant()) why = WImportant;
                            // Resolution caps before the flight filter (Affected/Targets, then Eligible): it takes a slot.
                            else if (q.Law != null && !LawCombat.Eligible(q.Law, o, false)) { why = WAirborne; candidates.Add(planCells.Count); }
                            else
                            {
                                bool friendly = q.Policy != QebPolicy.Protective && !QebWorld.Hostile(actor, o);
                                if (friendly)
                                {
                                    cls = (byte)QebCellClass.Collateral; why = WCollateral; creatureCollateral++;
                                    if (collateralNames.Count < 4) collateralNames.Add((QebWorld.Ally(actor, o) ? "your " : "neutral ") + o.ShortDisplayNameStripped);
                                }
                                // m5-fix: under Protective the creatures this cast reaches are allies being aided.
                                else why = q.Policy == QebPolicy.Protective && QebWorld.Ally(actor, o) ? WAlly : WHostile;
                                candidates.Add(planCells.Count);
                            }
                        }
                    }
                    Put(c, cls, why, role, who);
                }
                if (s.Rejected != null)
                    foreach (var kv in s.Rejected)
                    {
                        var c = kv.Key; if (s.Contains(c) || planIndex.ContainsKey(c)) continue;
                        byte cls, why;
                        if (invalid != null) { cls = (byte)QebCellClass.Invalid; why = WAim; }
                        else if (!c.IsExplored()) { cls = (byte)QebCellClass.Invalid; why = WUnexplored; }
                        else if (kv.Value == ApexShape.RejCap) { cls = (byte)QebCellClass.Invalid; why = WRejCap; }
                        else { cls = (byte)QebCellClass.Obstructed; why = kv.Value == ApexShape.RejSolid ? WRejSolid : kv.Value == ApexShape.RejSight ? WRejSight : WRejBehind; }
                        Put(c, cls, why, 0, kv.Value == ApexShape.RejSolid ? Solid(c) : null);
                    }
                // Target cap: creatures past the cap are not struck by this cast/beat (shape order, or nearest-first for
                // Domains, as QebDomain.Census sorts). Collateral stays collateral: it remains at risk.
                if (invalid == null && candidates.Count > q.Cap)
                {
                    if (q.Nearest) { byDistance.Center = s.Center ?? origin; candidates.Sort(byDistance); }
                    for (int k = q.Cap; k < candidates.Count; k++)
                    {
                        int i = candidates[k];
                        if (planClass[i] == (byte)QebCellClass.Guaranteed) { counts[planClass[i]]--; planClass[i] = (byte)QebCellClass.Secondary; counts[planClass[i]]++; planWhy[i] = WCap; }
                    }
                }
            }
            if (!planIndex.ContainsKey(cursor) && invalid != null) Put(cursor, (byte)QebCellClass.Invalid, WAim, 0, null);
        }
        static void Put(Cell c, byte cls, byte why, byte role, GameObject who)
        {
            planIndex[c] = planCells.Count; planCells.Add(c); planClass.Add(cls); planWhy.Add(why); planRole.Add(role); planWho.Add(who); counts[cls]++;
        }
        sealed class ByDistance : IComparer<int>
        {
            public Cell Center;
            public int Compare(int a, int b)
            {
                Cell ca = planCells[a], cb = planCells[b];
                int da = (ca.X - Center.X) * (ca.X - Center.X) + (ca.Y - Center.Y) * (ca.Y - Center.Y), db = (cb.X - Center.X) * (cb.X - Center.X) + (cb.Y - Center.Y) * (cb.Y - Center.Y);
                return da != db ? da.CompareTo(db) : ca.Y != cb.Y ? ca.Y.CompareTo(cb.Y) : ca.X != cb.X ? ca.X.CompareTo(cb.X) : a.CompareTo(b);
            }
        }
        static readonly ByDistance byDistance = new ByDistance();
        // A creature the player can see (never leaks hidden actors), alive with a Brain; the caster counts too.
        static GameObject CreatureOn(GameObject actor, Cell c)
        {
            foreach (var o in ApexCombat.Creatures(c)) if (o == actor || ApexCombat.Seen(actor, o)) return o;
            return null;
        }
        static GameObject TerrainOn(Cell c, int tier)
        {
            var objs = c.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var o = objs[i]; int t = QebWorld.TerrainTier(o); if (t >= 1 && t <= tier) return o; }
            return null;
        }
        static GameObject Solid(Cell c)
        {
            if (c == null) return null; var objs = c.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var o = objs[i]; if (o.Brain == null && o.ConsiderSolid()) return o; }
            return null;
        }

        // ---------------- text ----------------
        static string Name(GameObject o) { return o == null ? null : o.ShortDisplayNameStripped; }
        public static string Describe(QebAreaRequest q, Cell c)
        {
            if (c == null) return "";
            int i; var sb = new StringBuilder(96).Append('(').Append(c.X).Append(',').Append(c.Y).Append(") ");
            if (!planIndex.TryGetValue(c, out i)) return sb.Append("outside the area").ToString();
            var cls = planClass[i]; var who = planWho[i]; byte role = planRole[i];
            sb.Append("{{").Append(Fore[cls]).Append('|').Append(Glyph[cls]).Append(' ').Append(ClassName[cls]).Append("}}");
            string note = role > 0 && role < q.RoleNote.Length ? q.RoleNote[role] : null;
            if (!string.IsNullOrEmpty(note) && cls != (byte)QebCellClass.Invalid) sb.Append(": ").Append(note);
            switch (planWhy[i])
            {
                case WHostile: sb.Append("; hostile ").Append(Name(who)); break;
                case WCollateral: sb.Append("; ").Append(QebWorld.Ally(q.Actor, who) ? "your companion " : "neutral ").Append(Name(who)); break;
                case WOwned: sb.Append("; owned ").Append(Name(who)).Append(" would be damaged"); break;
                case WTerrain: sb.Append("; terrain ").Append(Name(who)); break;
                case WSight: sb.Append(" - no line of sight from the centre"); if (who != null) sb.Append(" (").Append(Name(who)).Append(')'); break;
                case WWall: sb.Append(" - solid ").Append(Name(who) ?? "wall").Append(", left intact"); break;
                case WCap: sb.Append(" - beyond the target cap (").Append(q.Cap).Append(')'); if (who != null) sb.Append(": ").Append(Name(who)); break;
                case WRejSolid: sb.Append(" - blocked by ").Append(Name(who) ?? "a wall"); break;
                case WRejSight: sb.Append(" - no clear line from the origin"); break;
                case WRejBehind: sb.Append(" - behind a wall"); break;
                case WRejCap: sb.Append(" - over the shape's cell cap"); break;
                case WAim: sb.Append(" - ").Append(planInvalid ?? "invalid aim"); break;
                case WUnexplored: sb.Append(" (unexplored)"); break;
                case WAirborne: sb.Append("; airborne ").Append(Name(who)).Append(" is out of this grounded law's reach"); break;
                case WImportant: sb.Append("; ").Append(Name(who)).Append(" is spared (important)"); break;
                case WCaster: sb.Append("; you (unharmed)"); break;
                case WAlly: sb.Append("; ally ").Append(Name(who)).Append(" (aided)"); break;
            }
            return sb.ToString();
        }
        static string Banner(QebAreaRequest q)
        {
            var sb = new StringBuilder(160);
            if (!string.IsNullOrEmpty(q.Label)) sb.Append(q.Label).Append(" | ");
            for (int k = 1; k <= 5; k++) { if (k > 1) sb.Append(' '); sb.Append("{{").Append(Fore[k]).Append('|').Append(Glyph[k]).Append("}}").Append(counts[k]); }
            sb.Append(" (sure/risk/collateral/blocked/invalid)");
            if (q.Cap < 9999) sb.Append(" cap ").Append(q.Cap).Append(q.Nearest ? "/beat" : "");
            if (collateralNames.Count > 0) { sb.Append(" | {{M|! hits ").Append(string.Join(", ", collateralNames)); if (creatureCollateral > collateralNames.Count) sb.Append(", ..."); sb.Append("}}"); }
            if (!string.IsNullOrEmpty(q.Timing)) sb.Append(" | ").Append(q.Timing);
            if (planCells.Count > DenseArea) sb.Append(" | ground glyphs every other cell (tinted between)");
            return sb.ToString();
        }

        // ---------------- modal loop (game thread) ----------------
        static readonly ScreenBuffer OldBuffer = ScreenBuffer.create(80, 25), Buffer = ScreenBuffer.create(80, 25);
        // Returns the chosen cell, or null on cancel (free). Never spends energy, cooldown or RNG.
        public static Cell Pick(QebAreaRequest q)
        {
            var actor = q == null ? null : q.Actor; var origin = actor == null ? null : actor.CurrentCell;
            if (origin == null || !actor.IsPlayer() || picking) return null;
            var zone = origin.ParentZone; var console = PickTarget._TextConsole ?? XRLCore._Console;
            if (console == null) return null;
            picking = true;
            PickTargetWindow.currentMode = PickTargetWindow.TargetMode.PickCells;
            GameManager.Instance.PushGameView("PickTarget");
            OldBuffer.Copy(TextConsole.CurrentBuffer); Buffer.Copy(TextConsole.CurrentBuffer);
            Cell result = null;
            int fxPick = 0;   // v0.5.2: transient preview id, minted on the first frame a handler sees
            try
            {
                int x = origin.X, y = origin.Y;
                var target = Sidebar.CurrentTarget; var tc = target == null ? null : target.CurrentCell;
                if (tc != null && tc.ParentZone == zone && ApexGeo.Dist(origin, tc) <= q.Range && target.IsVisible()) { x = tc.X; y = tc.Y; }
                string keys = "{{W|" + ControlManager.getCommandInputDescription("Accept") + "}}-confirm | {{W|Esc}}-cancel | {{W|Tab}}-next foe";
                int px = -1, py = -1; bool firstPointer = true, done = false, keyboardFocus = false; string banner = "", hover = "";
                while (!done)
                {
                    XRL.World.Event.ResetStringbuilderPool();
                    XRL.World.Event.ResetGameObjectListPool();
                    XRLCore.Core.RenderMapToBuffer(Buffer);
                    XRLCore.ParticleManager.Frame();
                    XRLCore.ParticleManager.Render(Buffer);
                    var cursor = zone.GetCell(x, y);
                    if (x != px || y != py)
                    {
                        px = x; py = y; Classify(q, origin, cursor);
                        banner = Banner(q); hover = Describe(q, cursor);
                    }
                    // v0.5.2: cell marks, origin tint and arrow are painted unless a renderer took this frame (H11); the cursor always is.
                    Paint(Buffer, q, origin, cursor, !QebFxBus.Active || (QebFxEmit.PreviewFrame(ref fxPick, q, origin, cursor) & QebFxTake.PickerCells) == 0);
                    if (Options.ModernUI) PickTargetWindow.currentText = banner + " | " + hover + " | " + keys;
                    else
                    {
                        int top = y <= 1 ? 23 : 0, bottom = y <= 1 ? 24 : y >= 23 ? 1 : 24;
                        Buffer.Goto(1, top); Buffer.Write(banner, maxCharsWritten: 78);
                        Buffer.Goto(1, bottom); Buffer.Write(hover + "  " + keys, maxCharsWritten: 78);
                    }
                    // As native: after a keyboard move the camera follows the cursor (Buffer.focusPosition).
                    if (keyboardFocus) Buffer.focusPosition = new Genkit.Point2D(x, y);
                    console.DrawBuffer(Buffer);
                    if (!Keyboard.kbhit()) continue;
                    var k = Keyboard.getvk(MapDirectionToArrows: true);
                    bool confirm = false;
                    if (k == Keys.MouseEvent)
                    {
                        var e = Keyboard.CurrentMouseEvent; string ev = e.Event;
                        // As native: the first PointerOver after entry is a stale position and only arms the mouse.
                        if (ev == "PointerOver") { if (!firstPointer) { x = e.x; y = e.y; keyboardFocus = false; } firstPointer = false; }
                        else if (ev == "RightClick" || ev == "Command:CmdTargetSelf") done = true;
                        else if (ev == "LeftClick" || ev == "Command:CmdFire") confirm = true;
                    }
                    else if (k == Keys.Escape || k == Keys.NumPad5) done = true;
                    else if (k == Keys.Enter || k == Keys.Space || k == Keys.F) confirm = true;
                    else if (k == Keys.Tab) { NextHostile(q, origin, ref x, ref y); keyboardFocus = true; }
                    else if (k >= Keys.NumPad1 && k <= Keys.NumPad9)
                    {
                        keyboardFocus = true;
                        int d = k - Keys.NumPad1;           // 0..8: 1 2 3 / 4 5 6 / 7 8 9
                        x += d % 3 - 1; y -= d / 3 - 1;
                    }
                    if (done) break;
                    // Native EnforceRange clamp (around the origin) and zone constraint.
                    if (x < origin.X - q.Range) x = origin.X - q.Range; else if (x > origin.X + q.Range) x = origin.X + q.Range;
                    if (y < origin.Y - q.Range) y = origin.Y - q.Range; else if (y > origin.Y + q.Range) y = origin.Y + q.Range;
                    zone.Constrain(ref x, ref y);
                    if (!confirm) continue;
                    // Commit check: recompute from the same pure builder at this exact cell (the world cannot change
                    // while the game thread is blocked here, but the plan is never trusted stale).
                    var chosen = zone.GetCell(x, y);
                    Classify(q, origin, chosen); px = x; py = y; banner = Banner(q); hover = Describe(q, chosen);
                    if (planInvalid != null) { Popup.ShowFail(q.Label + ": " + planInvalid); continue; }
                    // Second confirmation only when friendly or neutral creatures would be struck (no constant dialogs).
                    int collateral = creatureCollateral;
                    if (collateral > 0)
                    {
                        string who = string.Join(", ", collateralNames) + (collateral > collateralNames.Count ? " and more" : "");
                        if (Popup.ShowYesNo(q.Label + " will also strike " + collateral + " non-hostile creature" + (collateral == 1 ? "" : "s") + " (" + who + "). Proceed?", defaultResult: DialogResult.No) != DialogResult.Yes) continue;
                    }
                    result = chosen; done = true;
                }
            }
            catch (Exception e) { MetricsManager.LogWarning("QEB area picker: " + e); result = null; }
            finally
            {
                ApexShape.Recording = false; picking = false;
                if (fxPick != 0) QebFxEmit.PreviewClosed(fxPick, actor, origin, result);   // H12 (only after a frame was announced)
                GameManager.Instance.PopGameView(bHard: true);
                console.DrawBuffer(OldBuffer);
            }
            return result;
        }

        // Tab: the next visible hostile within range, nearest first from the origin, cycling past the cursor.
        static void NextHostile(QebAreaRequest q, Cell origin, ref int x, ref int y)
        {
            var z = origin.ParentZone; var actor = q.Actor; int r = Math.Min(q.Range, 80);
            int curD = (x - origin.X) * (x - origin.X) + (y - origin.Y) * (y - origin.Y);
            int bestD = int.MaxValue, bestX = -1, bestY = -1, firstD = int.MaxValue, firstX = -1, firstY = -1;
            int y0 = Math.Max(0, origin.Y - r), y1 = Math.Min(z.Height - 1, origin.Y + r), x0 = Math.Max(0, origin.X - r), x1 = Math.Min(z.Width - 1, origin.X + r);
            for (int cy = y0; cy <= y1; cy++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    bool foe = false; foreach (var o in ApexCombat.Creatures(z.GetCell(cx, cy), actor)) if (o.IsVisible() && QebWorld.Hostile(actor, o)) { foe = true; break; }
                    if (!foe) continue;
                    int d = (cx - origin.X) * (cx - origin.X) + (cy - origin.Y) * (cy - origin.Y);
                    // Order key: (distance, y, x). "After the cursor" in that order, else wrap to the first.
                    bool after = d > curD || (d == curD && (cy > y || (cy == y && cx > x)));
                    if (after && (d < bestD || (d == bestD && (cy < bestY || (cy == bestY && cx < bestX))))) { bestD = d; bestX = cx; bestY = cy; }
                    if (d < firstD || (d == firstD && (cy < firstY || (cy == firstY && cx < firstX)))) { firstD = d; firstX = cx; firstY = cy; }
                }
            if (bestX >= 0) { x = bestX; y = bestY; } else if (firstX >= 0) { x = firstX; y = firstY; }
        }

        // ---------------- painting ----------------
        // cells == false (v0.5.2, a renderer took PickerCells this frame): only the cursor is drawn.
        static void Paint(ScreenBuffer buffer, QebAreaRequest q, Cell origin, Cell cursor, bool cells)
        {
            bool still = ReducedMotion; bool phase = !still && XRLCore.CurrentFrame % 32 >= 16;
            bool dense = planCells.Count > DenseArea;
            for (int i = 0; cells && i < planCells.Count; i++)
            {
                var c = planCells[i]; if (c == cursor) continue;
                byte cls = planClass[i];
                if (dense && planRole[i] == ApexShape.Body && (cls == (byte)QebCellClass.Guaranteed || cls == (byte)QebCellClass.Secondary) && ((c.X + c.Y) & 1) == 1 && c != origin)
                { Shade(buffer, c, Tint[cls]); continue; }   // terrain glyph kept, class tint only (I-04)
                Mark(buffer, c, cls, phase, c == origin);
            }
            // Origin: tinted, the actor stays visible. Orientation arrow on the first ring toward the cursor.
            if (cells && origin != cursor) Shade(buffer, origin, 'W');
            if (cells && q.Facing && cursor != null && cursor != origin)
            {
                int dx = Math.Sign(cursor.X - origin.X), dy = Math.Sign(cursor.Y - origin.Y);
                var a = ApexGeo.At(origin.ParentZone, origin.X + dx, origin.Y + dy);
                if (a != null && a != cursor && CreatureOn(q.Actor, a) == null && In(buffer, a))
                {
                    var ch = buffer[a.X, a.Y];
                    ch.Char = dy == 0 ? (dx > 0 ? '\u001a' : '\u001b') : dx == 0 ? (dy > 0 ? '\u0019' : '\u0018') : dx == dy ? '\\' : '/';
                    ch.SetForeground('Y'); ch.SetBackground('k');
                }
            }
            // Cursor: native reticle imposter when imposters are on; otherwise an inverted glyph (blinks only when motion
            // is allowed, as the native picker does with CurrentFrame % 32).
            if (cursor != null && In(buffer, cursor))
            {
                int i; byte cls = planIndex.TryGetValue(cursor, out i) ? planClass[i] : (byte)0;
                var ch = buffer[cursor.X, cursor.Y];
                bool occupied = CreatureOn(q.Actor, cursor) != null, hide = phase && !Options.UseImposters;   // native ASCII blink
                if (occupied) Shade(buffer, cursor, cls == 0 ? 'W' : Fore[cls]);   // the creature stays visible under the cursor
                else if (!hide) { ch.Char = cls == 0 ? 'X' : Glyph[cls]; ch.SetForeground(cls == 0 ? 'W' : 'k'); ch.SetBackground(cls == 0 ? 'k' : Fore[cls]); }
                if (Options.UseImposters) ch.imposterExtra.Add("Prefabs/Imposters/TargetReticle");   // native prefab (R5 2.3)
            }
        }
        static bool In(ScreenBuffer b, Cell c) { return c.X >= 0 && c.Y >= 0 && c.X < b.Width && c.Y < b.Height; }
        // A class mark: the glyph on empty cells; on a creature's cell the creature stays visible with the class tint,
        // and (motion allowed) the glyph alternates with it every 16 frames. Reduced motion: steady tint, the class is
        // still named by the hover line and counted in the banner.
        static void Mark(ScreenBuffer buffer, Cell c, byte cls, bool phase, bool origin)
        {
            if (cls == 0 || !In(buffer, c)) return;
            bool occupied = origin || HasVisibleCreature(c);
            if (occupied && !phase) { Shade(buffer, c, Tint[cls]); return; }
            var ch = buffer[c.X, c.Y];
            ch.Char = Glyph[cls]; ch.SetForeground(Fore[cls]); ch.SetBackground('k');
        }
        static bool HasVisibleCreature(Cell c)
        {
            if (!c.IsVisible()) return false; var objs = c.Objects;
            for (int i = 0, n = objs.Count; i < n; i++) { var o = objs[i]; if (o.Brain != null && o.IsVisible()) return true; }
            return false;
        }
        static void Shade(ScreenBuffer buffer, Cell c, char code)
        {
            if (c == null || !In(buffer, c)) return;
            var ch = buffer[c.X, c.Y]; if (ch == null) return;
            ch.SetBackground(code); ch.TileBackground = ColorUtility.ColorMap[code];
        }
    }
}
