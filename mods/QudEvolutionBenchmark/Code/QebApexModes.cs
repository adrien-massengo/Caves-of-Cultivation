using System;
using System.Collections.Generic;
using XRL;
using XRL.World;
using XRL.World.Parts.Mutation;

// v0.5.0 (K2): the passive aura is a radius-5 Body disc that follows the caster, cap 4 (+QebScale.PassiveTargets(E):
// +1 at effective mastery 3, at most +3; M3 C-02), through the shared census, Discriminating policy and per-caster
// beat ledger.
// v0.3.1 Dao Domain modes. One shared, data-driven system for all eleven
// lineages:
// - every Dao Domain manifests from its caster's own tile (player origin);
// - at the fifth Apex transformation the active Domain is Enhanced (a measured
//   uplift of the tier-5 catalog values plus lineage geometry/law upgrades in
//   QebApexLaws.cs);
// - at the fifth transformation a native toggle, "Dao Domain - Passive", radiates
//   a small, weak, player-following aura. Passive and active never overlap.
// Persistent state is only the player's ON/OFF preference (a named native int
// property mirrored by the native toggle state); every aura cell, pulse counter
// and suspension flag is transient and rebuilt from live state.
namespace QudEvolutionBenchmark
{
    // Passive aura law for one lineage. Values are intentionally a fraction of the
    // tier-3 Domain beat (a weaker, smaller, always-on expression of the same Dao).
    public sealed class ApexPassiveSpec
    {
        public string Name, Damage, Effect;
        // v0.5.0 (ARCHITECTURE 2.5): every passive aura is a radius-5 disc that follows the caster; cap 4 (+1 at
        // organ rank 3). Damage stays a fraction of the tier-3 Domain beat.
        public int Radius = QebDomain.PassiveRadius, Interval = 2, Cap = QebDomain.PassiveTargets, Low = 2, High = 4;
        // Displacement first: if the shove moves the foe no damage packet is sent;
        // a blocked foe takes the packet instead (one packet or one step per pulse).
        public int ShoveMode; // 0 none, 1 away from owner, 2 toward owner, 3 lateral
        public bool GroundedOnly;
        public Action<ApexCast, GameObject> Rider;
    }

    public static class ApexModes
    {
        public const string PassiveProperty = "QebApexPassive";
        public const int PassiveUnlock = 5;
        // Enhanced (transformation 5) uplift over the tier-5 catalog row.
        public const int EnhancedCellPercent = 150, EnhancedDamagePercent = 125, EnhancedExtraTargets = 4, EnhancedExtraBeats = 2;
        // Enhanced Domain-assisted ultimate uplift over the ordinary assisted finale.
        public const int EnhancedUltimateCellPercent = 150, EnhancedUltimateExtraTargets = 3, EnhancedUltimateDamagePercent = 115;
        public static string PassiveCommand(string lineage) { return "qeb.cmd.apex." + lineage + ".passive"; }
        public const string PassiveLabel = "Dao Domain - Passive";
        // Test seam: never set by shipped code. Disposable engine fixtures set it so a
        // synthetic (non-player) caster can exercise the passive law; the live game
        // only ever runs the passive for the player character.
        public static bool DiagnosticNonPlayerPassive;

        static Dictionary<string, ApexPassiveSpec> specs;
        public static ApexPassiveSpec Passive(string key)
        {
            if (specs == null)
            {
                specs = new Dictionary<string, ApexPassiveSpec>
                {
                    { "slime", new ApexPassiveSpec { Name = "Reagent Seep", Damage = "Acid", Effect = "acid seeps into up to 4 foes within 5 every second turn (2-4 acid, AV -1 for 1 turn)",
                        Rider = (c, t) => ApexCombat.Hinder(c.Actor, t, "Seeped armor", 1, av: -1) } },
                    { "goblin", new ApexPassiveSpec { Name = "Murmured Edict", Damage = "Mental", Effect = "a murmured edict tests up to 4 foes within 5 every second turn (2-4 mental vs native mental armor, DV -1 for 1 turn)",
                        Rider = (c, t) => ApexCombat.Hinder(c.Actor, t, "Murmured edict", 1, dv: -1) } },
                    { "kobold", new ApexPassiveSpec { Name = "Ember Hearth", Damage = "Heat", Low = 3, High = 5, Effect = "hearth heat scorches up to 4 foes within 5 every second turn (3-5 heat; no burning, no terrain heat)" } },
                    { "skeleton", new ApexPassiveSpec { Name = "Silent Witness", Damage = "Mental", Low = 1, High = 3, Effect = "a silent witness weighs on up to 4 foes within 5 every second turn (1-3 mental vs native mental armor, MA -1 for 1 turn)",
                        Rider = (c, t) => ApexCombat.Hinder(c.Actor, t, "Silent witness", 1, ma: -1) } },
                    { "snake", new ApexPassiveSpec { Name = "Coil Drift", Damage = "Physical", GroundedOnly = true, Effect = "a drifting coil grinds up to 4 grounded foes within 5 every second turn (2-4 physical vs native AV, MoveSpeed +15 for 1 turn)",
                        Rider = (c, t) => ApexCombat.Hinder(c.Actor, t, "Coil drag", 1, move: 15) } },
                    { "water", new ApexPassiveSpec { Name = "Slack Undertow", Damage = "Physical", ShoveMode = 1, Effect = "an undertow pushes up to 4 foes within 5 one step away every second turn; a foe that cannot move takes 2-4 physical instead" } },
                    { "wind", new ApexPassiveSpec { Name = "Lee Breeze", Damage = "Physical", ShoveMode = 3, Low = 1, High = 3, Effect = "a crosswind shoves up to 4 foes within 5 one step sideways every second turn; a foe that cannot move takes 1-3 physical instead" } },
                    { "fire", new ApexPassiveSpec { Name = "Corona Glow", Damage = "Heat", Effect = "a low corona scorches up to 4 foes within 5 every second turn (2-4 heat, DV -1 for 1 turn on a failed mental save)",
                        Rider = (c, t) => { if (QebMental.Penetrates(c.Actor, t, c.Stage, c.Rank)) ApexCombat.Hinder(c.Actor, t, "Glare", 1, dv: -1); } } },
                    { "earth", new ApexPassiveSpec { Name = "Footing of Mountains", Damage = "Physical", GroundedOnly = true, Effect = "the ground answers you: up to 4 grounded foes within 5 take 2-4 physical every second turn and stumble (MoveSpeed +10) unless they win a strength contest",
                        Rider = (c, t) => { if (t.Stat("Strength") + XRL.Rules.Stat.Random(1, 10) < c.Actor.Stat("Strength") + 4) ApexCombat.Hinder(c.Actor, t, "Unsteady footing", 1, move: 10); } } },
                    { "ice", new ApexPassiveSpec { Name = "Rime Breath", Damage = "Cold", Effect = "rime breath chills up to 4 foes within 5 every second turn (2-4 cold vs native resistance, MoveSpeed +10 for 1 turn)",
                        Rider = (c, t) => ApexCombat.Hinder(c.Actor, t, "Rimed", 1, move: 10) } },
                    { "gravity", new ApexPassiveSpec { Name = "Minor Weight", Damage = "Physical", ShoveMode = 2, Effect = "a minor weight draws up to 4 foes within 5 one step toward you every second turn; a foe that cannot move takes 2-4 physical instead" } },
                };
            }
            ApexPassiveSpec s; return specs.TryGetValue(key ?? "", out s) ? s : null;
        }

