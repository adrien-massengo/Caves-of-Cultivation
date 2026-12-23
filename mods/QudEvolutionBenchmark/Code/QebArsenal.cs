// v0.9.5 Spiritual Arsenal - artifacts and talismans: attunement, resonance, gifts, arts and how they are found.
// Design: docs/v095_spiritual_arsenal/ARSENAL_DESIGN.md. The arithmetic is in QebArsModel.cs, the arts are techniques of the martial engine (QebMa.Perform): one plan,
// one payment, the same slots and refusals, and the realm multiplies damage only in QebCultivation.
// Native facts (decompile of 2.0.213.26): EquippedEvent and UnequippedEvent go to the item (Actor = wearer); CommandEvent, GetToHitModifierEvent and GetAttackerMeleePenetrationEvent cascade
// to equipped items (level 17), GetMaxCarriedWeightEvent too (level 1); GetWeaponMeleePenetrationEvent goes to the weapon; GetToHitModifierEvent.Checking is "Actor" on the attacker's side.
using System;
using System.Collections.Generic;
using QudEvolutionBenchmark;
using XRL;
using XRL.Core;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    [HasOptionFlagUpdate]
    [HasCallAfterGameLoaded]
    public static class QebArs
    {
        public const string OptionId = "OptionQebArsenal", CommandPrefix = "QebArs.", VeinPath = "spirit.vein", StockGroup = "QebArsenal";
        static QebArsModel model; static string loadError;
        public static QebArsModel Model { get { if (model == null) Load(); return model; } }
        public static QebArsRules R { get { return Model.Rules; } }
        public static string LoadError { get { if (model == null) Load(); return loadError; } }

        [ModSensitiveCacheInit]
        public static void Reset() { model = null; loadError = null; }

        static void Load()
        {
            try
            {
                var m = QebArsModel.Parse(QebXml.Load("qebArsenal", "1"));
                foreach (var x in m.Items) if (!QebMa.Model.Families.ContainsKey(x.Family) || !QebMa.Model.Elements.ContainsKey(x.Element)) throw new InvalidOperationException("Artifact " + x.Id + " names an unknown family or element.");
                loadError = null; model = m;
            }
            catch (Exception x) { loadError = x.Message; model = new QebArsModel(); MetricsManager.LogError("QebArs.Load: " + x); }      // empty model: everything declines
        }

        public static bool Enabled()
        {
            try { return string.Equals(Options.GetOption(OptionId, "Yes"), "Yes", StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return true; }
        }

        /// <summary>Why nothing spiritual answers this creature (null = it does).</summary>
        public static string Refusal(GameObject o)
        {
            if (!Enabled()) return "The spiritual arsenal is turned off in the options.";
            if (!QebCv.Enabled()) return "Human cultivation is turned off in the options.";
            var cv = o == null ? null : o.GetPart<QebCultivation>(); if (cv == null) return "Only a Human Cultivator can wake it.";
            if (!cv.Started) return "You have not begun your path yet.";
            if (LoadError != null) return "The arsenal data could not be read.";
            return null;
        }
        /// <summary>The spiritual major realm an artifact answers to; -1 when nothing answers.</summary>
        public static int Realm(GameObject o) { return Refusal(o) != null ? -1 : o.GetPart<QebCultivation>().Major; }
        public static int Asked(QebArsItem x) { return QebMa.Model.Grades[x.Grade].MinMajor; }
        public static int AttuneMax(GameObject o) { return QebArsMath.Attune(R, Realm(o)); }

        // ------------------------------------------------------------------ arts
        static QebMaTech Make(QebArsItem x, double power, double cost, double cd)
        {
            var M = QebMa.Model; var f = M.Families[x.Family];
            return new QebMaTech { Id = x.ArtId, Name = x.Art, Family = x.Family, Element = x.Element, Grade = x.Grade, Cat = f.Cat, Fam = f, El = M.Elements[x.Element], G = M.Grades[x.Grade],
                MinMajor = M.Grades[x.Grade].MinMajor, Tile = x.Tile, Blueprint = x.Blueprint, Text = f.Text, IsArt = true, ArtPower = power, ArtCost = cost, ArtCd = cd };
        }
        /// <summary>The art of an artifact at this resonance, with what refinement opened.</summary>
        public static QebMaTech TechOf(QebArsItem x, int share, int vein)
        {
            return x.IsTalisman ? Make(x, R.TalismanPower, R.TalismanCost, 1) : Make(x, R.ArtPower, QebArsMath.Cost(R, share, vein), QebArsMath.Cooldown(R, share, vein));
        }
        /// <summary>By the id an effect carries ("ars.&lt;item&gt;"): name and look only.</summary>
        public static QebMaTech Tech(string artId) { var x = artId == null || artId.Length < 5 ? null : Model.Item(artId.Substring(4)); return x == null ? null : TechOf(x, R.ShareFull, 0); }

        // ------------------------------------------------------------------ what is worn
        public static List<QebArtifact> Worn(GameObject o)
        {
            var l = new List<QebArtifact>(); if (o == null || o.Body == null) return l;
            var all = o.Body.GetEquippedObjectsReadonly(); if (all == null) return l;      // the game answers null for a bare body
            foreach (var e in all) { var a = e.GetPart<QebArtifact>(); if (a != null && a.Def != null && !l.Contains(a)) l.Add(a); }
            if (l.Count > 1) l.Sort((a, b) => { int c = a.WornSince.CompareTo(b.WornSince); return c != 0 ? c : string.CompareOrdinal(a.ParentObject.ID, b.ParentObject.ID); });
            return l;
        }

        /// <summary>Brings every worn artifact into the state that the wearer's realm, the option and the order of wearing ask for. Doing it twice changes nothing.</summary>
        public static void Sync(GameObject o)
        {
            try
            {
                var worn = Worn(o); if (worn.Count == 0) return;
                int realm = Realm(o), room = QebArsMath.Attune(R, realm);
                foreach (var a in worn)
                {
                    int share = QebArsMath.Share(R, realm, Asked(a.Def)); if (share > 0 && --room < 0) share = 0;
                    a.Set(o, share);
                }
            }
            catch (Exception x) { MetricsManager.LogError("QebArs.Sync: " + x); }
        }

        /// <summary>One step of craft standing for one line of recipes, while a tool for it is awake.</summary>
        public static int Craft(GameObject o, string line)
        {
            if (!Enabled()) return 0;
            foreach (var a in Worn(o)) if (a.Share > 0) foreach (var g in a.Def.Gifts) if (g.Id == "craft" && g.Line == line) return 1;
            return 0;
        }
        public static string CraftLine(string category) { return category == "refill" ? "treasure" : category == "talisman" ? "arsenal" : category; }
        public static bool RecipeHidden(QebEcoRecipe r) { return (r.Cat == "arsenal" || r.Cat == "talisman") && !Enabled(); }

        // ------------------------------------------------------------------ hidden realms and tables
        /// <summary>The artifacts of a hidden realm's guardian or coffer, beside what it already held (only when the zone is first built).</summary>
        public static void Stock(GameObject holder, string realm, string type)
        {
            try
            {
                if (holder == null || !Enabled() || LoadError != null) return;
                foreach (var a in Model.Acq)
                    if (a.Type == type && a.Realm == realm && Stat.Random(1, 10000) <= (int)Math.Round(a.Chance * 100)) holder.ReceiveObject(GameObject.Create(Model.Item(a.Item).Blueprint));
            }
            catch (Exception x) { MetricsManager.LogError("QebArs.Stock: " + x); }
        }

        static readonly Dictionary<PopulationObject, string> chances = new Dictionary<PopulationObject, string>();
        static void Visit(PopulationItem item, bool on, bool ours)
        {
            var o = item as PopulationObject;
            if (o != null) { if (!ours) return; string was; if (!chances.TryGetValue(o, out was)) chances[o] = was = o.Chance; o.Chance = on ? was : "0"; return; }
            var g = item as PopulationGroup; if (g != null) foreach (var c in g.Items) Visit(c, on, ours || g.Name == StockGroup);
        }
        /// <summary>Turned off, the tables give none of it; the numbers of every other group are never touched.</summary>
        public static void SyncWorld()
        {
            try { bool on = Enabled(); foreach (var p in PopulationManager.Populations.Values) foreach (var i in p.Items) if (i is PopulationGroup) Visit(i, on, false); }
            catch (Exception x) { MetricsManager.LogError("QebArs.SyncWorld: " + x); }
        }
        [OptionFlagUpdate]
        public static void OnOptionsChanged() { if (The.Game != null) { SyncWorld(); Sync(The.Player); } }
        [CallAfterGameLoaded]
        public static void OnGameLoaded() { SyncWorld(); }
    }

    [PlayerMutator]
    public class QebArsNewGame : IPlayerMutator { public void mutate(GameObject player) { QebArs.SyncWorld(); } }

    /// <summary>The artifact's own picture in flight or rising from its keeper, beside or without Celestial Effects. Presentation only.</summary>
    public static class QebArsFx
    {
        public static void Play(GameObject actor, QebMaTech t, Cell from, Cell aim)
        {
            if (QebPresentationOptions.ReducedMotion || !QebFx.Enabled || string.IsNullOrEmpty(t.Tile)) return;
            var at = from ?? actor.CurrentCell; if (at == null) return;
            var bp = GameObjectFactory.Factory.GetBlueprintIfExists(t.Blueprint); if (bp == null) return;
            string col = bp.GetPartParameter("Render", "ColorString", "&Y"), det = bp.GetPartParameter("Render", "DetailColor", "W");
            QebFx.Open(actor, 12);
            if (aim == null || aim == at || aim.ParentZone != at.ParentZone)
            {   // it rises, shines and sinks back
                for (int i = 0; i < 3; i++) { var c = at.ParentZone.GetCell(at.X, Math.Max(0, at.Y - (i == 1 ? 1 : 0))); QebFx.Blip(c, t.Tile, col, i == 1 ? "W" : det, i * 110, 110, actor); }
                return;
            }
            int n = Math.Max(Math.Abs(aim.X - at.X), Math.Abs(aim.Y - at.Y));
            for (int i = 1; i <= n; i++)
            {
                var c = at.ParentZone.GetCell(at.X + (int)Math.Round((aim.X - at.X) * (double)i / n), at.Y + (int)Math.Round((aim.Y - at.Y) * (double)i / n));
                QebFx.Blip(c, t.Tile, col, i % 2 == 0 ? "W" : det, i * 35, i == n ? 180 : 55, actor);
            }
        }
    }
}

