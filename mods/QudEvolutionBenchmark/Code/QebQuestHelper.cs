using System;
using System.Collections.Generic;
using System.Text;
using ConsoleLib.Console;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;

// v0.5.7 quest helper (Options > Caves of Cultivation, section Interface and Information > OptionQebQuestHelper,
// default Yes): the player picks up to three active quests to track; a compact panel shows them during ordinary
// play with their objectives exactly as the game's own quest log shows them. Original implementation, no Harmony.
// MIT licence like the rest of the mod. This file: the model, persistence, game-thread refresh and the quest list
// popup. QebQuestHelperUi.cs: the Unity panel and the Quests page of the character sheet.
//
// Game symbols relied on (VERIFIED_LOCAL, game build 2.0.211.58 decompile, <private build cache>):
//   * XRL.XRLGame: Quests / FinishedQuests (StringMap<Quest>; FinishQuest keeps the quest in Quests with
//     Quest.Finished = true and adds it to FinishedQuests; FailQuest removes it from Quests and adds it to
//     FinishedQuests with Finished false), GetStringGameState(key, default) / SetStringGameState /
//     RemoveStringGameState over the per-game StringGameState dictionary, which XRLGame's save writes
//     (Writer.Write(StringGameState), after checkval 666666) and LoadGame reads back; CreateNewGame starts it empty.
//     GameID (QudGameBootModule: Guid per new game).
//   * XRL.World.Quest: ID, Name, Finished, StepsByID (Dictionary<string, QuestStep>).
//   * XRL.World.QuestStep: Name, Text, Ordinal, Flags; Finished, Failed, Hidden, Optional.
//   * XRL.UI.QuestLog.GetLinesForQuest(Quest, IncludeTitle, Clip, ClipWidth): the game's own rendering of a quest
//     (used verbatim in the popup). Its rules are mirrored by the panel: steps ordered by Ordinal (stable), Hidden
//     steps skipped, Optional steps prefixed "Optional: ", failed / finished / open marks.
//   * Qud.UI.QuestsStatusScreen.UpdateViewFromData lists QuestsAPI.allQuests() where !quest.Finished: "active".
//   * XRLCore.RegisterAfterRenderCallback (game thread, no remove API: one per assembly, owner token below),
//     QebPlayerHook (QebXpPolicy.cs: begin-player-turn listeners and transient player event handlers).
//   * Unknown Adventure-layer commands reach CommandEvent.Send(The.Player, command) (XRLCore player loop, default
//     branch; also "Command:<id>" mouse events from Keyboard.PushCommand). AbilityManager.IsWorldMapUsable is true
//     for commands that are not abilities, so the list also opens on the world map.
//   * Popup.PickOption / Popup.Show (game thread, blocking), Keyboard.PushCommand("CmdQuests") (the game's own
//     "Open quests" command).
// Information boundary: only quests in the player's quest log and only their non-Hidden steps are ever read for
// display; no location, map note, direction or quest-giver zone is used; nothing in a quest is ever written.
namespace QudEvolutionBenchmark
{
    [HasModSensitiveStaticCache]
    [HasGameBasedStaticCache]
    public static class QebQuestHelper
    {
        public const int MaxTracked = 3;
        public const int NoticeTurns = 15;
        public const string StateKey = "QebQuestHelper.Tracked";
        public const string ViewKey = "QebQuestHelper.View";
        public const string ListCommand = "QebQuestHelperList";
        public const string ViewCommand = "QebQuestHelperView";
        public const string TrackCommand = "QebQuestHelperTrack";
        const string OwnerKey = "QEB.v057.QuestHelper.Owner";
        const int RenderCheckMs = 250, MaxStepText = 240;
        const char Separator = '\n';

        static readonly object Token = new object();
        static readonly object gate = new object();

        // ---- model (under gate; written by the game thread, and by the UI thread from the Quests page) ----
        static readonly List<string> tracked = new List<string>(MaxTracked);
        static bool expanded;
        static XRLGame loadedGame;
        static string loadedGameId;
        static bool persistDirty, contentDirty;
        static volatile string[] snapshot = new string[0];
        static int modelVersion;

        // ---- published to the UI thread (under gate) ----
        static string pubRtf = "";
        static int pubSerial;
        static bool pubVisible, pubExpanded;

