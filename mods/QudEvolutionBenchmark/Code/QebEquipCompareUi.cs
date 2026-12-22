using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Qud.UI;
using UnityEngine;
using XRL;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

// v0.5.7 equipment comparison: short tags in the item lists (see QebEquipCompare.cs for the comparison itself).
// Original implementation, no Harmony, no saved state. MIT licence like the rest of the mod.
//
// Why a watcher component and not Harmony: the three list rows write their item text in setData and expose
// everything needed publicly, so a component can annotate the visible rows while those screens are open
// (VERIFIED_LOCAL, game build 2.0.211.58 decompile):
//   * Qud.UI.InventoryLine (inventory tab of StatusScreensScreen): setData(FrameworkDataElement) writes
//     text.SetText(InventoryLineData.displayName) for an item row (category rows show categoryMode instead);
//     GetNavigationContext() returns InventoryLine.Context whose data (InventoryLineData) has go and category.
//   * Qud.UI.PickGameObjectLine (pick-up/get list and every item selection list): setData writes text.SetText(name...);
//     GetNavigationContext() -> PickGameObjectLine.Context.data (PickGameObjectLineData: type, go).
//   * Qud.UI.TradeLine: public context.data (TradeLineData: type, go, traderInventory); setData writes text.SetText.
//   * XRL.UI.UITextSkin.text (public, the markup) and SetText(string) (returns early when the text is unchanged).
//   * The rows are clones listed in XRL.UI.Framework.FrameworkScroller.selectionClones
//     (InventoryAndEquipmentStatusScreen.inventoryController, PickGameObjectScreen.itemScrollerController,
//     TradeScreen.scrollerControllers[0/1]); screens are SingletonWindowBase<T>.instance (the inventory tab is found
//     in StatusScreensScreen.Screens: as a tab it is never registered, so its instance stays null), WindowBase.Visible
//     (active and canvas enabled; WindowBase.Hide disables the canvas). The inventory tab lives inside
//     StatusScreensScreen, whose canvas is hidden while a pick list is shown over it.
//   * Equipment screen: selecting an EMPTY body part runs EquipmentScreen.ShowBodypartEquipUI(GO, part), which fills
//     the static EquipmentScreen.EquipmentList with Inventory.GetEquipmentListForSlot(part.Type, RequirePossible) and
//     shows it with PickItem.ShowPicker (PickGameObjectScreen, style SelectItemDialog, rawGameObjects). The selected
//     part is the active navigation context (EquipmentLine.Context.data.bodyPart; NavigationController.instance.
//     activeContext, possibly a ProxyNavigationContext.proxyTo); a click may select and accept in one frame, so the part
//     is otherwise resolved from the list itself (Inventory.GetEquipmentListForSlot per empty part type). When that
//     list is shown, tags compare with THAT part.
// Re-application without growing the text twice: each annotated UITextSkin is remembered with the original text and
// the text we wrote. When the row's text is still ours and nothing relevant changed, nothing happens; when the game
// re-sets the row (setData), its text differs from ours, so the new text is taken as the original and the tag is
// added again. A change of equipment, body plan, controlled body or attributes (signature) recomputes every row.
// Option off / Bright Qud stepping in / error / OnDestroy: every row that still shows our text gets its original back.
// Cost: one frame counter per frame; every 4th frame a cached option flag and, when on, three window checks. Work
// (row scan, signature) only while one of the three screens is visible.
namespace QudEvolutionBenchmark
{
    public sealed class QebEquipCompareUi : MonoBehaviour
    {
        const string ObjectName = "QEB Equip Compare";
        const string OwnerKey = "QudEvolutionBenchmark.QebEquipCompareUi.Owner";
        const int PollFrames = 4;
        // Unique per loaded assembly; the newest Boot publishes it in the AppDomain. A component left by an earlier
        // load of the mod's assembly sees a foreign token, restores its rows and destroys itself.
        static readonly object Token = new object();
        static readonly string[] Attributes = { "Strength", "Agility", "Toughness", "Intelligence", "Willpower", "Ego" };
        static QebEquipCompareUi instance;

        sealed class Rec
        {
            public string Original, Annotated;
            public XRL.World.GameObject Item;
            public BodyPart Forced;
            public int Sig;
        }

        readonly Dictionary<UITextSkin, Rec> recs = new Dictionary<UITextSkin, Rec>(64);
        readonly Dictionary<XRL.World.GameObject, string> tags = new Dictionary<XRL.World.GameObject, string>(64);
        readonly List<UITextSkin> dead = new List<UITextSkin>(16);
        int frame, sig = int.MinValue, tagged;
        bool anyOpen, gone, off;
        BodyPart tagsForced, lastEquipPart;
        XRL.World.GameObject player;