namespace XRL.World.Parts
{
    /// <summary>An artifact: plain equipment of its kind, awake while a Human Cultivator of the asked realm wears it. Recovery is the item's own, so taking it off resets nothing.</summary>
    [Serializable]
    public class QebArtifact : QebVersionedPart
    {
        protected override int CurrentVersion { get { return 1; } }

        public string Item = "";
        public long WornSince;              // the turn it was put on: order of attunement, and when it has settled
        public long ReadyAt;                // the turn its art is ready again
        public string Ability = "";         // the art's ability on the wearer (Guid)
        public int Share;                   // resonance in percent, as last applied

        public QebArsItem Def { get { return QebArs.Model.Item(Item); } }
        public GameObject Wearer { get { return ParentObject == null ? null : ParentObject.Equipped; } }
        public string Command { get { return QebArs.CommandPrefix + ParentObject.ID; } }
        public int Vein
        {
            get
            {
                var r = ParentObject.GetPart<QebRefinement>(); var p = r == null || r.Path != QebArs.VeinPath ? null : QebEco.Path(r.Path); int v;
                return p != null && r.Tier >= 1 && r.Tier <= p.Tiers.Count && p.Tiers[r.Tier - 1].Fx.TryGetValue("Vein", out v) ? v : 0;
            }
        }
        public QebMaTech Art { get { return QebArs.TechOf(Def, Share, Vein); } }
        public int Recovering { get { return (int)Math.Max(0, Math.Min(int.MaxValue, ReadyAt - XRLCore.CurrentTurn)); } }
        public int Settling { get { return (int)Math.Max(0, Math.Min(int.MaxValue, WornSince + QebArs.R.SettleTurns - XRLCore.CurrentTurn)); } }
        public override bool SameAs(IPart p) { return false; }

