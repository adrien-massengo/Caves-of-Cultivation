using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

// v0.9.3 Living Cultivator World: the human cultivator NPCs. One component (QebCvNpc) records WHO a creature is (profile id, the creation seed, whether its cultivation was set up); everything else
// is the SAME state the player uses (QebCultivation, QebCvKeep, QebMartial, native activated abilities, native cooldowns), so a cultivator NPC follows the same realm / spiritual energy /
// scripture / technique / cooldown rules as the player and nothing is stored twice. The numbers come from CultivatorNpcs.xml (QebCvNpcModel, shared with the unit tests).
//
// SAVE SAFETY: no field was added to any class of a released archive. QebCvNpc is a NEW part (a v0.9.2 save simply does not contain it); an old sect NPC adopts it lazily (Adopt) from the
// blueprint it already has. Initialisation is idempotent (Done) and never runs the player's start sequence (QebCvStart / QebMa.StartGrants are player-only and untouched).
#if !VERSION_1_0
namespace QudEvolutionBenchmark
{
    [HasOptionFlagUpdate, HasModSensitiveStaticCache]
    public static class QebCvNpcWorld
    {
        public const string OptWorld = "OptionQebHumanCultivatorWorld", OptDensity = "OptionQebHumanCultivatorDensity", OptAi = "OptionQebHumanCultivatorAI", Cmd = "QebCvNpcCast.";
        static QebCvNpcModel model; static string loadError;
        [ModSensitiveCacheInit] public static void Reset() { model = null; loadError = null; }
        public static QebCvNpcModel Model
        {
            get
            {
                if (model == null)
                {
                    if (loadError != null) throw new InvalidOperationException(loadError);    // a failed load is not re-parsed and re-logged on every access (review item 6)
                    try
                    {
                        var files = DataManager.GetXMLFilesWithRoot("qebCultivatorNpcs");
                        if (files.Count != 1) throw new InvalidOperationException("Exactly one qebCultivatorNpcs file required, found " + files.Count);
                        var doc = new XmlDocument(); doc.Load(files[0].Path); model = QebCvNpcModel.Parse(doc);
                    }
                    catch (Exception x) { loadError = x.Message; MetricsManager.LogError("QebCvNpcWorld.Load: " + x); throw; }
                }
                return model;
            }
        }
        public static string LoadError { get { return loadError; } }

        // Diagnostics (read by the TEST-ONLY controller by reflection; never saved).
        public static int Created, Adopted, Suppressed, Offers, Proposed, Casts, Refusals, Gated, PostCommitFaults;
        public static readonly int[] CreatedByMajor = new int[7];
        public static string LastCast = "", LastCastActor = "", LastRefusal = "", LastPick = "", LastInitError = "";
        public static long OfferTicks, OfferCalls;

        static bool Opt(string id, string dflt) { try { return string.Equals(Options.GetOption(id, dflt), "Yes", StringComparison.OrdinalIgnoreCase); } catch (Exception) { return dflt == "Yes"; } }
        /// <summary>The world option: new cultivators appear in the world and existing sect members are given cultivation. The cultivation option is the master switch.</summary>
        public static bool Enabled() { try { return QebCv.Enabled() && Opt(OptWorld, "Yes"); } catch (Exception) { return false; } }
        public static bool AiEnabled() { return Enabled() && Opt(OptAi, "Yes"); }
        public static int DensityPct()
        {
            string d = "Standard"; try { d = Options.GetOption(OptDensity, "Standard"); } catch (Exception) { }
            return QebCvNpcModel.DensityPctOf(d);
        }

        // The sect compound's disciple cells (v0.9.3): outer / inner / core / specialist members in turn. With the world option off the compound is exactly the v0.9.2 one.
        static readonly string[] DiscipleRoles = { "disciple", "outer", "disciple", "core", "outer", "specialist" };
        public static string DiscipleBlueprint(string sect, int n)
        {
            string role = Enabled() ? DiscipleRoles[((n % DiscipleRoles.Length) + DiscipleRoles.Length) % DiscipleRoles.Length] : "disciple";
            return role == "disciple" ? "QEB_Sect_" + sect + "_disciple" : "QEB_CvNpc_" + sect + "_" + role;
        }

        // A cultivator NPC: carries the part, is not the player, is not controlled by the player (a dominated creature runs on the player's rules), and is not a temporary summon.
        public static bool IsNpc(GameObject o) { return o != null && !o.IsPlayer() && o.HasPart<QebCvNpc>() && !o.IsPlayerControlled() && !o.IsTemporary; }
        /// <summary>v0.9.7: the share of a technique's damage that a cultivator creature does with it, by its major realm; 1 for the player and for everybody else.</summary>
        public static double CastPower(GameObject o, int stage)
        {
            if (o == null || o.IsPlayer() || !o.HasPart<QebCvNpc>()) return 1; var m = PeekModel(); return m == null ? 1 : m.Rules.CastPower[QebMaMath.Major(stage)];
        }
        public static QebCvNpcModel PeekModel() { try { return Model; } catch (Exception) { return null; } }

        public static int PendingStage = -1;      // set by the population slot for the one creature it is about to create, consumed by QebCvNpc at creation

        static ulong Fnv(string s)
        {
            ulong h = 1469598103934665603UL; foreach (char c in s ?? "") { h ^= c; h *= 1099511628211UL; }
            return h == 0 ? 1 : h;
        }