        internal static void Boot()
        {
            try
            {
                AppDomain.CurrentDomain.SetData(OwnerKey, Token);
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.uiQueue != null) gm.uiQueue.queueTask(Ensure);
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB equipment comparison: list tags start-up failed: " + x.Message); }
        }

        static bool IsOwner { get { return ReferenceEquals(AppDomain.CurrentDomain.GetData(OwnerKey), Token); } }

        public static void Ensure()
        {
            try
            {
                if (instance != null) return;
                UnityEngine.GameObject old = UnityEngine.GameObject.Find(ObjectName);
                if (old != null) Destroy(old);          // an earlier assembly's copy: its OnDestroy restores its rows
                var go = new UnityEngine.GameObject(ObjectName);
                DontDestroyOnLoad(go);
                instance = go.AddComponent<QebEquipCompareUi>();
                MetricsManager.LogInfo("QEB equipment comparison: list tags attached.");
            }
            catch (Exception x) { MetricsManager.LogWarning("QEB equipment comparison: list tags attach failed: " + x.Message); }
        }

        void OnDestroy()
        {
            try { RestoreAll(); } catch (Exception) { }
            if (instance == this) instance = null;
        }

        void Update()
        {
            if (gone || ++frame % PollFrames != 0) return;
            if (QebEquipCompare.Latch.Off) { if (!off) { off = true; try { RestoreAll(); } catch (Exception) { } } return; }
            off = false;
            try { Poll(); QebEquipCompare.Latch.Good(QebLatch.Window); }
            catch (Exception x)
            {
                try { RestoreAll(); } catch (Exception) { }
                QebEquipCompare.Latch.Hit(x, QebLatch.Window);
            }
        }

        static bool Shown(WindowBase w) { return w != null && w.Visible; }

        // The inventory tab is not a registered window (its SingletonWindowBase.instance stays null): it is one of the
        // StatusScreensScreen.Screens transforms; a hidden tab has its canvas disabled (BaseStatusScreen.HideScreen).
        InventoryAndEquipmentStatusScreen invTab;
        InventoryAndEquipmentStatusScreen InventoryTab(StatusScreensScreen status)
        {
            if (invTab != null) return invTab;
            InventoryAndEquipmentStatusScreen s = SingletonWindowBase<InventoryAndEquipmentStatusScreen>.instance;
            if (s == null && status != null && status.Screens != null)
                for (int i = 0; i < status.Screens.Count && s == null; i++)
                    if (status.Screens[i] != null) s = status.Screens[i].GetComponent<InventoryAndEquipmentStatusScreen>();
            return invTab = s;
        }

        void Poll()
        {
            if (!IsOwner) { RestoreAll(); gone = true; Destroy(gameObject); return; }
            if (!QebEquipCompare.Active) { if (recs.Count > 0 || anyOpen) { RestoreAll(); anyOpen = false; } return; }
            QebEquipCompare.UiPolls++;
            PickGameObjectScreen pick = SingletonWindowBase<PickGameObjectScreen>.instance;
            TradeScreen trade = SingletonWindowBase<TradeScreen>.instance;
            StatusScreensScreen status = SingletonWindowBase<StatusScreensScreen>.instance;
            InventoryAndEquipmentStatusScreen inv = InventoryTab(status);
            bool invOpen = Shown(status) && Shown(inv);
            bool pickOpen = Shown(pick), tradeOpen = Shown(trade);
            // Diagnostics without allocation: which windows the watcher sees.
            QebEquipCompare.UiFlags = (inv != null ? 1 : 0) | (Shown(inv) ? 2 : 0) | (Shown(status) ? 16 : 0) | (pickOpen ? 32 : 0) | (tradeOpen ? 64 : 0);
            if (!invOpen && !pickOpen && !tradeOpen)
            {
                if (anyOpen) Closed();
                return;
            }
            anyOpen = true;
            XRL.World.GameObject p = The.Player;
            if (p == null) return;
            if (invOpen && !pickOpen) TrackEquipmentSelection(p);
            if (!pickOpen) pickerRaw = null;
            BodyPart forced = pickOpen ? SlotPickerPart(pick, p) : null;
            if (forced != null) QebEquipCompare.UiFlags |= 128;
            int s = Signature(p);
            if (s != sig || !ReferenceEquals(forced, tagsForced) || !ReferenceEquals(p, player)) { tags.Clear(); sig = s; tagsForced = forced; player = p; }
            tagged = 0; QebEquipCompare.UiRows = 0; QebEquipCompare.UiItems = 0;
            if (invOpen && inv.inventoryController != null) Rows(inv.inventoryController, 0, null);
            if (pickOpen && pick.itemScrollerController != null) Rows(pick.itemScrollerController, 1, forced);
            if (tradeOpen && trade.scrollerControllers != null)
                for (int i = 0; i < trade.scrollerControllers.Length; i++) if (trade.scrollerControllers[i] != null) Rows(trade.scrollerControllers[i], 2, null);
            QebEquipCompare.TaggedNow = tagged;
        }