        Guid AbilityId { get { Guid g; return Guid.TryParse(Ability, out g) ? g : Guid.Empty; } }

        /// <summary>Applies a resonance to this wearer: gifts as stat shifts, the art as an ability. Only differences are written.</summary>
        public void Set(GameObject who, int share)
        {
            var d = Def; var id = AbilityId; var e = id == Guid.Empty ? null : who.GetActivatedAbility(id); if (e != null && e.Command != Command) e = null;      // a copy's ability is not its own
            bool same = share == Share; Share = share;
            if (!same || share == 0) Shift(who);
            if (!same) who.FlushCarriedWeightCache();      // the game keeps the limit it once worked out
            if (share <= 0) { if (id != Guid.Empty) { if (e != null) who.RemoveActivatedAbility(ref id); Ability = ""; } return; }
            if (e != null && same) return;
            var t = Art; string text = t.Text + " (" + ParentObject.GetDisplayName(Stripped: true, Single: true) + ")";
            if (e == null)
            {
                id = who.AddActivatedAbility(t.Name, Command, "Spiritual Arsenal", Description: text, Icon: "*", AffectedByWillpower: false, TickPerTurn: true, AIDisable: true, Silent: true, UITileDefault: ConsoleLib.Console.Renderable.UITile(t.Tile));      // silent: the game would stop with a dialogue each time something is put on
                Ability = id == Guid.Empty ? "" : id.ToString();
                if (id != Guid.Empty && who.IsPlayer()) XRL.Messages.MessageQueue.AddPlayerMessage("{{W|" + ParentObject.GetDisplayName(Stripped: true, Single: true) + "}} wakes in your keeping. Its art: {{C|" + t.Name + "}}.");
                int left = Math.Max(Recovering, Settling); if (id != Guid.Empty && left > 0) who.CooldownActivatedAbility(id, left);
            }
        }
        static readonly string[] Stats = { "av", "AV", "dv", "DV", "ma", "MA", "heat", "HeatResistance", "cold", "ColdResistance", "electric", "ElectricResistance", "acid", "AcidResistance", "move", "MoveSpeed" };
        void Shift(GameObject who)
        {
            StatShifter.RemoveStatShifts(who); if (Share <= 0) return;
            foreach (var g in Def.Gifts)
            {
                int i = Array.IndexOf(Stats, g.Id), v = QebArsMath.Gift(g.Full, Share); if (i < 0 || i % 2 != 0) continue;
                StatShifter.SetStatShift(who, Stats[i + 1], g.Id == "move" ? -v : v);      // a LOWER move speed is faster
            }
        }
        int Gift(string id) { if (Share <= 0 || Def == null) return 0; foreach (var g in Def.Gifts) if (g.Id == id) return QebArsMath.Gift(g.Full, Share); return 0; }