        // ------------------------------------------------------------------ the population slot
        /// <summary>The blueprint of the cultivator a slot in this zone produces (null = none), and the stage it was rolled at. Pure given the random source.</summary>
        public static string PickForZone(string habitat, out int stage)
        {
            stage = -1;
            try
            {
                if (!Enabled()) { Suppressed++; return null; }
                string zoneId = ZoneManager.zoneGenerationContextZoneID;
                if (QebWildWorld.BlockedZone(zoneId)) { Suppressed++; return null; }
                DensityRolls++; if (Stat.Random(1, 100) > DensityPct()) { Suppressed++; return null; }
                DensityKept++;
                int tier = QebWildWorld.Tier(ZoneManager.zoneGenerationContextTier, zoneId);
                string sect = null; int infl = 0;
                if (habitat == "surface") { try { if (QebSects.Enabled()) sect = QebSects.TerritoryOfZone(zoneId, out infl); } catch (Exception) { sect = null; infl = 0; } }
                var rng = new QebNpcRng((ulong)Stat.Random(1, 1000000000) * 2654435761UL + (ulong)Stat.Random(1, 1000000000));   // Stat.Random(1, int.MaxValue) throws (max + 1 overflows): found by native launch 2
                var pick = Model.PickWild(tier, habitat, sect, infl, ref rng);
                if (pick == null) { Suppressed++; return null; }
                stage = pick.Stage; LastPick = habitat + ":" + zoneId + ":" + pick.Profile.Id + ":" + stage;
                return pick.Profile.Blueprint;
            }
            catch (Exception ex) { Suppressed++; MetricsManager.LogError("QebCvNpcWorld.PickForZone: " + ex); return null; }
        }

