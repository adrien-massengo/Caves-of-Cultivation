using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using XRL;
using XRL.Rules;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;
using XRL.World.Parts.Skill;
using XRL.World.Skills;

// v0.5.6 look information (Options > Caves of Cultivation, section Interface and Information):
//   OptionQebExplainPowers (checkbox, default Yes): a creature's mutations and skills with the game's own text.
//   OptionQebLookStats ("With scanning" / "Always" / "Off"): a creature's key statistics.
// Original implementation, no Harmony, no saved state. MIT licence like the rest of the mod.
//
// Hook (VERIFIED_LOCAL, game build 2.0.211.58 decompile):
//   * Description.GetShortDescription(AsIfKnown, NoConfusion, Context): a confused player gets "???" and nothing
//     else; epistemic status 0/1 uses GetUnknownShortDescriptionEvent + OwnerGetUnknownShortDescriptionEvent (this
//     feature does not handle those, so unidentified things never get a block); a known object uses
//     GetShortDescriptionEvent + OwnerGetShortDescriptionEvent. Description.GetDescription(E, OE) calls
//     E.Process(ParentObject) then OE.Process(IComponent<GameObject>.ThePlayer, E) and joins Prefix, Base, Infix and
//     Postfix with newlines. Description.GetLongDescription(SB) starts with Short and is what
//     Look.GenerateTooltipInformation shows (built on the game thread via gameQueue.executeAsync for hover tooltips).
//   * IShortDescriptionEvent.Process(Handler, ParentEvent): if Handler.WantEvent(ID) the parent's fields (Object,
//     Base, Prefix, Infix, Postfix, Context, AsIfKnown) are copied in, Handler.HandleEvent(this) runs, and the
//     builders are copied back in the finally block. So text appended to E.Postfix here appears after the base
//     description. GameObject.WantEvent is true for an ID in RegisteredEvents; the handler is registered transiently
//     on the player body by QebPlayerHook (QebXpPolicy.cs), XRL.IEventHandler.HandleEvent(OwnerGetShortDescriptionEvent).
//   * Description.GetLongDescription hides physical features and equipment for objects with the "HideCon" property;
//     this feature adds nothing to such objects either.
// Data (VERIFIED_LOCAL): Mutations.MutationList (List<BaseMutation>); BaseMutation.GetDisplayName(bool),
//   GetUIDisplayLevel(), ShouldShowLevel(), GetDescription() (default "<description>" when no template),
//   GetMutationEntry() (MutationEntry : IPartEntry, Hidden). Skills.SkillList (List<BaseSkill>); BaseSkill.DisplayName,
//   Entry (IBaseSkillEntry : IPartEntry: Name, Description, Hidden, GetFormattedDescription()); SkillEntry / PowerEntry.
//   Stats: GameObject.GetStat(name).Value, hitpoints / baseHitpoints ("Hitpoints"), Stats.GetCombatAV/DV/MA (the
//   values the game uses in combat), stat names Strength, Agility, Toughness, Intelligence, Willpower, Ego,
//   HeatResistance, ColdResistance, AcidResistance, ElectricResistance (Statistic). Scanning.GetScanTypeFor(obj),
//   Scanning.HasScanningFor(who, Scan) (int property Bio/Tech/StructureScannerEquipped > 0; the game's own
//   GetScanEpistemicStatus also accepts techscanning for Structure). GameObject.IsPlayerLed().
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    public static class QebLookInfo
    {
        sealed class Handler : IEventHandler
        {
            public bool HandleEvent(OwnerGetShortDescriptionEvent E) { QebLookInfo.OnDescribe(E); return true; }
        }

        const int MaxMutations = 8, MaxSkills = 6, SentenceChars = 90;
        static readonly Handler handler = new Handler();
        static readonly StringBuilder block = new StringBuilder(512);
        static readonly string[] Attributes = { "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego" };
        static readonly string[] AttributeLabels = { "Str", "Agi", "Tou", "Int", "Wil", "Ego" };
        static readonly string[] Resists = { "HeatResistance", "ColdResistance", "AcidResistance", "ElectricResistance" };
        static readonly string[] ResistLabels = { "{{R|heat}}", "{{C|cold}}", "{{G|acid}}", "{{B|elec}}" };
        static bool faulted, startLogged;

        // Diagnostics (read by the test controller; never saved).
        public static int Appended;
        public static string LastBlock = "";

        [ModSensitiveCacheInit]
        public static void Init()
        {
            Appended = 0; LastBlock = ""; faulted = false;
            QebPlayerHook.Add(handler, OwnerGetShortDescriptionEvent.ID, Wanted);
            if (!startLogged) { startLogged = true; MetricsManager.LogInfo("QEB look info: creature powers and key stats hook ready."); }
        }

        static bool ExplainOn { get { return QebPresentationOptions.ExplainPowersOn && !QebCompat.StepAsideExplainPowers; } }
        static QebPresentationOptions.StatsMode StatsMode
        {
            get
            {
                QebPresentationOptions.StatsMode m = QebPresentationOptions.LookStatsMode;
                return m != QebPresentationOptions.StatsMode.Off && QebCompat.StepAsideLookStats ? QebPresentationOptions.StatsMode.Off : m;
            }
        }
        static bool Wanted() { return !faulted && (QebPresentationOptions.ExplainPowersOn || QebPresentationOptions.LookStatsMode != QebPresentationOptions.StatsMode.Off); }

        static void OnDescribe(OwnerGetShortDescriptionEvent E)
        {
            if (faulted || E == null) return;
            try
            {
                bool explain = ExplainOn;
                QebPresentationOptions.StatsMode mode = StatsMode;
                if (!explain && mode == QebPresentationOptions.StatsMode.Off) return;
                GameObject o = E.Object;
                GameObject player = The.Player;
                if (o == null || player == null || ReferenceEquals(o, player) || o.IsPlayer() || o.Brain == null) return;
                if (o.HasProperty("HideCon")) return;
                bool stats = mode == QebPresentationOptions.StatsMode.Always || (mode == QebPresentationOptions.StatsMode.WithScanning && Scanned(player, o));
                block.Length = 0;
                if (stats) AppendStats(o);
                if (explain) AppendPowers(o);
                if (explain) { string npc = QebNpcCombat.Describe(o); if (npc != null) { if (block.Length > 0) block.Append('\n'); block.Append(npc); } }   // v0.6.3: perceivable techniques only
                if (block.Length == 0) return;
                if (E.Postfix.Length > 0 && E.Postfix[E.Postfix.Length - 1] != '\n') E.Postfix.Append('\n');
                E.Postfix.Append('\n').Append(block);
                Appended++;
                LastBlock = block.ToString();
            }
            catch (Exception x)
            {
                faulted = true;
                MetricsManager.LogWarning("QEB look info: disabled for this session after an error: " + x);
            }
        }

        // "With scanning": the player's own scanning covers the creature, or it follows the player.
        static bool Scanned(GameObject player, GameObject o)
        {
            if (o.IsPlayerLed()) return true;
            Scanning.Scan scan = Scanning.GetScanTypeFor(o);
            if (scan == Scanning.Scan.Unscannable) return false;
            if (Scanning.HasScanningFor(player, scan)) return true;
            return scan == Scanning.Scan.Structure && Scanning.HasScanningFor(player, Scanning.Scan.Tech);
        }

        static void AppendStats(GameObject o)
        {
            Statistic level = o.GetStat("Level");
            bool any = false;
            if (level != null) { block.Append("{{K|Level}} {{W|").Append(level.Value).Append("}}"); any = true; }
            if (o.HasStat("Hitpoints"))
            {
                int hp = o.hitpoints, max = o.baseHitpoints;
                string c = max <= 0 ? "y" : hp * 3 >= max * 2 ? "G" : hp * 3 >= max ? "W" : "R";
                Sep(ref any).Append("{{K|HP}} {{").Append(c).Append('|').Append(hp).Append("}}{{K|/").Append(max).Append("}}");
            }
            if (o.HasStat("AV")) Sep(ref any).Append("{{K|AV}} {{c|").Append(Stats.GetCombatAV(o)).Append("}}");
            if (o.HasStat("DV")) Sep(ref any).Append("{{K|DV}} {{c|").Append(Stats.GetCombatDV(o)).Append("}}");
            if (o.HasStat("MA")) Sep(ref any).Append("{{K|MA}} {{c|").Append(Stats.GetCombatMA(o)).Append("}}");
            Line(ref any);
            for (int i = 0; i < Attributes.Length; i++)
            {
                Statistic s = o.GetStat(Attributes[i]);
                if (s != null) Sep(ref any).Append("{{K|").Append(AttributeLabels[i]).Append("}} {{y|").Append(s.Value).Append("}}");
            }
            Line(ref any);
            for (int i = 0; i < Resists.Length; i++)
            {
                Statistic s = o.GetStat(Resists[i]);
                if (s == null) continue;
                if (!any) block.Append("{{K|Resist}} ");
                Sep(ref any).Append(ResistLabels[i]).Append(' ').Append(s.Value);
            }
            Line(ref any);
        }

        static StringBuilder Sep(ref bool any)
        {
            if (any) block.Append("  ");
            any = true;
            return block;
        }
        static void Line(ref bool any) { if (any) block.Append('\n'); any = false; }

        static void AppendPowers(GameObject o)
        {
            Mutations mutations = o.GetPart<Mutations>();
            if (mutations != null && mutations.MutationList != null && mutations.MutationList.Count > 0)
            {
                int shown = 0, more = 0;
                List<BaseMutation> list = mutations.MutationList;
                for (int i = 0; i < list.Count; i++)
                {
                    BaseMutation m = list[i];
                    if (m == null || Hidden(m)) continue;
                    if (shown >= MaxMutations) { more++; continue; }
                    string name = null, text = null; int lvl = 0; bool showLevel = false;
#if VERSION_1_0
                    try { name = m.GetDisplayName(true); lvl = m.GetUIDisplayLevel(); showLevel = m.ShouldShowLevel(); } catch (Exception) { }
#else
                    // v0.6.1.5 (game 2.0.213): GetUIDisplayLevel was removed; the native status screen and mutation
                    // tooltip (XRL.UI.StatusScreen, BaseMutation tooltip data) print BaseMutation.Level.
                    try { name = m.GetDisplayName(true); lvl = m.Level; showLevel = m.ShouldShowLevel(); } catch (Exception) { }
#endif
                    if (string.IsNullOrEmpty(name)) continue;
                    try { text = Sentence(m.GetDescription()); } catch (Exception) { }
                    if (shown == 0) block.Append("{{K|Mutations}}\n");
                    block.Append(" {{M|").Append(name).Append("}}");
                    if (showLevel) block.Append(" {{K|lv}} ").Append(lvl);
                    if (text != null) block.Append(" {{K|-}} {{y|").Append(text).Append("}}");
                    block.Append('\n');
                    shown++;
                }
                if (more > 0) block.Append(" {{K|+").Append(more).Append(" more}}\n");
            }
            Skills skills = o.GetPart<Skills>();
            if (skills != null && skills.SkillList != null && skills.SkillList.Count > 0)
            {
                int shown = 0, more = 0;
                List<BaseSkill> list = skills.SkillList;
                for (int i = 0; i < list.Count; i++)
                {
                    BaseSkill s = list[i];
                    if (s == null) continue;
                    IBaseSkillEntry entry = null;
                    try { entry = s.Entry; } catch (Exception) { }
                    if (entry != null && entry.Hidden) continue;
                    if (shown >= MaxSkills) { more++; continue; }
                    string name = null, text = null;
                    try { name = s.DisplayName; } catch (Exception) { }
                    if (string.IsNullOrEmpty(name)) continue;
                    if (entry != null)
                    {
                        try { text = Sentence(entry.GetFormattedDescription()); } catch (Exception) { text = Sentence(entry.Description); }
                    }
                    if (shown == 0) block.Append("{{K|Skills}}\n");
                    block.Append(" {{C|").Append(name).Append("}}");
                    if (entry is SkillEntry) block.Append(" {{K|(skill)}}");
                    if (text != null) block.Append(" {{K|-}} {{y|").Append(text).Append("}}");
                    block.Append('\n');
                    shown++;
                }
                if (more > 0) block.Append(" {{K|+").Append(more).Append(" more}}\n");
            }
            // Trim the final newline: the game joins description parts with its own newlines.
            if (block.Length > 0 && block[block.Length - 1] == '\n') block.Length--;
        }

        static bool Hidden(BaseMutation m)
        {
            try { MutationEntry e = m.GetMutationEntry(); return e != null && e.Hidden; }
            catch (Exception) { return false; }
        }

        // The first sentence (or line) of the game's own text, formatting removed, at most SentenceChars characters.
        // Placeholders the game prints when no text exists ("<description>") give nothing.
        internal static string Sentence(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            s = ColorUtility.StripFormatting(s).Trim();
            if (s.Length == 0 || s[0] == '<') return null;
            int end = s.Length;
            int nl = s.IndexOf('\n'); if (nl > 0 && nl < end) end = nl;
            for (int i = 0; i < end - 1; i++)
            {
                char c = s[i];
                if ((c == '.' || c == '!' || c == '?') && char.IsWhiteSpace(s[i + 1])) { end = i + 1; break; }
            }
            s = s.Substring(0, end).Trim();
            if (s.Length > SentenceChars)
            {
                int cut = s.LastIndexOf(' ', SentenceChars - 3);
                s = s.Substring(0, cut > SentenceChars / 2 ? cut : SentenceChars - 3).TrimEnd(',', ';', ':', ' ') + "...";
            }
            return s.Length == 0 ? null : s;
        }
    }
}