        // ------------------------------------------------------------------ the art
        /// <summary>Why the art cannot be used now (null = it can, as far as the item and the keeper go; the aim is checked by the plan).</summary>
        public string Block(GameObject who)
        {
            string b = QebArs.Refusal(who); if (b != null) return b;
            var d = Def; if (d == null) return "Nothing answers from it.";
            if (Wearer != who) return "You must have it equipped.";
            int asked = QebArs.Asked(d); if (QebArs.Realm(who) < asked) return "It sleeps until you reach the " + QebCvMath.RealmNames[asked] + " realm.";
            if (Share <= 0) return "Your spirit already holds " + QebArs.AttuneMax(who) + " artifacts awake.";
            if (Settling > 0) return "It has not settled to you yet (" + Settling + " turns).";
            if (Recovering > 0) return "It has not recovered yet (" + Recovering + " turns).";
            var cv = who.GetPart<QebCultivation>(); double se = QebMa.StatsFor(who, Art).SE;
            if (cv.SE + 1e-9 < se) return "Not enough spiritual energy (" + (long)cv.SE + " of " + (long)se + ").";
            return ApexCombat.Alive(who) ? null : "You cannot act.";
        }
        public bool Use(GameObject who, Cell aim = null, bool interactive = true)
        {
            QebArs.Sync(who); var d = Def; string b = Block(who);
            if (b != null) { ApexCombat.Note(who, (d == null ? "The artifact" : d.Art) + ": " + b); return false; }
            return QebMa.Perform(who, Art, aim, interactive, "Item", s =>
            {
                ReadyAt = XRLCore.CurrentTurn + s.Cd; var id = AbilityId; if (id != Guid.Empty) who.CooldownActivatedAbility(id, s.Cd);
            }, null);
        }