        // ---- game thread only ----
        sealed class Notice { public string Markup; public int TurnsLeft; }
        static readonly List<Notice> notices = new List<Notice>(4);
        static readonly string[] work = new string[MaxTracked];
        static readonly List<QuestStep> steps = new List<QuestStep>(16);
        static readonly StringBuilder sb = new StringBuilder(1024);
        static int lastSig, renderStamp = -1;
        internal static readonly QebLatch Latch = new QebLatch("the quest helper");
        static bool sigValid, startLogged;
        static string lastMarkup = "";

        sealed class Handler : IEventHandler
        {
            public bool HandleEvent(CommandEvent E) { QebQuestHelper.OnCommand(E); Latch.Good(QebLatch.Event); return true; }
        }
        static readonly Handler handler = new Handler();

        // ---- diagnostics (read by the test controller by reflection; never saved) ----
        public static int RefreshCount, SignatureChecks, Persisted, CommandCount, Loads;
        public static string LastText = "", LastEvent = "none";

        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                QebFrame.Add("quest helper", AfterRender, false, Latch);
                QebPlayerHook.OnTurn(Turn, Latch);
                QebPlayerHook.Add(handler, PooledEvent<CommandEvent>.ID, Wanted, Latch);
                ResetModel();
                if (!startLogged) { startLogged = true; MetricsManager.LogInfo("QEB quest helper: ready (option " + QebPresentationOptions.QuestHelper + ")."); }
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB quest helper: start-up failed: " + x.Message); }
        }

        // New game or load: forget everything that belonged to the previous game. Nothing is written here.
        [GameBasedCacheInit]
        public static void GameReset()
        {
            try { ResetModel(); } catch (Exception) { }
        }

        static void ResetModel()
        {
            lock (gate)
            {
                tracked.Clear(); expanded = false; loadedGame = null; loadedGameId = null;
                persistDirty = false; contentDirty = false; snapshot = new string[0]; modelVersion++;
            }
            notices.Clear(); sigValid = false;
            Publish("");
        }

        static bool IsOwner { get { return ReferenceEquals(AppDomain.CurrentDomain.GetData(OwnerKey), Token); } }

        /// <summary>Option on and not replaced by Bright Qud's quest banner.</summary>
        public static bool On { get { return QebPresentationOptions.QuestHelperOn && !QebCompat.StepAsideQuestHelper; } }

        static bool Wanted() { return IsOwner && On; }

        // ================================================================== public API (game thread unless noted)

        /// <summary>IDs of the tracked quests in tracking order, joined by '|'. Any thread.</summary>
        public static string TrackedIds { get { return string.Join("|", snapshot); } }
        public static int TrackedCount { get { return snapshot.Length; } }
        public static bool Expanded { get { lock (gate) return expanded; } }
        public static int ModelVersion { get { lock (gate) return modelVersion; } }

        /// <summary>Any thread: whether a quest ID is currently tracked (reads an immutable snapshot).</summary>
        public static bool IsTracked(string questId)
        {
            if (questId == null) return false;
            string[] s = snapshot;
            for (int i = 0; i < s.Length; i++) if (s[i] == questId) return true;
            return false;
        }

        /// <summary>Tracks an active quest of the player's quest log. Game thread. Returns false when the quest is not
        /// active, already tracked, or the helper is off. A fourth quest replaces the oldest tracked one.</summary>
        public static bool Track(string questId)
        {
            if (!On || !EnsureLoaded()) return false;
            Quest q;
            if (questId == null || !The.Game.Quests.TryGetValue(questId, out q) || q == null || q.Finished) return false;
            bool done;
            lock (gate) done = AddLocked(questId);
            if (done) LastEvent = "track " + questId;
            return done;
        }

        /// <summary>Stops tracking a quest. Game thread.</summary>
        public static bool Untrack(string questId)
        {
            if (!On || !EnsureLoaded()) return false;
            bool done;
            lock (gate) done = RemoveLocked(questId);
            if (done) LastEvent = "untrack " + questId;
            return done;
        }

        /// <summary>Compact (names and the first open objective) or expanded (every visible objective). Game thread.</summary>
        public static void SetExpanded(bool value)
        {
            if (!On || !EnsureLoaded()) return;
            lock (gate)
            {
                if (expanded == value) return;
                expanded = value; persistDirty = true; contentDirty = true; modelVersion++;
            }
            LastEvent = value ? "view expanded" : "view compact";
        }

