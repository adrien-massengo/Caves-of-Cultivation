using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace QebCelestialFx
{
    // One admitted request, from admission until its effect has ended. A sustained slot (Domain, wind-up, rim)
    // stays until the event that closes it.
    internal sealed class QcfSlot
    {
        public const byte Pending = 0, Running = 1, Closing = 2, Done = 3;
        public QcfCue Cue; public QcfFx Fx; public QcfClass Class; public QcfSustain Sustain;
        public int Priority, X, Y, Retries, Layer = int.MinValue, RimSum;
        public long Key, AdmittedMS, PlayedMS, CloseMS, CloseStampMS = -1;
        public byte State;
        public bool Overlay;                    // sustained and drawn instead of the gameplay mod's cell overlay
        public bool StopFast, StopSent, Moved;
        public bool Rebound;                    // v0.5.3: a technique damage packet whose recipe changed after it was admitted (Rebind)
        public QcfHandle Handle; public QcfMask Mask; public QcfForm Form;     // Unity main thread only
        // v0.5.3 pass 2: the motif overlay layer played next to this effect (ART_TECH_CONTRACT 7b); a companion of the
        // slot: it takes no pass of the budget, stops with the effect, moves with it. Unity main thread only.
        public QcfHandle Motif; public int MotifLayer = int.MinValue; public float MotifAmount;
    }
    internal struct QcfStamp { public long Key; public string Name; public float X, Y, W; }

    // Decides what is drawn and keeps every handle. Offer, Close and Moved may be called on any thread and never
    // touch Unity or the library; Tick runs on the Unity main thread and is the only place that plays or stops.
    // Budget: at most QcfConfig.Passes effects alive (2, 4 or 6 by the quality option), each a full-screen pass.
    internal static class QcfDirector
    {
        const int ReassertGapMS = 500, ReassertMax = 5, ReassertForgetMS = 10000, EndGraceMS = 2000, EvolutionHoldMS = 20000, AppearMS = 500;
        static readonly object gate = new object();
        static readonly List<QcfSlot> slots = new List<QcfSlot>();
        static readonly List<QcfStamp> stamps = new List<QcfStamp>();
        static readonly List<QcfSlot> work = new List<QcfSlot>();           // main thread scratch
        static readonly List<QcfStamp> stampWork = new List<QcfStamp>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly long[] starts = new long[16];                        // admission times of one-shots
        static int startAt, layerSerial;
        // This mod is able to draw cell overlays, and every one it took is on screen or was taken a moment ago: the
        // render hook renews the bus stamp on every rendered frame, whether or not an overlay is open. The gameplay
        // mod's tint is then never drawn for the first frames of a Domain, and comes back when an effect is missing.
        public static volatile bool Renewing;

        public static long NowMS { get { return clock.ElapsedMilliseconds; } }
        public static int Count { get { lock (gate) return slots.Count; } }

        // ------------------------------------------------------------------------------ any thread
        public static QcfAnswer Offer(QcfCue cue)
        {
            QcfConfig cfg = QcfState.Config; QcfTable table = QcfState.Table;
            if (!QcfState.Ready || cfg == null || table == null || !cfg.Allows(QcfClasses.Group(cue.Class))) return QcfAnswer.NotTaken;
            bool parentOwn = false;
            if (cue.ParentKey != 0)
                lock (gate)
                {
                    QcfSlot p = Find(cue.ParentKey);
                    if (p != null) { parentOwn = p.Fx.Own && p.State == QcfSlot.Running; cue.TakeFrom(p.Cue); }
                }
            int x, y;
            List<QcfMark> also = table.HasAlso(cue.Class) ? new List<QcfMark>(1) : null;
            QcfFx fx = table.Pick(cue, cfg, parentOwn, out x, out y, also);
            if (also != null && also.Count > 0)
                lock (gate) for (int i = 0; i < also.Count; i++) AddStamps(cue, also[i].Fx, also[i].X, also[i].Y, table);
            if (fx == null) { QcfDiagnostics.Count(ref QcfDiagnostics.Declined); return QcfAnswer.NotTaken; }
            if (!fx.Mask) cue.Area = null;
            long now = NowMS;
            QcfAnswer answer;
            lock (gate)
            {
                if (fx.Stamp != null)
                {
                    AddStamps(cue, fx, x, y, table);
                    answer = Answer(fx);
                }
                else answer = QcfClasses.Sustained(cue.Class) != QcfSustain.None ? Open(cue, fx, x, y, cfg, now) : Admit(cue, fx, x, y, cfg, table, now);
            }
            if (answer == QcfAnswer.Taken) QcfDiagnostics.Count(ref QcfDiagnostics.Taken);
            else if (answer == QcfAnswer.Decorated) QcfDiagnostics.Count(ref QcfDiagnostics.Decorated);
            return answer;
        }

        // The bus closed a Domain, a wind-up or a rim: its effect fades out.
        public static void Close(long key)
        {
            lock (gate)
            {
                int i = IndexOf(key);
                if (i >= 0) Leave(slots[i], i, false);
            }
        }

        // v0.5.3 status watch: the director still holds an open (waiting or running, not closing) effect under this key.
        // An indicator the director dropped by itself (options or mode switched, a failed start, the follow guard of Tick)
        // is then offered again by the watch at the next turn instead of being remembered as shown.
        public static bool Holds(long key)
        {
            lock (gate)
            {
                int i = IndexOf(key);
                return i >= 0 && slots[i].State != QcfSlot.Closing && slots[i].State != QcfSlot.Done;
            }
        }

        // A following Domain was rebuilt around a new anchor.
        public static void Moved(long key, int x, int y, object area)
        {
            lock (gate)
            {
                QcfSlot s = Find(key);
                if (s == null || s.State == QcfSlot.Closing) return;
                s.X = x; s.Y = y; s.Cue.AnchorX = x; s.Cue.AnchorY = y; s.Cue.AreaOriginX = x; s.Cue.AreaOriginY = y;
                if (s.Fx.Mask && area != null) s.Cue.Area = area;
                s.Moved = true;
            }
        }

        // Stops effects that no bus event will close (zone change, game left, option switched off, failure).
        // which == null: all. An abandoned cell overlay cannot be handed back one by one: the bus releases every
        // overlay at once, so every other effect that replaces an overlay is closed as well and the gameplay mod
        // draws those itself again. The bus then announces every Domain, wind-up and rim that is still open again
        // (Replay) at its owner's next turn, and they are taken anew.
        public static void Abandon(Func<QcfSlot, bool> which, bool fast)
        {
            bool release = false;
            lock (gate)
            {
                for (int i = slots.Count - 1; i >= 0; i--)
                {
                    QcfSlot s = slots[i];
                    if (which != null && !which(s)) continue;
                    if (s.Overlay && s.State != QcfSlot.Closing) release = true;
                    if (s.State != QcfSlot.Closing || (fast && !s.StopFast)) QcfDiagnostics.Count(ref QcfDiagnostics.Abandoned);
                    Leave(s, i, fast);
                }
                if (release)
                    for (int i = slots.Count - 1; i >= 0; i--)
                        if (slots[i].Overlay && slots[i].State != QcfSlot.Closing) Leave(slots[i], i, false);
                if (which == null) stamps.Clear();
            }
            if (release) QcfBusAdapter.ReleaseOverlays();
        }

        // ------------------------------------------------------------------------------ admission (gate held)
        static QcfAnswer Answer(QcfFx fx) { return fx.KeepLegacy ? QcfAnswer.Decorated : QcfAnswer.Taken; }

        // The stamps of one stamp candidate on the running effect the event belongs to: (x, y, moment, w), w = StampW
        // or Amount. Hits: also _Hit0.._Hit3 = the struck creatures the player sees, (x, y, moment, 1), and
        // (-1, -1, moment, 0) for the slots of the beat that struck nobody (SHADER_CONTRACT section 4, _QebDomain).
        public const string HitPrefix = "_Hit";
        static void AddStamps(QcfCue cue, QcfFx fx, int x, int y, QcfTable table)
        {
            float w = fx.StampW != null ? table.Number(fx.StampW, cue, 0f) : fx.Amount;
            stamps.Add(new QcfStamp { Key = cue.ParentKey, Name = fx.Stamp, X = x, Y = y, W = w });
            QcfDiagnostics.Count(ref QcfDiagnostics.Stamped);
            if (!fx.Hits) return;
            int n = cue.Hits == null ? 0 : cue.Hits.Length / 2;
            for (int i = 0; i < QcfBusAdapter.HitMax; i++)
                stamps.Add(i < n ? new QcfStamp { Key = cue.ParentKey, Name = HitPrefix + i, X = cue.Hits[2 * i], Y = cue.Hits[2 * i + 1], W = 1f }
                                 : new QcfStamp { Key = cue.ParentKey, Name = HitPrefix + i, X = -1f, Y = -1f, W = 0f });
        }

        static QcfAnswer Open(QcfCue cue, QcfFx fx, int x, int y, QcfConfig cfg, long now)
        {
            int i = IndexOf(cue.SustainKey);
            if (i >= 0)
            {
                // offered again while it is open (announced again by the bus, or a rim whose owner moved): same answer, nothing new
                QcfSlot old = slots[i];
                if (old.State != QcfSlot.Closing) { QcfDiagnostics.Count(ref QcfDiagnostics.Coalesced); return Answer(old.Fx); }
                old.Key = 0;        // the closing one fades out on its own
            }
            // Closing effects are not counted: a record announced again right after a release must not be refused
            // because its own old effect is still fading. Nothing starts over the limit (Tick), it only waits.
            int sustained = 0, counted = 0, statuses = 0;
            for (int k = 0; k < slots.Count; k++)
            {
                QcfSlot s = slots[k];
                if (s.State == QcfSlot.Closing) continue;
                // status indicators have a budget of their own and never count against the other effects (v0.5.3)
                if (s.Sustain == QcfSustain.Status) { statuses++; continue; }
                counted++; if (s.Sustain != QcfSustain.None) sustained++;
            }
            int priority = QcfClasses.Priority(cue.Class);
            if (cue.Class == QcfClass.Status)
            {
                if (statuses >= cfg.StatusCap) { QcfDiagnostics.Count(ref QcfDiagnostics.DroppedBudget); return QcfAnswer.NotTaken; }
                slots.Add(new QcfSlot { Cue = cue, Fx = fx, Class = cue.Class, Sustain = QcfSustain.Status, Priority = priority, X = x, Y = y, Key = cue.SustainKey, AdmittedMS = now, Overlay = false });
                return QcfAnswer.Decorated;
            }
            // One pass is always left for one-shots, and a passive rim never takes the last sustained pass
            // (sustained effects are not ended for room, so a rim would keep a Domain or a wind-up out).
            int room = cfg.Passes - 1 - (cue.Class == QcfClass.PassiveRim ? 1 : 0);
            if (sustained >= room || (counted >= cfg.Passes && !Preempt(priority))) { QcfDiagnostics.Count(ref QcfDiagnostics.DroppedBudget); return QcfAnswer.NotTaken; }
            slots.Add(new QcfSlot
            {
                Cue = cue, Fx = fx, Class = cue.Class, Sustain = QcfClasses.Sustained(cue.Class), Priority = priority, X = x, Y = y,
                Key = cue.SustainKey, AdmittedMS = now, Overlay = !fx.KeepLegacy
            });
            return Answer(fx);
        }

        static QcfAnswer Admit(QcfCue cue, QcfFx fx, int x, int y, QcfConfig cfg, QcfTable table, long now)
        {
            long key = (1L << 60) | ((long)cue.Class << 32) | ((long)x << 8) | (long)y;
            int counted = 0, burst = 0;
            for (int k = 0; k < slots.Count; k++)
            {
                QcfSlot s = slots[k];
                if (s.State == QcfSlot.Closing && s.StopFast) continue;
                if (s.Sustain == QcfSustain.Status) continue;          // a budget of their own
                counted++;
                if (s.Sustain != QcfSustain.None) continue;
                bool young = s.State == QcfSlot.Pending || (s.State == QcfSlot.Running && now - s.PlayedMS < table.CoalesceMS);
                if (!young) continue;
                if (s.Key == key)
                {
                    // a burst on one cell is one effect: a waiting one takes the latest values
                    if (s.State == QcfSlot.Pending) { s.Cue = cue; s.Fx = fx; }
                    QcfDiagnostics.Count(ref QcfDiagnostics.Coalesced);
                    return Answer(s.Fx);
                }
                if (s.Class == cue.Class) burst++;
            }
            bool refuse = burst >= table.BurstPerClass;
            if (!refuse && cfg.FlashLimit)
            {
                int recent = 0;
                for (int k = 0; k < starts.Length; k++) if (starts[k] != 0 && now - starts[k] < 1000) recent++;
                refuse = recent >= table.FlashLimitPerSecond;
            }
            int priority = QcfClasses.Priority(cue.Class);
            if (refuse || (counted >= cfg.Passes && !Preempt(priority))) { QcfDiagnostics.Count(ref QcfDiagnostics.DroppedBudget); return QcfAnswer.NotTaken; }
            starts[startAt] = now == 0 ? 1 : now; startAt = (startAt + 1) % starts.Length;
            slots.Add(new QcfSlot { Cue = cue, Fx = fx, Class = cue.Class, Priority = priority, X = x, Y = y, Key = key, AdmittedMS = now });
            return Answer(fx);
        }

        // Makes room by ending the least important one-shot of strictly lower priority. Sustained effects are
        // never ended for room. A waiting victim is dropped (it was answered already and draws nothing).
        static bool Preempt(int priority)
        {
            int victim = -1;
            for (int k = 0; k < slots.Count; k++)
            {
                QcfSlot s = slots[k];
                if (s.Sustain != QcfSustain.None || s.State == QcfSlot.Closing || s.Priority >= priority) continue;
                if (victim < 0 || s.Priority < slots[victim].Priority || (s.Priority == slots[victim].Priority && s.AdmittedMS < slots[victim].AdmittedMS)) victim = k;
            }
            if (victim < 0) return false;
            QcfDiagnostics.Count(ref QcfDiagnostics.DroppedBudget);
            Leave(slots[victim], victim, true);
            return true;
        }

        static void Leave(QcfSlot s, int index, bool fast)
        {
            if (s.State == QcfSlot.Pending) { s.State = QcfSlot.Done; slots.RemoveAt(index); return; }
            if (s.State != QcfSlot.Closing) { s.State = QcfSlot.Closing; s.StopSent = false; }
            if (fast && !s.StopFast) { s.StopFast = true; s.StopSent = false; }
        }

        static int IndexOf(long key)
        {
            if (key != 0) for (int i = 0; i < slots.Count; i++) if (slots[i].Key == key) return i;
            return -1;
        }
        static QcfSlot Find(long key) { int i = IndexOf(key); return i < 0 ? null : slots[i]; }

        // ------------------------------------------------------------------------------ Unity main thread, once per frame
        public static void Tick()
        {
            QcfConfig cfg = QcfState.Config; QcfTable table = QcfState.Table;
            lock (gate)
            {
                work.Clear(); work.AddRange(slots);
                stampWork.Clear(); stampWork.AddRange(stamps); stamps.Clear();
            }
            if (warmQueue != null && warmQueue.Count > 0) WarmLibraryStep(cfg, table);
            // stage 3 only on a quiet frame (Warm3Quiet: its hitch never lands on an appearing or one-shot effect)
            else if ((lineagePending != null || (lineageQueue != null && lineageQueue.Count > 0)) && Warm3Quiet(work, stampWork.Count, NowMS)) WarmLineageStep(table);
            if (work.Count == 0 && stampWork.Count == 0) { Renewing = Able(false); return; }
            long now = NowMS;
            int live = 0, statusLive = 0;
            for (int i = 0; i < work.Count; i++)
            {
                QcfSlot s = work[i];
                byte state; bool fast, moved, rebound;
                lock (gate) { state = s.State; fast = s.StopFast; moved = s.Moved; s.Moved = false; rebound = s.Rebound; s.Rebound = false; }
                bool alive = s.Handle != null && !s.Handle.Ended;
                if (state == QcfSlot.Closing)
                {
                    if (!alive) { Finish(s, true); continue; }
                    if (!s.StopSent)
                    {
                        // A sustained effect of ours with a closing animation (Close seconds): _Close = (0, 0, moment, 1)
                        // is stamped when closing starts, the usual fade and stop follow Close seconds later. A fast
                        // stop (zone change, game left, budget) skips the animation.
                        if (!fast && s.Fx.Own && s.Fx.Close > 0f && s.Sustain != QcfSustain.None)
                        {
                            if (s.CloseStampMS < 0) { s.Handle.Stamp(CloseStamp, 0f, 0f, 1f); s.CloseStampMS = now; QcfDiagnostics.Count(ref QcfDiagnostics.Stamped); }
                            if (now - s.CloseStampMS < (long)(s.Fx.Close * 1000f)) { live++; continue; }
                        }
                        s.Handle.Stop(fast); StopMotif(s, fast); s.StopSent = true; s.CloseMS = now;
                    }
                    else if (now - s.CloseMS > (long)(s.Fx.FadeOut * 1000f) + EndGraceMS) { Finish(s, false); continue; }    // the end was never reported
                }
                else if (state == QcfSlot.Running)
                {
                    if (!alive)
                    {
                        if (s.Sustain == QcfSustain.None) { Finish(s, true); continue; }
                        Reassert(s, cfg, table, now);       // open by the game's state, yet no longer drawn
                        alive = s.Handle != null && !s.Handle.Ended;
                    }
                    else if (s.Sustain == QcfSustain.None && now - s.PlayedMS > (long)((s.Fx.Delay + s.Fx.Seconds + s.Fx.FadeOut) * 1000f) + EndGraceMS)
                    {
                        QcfDiagnostics.Note("an effect of " + s.Fx.Shader + " never reported its end");
                        s.Handle.Stop(true); Finish(s, false); continue;
                    }
                    else
                    {
                        if (moved) Move(s, table);
                        if (s.Mask != null && s.Overlay) Resee(s);
                        if (rebound) Rerecipe(s, table);
                        if (s.Retries > 0 && now - s.PlayedMS > ReassertForgetMS) s.Retries = 0;
                        // a status indicator stops the frame its creature is no longer seen (the watch decides again next turn)
                        if (s.Sustain == QcfSustain.Status && !QcfWorld.FollowSeen(s.Cue.Follow, s.Cue.Zone))
                        {
                            lock (gate) { int k = slots.IndexOf(s); if (k >= 0) Leave(s, k, true); }
                            QcfDiagnostics.Count(ref QcfDiagnostics.StatusClosed);
                        }
                    }
                }
                if (alive) { if (s.Sustain == QcfSustain.Status) statusLive++; else live++; }
            }
            for (int i = 0; i < stampWork.Count; i++)
            {
                QcfSlot p; lock (gate) p = Find(stampWork[i].Key);
                if (p != null && p.Handle != null) p.Handle.Stamp(stampWork[i].Name, stampWork[i].X, stampWork[i].Y, stampWork[i].W);
            }
            // waiting effects, most important first; none starts over the limit
            if (cfg != null && table != null)
                for (int priority = 60; priority >= 0; priority -= 5)
                    for (int i = 0; i < work.Count; i++)
                    {
                        QcfSlot s = work[i];
                        if (s.Priority / 5 * 5 != priority || s.Handle != null) continue;
                        lock (gate) if (s.State != QcfSlot.Pending) continue;
                        long waited = now - s.AdmittedMS;
                        bool hold = s.Class == QcfClass.Evolution && !QcfWorld.OnStage;      // an evolution waits for the map view
                        if (s.Sustain == QcfSustain.None && waited > (s.Class == QcfClass.Evolution ? EvolutionHoldMS : table.StaleMS))
                        {
                            QcfDiagnostics.Count(ref QcfDiagnostics.DroppedStale); Finish(s, true); continue;
                        }
                        bool status = s.Sustain == QcfSustain.Status;
                        if (hold || (status ? statusLive >= cfg.StatusCap : live >= cfg.Passes) || !QcfWorld.HasMapCamera) continue;
                        if (Start(s, cfg, table, now)) { if (status) statusLive++; else live++; } else Fail(s);
                    }
            bool any = false, all = true;
            lock (gate)
                for (int i = 0; i < slots.Count; i++)
                {
                    QcfSlot s = slots[i];
                    if (!s.Overlay || s.State == QcfSlot.Closing) continue;
                    any = true;
                    if (s.Handle != null && s.Handle.Live) continue;
                    // a new one has a moment to appear; one that ended or is being restarted has not
                    bool appearing = s.Handle == null ? now - s.AdmittedMS <= AppearMS : !s.Handle.Ended && s.Retries == 0 && now - s.PlayedMS <= AppearMS;
                    if (!appearing) all = false;
                }
            Renewing = all && Able(any);
        }
        // The handler is installed, the map camera exists and the library's image effect is enabled on it. The
        // library adds that component with the first effect it plays: before that nothing of ours is open.
        static bool Able(bool any)
        {
            return QcfState.Ready && QcfWorld.HasMapCamera && (QcfLibrary.CameraLive || (!any && QcfLibrary.CameraAbsent));
        }

        // Everything a start of this effect sends, except the layer and the Unity textures (mask, form): the timing, the
        // uniform contract, the row's values, the shared noise / atlas, and the shader actually played (v0.5.3 pass 2:
        // "<Shader>_<matter>" when the bundle holds that variant, else "<Shader>"; ART_TECH_CONTRACT 7a). Pure data, no
        // Unity call: the offline tests compose with it too.
        internal static QcfPlay Compose(QcfCue cue, QcfFx fx, QcfConfig cfg, QcfTable table, int x, int y, bool sustained, out QcfEvo evo)
        {
            evo = null;
            var p = new QcfPlay
            {
                Shader = fx.Shader, Seconds = sustained ? 0f : fx.Seconds, Amount = Mathf.Clamp(fx.Amount * cfg.Strength, 0f, 3f),
                FadeIn = FadeIn(fx, cfg, table), FadeOut = fx.FadeOut, Delay = fx.Delay, Refire = fx.Refire,
                X = x, Y = y, Follow = fx.Anchor == QcfAnchor.Follow ? cue.Follow : null
            };
            if (!fx.Own) return p;
            // an evolution plays its edge's generated data (EvolutionFx.xml); its seed is the edge's own
            evo = cue.Class == QcfClass.Evolution ? table.Evolution(cue) : null;
            float seed = evo != null && evo.Seed >= 0 ? evo.Seed : Seed(cue) * SeedRange;
            p.Contract = Contract(cue, fx, cfg, table, seed, x, y, evo);
            // the shared noise (and the optional atlas) of every own effect: _QNoise / _QAtlas (ART_TECH_CONTRACT section 3)
            p.Noise = QcfTextures.Noise(); p.Atlas = QcfTextures.Atlas();
            if (fx.Values != null) { p.Values = new QcfValue[fx.Values.Length]; for (int i = 0; i < fx.Values.Length; i++) p.Values[i] = table.Eval(fx.Values[i], cue, seed); }
            // the matter the base shader would draw (qm_matter1: the final _QR.x, a row's value included, else the element)
            p.Matter = QcfVariants.Matter1(Final(p, "_QR"), Final(p, "_QC"));
            p.Shader = QcfVariants.Choose(fx.Shader, p.Matter);
            return p;
        }
        // The value of a vector uniform as the shader receives it: the contract's, replaced by the row's when it sets one.
        internal static Vector4 Final(QcfPlay p, string name)
        {
            Vector4 v = Vector4.zero;
            if (p.Contract != null) for (int i = 0; i < p.Contract.Count; i++) { QcfValue c = p.Contract[i]; if (c != null && c.Kind == 1 && c.Name == name) v = c.V; }
            if (p.Values != null) for (int i = 0; i < p.Values.Length; i++) { QcfValue c = p.Values[i]; if (c != null && c.Kind == 1 && c.Name == name) v = c.V; }
            return v;
        }

        // ---- the motif overlay layer (ART_TECH_CONTRACT 7b; v0.5.3 pass 2). Next to an own effect whose final recipe has a
        // motif (_QO.y 1..20) and whose event has a <motif> row in the table (class, size, appear, vanish per family doc):
        // "_QebMotif_<motif>" at the same cell (or followed body), with the same delay and duration (a sustained effect:
        // the row's Seconds), the same _QA _QB _QC _QD and final _QR _QO, and _QG = (class, size, appear, vanish). Not
        // played below the table's MotifQuality, nor when the bundle lacks that motif's variant. Pure data (no Unity call).
        internal static QcfPlay MotifPlay(QcfCue cue, QcfFx fx, QcfConfig cfg, QcfTable table, QcfPlay f, out string why, out QcfMotifRow row)
        {
            why = null; row = null;
            if (!fx.Own || f == null || f.Contract == null) return null;
            Vector4 qr = Final(f, "_QR"), qo = Final(f, "_QO");
            int motif = (int)Math.Floor(qo.y + 0.5f);
            if (motif <= 0) return null;
            row = table.Motif(cue, (int)Math.Floor(qr.z + 0.5f));
            if (row == null) return null;
            if (cfg.Quality < table.MotifQuality) { why = "quality"; return null; }
            string name = QcfVariants.Motif(motif);
            if (name == null) { why = "no variant for motif " + motif; return null; }
            float seconds = row.Seconds > 0f ? row.Seconds : f.Seconds;
            if (seconds <= 0f) { why = "untimed"; return null; }
            var list = new List<QcfValue>(7);
            for (int i = 0; i < f.Contract.Count; i++)
            {
                QcfValue v = f.Contract[i];
                if (v != null && (v.Name == "_QA" || v.Name == "_QB" || v.Name == "_QC" || v.Name == "_QD")) list.Add(v);
            }
            list.Add(QcfValue.Vec("_QR", qr.x, qr.y, qr.z, qr.w));
            list.Add(QcfValue.Vec("_QO", qo.x, qo.y, qo.z, qo.w));
            list.Add(QcfValue.Vec(MotifClass, row.Class, row.Size, row.Appear, row.Vanish));
            return new QcfPlay
            {
                Shader = name, Seconds = seconds, Amount = Mathf.Clamp(row.Amount * cfg.Strength, 0f, 3f),
                FadeIn = row.FadeIn >= 0f ? LimitFadeIn(row.FadeIn, fx.Local, cfg, table) : f.FadeIn, FadeOut = row.FadeOut >= 0f ? row.FadeOut : f.FadeOut,
                Delay = f.Delay, X = f.X, Y = f.Y, Follow = f.Follow, Contract = list, Noise = f.Noise, Atlas = f.Atlas, Matter = f.Matter
            };
        }
        public const string MotifClass = "_QG";

        static bool Start(QcfSlot s, QcfConfig cfg, QcfTable table, long now)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew(); float tFill = 0f, tUpload = 0f;
                QcfCue cue; QcfFx fx; int x, y;
                lock (gate) { cue = s.Cue; fx = s.Fx; x = s.X; y = s.Y; s.Rebound = false; }
                QcfEvo evo;
                QcfPlay p = Compose(cue, fx, cfg, table, x, y, s.Sustain != QcfSustain.None, out evo);
                // the motif layer only with the first start (a sustained effect restarted by Reassert keeps its moment)
                string why = null;
                QcfMotifRow motifRow = null;
                QcfPlay motif = s.Retries == 0 ? MotifPlay(cue, fx, cfg, table, p, out why, out motifRow) : null;
                if (why != null) QcfDiagnostics.Count(ref QcfDiagnostics.MotifSkipped);
                p.Layer = NextLayer(s, fx.Layer, motif != null);
                if (fx.Own)
                {
                    if (evo != null && evo.Tile != null)
                    {
                        if (s.Form == null) s.Form = QcfForms.Acquire(evo.Tile);
                        if (s.Form != null) { p.FormName = FormTexture; p.Form = QcfForms.TextureOf(s.Form); }
                    }
                    p.TextureName = "_QMask";
                    if (fx.Mask && (cue.Area != null || s.Sustain == QcfSustain.Rim))
                    {
                        if (s.Mask == null) s.Mask = QcfTextures.Rent();
                        // a rim has no cells of its own: empty until the gameplay mod has sampled what is seen of it
                        float t0 = Ms(sw);
                        if (cue.Area != null) QcfBusAdapter.FillMask(cue, s.Mask.Bytes);
                        else { Array.Clear(s.Mask.Bytes, 0, s.Mask.Bytes.Length); s.RimSum = 0; QcfBusAdapter.FillRimMask(x, y, cue.Radius, s.Mask.Bytes, ref s.RimSum); }
                        float t1 = Ms(sw); tFill = t1 - t0;
                        QcfTextures.Upload(s.Mask);
                        tUpload = Ms(sw) - t1;
                        p.Texture = s.Mask.Texture;
                    }
                    else p.Texture = QcfTextures.Empty();
                }
                float tPlay0 = Ms(sw);
                QcfHandle h = QcfLibrary.Play(p);
                float total = Ms(sw);
                string timing = p.Shader + " " + cue.Class + " frame=" + Time.frameCount + " ms=" + total.ToString("0.00") + " fill=" + tFill.ToString("0.00") +
                    " upload=" + tUpload.ToString("0.00") + " play=" + (total - tPlay0).ToString("0.00");
                QcfDiagnostics.Timed(timing, total, true);
                QcfDiagnostics.Mark("start " + timing, total);
                if (h == null) return false;
                if (fx.Own) Sent(cue, fx, p, table);
                QcfDiagnostics.Count(ref QcfDiagnostics.Started);
                bool gone;
                lock (gate) { gone = s.State == QcfSlot.Done; if (s.State == QcfSlot.Pending) s.State = QcfSlot.Running; }
                if (gone)
                {
                    // closed by another thread while it was being started: nobody would stop it later
                    h.Stop(true); QcfDiagnostics.Count(ref QcfDiagnostics.Stopped);
                    if (s.Mask != null) { QcfTextures.Retire(s.Mask); s.Mask = null; }
                    if (s.Form != null) { QcfForms.Release(s.Form, false); s.Form = null; }
                    return true;
                }
                s.Handle = h; s.PlayedMS = now;
                if (motif != null) StartMotif(s, motif, motifRow.Amount);
                return true;
            }
            catch (Exception x) { QcfDiagnostics.Fault("play " + s.Fx.Shader, x); return false; }
        }

        static void StartMotif(QcfSlot s, QcfPlay m, float baseAmount)
        {
            try
            {
                m.Layer = s.MotifLayer != int.MinValue ? s.MotifLayer : s.Layer + 1;
                m.TextureName = "_QMask"; m.Texture = QcfTextures.Empty();
                QcfHandle h = QcfLibrary.Play(m);
                if (h == null) { QcfDiagnostics.Count(ref QcfDiagnostics.MotifSkipped); return; }
                s.Motif = h; s.MotifAmount = baseAmount;
                QcfDiagnostics.Count(ref QcfDiagnostics.MotifStarted);
                Vector4 g = Final(m, MotifClass);
                QcfDiagnostics.Sent("Motif " + m.Shader + " for " + s.Class + " L=" + m.Layer + " _QG=" + V(g) + " sec=" + m.Seconds.ToString("0.##") + " delay=" + m.Delay.ToString("0.##") +
                    " amount=" + m.Amount.ToString("0.##"));
            }
            catch (Exception x) { QcfDiagnostics.Fault("motif " + m.Shader, x); }
        }
        // The motif layer goes with its effect: stopped (fading, or at once) when the effect stops.
        static void StopMotif(QcfSlot s, bool fast)
        {
            QcfHandle m = s.Motif;
            if (m == null) return;
            if (!m.Ended) m.Stop(fast);
            s.Motif = null; s.MotifLayer = int.MinValue;
        }

        static float Ms(System.Diagnostics.Stopwatch sw) { return (float)sw.Elapsed.TotalMilliseconds; }

        public const string CloseStamp = "_Close", FormTexture = "_Form", NoiseTexture = "_QNoise", AtlasTexture = "_QAtlas";

        // FadeIn under the flash limiter (finding 13 of DIAGNOSIS.md): an area effect (technique, Domain, ultimate,
        // evolution) fades in over at least FlashLimitFadeIn (0.15 s); a small local effect (Local="true": a hit, a damage
        // packet, a summon, a status mark: a few cells, far below the area a general flash is measured over) over at
        // least FlashLimitFadeInLocal, so that a 0.5 s hit is not spent fading in. Flashes inside the shader still go
        // through q_flash (_QB.z), and the limiter's three starts per second stay.
        internal static float FadeIn(QcfFx fx, QcfConfig cfg, QcfTable table) { return LimitFadeIn(fx.FadeIn, fx.Local, cfg, table); }
        internal static float LimitFadeIn(float fadeIn, bool local, QcfConfig cfg, QcfTable table)
        {
            if (!cfg.FlashLimit) return fadeIn;
            return Math.Max(fadeIn, local ? table.FlashLimitFadeInLocal : table.FlashLimitFadeIn);
        }

        // The recipe values actually sent with a start, kept in a small ring for the tests and counted by source.
        // v0.5.3 pass 2: the shader really played (the per-matter variant or the base) and the matter it was chosen for.
        static void Sent(QcfCue cue, QcfFx fx, QcfPlay p, QcfTable table)
        {
            string source = (cue.Recipe != null ? cue.Recipe + ">" : "") + QcfRecipe.Resolve(table, cue).Source;
            Vector4 qr = Final(p, "_QR"), qo = Final(p, "_QO");
            QcfDiagnostics.Sent(cue.Class + " " + p.Shader + (p.Shader == fx.Shader ? " (base, m=" + p.Matter + ")" : "") + " ab=" + (cue.Ability ?? "-") + " _QR=" + V(qr) + " _QO=" + V(qo) +
                " from=" + source + " sec=" + fx.Seconds.ToString("0.##") + " in=" + p.FadeIn.ToString("0.##") + " out=" + p.FadeOut.ToString("0.##") + " noise=" + (p.Noise != null ? "y" : "n"));
            if (p.Shader == fx.Shader) QcfDiagnostics.Count(ref QcfDiagnostics.VariantBase); else QcfDiagnostics.Count(ref QcfDiagnostics.VariantPlayed);
        }
        static string V(Vector4 v) { return "(" + v.x.ToString("0.###") + "," + v.y.ToString("0.###") + "," + v.z.ToString("0.###") + "," + v.w.ToString("0.###") + ")"; }

        // Any thread. A technique's event arrived after damage packets of the same actor and the same turn (the bus raises
        // TechniqueResolved after the cast's gameplay, so its immediate packets come first): those packets that have not
        // inherited from this turn take this technique's recipe now (a waiting one at its start, a running one at once).
        public static int Rebind(int actor, long turn, int seq, string ability, string law, string lineage)
        {
            int n = 0;
            if (actor == 0 || turn < 0) return 0;
            lock (gate)
                for (int i = 0; i < slots.Count; i++)
                {
                    QcfSlot s = slots[i]; QcfCue c = s.Cue;
                    if (s.Class != QcfClass.Strike || c.Actor != actor || c.Turn != turn || c.Seq >= seq || c.InheritTurn == turn || s.State == QcfSlot.Closing) continue;
                    QcfCue copy = c.Describe(); copy.Ability = ability; copy.Law = law; copy.Lineage = lineage ?? c.Lineage; copy.InheritTurn = turn; copy.Recipe = "rebound";
                    s.Cue = copy; s.Rebound = true; n++;
                }
            if (n > 0) QcfDiagnostics.StrikeRebound += n;
            return n;
        }
        // Unity main thread: a running packet whose recipe changed gets the new _QR / _QO.
        static void Rerecipe(QcfSlot s, QcfTable table)
        {
            try
            {
                if (!s.Fx.Own || s.Handle == null) return;
                QcfCue cue; lock (gate) cue = s.Cue;
                QcfRecipeValue r = QcfRecipe.Resolve(table, cue);
                s.Handle.SetVector("_QR", r.QR); s.Handle.SetVector("_QO", r.QO);
                // the shader of a running packet stays the one it started with: a variant draws its own matter whatever _QR.x says
                QcfDiagnostics.Sent("Strike(rebound) " + s.Fx.Shader + " ab=" + (cue.Ability ?? "-") + " " + QcfRecipe.Text(r));
            }
            catch (Exception x) { QcfDiagnostics.Fault("rebind " + s.Fx.Shader, x); }
        }
        public const float SeedRange = 1000f;       // _QA.z is 0..1000 (SHADER_CONTRACT section 3)

        // The uniform contract (SHADER_CONTRACT.md section 3), set on every effect of our own shaders.
        // evo: an evolution's data; it gives stage, power, seed, alignment, variant and palette, plus _QE _QM1 _QM2.
        static List<QcfValue> Contract(QcfCue cue, QcfFx fx, QcfConfig cfg, QcfTable table, float seed, int x, int y, QcfEvo evo)
        {
            Color c1, c2, c3; table.Palette(cue, out c1, out c2, out c3);
            Vector4 qb = Qb(cue, fx, cfg, table), qd = Qd(cue, x, y);
            var list = new List<QcfValue>(10)
            {
                QcfValue.Vec("_QB", qb.x, qb.y, qb.z, qb.w),
                QcfValue.Vec("_QD", qd.x, qd.y, qd.z, qd.w)
            };
            Vector4 qa = Qa(cue, cfg, table, seed, evo);
            list.Add(QcfValue.Vec("_QA", qa.x, qa.y, qa.z, qa.w));
            if (evo == null)
                list.Add(QcfValue.Vec("_QC", table.Id("Element", cue.Element, 0f), table.ShapeOf(fx, cue), table.Id("Alignment", cue.Alignment, 0f), fx.Variant));
            else
            {
                // _QC = (0, 0, alignment, variant 0..2 as 0..1)
                list.Add(QcfValue.Vec("_QC", 0f, 0f, Mathf.Clamp(evo.Align, 0, 2), Mathf.Clamp01(evo.Variant / 2f)));
                list.Add(QcfValue.Vec("_QE", evo.Affinity, evo.Spin < 0 ? -1f : 1f, 0f, 0f));
                list.Add(QcfValue.Vec("_QM1", evo.Motifs[0], evo.Motifs[1], evo.Motifs[2], 0f));
                list.Add(QcfValue.Vec("_QM2", evo.Motifs[3], evo.Motifs[4], evo.Motifs[5], 0f));
                if (evo.Known) { c1 = evo.C1; c2 = evo.C2; c3 = evo.C3; }
            }
            list.Add(QcfValue.Col("_C1", c1)); list.Add(QcfValue.Col("_C2", c2)); list.Add(QcfValue.Col("_C3", c3));
            // v0.5.3 identity: Ability -> Law -> Lineage -> 0, or the event's own family (spawn kind, evolution edge, status).
            // A row of the table may still set _QR / _QO itself (its values are applied after these).
            QcfRecipeValue r = QcfRecipe.Resolve(table, cue);
            list.Add(QcfValue.Vec("_QR", r.QR.x, r.QR.y, r.QR.z, r.QR.w));
            list.Add(QcfValue.Vec("_QO", r.QO.x, r.QO.y, r.QO.z, r.QO.w));
            CountSource(r.Source);
            return list;
        }
        // Start-up rehearsal (QcfBusAdapter.Rehearse): the table's choice, the recipe and the uniform contract of a
        // synthetic cue, nothing admitted, nothing counted.
        internal static void Rehearse(QcfCue cue, QcfConfig cfg, QcfTable table)
        {
            int x, y;
            QcfFx fx = table.Pick(cue, cfg, false, out x, out y, null);
            QcfRecipe.Resolve(table, cue);
            quiet = true;
            try
            {
                // the whole composition of a start (contract, variant choice, motif layer), nothing played
                if (fx != null && fx.Own)
                {
                    QcfEvo evo; string why; QcfMotifRow row;
                    QcfPlay p = Compose(cue, fx, cfg, table, x < 0 ? 40 : x, y < 0 ? 12 : y, false, out evo);
                    MotifPlay(cue, fx, cfg, table, p, out why, out row);
                }
            }
            finally { quiet = false; }
        }
        [ThreadStatic] static bool quiet;

        // ---- stage 2 of the warm-up (first-use hitch): once a map is on screen, each own shader the library loaded
        // is played once through the library's own path (ShaderFX, the camera's material and blit chain) at strength 0
        // for 0.1 s, one per frame, before any real effect needs it. Amount 0: the shaders return the map unchanged.
        // v0.5.3 pass 2: the queue holds the BASE shaders only (QcfLibrary.OwnLoaded). The ~220 per-matter and motif variants
        // are not warmed at start (that would multiply the measured hitch budget by ~25). Stage 3 (WarmLineageStep): once
        // the player's lineage is known (QcfWatch.Turn, each player turn; it only acts when the lineage changes), the
        // variants of that lineage's matters LM1 / LM2 in every family shader and its motif LMf (QcfVariants.ForLineage,
        // at most 2 x 8 + 1 = 17) are drawn once each, one per frame, through QcfLibrary.WarmOne. Every other variant is
        // created by the driver at its first use (the hitch the base warm-up measured, about 1.5 ms per shader).
        static Queue<string> warmQueue;
        static int warmPlayed; static float warmMs;
        internal static void ArmLibraryWarmUp()
        {
            warmQueue = new Queue<string>(QcfLibrary.OwnLoaded()); warmPlayed = 0; warmMs = 0f;
            // a new boot (new shader objects): stage 3 starts again at the next player turn
            lineageDone.Clear(); lineageWarmed = null; lineageQueue = null; QcfDiagnostics.Warm3 = "waiting for the player's lineage";
        }
        static volatile string lineagePending;
        static string lineageWarmed;
        static Queue<string> lineageQueue;
        static int lineageDrawn; static float lineageMs;
        static readonly HashSet<string> lineageDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Any thread: the player's lineage key ("" or null: none). Only a change queues work.
        internal static void PlayerLineage(string lineage)
        {
            if (string.IsNullOrEmpty(lineage)) return;
            if (lineage != lineageWarmed) lineagePending = lineage;
        }
        // The variants stage 3 warms for this lineage, the ones already warmed left out (pure data: offline tests too).
        internal static List<string> LineageWarmList(QcfTable table, string lineage)
        {
            var list = QcfVariants.ForLineage(table, lineage);
            list.RemoveAll(n => lineageDone.Contains(n));
            return list;
        }
        static void WarmLineageStep(QcfTable table)
        {
            string pending = lineagePending;
            if (pending != null && pending != lineageWarmed && table != null)
            {
                lineagePending = null; lineageWarmed = pending;
                lineageQueue = new Queue<string>(LineageWarmList(table, pending)); lineageDrawn = 0; lineageMs = 0f; lineageMaxMs = 0f;
                if (lineageQueue.Count == 0) QcfDiagnostics.Warm3 = "lineage " + pending + ": no variant loaded";
            }
            if (lineageQueue == null || lineageQueue.Count == 0 || !QcfWorld.HasMapCamera || !QcfWorld.OnStage) return;
            string name = lineageQueue.Dequeue();
            lineageDone.Add(name);
            float ms = QcfLibrary.WarmOne(name);
            if (ms >= 0f) { lineageDrawn++; lineageMs += ms; if (ms > lineageMaxMs) lineageMaxMs = ms; }
            if (lineageQueue.Count == 0)
                QcfDiagnostics.Warm3 = "lineage " + lineageWarmed + ": " + lineageDrawn + " variants, " + lineageMs.ToString("0.0") + " ms over " + lineageDrawn + " frames, max " + lineageMaxMs.ToString("0.0") + " ms";
        }
        static float lineageMaxMs;
        // Adversarial review (INTEGRATION.md 14.7): stage 3 first waited for a frame without ANY slot, but a passive rim,
        // a status indicator or an open Domain is a slot for as long as it lasts (often the whole session), so the
        // lineage variants were never drawn. Quiet now = no stamp, and every slot is a sustained effect that has been
        // running (on screen) for at least Warm3SettleMS: never a one-shot, a waiting start, a closing animation or the
        // first seconds of a Domain / wind-up (opening 1.4-1.8 s, its motif layer up to 3.4 s).
        internal const long Warm3SettleMS = 4000;
        internal static bool Warm3Quiet(List<QcfSlot> work, int stamps, long now)
        {
            if (stamps > 0) return false;
            lock (gate)
                for (int i = 0; i < work.Count; i++)
                {
                    QcfSlot s = work[i];
                    if (s.Sustain == QcfSustain.None || s.State != QcfSlot.Running || s.Handle == null || now - s.PlayedMS < Warm3SettleMS) return false;
                }
            return true;
        }
        static List<QcfValue> Warm(QcfCue cue, QcfFx fx, QcfConfig cfg, QcfTable table)
        {
            quiet = true;
            try { return Contract(cue, fx, cfg, table, 0.5f, 40, 12, null); } finally { quiet = false; }
        }
        static void WarmLibraryStep(QcfConfig cfg, QcfTable table)
        {
            if (warmQueue == null || warmQueue.Count == 0 || cfg == null || table == null || !QcfWorld.HasMapCamera || !QcfWorld.OnStage) return;
            XRL.XRLGame game;
            if (!QcfWorld.InGame(out game)) return;
            string name = warmQueue.Dequeue();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var cue = new QcfCue { Class = QcfClass.Technique, ActorX = 40, ActorY = 12, ActorSeen = true, Zone = "qeb.warm" };
                var fx = new QcfFx { Shader = name, Own = true };
                var p = new QcfPlay
                {
                    Shader = name, Seconds = 0.1f, Amount = 0f, Layer = -100000, X = 40, Y = 12,
                    Contract = Warm(cue, fx, cfg, table), TextureName = "_QMask", Texture = QcfTextures.Empty(),
                    Noise = QcfTextures.Noise(), Atlas = QcfTextures.Atlas()
                };
                QcfLibrary.Play(p);
                warmPlayed++;
            }
            catch (Exception x) { QcfDiagnostics.Note("library warm-up " + name + ": " + x.Message); }
            warmMs += (float)sw.Elapsed.TotalMilliseconds;
            if (warmQueue.Count == 0) QcfDiagnostics.Warm2 += "; library pass " + warmPlayed + " shaders, " + warmMs.ToString("0.0") + " ms over " + warmPlayed + " frames";
        }

        static void CountSource(string source)
        {
            if (quiet) return;
            switch (source)
            {
                case "ability": QcfDiagnostics.Count(ref QcfDiagnostics.RecipeAbility); break;
                case "law": QcfDiagnostics.Count(ref QcfDiagnostics.RecipeLaw); break;
                case "lineage": QcfDiagnostics.Count(ref QcfDiagnostics.RecipeLineage); break;
                case "none": QcfDiagnostics.Count(ref QcfDiagnostics.RecipeNone); break;
                default: QcfDiagnostics.Count(ref QcfDiagnostics.RecipeFamily); break;
            }
        }
        // _QB = (reduced motion, readability, flash limit, 0): the options part of the contract.
        static Vector4 Qb(QcfCue cue, QcfFx fx, QcfConfig cfg, QcfTable table)
        {
            bool reduced = cfg.Reduced || cue.Has(QcfTag.Reduced);
            return new Vector4(reduced ? 1f : 0f, fx.Readability >= 0f ? Mathf.Clamp01(fx.Readability) : table.Readability, cfg.FlashLimit ? 1f : 0f, 0f);
        }
        // _QA = (stage, power, seed, quality); an evolution: (stage, stage / 5, seed, quality).
        static Vector4 Qa(QcfCue cue, QcfConfig cfg, QcfTable table, float seed, QcfEvo evo)
        {
            if (evo == null) return new Vector4(Mathf.Clamp(cue.Stage, 0, 5), table.Power(cue), seed, cfg.Quality);
            int stage = Mathf.Clamp(evo.Stage, 0, 5);
            return new Vector4(stage, stage / 5f, seed, cfg.Quality);
        }

        // Unity main thread, after the options changed. The effects that are still allowed keep running, but they were
        // started with the old values: strength (intensity), and for our own shaders _QB (reduced motion, flash limit)
        // and _QA.w (quality). Without this a Domain opened before a switch to Reduced motion kept moving until it
        // closed (native test E2E 1, launch e2e2: _QB.x stayed 0 and the pass kept changing ~12,000 pixels per 0.25 s).
        public static void Retune(QcfConfig cfg, QcfTable table)
        {
            if (cfg == null || table == null) return;
            var live = new List<QcfSlot>();
            lock (gate) for (int i = 0; i < slots.Count; i++) if (slots[i].State == QcfSlot.Running && slots[i].Handle != null) live.Add(slots[i]);
            for (int i = 0; i < live.Count; i++)
            {
                QcfSlot s = live[i];
                try
                {
                    if (s.Handle.Ended) continue;
                    s.Handle.Strength(Mathf.Clamp(s.Fx.Amount * cfg.Strength, 0f, 3f));
                    if (!s.Fx.Own) continue;
                    QcfCue cue; lock (gate) cue = s.Cue;
                    QcfEvo evo = cue.Class == QcfClass.Evolution ? table.Evolution(cue) : null;
                    float seed = evo != null && evo.Seed >= 0 ? evo.Seed : Seed(cue) * SeedRange;
                    Vector4 qb = Qb(cue, s.Fx, cfg, table), qa = Qa(cue, cfg, table, seed, evo);
                    s.Handle.SetVector("_QB", qb);
                    s.Handle.SetVector("_QA", qa);
                    // the motif layer: the same options; gone below the table's MotifQuality
                    if (s.Motif != null && !s.Motif.Ended)
                    {
                        if (cfg.Quality < table.MotifQuality) StopMotif(s, false);
                        else { s.Motif.Strength(Mathf.Clamp(s.MotifAmount * cfg.Strength, 0f, 3f)); s.Motif.SetVector("_QB", qb); s.Motif.SetVector("_QA", qa); }
                    }
                }
                catch (Exception x) { QcfDiagnostics.Fault("retune " + s.Fx.Shader, x); }
            }
        }

        // _QD: xy origin (caster / attacker / owner), zw aim (target / defender / aimed point). A Domain: xy its
        // anchor, zw its facing as a unit vector in cell space (SHADER_CONTRACT section 4, _QebDomain).
        static Vector4 Qd(QcfCue cue, int x, int y)
        {
            float ox = cue.OriginX >= 0 ? cue.OriginX : cue.ActorX >= 0 ? cue.ActorX : x, oy = cue.OriginX >= 0 ? cue.OriginY : cue.ActorX >= 0 ? cue.ActorY : y;
            float ax = x, ay = y;
            if (cue.AimX >= 0) { ax = cue.AimX; ay = cue.AimY; }
            else if (cue.TargetX >= 0) { ax = cue.TargetX; ay = cue.TargetY; }
            if (cue.Class == QcfClass.DomainOpen) return DomainQd(cue.AnchorX >= 0 ? cue.AnchorX : x, cue.AnchorX >= 0 ? cue.AnchorY : y, cue.Facing);
            // another record with a facing: origin = its anchor, aim = anchor + facing
            if (cue.AnchorX >= 0 && !double.IsNaN(cue.Facing)) { ox = cue.AnchorX; oy = cue.AnchorY; ax = ox + (float)Math.Cos(cue.Facing); ay = oy + (float)Math.Sin(cue.Facing); }
            return new Vector4(ox, oy, ax, ay);
        }
        static Vector4 DomainQd(float x, float y, double facing)
        {
            double f = double.IsNaN(facing) ? 0.0 : facing;
            return new Vector4(x, y, (float)Math.Cos(f), (float)Math.Sin(f));
        }
        // 0..1 from the event's own numbers: the same event always looks the same, and no game random number is drawn.
        static float Seed(QcfCue cue)
        {
            uint h = unchecked((uint)cue.Seq * 2654435761u ^ (uint)cue.Actor * 40503u);
            return (h >> 8 & 0xFFFF) / 65536f;
        }
        // Two live effects on one layer are drawn in no reliable order: every start gets a layer of its own,
        // band .. band + LayerSpan - 1 (the bands of the table are at least LayerSpan apart).
        const int LayerSpan = 40;
        // motif: the layer just above is kept for the slot's motif overlay too (drawn over its own effect, ART_TECH_CONTRACT 7b).
        static int NextLayer(QcfSlot s, int band, bool motif)
        {
            lock (gate)
            {
                int layer = band, span = motif ? LayerSpan - 1 : LayerSpan;
                // review 14.7: a restart without a new motif keeps the layer of the slot's motif if it still runs (the
                // effect must not land on it), else frees that reservation
                bool keep = !motif && s.Motif != null && !s.Motif.Ended;
                if (!motif && !keep) s.MotifLayer = int.MinValue;
                for (int tries = 0; tries < LayerSpan; tries++)
                {
                    layerSerial = (layerSerial + 1) % span; layer = band + layerSerial;
                    if (!Taken(s, layer) && (!motif || !Taken(s, layer + 1)) && (!keep || layer != s.MotifLayer)) break;
                }
                s.Layer = layer;
                if (motif) s.MotifLayer = layer + 1;
                return layer;
            }
        }
        static bool Taken(QcfSlot s, int layer)
        {
            for (int i = 0; i < slots.Count; i++) if (slots[i] != s && (slots[i].Layer == layer || slots[i].MotifLayer == layer)) return true;
            return false;
        }

        static void Move(QcfSlot s, QcfTable table)
        {
            try
            {
                QcfCue cue; int x, y;
                lock (gate) { cue = s.Cue; x = s.X; y = s.Y; }
                s.Handle.Move(x, y);
                QcfHandle m = s.Motif != null && !s.Motif.Ended ? s.Motif : null;
                if (m != null) m.Move(x, y);
                if (!s.Fx.Own) return;
                float ax = x, ay = y;
                Vector4 qd;
                if (s.Class == QcfClass.DomainOpen) qd = DomainQd(x, y, cue.Facing);
                else
                {
                    if (!double.IsNaN(cue.Facing)) { ax = x + (float)Math.Cos(cue.Facing); ay = y + (float)Math.Sin(cue.Facing); }
                    qd = new Vector4(x, y, ax, ay);
                }
                s.Handle.SetVector("_QD", qd);
                if (m != null) m.SetVector("_QD", qd);
                if (s.Mask != null && cue.Area != null) { QcfBusAdapter.FillMask(cue, s.Mask.Bytes); QcfTextures.Upload(s.Mask); }
            }
            catch (Exception x) { QcfDiagnostics.Fault("move " + s.Fx.Shader, x); }
        }

        // What the player sees of a Domain, a wind-up or a rim changes while it is open. The gameplay mod samples it
        // on every frame it renders for the overlays this mod holds; the mask keeps the seen cells only.
        static void Resee(QcfSlot s)
        {
            try
            {
                QcfCue cue; int x, y;
                lock (gate) { cue = s.Cue; x = s.X; y = s.Y; }
                bool changed;
                if (s.Sustain == QcfSustain.Rim) changed = QcfBusAdapter.FillRimMask(x, y, cue.Radius, s.Mask.Bytes, ref s.RimSum);
                else { changed = QcfBusAdapter.Resight(cue); if (changed) QcfBusAdapter.FillMask(cue, s.Mask.Bytes); }
                if (changed) QcfTextures.Upload(s.Mask);
            }
            catch (Exception x) { QcfDiagnostics.Fault("sight " + s.Fx.Shader, x); }
        }

        // A sustained effect whose game state is still open ended without us (the library was cleared, its camera
        // component was removed, the effect never appeared): play it again, a few times at most.
        static void Reassert(QcfSlot s, QcfConfig cfg, QcfTable table, long now)
        {
            if (cfg == null || table == null || !QcfWorld.HasMapCamera || now - s.PlayedMS < ReassertGapMS) return;
            if (s.Retries >= ReassertMax) { QcfDiagnostics.Note("gave up on " + s.Fx.Shader + " after " + ReassertMax + " restarts"); Fail(s); return; }
            s.Retries++; s.Handle = null; QcfDiagnostics.Count(ref QcfDiagnostics.Stopped);
            if (Start(s, cfg, table, now)) QcfDiagnostics.Count(ref QcfDiagnostics.Reasserted); else Fail(s);
        }

        // Could not be drawn after it was answered: the slot goes. A cell overlay it replaced cannot be handed
        // back alone (see Abandon): every effect that replaces an overlay closes and the bus releases them all.
        static void Fail(QcfSlot s)
        {
            bool overlay; lock (gate) overlay = s.Overlay && s.State != QcfSlot.Closing;
            Finish(s, true);
            if (!overlay) return;
            lock (gate) for (int i = slots.Count - 1; i >= 0; i--) if (slots[i].Overlay && slots[i].State != QcfSlot.Closing) Leave(slots[i], i, false);
            QcfBusAdapter.ReleaseOverlays();
        }

        // clean: the effect has really ended, so its texture can be used again at once.
        static void Finish(QcfSlot s, bool clean)
        {
            lock (gate) { s.State = QcfSlot.Done; slots.Remove(s); }
            if (s.Handle != null) QcfDiagnostics.Count(ref QcfDiagnostics.Stopped);
            if (s.Mask != null) { if (clean) QcfTextures.Return(s.Mask); else QcfTextures.Retire(s.Mask); }
            if (s.Form != null) QcfForms.Release(s.Form, clean);
            // its motif layer goes with it (a timed motif of the same duration has ended already; the rest stop now)
            StopMotif(s, !clean);
            s.Mask = null; s.Form = null; s.Handle = null;
        }
    }
}