        void Rows(FrameworkScroller scroller, int kind, BodyPart forced)
        {
            List<FrameworkUnityScrollChild> clones = scroller.selectionClones;
            if (clones == null) return;
            for (int i = 0; i < clones.Count; i++)
            {
                FrameworkUnityScrollChild c = clones[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                UITextSkin skin = null; XRL.World.GameObject go = null;
                if (kind == 0)
                {
                    InventoryLine line = c.GetComponent<InventoryLine>();
                    if (line == null) continue;
                    skin = line.text;
                    InventoryLineData d = (line.GetNavigationContext() as InventoryLine.Context)?.data;
                    if (d != null && !d.category) go = d.go;
                }
                else if (kind == 1)
                {
                    PickGameObjectLine line = c.GetComponent<PickGameObjectLine>();
                    if (line == null) continue;
                    skin = line.text;
                    PickGameObjectLineData d = (line.GetNavigationContext() as PickGameObjectLine.Context)?.data;
                    if (d != null && d.type == PickGameObjectLineDataType.Item) go = d.go;
                }
                else
                {
                    TradeLine line = c.GetComponent<TradeLine>();
                    if (line == null) continue;
                    skin = line.text;
                    TradeLineData d = line.context?.data;
                    if (d != null && d.type == TradeLineDataType.Item && d.traderInventory) go = d.go;   // the other side's goods only
                }
                if (skin == null) continue;
                QebEquipCompare.UiRows++;
                if (go != null) QebEquipCompare.UiItems++;
                if (Apply(skin, go, forced)) tagged++;
            }
        }

        bool Apply(UITextSkin skin, XRL.World.GameObject item, BodyPart forced)
        {
            Rec r;
            recs.TryGetValue(skin, out r);
            string cur = skin.text ?? "";
            bool ours = r != null && cur == r.Annotated;
            if (ours && ReferenceEquals(r.Item, item) && r.Sig == sig && ReferenceEquals(r.Forced, forced)) return true;
            string original = ours ? r.Original : cur;
            string tag = item != null ? TagFor(item, forced) : null;
            if (tag == null)
            {
                if (ours) { skin.SetText(original); QebEquipCompare.TagsRestored++; }
                if (r != null) recs.Remove(skin);
                return false;
            }
            if (r == null) { r = new Rec(); recs[skin] = r; }
            r.Original = original; r.Annotated = original + " " + tag; r.Item = item; r.Sig = sig; r.Forced = forced;
            skin.SetText(r.Annotated);
            QebEquipCompare.TagsApplied++;
            QebEquipCompare.LastTag = tag;
            return true;
        }

        string TagFor(XRL.World.GameObject item, BodyPart forced)
        {
            string tag;
            if (tags.TryGetValue(item, out tag)) return tag.Length == 0 ? null : tag;
            tag = QebEquipCompare.RowTag(QebEquipCompare.Compute(player, item, forced, false));
            tags[item] = tag ?? "";
            return tag;
        }

        // Every row that still shows our text gets its original text back.
        void RestoreAll()
        {
            foreach (KeyValuePair<UITextSkin, Rec> kv in recs)
            {
                UITextSkin skin = kv.Key;
                if (skin != null && skin.text == kv.Value.Annotated) { skin.SetText(kv.Value.Original); QebEquipCompare.TagsRestored++; }
            }
            recs.Clear(); tags.Clear();
            sig = int.MinValue; tagsForced = null; lastEquipPart = null; player = null; pickerRaw = null;
            QebEquipCompare.TaggedNow = 0;
        }

        // All three screens closed: forget computed tags (the next opening recomputes) and destroyed rows.
        void Closed()
        {
            anyOpen = false;
            tags.Clear(); sig = int.MinValue; tagsForced = null; player = null; pickerRaw = null;
            QebEquipCompare.TaggedNow = 0;
            dead.Clear();
            foreach (KeyValuePair<UITextSkin, Rec> kv in recs) if (kv.Key == null) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) recs.Remove(dead[i]);
            dead.Clear();
        }