        // UI thread (Quests page of the character sheet; the game thread is blocked in Screens.Show meanwhile).
        // Changes only the in-memory model of the game that is already loaded; it is written to the game's state on
        // the next game-thread refresh (after-render callback), before the player can act or save.
        internal static bool ToggleFromQuestsPage(string questId)
        {
            if (questId == null) return false;
            lock (gate)
            {
                if (loadedGame == null || !ReferenceEquals(loadedGame, The.Game)) return false;
                if (tracked.Contains(questId)) RemoveLocked(questId); else AddLocked(questId);
            }
            LastEvent = "quests page toggle " + questId;
            return true;
        }

        internal static void ReadPublished(out string rtf, out int serial, out bool visible, out bool isExpanded)
        {
            lock (gate) { rtf = pubRtf; serial = pubSerial; visible = pubVisible; isExpanded = pubExpanded; }
        }

        static bool AddLocked(string id)
        {
            if (tracked.Contains(id)) return false;
            if (tracked.Count >= MaxTracked) tracked.RemoveAt(0);
            tracked.Add(id);
            ChangedLocked();
            return true;
        }

        static bool RemoveLocked(string id)
        {
            if (!tracked.Remove(id)) return false;
            ChangedLocked();
            return true;
        }

        static void ChangedLocked()
        {
            persistDirty = true; contentDirty = true; modelVersion++;
            snapshot = tracked.ToArray();
        }

        // ================================================================== game thread: loading and saving