        // ------------------------------------------------------------------ events
        public override bool WantEvent(int ID, int cascade)
        {
            return ID == EquippedEvent.ID || ID == UnequippedEvent.ID || ID == GetShortDescriptionEvent.ID || ID == CommandEvent.ID || ID == GetMaxCarriedWeightEvent.ID || ID == GetToHitModifierEvent.ID
                || ID == GetWeaponMeleePenetrationEvent.ID || ID == GetAttackerMeleePenetrationEvent.ID || base.WantEvent(ID, cascade);
        }
        public override bool HandleEvent(EquippedEvent E)
        {
            if (E.Actor != null) { WornSince = XRLCore.CurrentTurn; QebArs.Sync(E.Actor); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(UnequippedEvent E)
        {
            if (E.Actor != null) { try { Set(E.Actor, 0); } catch (Exception x) { MetricsManager.LogError("QebArtifact.Unequipped: " + x); } QebArs.Sync(E.Actor); }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(CommandEvent E)
        {
            if (E.Command != null && E.Command.StartsWith(QebArs.CommandPrefix, StringComparison.Ordinal) && E.Command == Command && E.Actor != null && E.Actor == Wearer)
            { try { Use(E.Actor); } catch (Exception x) { MetricsManager.LogError("QebArtifact.Command: " + x); } return false; }
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(GetMaxCarriedWeightEvent E) { int v = Gift("carry"); if (v > 0) E.Weight += v; return base.HandleEvent(E); }
        bool Own { get { return !ParentObject.HasPart<Armor>() && !ParentObject.HasPart<Shield>(); } }      // a weapon's edge is its own; worn pieces guide every blow (every native item has a MeleeWeapon part)
        public override bool HandleEvent(GetToHitModifierEvent E)
        {
            if (Share > 0 && !E.Missile && !E.Thrown && E.Checking == "Actor" && E.Weapon != null && E.Actor == Wearer && (!Own || E.Weapon == ParentObject)) E.Modifier += Gift("hit");
            return base.HandleEvent(E);
        }
        void Pierce(IMeleePenetrationEvent E) { int v = Gift("pen"); if (v > 0) { E.PenetrationBonus += v; E.MaxPenetrationBonus += v; } }
        public override bool HandleEvent(GetWeaponMeleePenetrationEvent E) { if (Share > 0 && Own && E.Weapon == ParentObject && E.Attacker == Wearer) Pierce(E); return base.HandleEvent(E); }
        public override bool HandleEvent(GetAttackerMeleePenetrationEvent E) { if (Share > 0 && !Own && E.Attacker == Wearer) Pierce(E); return base.HandleEvent(E); }
        public override bool HandleEvent(GetShortDescriptionEvent E) { try { E.Postfix.AppendRules(QebArsUi.Rules(this, The.Player)); } catch (Exception x) { MetricsManager.LogError("QebArtifact.Description: " + x); } return base.HandleEvent(E); }
    }

    /// <summary>A talisman paper: one art, used up when it goes off.</summary>
    [Serializable]
    public class QebTalisman : QebVersionedPart
    {
        protected override int CurrentVersion { get { return 1; } }
        public string Item = "";
        public const string Cmd = "QebArsTalisman";
        public QebArsItem Def { get { return QebArs.Model.Item(Item); } }

        public string Block(GameObject who)
        {
            string b = QebArs.Refusal(who); if (b != null) return b.Replace("wake it", "use it");
            var d = Def; if (d == null) return "The ink has faded.";
            int asked = QebArs.Asked(d); if (QebArs.Realm(who) < asked) return "The ink does not answer below the " + QebCvMath.RealmNames[asked] + " realm.";
            var u = who.GetPart<QebArsenalUser>(); long left = u == null ? 0 : u.TalismanReadyAt - XRLCore.CurrentTurn; if (left > 0) return "The ash of the last talisman still hangs around you (" + left + " turns).";
            double se = QebMa.StatsFor(who, QebArs.TechOf(d, 0, 0)).SE; var cv = who.GetPart<QebCultivation>();
            if (cv.SE + 1e-9 < se) return "Not enough spiritual energy (" + (long)cv.SE + " of " + (long)se + ").";
            return ApexCombat.Alive(who) ? null : "You cannot act.";
        }
        public bool Use(GameObject who, Cell aim = null, bool interactive = true)
        {
            var d = Def; string b = Block(who);
            if (b != null) { ApexCombat.Note(who, (d == null ? "The talisman" : d.Name) + ": " + b); return false; }
            return QebMa.Perform(who, QebArs.TechOf(d, 0, 0), aim, interactive, "Item", s =>
            {
                who.RequirePart<QebArsenalUser>().TalismanReadyAt = XRLCore.CurrentTurn + QebArs.R.TalismanGap;
                var one = ParentObject; one.SplitFromStack(); one.Obliterate();
            }, null);
        }
        public override bool WantEvent(int ID, int cascade) { return ID == GetInventoryActionsEvent.ID || ID == InventoryActionEvent.ID || ID == GetShortDescriptionEvent.ID || base.WantEvent(ID, cascade); }
        public override bool HandleEvent(GetInventoryActionsEvent E)
        {
            if (E.Actor != null && E.Actor.IsCreature)
#if VERSION_1_0
                E.AddAction("QebArsTalisman", "burn talisman", Cmd, Key: 'b', FireOnActor: false);
#else
                E.AddAction(new InventoryAction { Name = "QebArsTalisman", Display = "burn talisman", Command = Cmd, Key = 'b', AsMinEvent = true });
#endif
            return base.HandleEvent(E);
        }
        public override bool HandleEvent(InventoryActionEvent E)
        {
            if (E.Command != Cmd) return base.HandleEvent(E);
            E.RequestInterfaceExit(); Use(E.Actor); return false;
        }
        public override bool HandleEvent(GetShortDescriptionEvent E) { try { E.Postfix.AppendRules(QebArsUi.Rules(this, The.Player)); } catch (Exception x) { MetricsManager.LogError("QebTalisman.Description: " + x); } return base.HandleEvent(E); }
    }

    /// <summary>What a user of talismans carries on their own body (added by the first talisman).</summary>
    [Serializable]
    public class QebArsenalUser : QebVersionedPart
    {
        protected override int CurrentVersion { get { return 1; } }
        public long TalismanReadyAt;
    }
}