        // A fresh passive territory (Body-filled disc). Organs keep one cached shape and re-centre it in place;
        // this allocating form is kept for fixtures only.
        public static ApexShape AuraShape(Cell center, int radius)
        {
            if (center == null) return null;
            var s = ApexShape.Disc(center, radius, false); QebDomain.Fill(s); return s;
        }

        static string Lateral(Cell from, Cell to)
        {
            double a = ApexGeo.Angle(from, to) + Math.PI / 2;
            return ApexGeo.Direction((int)Math.Round(Math.Cos(a) * 2), (int)Math.Round(Math.Sin(a) * 2));
        }

        // Fixture form (allocates its own census; no ledger).
        public static int Pulse(ApexCast c, ApexPassiveSpec spec, ApexShape aura, List<GameObject> affected)
        {
            var census = new List<GameObject>(); QebDomain.Census(aura, 0, census);
            return Pulse(c, spec, aura, census, null, 0, affected);
        }
        // One passive pulse over the aura census: hostile creatures the passive policy admits (Discriminating), visible
        // from the caster unless Pierce, not quest-important, claimed in the caster's beat ledger under the
        // passive's own source (never a second hit on a creature an active Domain struck this turn, K-07), then
        // one native step or one native damage packet each. Allocation-free. Returns creatures affected.
        public static int Pulse(ApexCast c, ApexPassiveSpec spec, ApexShape aura, List<GameObject> census, QebDomainLedger ledger, int source, List<GameObject> affected)
        {
            // C-02 (SCALING.md row 9): c.Rank is the effective mastery E; the v0.4 terms (+1 target at rank 3,
            // +min(2,(rank-1)/2) damage) are the floors of PassiveTargets/PassiveBonus (at most +3 targets, +5 damage).
            int cap = spec.Cap + QebScale.PassiveTargets(c.Rank);
            int bonus = QebScale.PassiveBonus(c.Rank);
            int n = 0; var b = QebDomain.BeatBudget(cap);
            // review-kernel-fix F1: an unaimed aura admits hostile creatures only (neutrals and villagers are never struck).
            var targets = QebDomain.Targets(c.Actor, aura, census, cap, QebPolicy.Discriminating, ApexShape.AnyRole, ledger, source, hostileOnly: true);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (!ApexCombat.Alive(t) || (spec.GroundedOnly && t.IsFlying)) continue;
                bool moved = false;
                if (spec.ShoveMode != 0)
                {
                    var from = t.CurrentCell;
                    string dir = spec.ShoveMode == 1 ? ApexCombat.Toward(c.Origin, from) : spec.ShoveMode == 2 ? ApexCombat.Toward(from, c.Origin) : Lateral(c.Origin, from);
                    if (!(spec.ShoveMode == 2 && ApexGeo.Dist(from, c.Origin) <= 1)) moved = ApexCombat.Shove(c.Actor, t, dir, 500);
                }
                if (!moved) ApexCombat.Strike(c.Actor, t, spec.Damage, ApexCombat.Roll(spec.Low + bonus, spec.High + bonus), 2 + c.Stage / 2, spec.Name, QebPolicy.Discriminating, ref b);
                if (ApexCombat.Alive(t) && spec.Rider != null) spec.Rider(c, t);
                affected.Add(t); n++;
            }
            return n;
        }

        public static int Percent(int value, int percent) { return (value * percent + 50) / 100; }
    }
}