        // Reads the tracked list of the CURRENT game from its own state the first time it is needed after a new game
        // or a load (object or GameID changed). Option off: never called.
        static bool EnsureLoaded()
        {
            XRLGame g = The.Game;
            if (g == null || The.Player == null) return false;
            string gid = g.GameID;
            lock (gate)
            {
                if (ReferenceEquals(g, loadedGame) && gid == loadedGameId) return true;
                tracked.Clear();
                string raw = g.GetStringGameState(StateKey, "");
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] parts = raw.Split(Separator);
                    for (int i = 0; i < parts.Length && tracked.Count < MaxTracked; i++)
                        if (parts[i].Length > 0 && !tracked.Contains(parts[i])) tracked.Add(parts[i]);
                }
                expanded = g.GetStringGameState(ViewKey, "") == "expanded";
                loadedGame = g; loadedGameId = gid;
                persistDirty = false; contentDirty = true; modelVersion++;
                snapshot = tracked.ToArray();
            }
            notices.Clear(); sigValid = false; Loads++;
            return true;
        }

        // Writes the model into the game that it was read from (never into another game). Only after a change.
        static void Flush()
        {
            XRLGame g; string value; bool exp;
            lock (gate)
            {
                if (!persistDirty) return;
                persistDirty = false;
                g = loadedGame; value = string.Join(Separator.ToString(), tracked); exp = expanded;
            }
            if (g == null || !ReferenceEquals(g, The.Game)) return;
            if (value.Length == 0) g.RemoveStringGameState(StateKey); else g.SetStringGameState(StateKey, value);
            if (exp) g.SetStringGameState(ViewKey, "expanded"); else g.RemoveStringGameState(ViewKey);
            Persisted++;
        }

        // Option switched off (or Bright Qud took over): hide, forget the in-memory copy. A change requested while it
        // was on is still written first; nothing else is read or written while it stays off.
        static void Unload()
        {
            Flush();
            lock (gate)
            {
                tracked.Clear(); loadedGame = null; loadedGameId = null; contentDirty = false;
                snapshot = new string[0]; modelVersion++;
            }
            notices.Clear(); sigValid = false;
            Publish("");
        }

        // ================================================================== game thread: refresh

        static void AfterRender(XRLCore core, ScreenBuffer buffer)
        {
            if (Latch.Off || !IsOwner) return;
            int now = Environment.TickCount;
            if (renderStamp != -1 && unchecked(now - renderStamp) < RenderCheckMs) return;
            renderStamp = now;
            try
            {
                if (!On) { if (loadedGame != null || pubVisible) Unload(); return; }
                if (!EnsureLoaded()) return;
                Flush();
                Refresh();
            }
            catch (Exception x) { Fault(x, QebLatch.Frame); }
        }

        static void Turn()
        {
            if (Latch.Off || !IsOwner) return;
            try
            {
                if (!On) { if (loadedGame != null || pubVisible) Unload(); return; }
                if (!EnsureLoaded()) return;
                bool expired = false;
                for (int i = notices.Count - 1; i >= 0; i--)
                    if (--notices[i].TurnsLeft <= 0) { notices.RemoveAt(i); expired = true; }
                if (expired) lock (gate) contentDirty = true;
                Flush();
                Refresh();
            }
            catch (Exception x) { Fault(x, QebLatch.Turn); }
        }

        static void Fault(Exception x, int path)
        {
            sigValid = false; try { Publish(""); } catch (Exception) { }   // the next good refresh shows the text again
            Latch.Hit(x, path);
        }

        // Cheap: at most three dictionary lookups and their steps (no allocation unless something changed).
        static void Refresh()
        {
            int n; bool dirty, exp;
            lock (gate)
            {
                n = tracked.Count;
                for (int i = 0; i < n; i++) work[i] = tracked[i];
                dirty = contentDirty; contentDirty = false; exp = expanded;
            }
            if (n == 0 && notices.Count == 0) { Publish(""); return; }
            XRLGame g = The.Game;
            if (CheckEnded(g, n)) { Refresh(); return; }   // a tracked quest ended: dropped, notice added, rebuilt once
            SignatureChecks++;
            int sig = Signature(g, n) * 31 + (exp ? 1 : 0);
            sig = sig * 31 + notices.Count;
            if (!dirty && sigValid && sig == lastSig) return;
            lastSig = sig; sigValid = true;
            Publish(Build(g, n, exp));
        }

        // A tracked quest that is no longer active is dropped from tracking and shown briefly as complete / failed.
        static bool CheckEnded(XRLGame g, int n)
        {
            for (int i = 0; i < n; i++)
            {
                string id = work[i];
                Quest q;
                if (g.Quests.TryGetValue(id, out q) && q != null && !q.Finished) continue;
                string markup;
                if (q != null && q.Finished) markup = "{{G|[x]}} {{W|" + q.Name + "}} {{G|- complete}}";
                else if (g.FinishedQuests.TryGetValue(id, out q) && q != null)
                    markup = q.Finished ? "{{G|[x]}} {{W|" + q.Name + "}} {{G|- complete}}" : "{{R|[!]}} {{W|" + q.Name + "}} {{R|- failed}}";
                else markup = "{{y|[?]}} {{W|" + id + "}} {{y|- no longer in your quest log}}";
                lock (gate) RemoveLocked(id);
                notices.Add(new Notice { Markup = markup, TurnsLeft = NoticeTurns });
                while (notices.Count > MaxTracked) notices.RemoveAt(0);
                LastEvent = "ended " + id;
                return true;
            }
            return false;
        }

        static int Signature(XRLGame g, int n)
        {
            int h = 17;
            for (int i = 0; i < n; i++)
            {
                Quest q;
                if (!g.Quests.TryGetValue(work[i], out q) || q == null) { h = h * 31 + 1; continue; }
                h = h * 31 + (q.Name != null ? q.Name.GetHashCode() : 0);
                Dictionary<string, QuestStep> d = q.StepsByID;
                if (d == null) continue;
                h = h * 31 + d.Count;
                foreach (KeyValuePair<string, QuestStep> kv in d)
                {
                    QuestStep s = kv.Value;
                    if (s == null) continue;
                    h = h * 31 + s.Flags;
                    h = h * 31 + s.Ordinal;
                    h = h * 31 + (s.Name != null ? s.Name.GetHashCode() : 0);
                    h = h * 31 + (s.Text != null ? s.Text.GetHashCode() : 0);
                }
            }
            return h;
        }

        // The steps the quest log shows (QuestLog.GetLinesForQuest): not Hidden, ordered by Ordinal (stable).
        static void VisibleSteps(Quest q)
        {
            steps.Clear();
            Dictionary<string, QuestStep> d = q.StepsByID;
            if (d == null) return;
            foreach (KeyValuePair<string, QuestStep> kv in d)
            {
                QuestStep s = kv.Value;
                if (s == null || s.Hidden) continue;
                int j = steps.Count;
                steps.Add(s);
                while (j > 0 && steps[j - 1].Ordinal > s.Ordinal) { steps[j] = steps[j - 1]; j--; }
                steps[j] = s;
            }
        }

        static bool IsOpen(QuestStep s) { return !s.Finished && !s.Failed; }

        // First open objective in quest-log order (a required one before an optional one). Null when none.
        static QuestStep FirstOpen()
        {
            for (int i = 0; i < steps.Count; i++) if (IsOpen(steps[i]) && !steps[i].Optional) return steps[i];
            for (int i = 0; i < steps.Count; i++) if (IsOpen(steps[i])) return steps[i];
            return null;
        }

        static string StepName(QuestStep s) { return (s.Optional ? "Optional: " : "") + s.Name; }

        static string Build(XRLGame g, int n, bool exp)
        {
            sb.Length = 0;
            for (int i = 0; i < notices.Count; i++) { if (sb.Length > 0) sb.Append('\n'); sb.Append(notices[i].Markup); }
            for (int i = 0; i < n; i++)
            {
                Quest q;
                if (!g.Quests.TryGetValue(work[i], out q) || q == null) continue;
                VisibleSteps(q);
                int done = 0;
                for (int k = 0; k < steps.Count; k++) if (steps[k].Finished) done++;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("{{W|").Append(q.Name).Append("}}");
                if (steps.Count > 0) sb.Append(" {{y|(").Append(done).Append('/').Append(steps.Count).Append(" done)}}");
                if (!exp)
                {
                    QuestStep s = FirstOpen();
                    sb.Append('\n');
                    if (s != null) sb.Append("[ ] <indent=2.6em>{{Y|").Append(StepName(s)).Append("}}</indent>");
                    else sb.Append("<indent=2.6em>{{y|No open objective in your quest log.}}</indent>");
                    continue;
                }
                // Every visible objective with its state; the description only for the next open one (the
                // quest log's own text), so three tracked quests still fit in the panel's height.
                QuestStep next = FirstOpen();
                for (int k = 0; k < steps.Count; k++)
                {
                    QuestStep s = steps[k];
                    sb.Append('\n');
                    if (s.Failed) sb.Append("{{R|[!]}} <indent=2.6em>{{y|").Append(StepName(s)).Append("}} {{R|(failed)}}</indent>");
                    else if (s.Finished) sb.Append("{{G|[x]}} <indent=2.6em>{{y|").Append(StepName(s)).Append("}}</indent>");
                    else
                    {
                        sb.Append("[ ] <indent=2.6em>{{Y|").Append(StepName(s)).Append("}}</indent>");
                        string text = s == next ? StepText(s.Text) : "";
                        if (text.Length > 0) sb.Append("\n<indent=2.6em>{{y|").Append(text).Append("}}</indent>");
                    }
                }
                if (steps.Count == 0) sb.Append("\n<indent=2.6em>{{y|No objective shown in your quest log.}}</indent>");
            }
            return sb.ToString();
        }

        static string StepText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Trim();
            if (text.Length <= MaxStepText) return text;
            // Too long: plain text (no markup cut in half), shortened at a word boundary.
            text = ColorUtility.StripFormatting(text).Trim();
            if (text.Length <= MaxStepText) return text;
            int cut = text.LastIndexOf(' ', MaxStepText - 3);
            return text.Substring(0, cut > MaxStepText / 2 ? cut : MaxStepText - 3) + "...";
        }

        static void Publish(string markup)
        {
            if (markup == lastMarkup) return;
            lastMarkup = markup;
            string rtf = markup.Length == 0 ? "" : Qud.UI.RTF.FormatToRTF(markup);
            LastText = markup.Length == 0 ? "" : StripTags(ColorUtility.StripFormatting(markup));
            bool exp;
            lock (gate)
            {
                exp = expanded;
                pubRtf = rtf; pubVisible = markup.Length > 0; pubExpanded = exp; pubSerial++;
            }
            RefreshCount++;
        }

        internal static string StripTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var b = new StringBuilder(s.Length);
            bool tag = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<') { tag = true; continue; }
                if (c == '>' && tag) { tag = false; continue; }
                if (!tag) b.Append(c);
            }
            return b.ToString();
        }

        // ================================================================== commands and the quest list popup

        static void OnCommand(CommandEvent E)
        {
            if (E == null || Latch.Off || !IsOwner) return;
            string cmd = E.Command;
            if (cmd != ListCommand && cmd != ViewCommand) return;
            CommandCount++;
            try
            {
                if (!On || !EnsureLoaded()) return;
                if (cmd == ViewCommand) SetExpanded(!Expanded);
                else OpenList();
                Flush();
                Refresh();
            }
            catch (Exception x) { Fault(x, QebLatch.Event); }
        }

        static string KeyHint(string command)
        {
            try
            {
                string key = ControlManager.getCommandInputDescription(command, false);
                return string.IsNullOrEmpty(key) ? "" : ColorUtility.StripFormatting(key).Replace("Control", "Ctrl");
            }
            catch (Exception) { return ""; }
        }

        static string QuestName(string id)
        {
            Quest q;
            return The.Game.Quests.TryGetValue(id, out q) && q != null ? q.Name : id;
        }

        /// <summary>The quest list (game thread): every active quest of the quest log, tracked ones first.</summary>
        public static void OpenList()
        {
            if (!On || !EnsureLoaded()) return;
            XRLGame g = The.Game;
            while (true)
            {
                var quests = new List<Quest>();
                string[] tr = snapshot;
                for (int i = 0; i < tr.Length; i++)
                {
                    Quest q;
                    if (g.Quests.TryGetValue(tr[i], out q) && q != null && !q.Finished) quests.Add(q);
                }
                foreach (Quest q in g.Quests.Values)
                    if (q != null && !q.Finished && !quests.Contains(q)) quests.Add(q);
                if (quests.Count == 0)
                {
                    Popup.Show("You have no active quests.", LogMessage: false);
                    return;
                }
                var options = new List<string>(quests.Count + 2);
                for (int i = 0; i < quests.Count; i++)
                {
                    Quest q = quests[i];
                    VisibleSteps(q);
                    QuestStep s = FirstOpen();
                    string line = (IsTracked(q.ID) ? "{{G|[tracked]}} " : "") + "{{W|" + q.Name + "}}";
                    if (s != null) line += "\n  {{y|[ ] " + StepName(s) + "}}";
                    options.Add(line);
                }
                bool exp = Expanded;
                options.Add(exp ? "Tracker view: all objectives {{y|(switch to compact)}}" : "Tracker view: compact {{y|(switch to all objectives)}}");
                options.Add("Open the quest log");
                string viewKey = KeyHint(ViewCommand);
                string intro = "Tracking " + snapshot.Length + " of " + MaxTracked + ". Choose a quest to track it, stop tracking it or read its objectives."
                    + (viewKey.Length > 0 ? " " + viewKey + " switches the tracker view." : "");
                int pick = Popup.PickOption("Quest tracker", intro, Options: options, AllowEscape: true, RespectOptionNewlines: true);
                if (pick < 0) return;
                if (pick == quests.Count) { SetExpanded(!exp); Flush(); Refresh(); continue; }
                if (pick == quests.Count + 1) { Keyboard.PushCommand("CmdQuests"); return; }
                if (pick >= quests.Count) return;
                if (!QuestMenu(quests[pick])) return;
            }
        }

        // One quest: its objectives exactly as the quest log renders them, and the tracking choices.
        // Returns true to go back to the list.
        static bool QuestMenu(Quest q)
        {
            var lines = QuestLog.GetLinesForQuest(q, IncludeTitle: false, Clip: true, ClipWidth: 60);
            string intro = string.Join("\n", lines).TrimEnd();
            bool isTracked = IsTracked(q.ID);
            string[] tr = snapshot;
            var options = new List<string>(3);
            if (isTracked) options.Add("Stop tracking this quest");
            else if (tr.Length >= MaxTracked) options.Add("Track this quest {{y|(stops tracking " + QuestName(tr[0]) + ")}}");
            else options.Add("Track this quest");
            options.Add("Show in the quest log");
            options.Add("Back to the list");
            int pick = Popup.PickOption("{{W|" + q.Name + "}}", intro, Options: options, AllowEscape: true, RespectOptionNewlines: true);
            if (pick == 0)
            {
                if (isTracked) Untrack(q.ID); else Track(q.ID);
                Flush(); Refresh();
                return true;
            }
            if (pick == 1) { Keyboard.PushCommand("CmdQuests"); return false; }
            return pick == 2;
        }
    }
}