        // The equipment pane's selected body part (keyboard/gamepad selection or a click activates its context).
        void TrackEquipmentSelection(XRL.World.GameObject p)
        {
            NavigationController nav = NavigationController.instance;
            NavigationContext c = nav != null ? nav.activeContext : null;
            EquipmentLine.Context ec = c as EquipmentLine.Context;
            if (ec == null && c is ProxyNavigationContext proxy) ec = proxy.proxyTo as EquipmentLine.Context;
            if (ec != null && ec.data != null && !ec.data.showCybernetics && ec.data.bodyPart != null) lastEquipPart = ec.data.bodyPart;
        }

        // The equipment screen's picker for an empty slot shows exactly EquipmentScreen.EquipmentList. Its body part is
        // resolved once per shown list: the equipment row last selected (keyboard/gamepad/hover) when it is empty and
        // lists the same items; otherwise the only type of empty part whose equipment list (the same query
        // ShowBodypartEquipUI makes) is that list, e.g. after a click that selects and accepts in one frame.
        // Ambiguous or unrecognised -> null: the rows use the game's default comparison part.
        List<XRL.World.GameObject> pickerRaw;
        int pickerCount = -1;
        BodyPart pickerPart;
        readonly List<XRL.World.GameObject> scratch = new List<XRL.World.GameObject>(16);
        readonly List<string> types = new List<string>(8);

        BodyPart SlotPickerPart(PickGameObjectScreen pick, XRL.World.GameObject p)
        {
            if (pick.style != PickItem.PickItemDialogStyle.SelectItemDialog || p.Body == null) return null;
            List<XRL.World.GameObject> list = EquipmentScreen.EquipmentList, raw = pick.rawGameObjects;
            if (list == null || raw == null || list.Count == 0 || raw.Count != list.Count) return null;
            if (ReferenceEquals(raw, pickerRaw) && raw.Count == pickerCount) return pickerPart;
            for (int i = 0; i < raw.Count; i++) if (!list.Contains(raw[i])) return null;
            pickerRaw = raw; pickerCount = raw.Count;
            pickerPart = ResolvePickerPart(p, list);
            return pickerPart;
        }

        BodyPart ResolvePickerPart(XRL.World.GameObject p, List<XRL.World.GameObject> list)
        {
            Body body = p.Body;
            BodyPart last = lastEquipPart;
            if (last != null && last.Equipped == null && ReferenceEquals(last.ParentBody, body) && SameList(p, last.Type, list)) return last;
            types.Clear();
            foreach (BodyPart part in body.LoopParts())
                if (part.Equipped == null && !types.Contains(part.Type)) types.Add(part.Type);
            string match = null;
            for (int i = 0; i < types.Count; i++)
            {
                if (!SameList(p, types[i], list)) continue;
                if (match != null) return null;          // two kinds of slot would list these items: ambiguous
                match = types[i];
            }
            if (match == null) return null;
            BodyPart first = null;
            foreach (BodyPart part in body.LoopParts())
            {
                if (part.Equipped != null || part.Type != match) continue;
                if (part.Primary) return part;
                if (first == null) first = part;
            }
            return first;
        }

        bool SameList(XRL.World.GameObject p, string type, List<XRL.World.GameObject> list)
        {
            if (p.Inventory == null) return false;
            scratch.Clear();
            p.Inventory.GetEquipmentListForSlot(scratch, type, false, true);
            bool same = scratch.Count == list.Count;
            for (int i = 0; same && i < scratch.Count; i++) same = list.Contains(scratch[i]);
            scratch.Clear();
            return same;
        }

        // Changes whenever the controlled body, anything equipped or default (natural) on any part, the body plan or
        // an attribute (penetration uses attribute modifiers) changes.
        static int Signature(XRL.World.GameObject p)
        {
            unchecked
            {
                int h = RuntimeHelpers.GetHashCode(p);
                Body body = p.Body;
                if (body != null)
                {
                    foreach (BodyPart part in body.LoopParts())
                    {
                        h = h * 31 + RuntimeHelpers.GetHashCode(part);
                        h = h * 31 + (part.Equipped == null ? 0 : RuntimeHelpers.GetHashCode(part.Equipped));
                        h = h * 31 + (part.DefaultBehavior == null ? 0 : RuntimeHelpers.GetHashCode(part.DefaultBehavior));
                    }
                }
                for (int i = 0; i < Attributes.Length; i++)
                {
                    Statistic s = p.GetStat(Attributes[i]);
                    h = h * 31 + (s == null ? 0 : s.Value);
                }
                return h;
            }
        }
    }
}