        // ------------------------------------------------------------------ initialisation (idempotent)
        /// <summary>Set up the cultivation of one creature from its profile. fresh: the creature was just made (its level, hit points and kit are set from the profile); !fresh: an existing sect member keeps its
        /// identity, inventory, role and location and only gains the cultivation state. Never runs a player routine. Safe to call twice.</summary>
        const int MaxTries = 3;
        public static bool Apply(GameObject o, QebCvNpc part, int stageHint, bool fresh)
        {
            if (o == null || part == null || part.Done || part.Tries >= MaxTries) return false;
            var prof = Model.Profile(part.Profile);
            if (prof == null) { part.Done = true; part.Note = "unknown profile " + part.Profile; return false; }
            ulong seed = part.Seed != 0 ? unchecked((ulong)part.Seed) : Fnv(o.ID);
            part.Seed = unchecked((long)seed); part.Fresh = fresh; part.Tries++;
            // Every step below can run again on the same creature. The same seed AND the same stage hint give the same result; the hint is not saved, so after loading the stage is rolled from the profile.
            if (part.Tries == 1) { part.Hint = stageHint; part.Was = part.Note != null && part.Note.StartsWith("init failed") ? "" : part.Note; } else { if (stageHint < 0) stageHint = part.Hint; part.Note = part.Was; }
            try
            {
                var cvm = QebCv.Model; var mm = QebMa.Model; var rng = new QebNpcRng(seed ^ 0xA5A5A5A5UL);
                int stage = stageHint >= 0 ? stageHint : Model.AuthoredStage(prof, ref rng);
                if (!fresh) stage = Math.Min(stage, 4 * Math.Min(prof.Max, 3) + 3);
                var spec = Model.Make(cvm, mm, prof, stage, seed);
                var cv = o.GetPart<QebCultivation>(); if (cv == null) cv = o.AddPart(new QebCultivation());
                cv.StateSchema = 2; cv.Started = true; cv.OriginId = "npc:" + prof.Id; cv.Stage = spec.Stage; cv.Talent = spec.Talent; cv.Seed = unchecked((long)seed); cv.Progress = 0;
                cv.Grant("npc.init"); cv.StartNote = "cultivator npc: " + prof.Id;
                if (spec.ScriptureId.Length > 0)
                {
                    cv.SetScripture(spec.ScriptureId, spec.Quality); cv.ActivePts = spec.MasteryPts; cv.LastMastery = cv.MasteryIdx();
                }
                cv.SE = Math.Round(cv.Capacity() * spec.SeFrac);
                try { cv.ApplyEffects(); } catch (Exception) { }
                if (fresh) { try { Temper(o, prof, spec.Stage); } catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.body: " + ex.Message); } }
                var mart = QebMa.Of(o);
                if (mart != null)
                {
                    for (int i = 0; i < spec.Techs.Count; i++)
                    {
                        string id = spec.Techs[i]; mart.Learn(id); mart.SetPoints(id, spec.TechPts[i]); mart.See(id);
                    }
                    mart.Grant("ma.start");                                   // the player's first-technique grant must never run for this creature
                    foreach (var id in spec.Techs) QebMa.Equip(o, id);       // the fixed loadout: a native activated ability per technique, with its own cooldown
                }
                if (fresh) FitOut(o, spec, prof, ref rng);
                if (fresh) { try { o.GiveProperName(spec.Name, true); } catch (Exception) { } }     // an adopted creature keeps its name (identity untouched)
                if (fresh) { Created++; CreatedByMajor[QebCvMath.Major(spec.Stage)]++; } else Adopted++;
                part.Realm = (byte)QebCvMath.Major(spec.Stage);
                if (fresh && stageHint >= 0 && string.IsNullOrEmpty(part.Note)) part.Note = "pop";   // made by the population slot (or a test spawn), not by a builder
                Ledger(prof, spec.Stage, fresh);
            }
            catch (Exception ex) { LastInitError = ex.Message; part.Note = "init failed: " + ex.Message; MetricsManager.LogError("QebCvNpcWorld.Apply(" + part.Profile + "): " + ex); return false; }   // not done: tried again next turn, at most MaxTries times until the game is loaded again
            part.Done = true;
            return true;
        }

        // v0.9.4: a newly made cultivator of a house that tempers the body carries a body stage, the data's number of realms from the spiritual one (never below 0, no
        // method). Cultivators that already exist are not changed.
        static void Temper(GameObject o, QebNpcProfile prof, int spirit)
        {
            if (string.IsNullOrEmpty(prof.Sect) || !QebBodyCore.Enabled() || QebBodyCore.LoadError != null) return;
            var n = QebBodyCore.Model.Npc(prof.Sect, prof.Role); int stage = n == null ? 0 : QebCvMath.Clamp(spirit + n.Offset * QebCvMath.MinorsPer);
            if (stage <= 0) return;
            var body = QebBody.Require(o); body.Stage = stage; body.Vigor = body.VigorCap(); body.ApplyBonuses();
        }

        static void FitOut(GameObject o, QebNpcSpec spec, QebNpcProfile prof, ref QebNpcRng rng)
        {
            try
            {
                var hp = o.GetStat("Hitpoints"); if (hp != null) { hp.BaseValue = spec.Hp; hp.Penalty = 0; }
                var lv = o.GetStat("Level"); if (lv != null) lv.BaseValue = spec.Level;
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.stats: " + ex.Message); }
            Upgrade(o, spec.WeaponBp, true); Upgrade(o, spec.ArmorBp, false);
            try
            {
                int major = QebCvMath.Major(spec.Stage);
                var sc = Model.Rules.StoneChance; int pct = sc[Math.Min(major, sc.Length - 1)];
                if (rng.Chance(pct)) Stones(o, 1 + rng.Next(1 + major * 2), spec.Level);
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.stones: " + ex.Message); }
            try { Inheritance(o, spec, prof, ref rng); } catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.inheritance: " + ex.Message); }
        }

        /// <summary>v1.2.0: the same Qi in other coin. Three stones may be one clear stone, and one stone may be three chips; no other random number is drawn for it.</summary>
        static void Stones(GameObject o, int count, int level)
        {
            int one = QebCv.R.StoneTurns, clear = Worth("QEB_Cv_ClearStone"), chip = Worth("QEB_Cv_StoneChip");
            if (clear > one && clear % one == 0 && count >= clear / one) { o.ReceiveObject("QEB_Cv_ClearStone", count / (clear / one)); count %= clear / one; }
            else if (chip > 0 && chip < one && one % chip == 0 && level % 2 == 1) { o.ReceiveObject("QEB_Cv_StoneChip", one / chip); count--; }
            if (count > 0) o.ReceiveObject("QEB_Cv_SpiritStone", count);
        }
        static int Worth(string blueprint) { var b = GameObjectFactory.Factory.GetBlueprintIfExists(blueprint); int n; return b != null && int.TryParse(b.GetTag("QebStoneTurns", ""), out n) ? n : 0; }

        // v0.9.3 (A5): a rare, legitimate extra route to the four independent Heaven techniques that otherwise depend on the 3 percent legendary scribe stock. Only a hermit, an ancient or a rogue lord
        // of Nascent Soul or higher (stage 12+, hundreds of times rarer than a stage-0 wanderer) may carry ONE such manual, and only with 20 percent. No sect role and no merchant carries one; nothing is carried when the
        // technique is not one of these four or the martial system is off. A manual is a normal loot item (carried, dropped on death, never re-created).
        static readonly string[] InheritedHeaven = { "free.void_tide", "free.star_bulwark", "free.hollow_deflection", "free.ray_dash" };
        public const int InheritanceChancePct = 20;
        static void Inheritance(GameObject o, QebNpcSpec spec, QebNpcProfile prof, ref QebNpcRng rng)
        {
            if (spec.Stage < 12 || prof == null || !(prof.Id == "hermit" || prof.Id == "ancient" || prof.Id == "rogue_lord")) return;
            if (!rng.Chance(InheritanceChancePct)) return;
            string id = InheritedHeaven[rng.Next(InheritedHeaven.Length)];
            var m = QebMaAcquire.MakeManual(id); if (m != null) { o.ReceiveObject(m); InheritanceGiven++; }
        }
        public static int InheritanceGiven;

        // Replace the carried weapon or body armour by the one of its realm. Only blueprints of the base game are used (no manuals, no uniques); nothing is added when the blueprint cannot be made.
        static void Upgrade(GameObject o, string bp, bool weapon)
        {
            try
            {
                if (string.IsNullOrEmpty(bp)) return;
                GameObject old = weapon ? o.GetPrimaryWeapon() : null;
                if (!weapon) { var body = o.GetFirstBodyPart("Body"); old = body == null ? null : body.Equipped; }
                if (old != null && old.Blueprint == bp) return;
                var made = GameObject.Create(bp); if (made == null) return;
                BodyPart where = old == null ? null : old.EquippedOn();
                if (where == null) where = o.GetFirstBodyPart(weapon ? "Hand" : "Body");
                if (where == null) { made.Obliterate(); return; }
                if (old != null) old.UnequipAndRemove();
                if (o.ForceEquipObject(made, where, true)) { if (old != null) old.Obliterate(); }
                else { made.Obliterate(); if (old != null) o.ForceEquipObject(old, where, true); }     // the old piece is destroyed only once the new one is on
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.Upgrade(" + bp + "): " + ex.Message); }
        }

        // The namespaced population ledger: counts by profile and realm, kept in the game state under a QebCvNpc key so it saves and loads with the game and no class layout changes.
        const string LedgerKey = "QebCvNpc.Ledger";
        static void Ledger(QebNpcProfile prof, int stage, bool fresh)
        {
            try
            {
                var g = The.Game; if (g == null) return;
                string cur = g.GetStringGameState(LedgerKey, "");
                var d = new SortedDictionary<string, int>(StringComparer.Ordinal);
                foreach (var part in cur.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { int k = part.LastIndexOf('='); int n; if (k > 0 && int.TryParse(part.Substring(k + 1), out n)) d[part.Substring(0, k)] = n; }
                string key = (fresh ? "n:" : "a:") + "r" + QebCvMath.Major(stage) + ":" + prof.Id; int c; d.TryGetValue(key, out c); d[key] = c + 1;
                var sb = new StringBuilder(); foreach (var kv in d) { if (sb.Length > 0) sb.Append(';'); sb.Append(kv.Key).Append('=').Append(kv.Value); }
                g.SetStringGameState(LedgerKey, sb.ToString());
            }
            catch (Exception) { }
        }
        public static string LedgerText() { try { return The.Game == null ? "" : The.Game.GetStringGameState(LedgerKey, ""); } catch (Exception) { return ""; } }

        /// <summary>A v0.9.2 sect member (no QebCvNpc part yet) takes up its profile once, from the blueprint it already has. Identity, inventory, role, location and merchant stock are untouched.</summary>
        public static void Adopt(GameObject o)
        {
            try
            {
                if (o == null || o.IsPlayer() || o.HasPart<QebCvNpc>() || !Enabled()) return;
                var m = PeekModel(); if (m == null) return;
                var prof = m.ByBlueprint(o.Blueprint); if (prof == null || !prof.Existing) return;
                var part = o.AddPart(new QebCvNpc { Profile = prof.Id });
                Apply(o, part, -1, false);
            }
            catch (Exception ex) { MetricsManager.LogError("QebCvNpcWorld.Adopt: " + ex); }
        }

        // ------------------------------------------------------------------ per-turn: spiritual energy
        sealed class State : QebNpcMind { public long LastMove, ModeUntil; public int Mode; public string LastCell = ""; }
        static readonly QebPerCreature<State> states = new QebPerCreature<State>();
        static State StateOf(GameObject o) { return states.Of(o); }

        public static void Tick(GameObject o, QebCvNpc part)
        {
            if (!part.Done || !Enabled()) return;
            var cv = o.GetPart<QebCultivation>(); if (cv == null || !cv.Started) return;
            double cap = cv.Capacity(); if (cv.SE >= cap) return;
            var t = o.Target; bool combat = t != null && t.CurrentCell != null && ApexCombat.Alive(t);
            double rate = combat ? Model.Rules.RegenCombat : Model.Rules.RegenIdle;
            double talent = Math.Min(Model.Rules.RegenTalentCap, Math.Max(0.5, cv.TalentDef == null ? 1.0 : cv.TalentDef.Absorb));
            cv.SE = Math.Min(cap, cv.SE + cap * rate * talent);
        }

        // ------------------------------------------------------------------ the combat AI
        static bool Defensive(QebMaTech t) { return t.Cat == 'D' || t.Cat == 'E'; }
        static string Group(QebMaTech t) { return t.Family; }

        // ---- diagnostics (v0.9.3 recovery): the decision can explain itself. Nothing here changes a decision; counters only count real offers (a dry run counts nothing).
        [ThreadStatic] static StringBuilder trace;
        public static int GatedTarget, GatedGap, DensityRolls, DensityKept; public static string LastGate = "";
        static int No(string reason) { if (trace != null) trace.Append(" [").Append(reason).Append(']'); return 0; }

        /// <summary>The whole decision for one actor and one target. count: true for the real native call (counters), false for a dry run. why: when not null receives one line per gate and per technique.</summary>
        static QebNpcChoice Decide(GameObject actor, GameObject target, bool defensive, bool count, StringBuilder why)
        {
            var prevTrace = trace; trace = why;
            try
            {
                if (!AiEnabled()) { if (why != null) why.Append("gate:ai-disabled\n"); return null; }
                if (!IsNpc(actor)) { if (why != null) why.Append("gate:not-a-cultivator-npc\n"); return null; }
                if (actor.CurrentCell == null) { if (why != null) why.Append("gate:actor-has-no-cell\n"); return null; }
                var part = actor.GetPart<QebCvNpc>(); if (part == null || !part.Done) { if (why != null) why.Append("gate:profile-not-initialised\n"); return null; }
                var cv = actor.GetPart<QebCultivation>(); var mart = QebMa.Peek(actor); if (cv == null || !cv.Started || mart == null) { if (why != null) why.Append("gate:no-cultivation-or-martial-state\n"); return null; }
                string vw = QebNpcTarget.Why(actor, target); if (vw != null) { if (count) { Gated++; GatedTarget++; LastGate = "target:" + vw; } if (why != null) why.Append("gate:target-invalid:" + vw + "\n"); return null; }
                var st = StateOf(actor); long now = XRLCore.CurrentTurn; var R = Model.Rules;
                if (now < st.NextTurn) { if (count) { Gated++; GatedGap++; LastGate = "gap"; } if (why != null) why.Append("gate:ai-gap " + (st.NextTurn - now) + " turn(s) left\n"); return null; }
                if (count) Offers++;
                var slots = mart.SlotIds(); if (slots.Count == 0) { if (why != null) why.Append("gate:no-equipped-techniques\n"); return null; }
                int hp = actor.GetHPPercent(); int dist = actor.DistanceTo(target);
                if (why != null) why.Append("state:hp%=" + hp + " dist=" + dist + " realm=" + cv.Major + " targetRealm=" + QebCv.LikelyMajor(target) + " se=" + Math.Round(cv.SE) + "/" + Math.Round(cv.Capacity()) + " list=" + (defensive ? "defensive" : "offensive") + "\n");
                var prof = Model.Profile(part.Profile); QebNpcStyle sty; if (prof == null || !Model.Styles.TryGetValue(prof.Style, out sty)) sty = Model.Styles["balanced"];
                var pk = new QebNpcChoice();
                for (int i = 0; i < slots.Count && i < R.LoadoutMax; i++)
                {
                    string id = slots[i]; var t = QebMa.Model.Tech(id); if (t == null) continue;
                    if (why != null) why.Append("tech:" + id + " cat=" + t.Cat + " fam=" + t.Fam.Id);
                    long wait = st.Wait(id, now); if (wait > 0) { if (why != null) why.Append(" -> backoff " + wait + " turn(s)\n"); continue; }
                    bool def = Defensive(t);
                    if (t.Cat == 'V') def = false;                                         // movement is judged below: approach goes in the offensive list, retreat in the defensive one
                    if (t.Cat != 'V' && def != defensive) { if (why != null) why.Append(" -> belongs to the other list\n"); continue; }
                    string elig = QebMa.Eligibility(actor, t); if (elig != null) { if (why != null) why.Append(" -> ineligible: " + elig + "\n"); continue; }   // equipped, known, realm, spiritual energy, cooldown, alive: the player's rules
                    Cell aim; int score = Score(actor, target, t, cv, st, hp, dist, defensive, now, sty, out aim);
                    if (why != null) why.Append(" -> score " + score + "\n");
                    if (score <= 0) continue;
                    pk.Take(id, score, aim);
                }
                return pk;
            }
            finally { trace = prevTrace; }
        }

        /// <summary>Offers at most two techniques to the native AI list. Evaluation never changes state (Eligibility and Plan are pure); the proxy command is what executes.</summary>
        public static void Offer(GameObject actor, IAICommandListEvent E, bool defensive)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                var target = E.Target ?? actor.Target; var pk = Decide(actor, target, defensive, true, null); if (pk != null) pk.Offer(E, Cmd, target, ref Proposed);
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.Offer: " + ex); }
            finally { OfferTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; OfferCalls++; }
        }

        /// <summary>Diagnostics for the test controller: what the native AI would be offered right now and why (no state change, no counter change).</summary>
        public static string Explain(GameObject actor, GameObject target, bool defensive)
        {
            var sb = new StringBuilder();
            try
            {
                var pk = Decide(actor, target, defensive, false, sb);
                sb.Append("result:").Append(pk == null ? "none (gated)" : (pk.BestId ?? "-") + "/" + pk.Best + " then " + (pk.SecondId ?? "-") + "/" + pk.Second).Append("\n");
            }
            catch (Exception ex) { sb.Append("explain-error:").Append(ex.GetType().Name).Append("\n"); }
            return sb.ToString();
        }

        /// <summary>0 = not worthwhile or not safe; otherwise a bounded score. aim receives the cell the technique is aimed at.</summary>
        static int Score(GameObject actor, GameObject target, QebMaTech t, QebCultivation cv, State st, int hp, int dist, bool defensive, long now, QebNpcStyle sty, out Cell aim)
        {
            aim = null; var R = Model.Rules; var S = QebMa.StatsFor(actor, t); var tc = target.CurrentCell;
            double cap = Math.Max(1, cv.Capacity()); double reserve = cap * R.ReserveFrac; bool emergency = hp < R.RetreatHp;
            int realmGap = QebCv.MajorOf(cv.ParentObject) - QebCv.LikelyMajor(target);      // v0.9.4: the higher of spirit and body on both sides
            double catW = sty.Cat[t.Cat == 'O' ? 0 : t.Cat == 'D' ? 1 : t.Cat == 'E' ? 2 : 3]; double catBias = catW / 25.0;       // 0.4..2.2
            switch (t.Fam.Id)
            {
                case "barrier": case "stance": case "riposte": case "ward":
                    {
                        if (dist > R.WardRange) return No("ward: foe farther than the ward range (" + R.WardRange + ")"); if (hp >= 100 && dist > 3) return No("ward: at full health a guard waits for a foe within 3");
                        { var pl = QebMa.Plan(actor, t, null); if (pl.Refusal != null) return No("plan refused: " + pl.Refusal); }
                        int s = 28 + Math.Max(0, R.GuardHp - hp) / 2; if (realmGap < 0) s += 12; if (t.Fam.Id == "ward") s -= 8; if (t.Fam.Id == "riposte" && dist > 2) s -= 12;
                        return (int)(s * catBias);
                    }
                case "mend":
                    {
                        if (hp >= R.MendHp) return No("mend: health not low enough"); { var pl = QebMa.Plan(actor, t, null); if (pl.Refusal != null) return No("plan refused: " + pl.Refusal); }
                        return (int)((45 + (R.MendHp - hp)) * Math.Min(1.8, catBias + 0.3));
                    }
                case "afterimage": case "evade": case "deflect":
                    {
                        if (dist > R.EvadeRange + (t.Fam.Id == "deflect" ? 5 : 0)) return No("evade: foe too far"); { var pl = QebMa.Plan(actor, t, null); if (pl.Refusal != null) return No("plan refused: " + pl.Refusal); }
                        int s = 26 + (realmGap < 0 ? 14 : 0) + (hp < R.GuardHp ? 8 : 0); return (int)(s * catBias);
                    }
                case "slip":
                    {
                        if (dist > 2) return No("slip: the foe is not within 2 cells"); if (hp >= R.RetreatHp + 10) return No("slip: not hurt enough"); if (now - st.LastMove < R.MoveGap) return No("slip: moved too recently");
                        { var pl = QebMa.Plan(actor, t, null); if (pl.Refusal != null) return No("plan refused: " + pl.Refusal); }
                        return (int)((50 + (R.RetreatHp - hp)) * Math.Min(1.6, catBias + 0.2));
                    }
                case "dash": case "blink": case "leap": case "charge":
                    return ScoreMove(actor, target, t, st, hp, dist, defensive, now, catBias, S, out aim);
            }
            if (defensive) return No("offensive technique in the defensive list");
            // ---- offence
            if (dist > S.Range) return No("out of range (" + dist + " > " + S.Range + ")");
            if (realmGap >= Model.Rules.HighRealmGap && S.SE > cap * 0.08) return No("realm gap " + realmGap + ": a far weaker foe is left to native combat");                 // a far weaker foe does not merit an expensive technique: native combat handles it
            if (cv.SE - S.SE < reserve && target.GetHPPercent() > 30) return No("keeps its spiritual-energy reserve");                      // keep a reserve unless the finishing blow is near
            aim = tc;
            bool area = t.Fam.Id == "burst" || t.Fam.Id == "descent"; int safeR = Math.Max(1, S.Radius);
            if (area && ApexGeo.Dist(actor.CurrentCell, tc) <= safeR)
            {
                // v0.9.3 recovery: a foe within the blast radius of the caster used to make the technique unusable for the rest of the fight (it was aimed only at the foe's own cell). Aim at a cell whose
                // area still covers the foe but not the caster, inside the technique's range, that the plan accepts and that spares every non-enemy.
                Cell alt = null; int altD = int.MaxValue; var oc = actor.CurrentCell; var zz = oc.ParentZone;
                for (int ay = -safeR; ay <= safeR; ay++) for (int ax = -safeR; ax <= safeR; ax++)
                    {
                        var c = ApexGeo.At(zz, tc.X + ax, tc.Y + ay); if (c == null) continue;
                        int dc = ApexGeo.Dist(oc, c); if (dc <= safeR || dc > S.Range) continue;
                        var pl = QebMa.Plan(actor, t, c); if (pl.Refusal != null || pl.Shape == null || pl.Shape.Cells.Contains(oc) || !pl.Shape.Cells.Contains(tc) || Spares(actor, pl.Shape)) continue;      // the area must really cover the intended foe (the disk is trimmed at its corners)
                        if (t.Fam.Id == "burst" && !pl.Targets.Contains(target)) continue;
                        int dd = ApexGeo.Dist(c, tc); if (dd < altD) { alt = c; altD = dd; }                         // the aim nearest to the foe
                    }
                if (alt == null) return No("would hit the caster's own cell and no offset aim covers the foe without it");
                aim = alt;
            }
            var plan = QebMa.Plan(actor, t, aim); if (plan.Refusal != null) return No("plan refused: " + plan.Refusal);
            int foes = Math.Max(1, plan.Targets.Count);
            if (t.Fam.Id == "burst" || t.Fam.Id == "descent" || t.Fam.Id == "arc" || t.Fam.Id == "pierce")
            {
                if (plan.Shape != null && Spares(actor, plan.Shape)) return No("collateral: a creature that is not an enemy stands in the area");                      // a creature that is not an enemy stands in the area: not cast
                if (area && (ApexGeo.Dist(actor.CurrentCell, aim) <= safeR || plan.Shape != null && plan.Shape.Cells.Contains(actor.CurrentCell))) return No("would hit the caster's own cell");   // never on one's own feet
            }
            double ratio = QebCvMath.Ratio(QebCv.R, QebCvMath.Growth(QebCv.R, cv.Stage), 1.0);      // the realm ratio is applied by the damage hook once; this is only an estimate for choosing
            double est = S.Amount * foes; double thp = Math.Max(1, target.hitpoints); double frac = Math.Min(1.0, est / thp);
            int score = (int)(30 + 40 * frac + 8 * Math.Min(foes, 3)); if (t.Grade > 0) score += 3 * t.Grade;
            double spend = S.SE / cap; score -= (int)(spend * 40);
            if (t.Fam.Id == "descent") score = (int)(score * 0.8);
            if (realmGap <= -1) score += 6;                                                        // a stronger foe: use what we have
            { int fin = Math.Max(0, (int)(score * catBias)); if (fin <= 0) return No("score " + score + " x style " + catBias.ToString("0.00") + " is not worthwhile"); return fin; }
        }

        static int ScoreMove(GameObject actor, GameObject target, QebMaTech t, State st, int hp, int dist, bool defensive, long now, double catBias, QebMaStats S, out Cell aim)
        {
            aim = null; var R = Model.Rules; bool retreat = hp < R.RetreatHp;
            if (retreat && t.Fam.Id == "charge") return No("a charge never retreats");                                          // a charge never retreats: no cell scan
            if (!retreat && now < st.ModeUntil && st.Mode == 2) return No("committed to a retreat: it does not turn back on the foe yet");          // no oscillation. A retreat is never blocked by an earlier approach (v0.9.3 recovery: a hurt cultivator that had just closed in could not retreat for 12 turns)
            if (now - st.LastMove < R.MoveGap) return No("moved too recently");
            if (defensive != retreat) return No(retreat ? "retreat belongs to the defensive list" : "approach belongs to the offensive list");                                                       // retreat in the defensive list, approach in the offensive one
            var o = actor.CurrentCell; var z = o.ParentZone;
            if (!retreat)
            {
                if (dist < R.ApproachMin) return No("already close enough (" + dist + " < " + R.ApproachMin + ")");
                if (t.Fam.Id == "charge") { aim = target.CurrentCell; var p = QebMa.Plan(actor, t, aim); if (p.Refusal != null) return No("plan refused: " + p.Refusal); return (int)(55 * catBias); }
                if (t.Fam.Id == "dash") { aim = target.CurrentCell; var p = QebMa.Plan(actor, t, aim); if (p.Refusal != null) return No("plan refused: " + p.Refusal); if (p.Dest == null || ApexGeo.Dist(p.Dest, target.CurrentCell) >= dist) return No("the dash would not bring it closer"); return (int)(40 * catBias); }
                // blink / leap: the cell next to the foe nearest to us, inside range, that the plan accepts
                Cell best = null; int bd = 99;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue; var c = ApexGeo.At(z, target.CurrentCell.X + dx, target.CurrentCell.Y + dy); if (c == null || ApexGeo.Dist(o, c) > S.Range) continue;
                        int d = ApexGeo.Dist(o, c); if (d < bd && QebMa.Plan(actor, t, c).Refusal == null) { bd = d; best = c; }
                    }
                if (best == null) return No("no accepted cell next to the foe"); aim = best; return (int)(38 * catBias);
            }
            else
            {
                Cell far = null; int fd = dist;
                for (int dy = -S.Range; dy <= S.Range; dy++) for (int dx = -S.Range; dx <= S.Range; dx++)
                    {
                        var c = ApexGeo.At(z, o.X + dx, o.Y + dy); if (c == null || c == o) continue; int d = ApexGeo.Dist(c, target.CurrentCell);
                        if (ApexGeo.Dist(o, c) > S.Range) continue;
                        var rp = QebMa.Plan(actor, t, c); if (rp.Refusal != null) continue;
                        int dd = ApexGeo.Dist(rp.Dest ?? c, target.CurrentCell);                                  // a dash may stop short of the aim: the cell it really reaches is what counts
                        if (dd <= dist || dd <= fd + 1 && far != null) continue;
                        far = c; fd = dd;
                    }
                if (far == null) return No("no safe cell farther from the foe"); aim = far; return (int)((52 + (R.RetreatHp - hp) / 2) * catBias);
            }
        }

        static bool Spares(GameObject actor, ApexShape shape)
        {
            foreach (var c in shape.Cells)
            {
                var objs = c.Objects;
                for (int j = 0, n = objs.Count; j < n; j++) { var x = objs[j]; if (x != actor && x.Brain != null && ApexCombat.Alive(x) && (!QebWorld.Hostile(actor, x) || QebWorld.Ally(actor, x))) return true; }
            }
            return false;
        }

        /// <summary>The proxy command. True only when the technique COMMITTED (the native brain then treats the turn as acted); false = refused before any commitment, the native brain tries another entry.
        /// Everything is revalidated here (target, line, destination, area, spiritual energy, cooldown, equipped); nothing that happens after the commit can turn the result into false.</summary>
        public static bool Execute(GameObject actor, string command, GameObject target, Cell aimCell)
        {
            try
            {
                if (!AiEnabled() || !IsNpc(actor) || actor.CurrentCell == null || command == null || !command.StartsWith(Cmd, StringComparison.Ordinal)) { Refusals++; return false; }
                string id = command.Substring(Cmd.Length); var t = QebMa.Model.Tech(id); var st = StateOf(actor); long now = XRLCore.CurrentTurn;
                if (t == null || now < st.NextTurn) { Refusals++; return false; }
                var mart = QebMa.Peek(actor); if (mart == null || !mart.Equipped(id)) { Refusals++; return false; }     // fixed validated loadout only
                if (t.Cat != 'D' && t.Cat != 'E' || t.Fam.Id == "slip") { if (!QebNpcTarget.Valid(actor, target)) { Refusals++; return false; } }
                bool needsAim = t.Fam.Rng > 0 && t.Fam.Id != "slip";
                if (needsAim && (aimCell == null || aimCell.ParentZone != actor.CurrentCell.ParentZone)) { Refusals++; return false; }
                if (needsAim && (t.Fam.Id == "burst" || t.Fam.Id == "descent" || t.Fam.Id == "arc" || t.Fam.Id == "pierce"))
                {
                    // the area is revalidated at the moment of commitment (v0.9.3 recovery): the offer was made earlier in the same decision; a creature that is not an enemy must still be outside it
                    var rp = QebMa.Plan(actor, t, aimCell);
                    if (rp.Refusal != null || rp.Shape != null && Spares(actor, rp.Shape) || (t.Fam.Id == "burst" || t.Fam.Id == "descent") && rp.Shape != null && rp.Shape.Cells.Contains(actor.CurrentCell)) { Refusals++; LastRefusal = actor.Blueprint + ":" + id + ":revalidation"; st.Refused(id, now); return false; }
                }
                bool visible = false; try { visible = actor.IsVisible(); } catch (Exception) { }
                bool committed = QebMa.Execute(actor, id, needsAim ? aimCell : null, false);
                if (!committed) { Refusals++; LastRefusal = actor.Blueprint + ":" + id; st.Refused(id, now); return false; }
                try
                {
                    st.NextTurn = now + Model.Rules.AiGap; Casts++; LastCast = actor.Blueprint + ":" + id; LastCastActor = actor.ID;
                    if (t.Cat == 'V' || t.Fam.Id == "slip") { st.LastMove = now; st.Mode = t.Fam.Id == "slip" || actor.GetHPPercent() < Model.Rules.RetreatHp ? 2 : 1; st.ModeUntil = now + 12; }
                    if (visible) XRL.Messages.MessageQueue.AddPlayerMessage(QebNpcTarget.Who(actor) + " uses " + t.Name + ".");
                }
                catch (Exception ex) { PostCommitFaults++; MetricsManager.LogWarning("QebCvNpcWorld.Execute (after commit, ignored): " + ex); }
                return true;
            }
            catch (Exception ex) { MetricsManager.LogWarning("QebCvNpcWorld.Execute: " + ex); return false; }
        }

        // ------------------------------------------------------------------ look text: the realm is read with the viewer's own cultivation
        public static string LookText(GameObject o, QebCvNpc part)
        {
            try
            {
                var cv = o.GetPart<QebCultivation>(); if (cv == null || !cv.Started || !part.Done) return null;
                var prof = Model.Profile(part.Profile); var sb = new StringBuilder();
                if (prof != null) sb.Append("\n{{c|Cultivator:}} ").Append(prof.Title).Append(prof.RankName.Length > 0 && prof.IsSect ? " (" + prof.RankName + ")" : "").Append('.');
                var me = The.Player; var mine = me == null ? null : me.GetPart<QebCultivation>();
                if ((mine == null || !mine.Started) && QebCv.MonsterStage(me) == 0) sb.Append("\n{{c|Realm:}} you cannot read the depth of a cultivator.");
                else
                {
                    int gap = QebCv.MajorOf(o) - QebCv.MajorOf(me); var flesh = QebBodyCore.Folding(o); string realm = flesh != null && flesh.Major > cv.Major ? QebBodyCore.Model.Realms[flesh.Major].Name + " of the body" : QebCvMath.RealmNames[cv.Major];
                    if (gap <= 0) sb.Append("\n{{c|Realm:}} ").Append(cv.StageName).Append(flesh == null ? "." : "; body: " + flesh.StageName + ".");
                    else if (gap < Model.Rules.HideRealmGap) sb.Append("\n{{c|Realm:}} ").Append(realm).Append(" (you cannot tell how far).");
                    else sb.Append("\n{{c|Realm:}} you cannot gauge it; it is like standing at the foot of a mountain.");
                }
                var mart = QebMa.Peek(o);
                if (mart != null && mine != null && mine.Started && cv.Major <= mine.Major + 1) { var ids = mart.SlotIds(); if (ids.Count > 0) { sb.Append("\n{{c|Seen to use:}} "); for (int i = 0; i < ids.Count && i < 3; i++) { var t = QebMa.Model.Tech(ids[i]); if (t != null) { if (i > 0) sb.Append(", "); sb.Append(t.Name); } } sb.Append('.'); } }
                return sb.ToString();
            }
            catch (Exception) { return null; }
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>Identity of a human cultivator NPC. Everything that matters in a fight lives in the same parts a player has (QebCultivation, QebCvKeep, QebMartial); this part only remembers who the creature is and
    /// that its cultivation was set up exactly once. New in v0.9.3: no released archive contains it.</summary>
    [Serializable]
    public class QebCvNpc : IPart
    {
        public string Profile = "";
        public bool Done, Fresh;
        public long Seed;
        public byte Realm;
        public string Note = "";
        [NonSerialized] public int Tries;      // failed or finished set-ups since the creature was made or loaded; never saved
        [NonSerialized] public int Hint = -1;  // the stage the population slot rolled, for the next try
        [NonSerialized] public string Was = "";   // Note before the first try

        public override bool WantEvent(int ID, int cascade)
        {
            return base.WantEvent(ID, cascade) || ID == ObjectCreatedEvent.ID || ID == EndTurnEvent.ID || ID == GetShortDescriptionEvent.ID
                || ID == AIGetOffensiveAbilityListEvent.ID || ID == AIGetDefensiveAbilityListEvent.ID || ID == CommandEvent.ID;
        }

        public override bool HandleEvent(ObjectCreatedEvent E)
        {
            try
            {
                int hint = QebCvNpcWorld.PendingStage; QebCvNpcWorld.PendingStage = -1;
                if (!Done && QebCvNpcWorld.Enabled()) QebCvNpcWorld.Apply(ParentObject, this, hint, true);
            }
            catch (Exception ex) { MetricsManager.LogError("QebCvNpc.Created: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EndTurnEvent E)
        {
            try
            {
                if (!Done) { if (QebCvNpcWorld.Enabled() && ParentObject.CurrentCell != null) QebCvNpcWorld.Apply(ParentObject, this, -1, Fresh); }
                else QebCvNpcWorld.Tick(ParentObject, this);
            }
            catch (Exception ex) { MetricsManager.LogError("QebCvNpc.EndTurn: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(GetShortDescriptionEvent E)
        {
            try { var s = QebCvNpcWorld.Enabled() ? QebCvNpcWorld.LookText(ParentObject, this) : null; if (s != null && E.Postfix != null) E.Postfix.Append(s); }
            catch (Exception ex) { MetricsManager.LogError("QebCvNpc.Look: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(AIGetOffensiveAbilityListEvent E) { QebCvNpcWorld.Offer(ParentObject, E, false); return base.HandleEvent(E); }
        public override bool HandleEvent(AIGetDefensiveAbilityListEvent E) { QebCvNpcWorld.Offer(ParentObject, E, true); return base.HandleEvent(E); }

        // Native convention: return false when the action was NOT taken so the brain tries another entry.
        public override bool HandleEvent(CommandEvent E)
        {
            if (E.Command != null && E.Command.StartsWith(QebCvNpcWorld.Cmd, StringComparison.Ordinal))
            {
                if (E.Actor != ParentObject || !QebCvNpcWorld.Execute(ParentObject, E.Command, E.Target, E.TargetCell)) return false;
            }
            return base.HandleEvent(E);
        }
    }

    /// <summary>The invisible population slot merged into native creature lists (CultivatorPopulationTables.xml). Replaced at creation by one cultivator, or removed: the same native pattern as the wild Monster slots.</summary>
    [Serializable]
    public class QebCvSlot : IPart
    {
        public string Habitat = "surface";
        public override bool WantEvent(int ID, int cascade) { return base.WantEvent(ID, cascade) || ID == BeforeObjectCreatedEvent.ID || ID == EnteredCellEvent.ID; }

        public override bool HandleEvent(BeforeObjectCreatedEvent E)
        {
            try
            {
                int stage; string bp = QebCvNpcWorld.PickForZone(Habitat, out stage);
                if (bp != null)
                {
                    QebCvNpcWorld.PendingStage = stage;
                    try { E.ReplacementObject = GameObject.Create(bp); }
                    finally { QebCvNpcWorld.PendingStage = -1; }
                }
            }
            catch (Exception ex) { MetricsManager.LogError("QebCvSlot: " + ex); }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(EnteredCellEvent E) { ParentObject.Obliterate(null, true); return false; }
    }
}
#else
namespace XRL.World.Parts
{
    [Serializable] public class QebCvNpc : IPart { public string Profile = ""; public bool Done, Fresh; public long Seed; public byte Realm; public string Note = ""; }
    [Serializable] public class QebCvSlot : IPart { public string Habitat = "surface"; }
}
#endif
