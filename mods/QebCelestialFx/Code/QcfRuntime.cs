using System;
using System.Threading;
using UnityEngine;
using XRL;
using XRL.Core;
using XRL.World;

// Start-up, the once-per-frame driver and the lifetime rules. Nothing here is saved: no part, no effect, no game
// system, and the one event registration is transient (Serialize: false).
namespace QebCelestialFx
{
    // The game invokes [ModSensitiveCacheInit] methods at the end of ModManager.Init (Unity main thread, once per
    // launch, after every mod is compiled) and again on a configuration hot-load. The handler it leads to is a
    // static of the process, so it serves a new game and a loaded game alike.
    [HasModSensitiveStaticCache]
    public static class QcfBoot
    {
        [ModSensitiveCacheInit]
        public static void Init()
        {
            try
            {
                QcfLifetime.Hook();
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.uiQueue != null) gm.uiQueue.queueTask(QcfDriver.Ensure);
                else QcfDiagnostics.Note("no UI queue at start-up; shader effects stay off");
            }
            catch (Exception x) { QcfDiagnostics.Fault("start-up", x); }
        }
    }

    // When effects end without a closing event of the bus.
    //   new game, load         [GameBasedCacheInit] (XRLCore.ResetGameBasedStaticCaches), [CallAfterGameLoaded]
    //   zone change            ZoneActivatedEvent through a transient handler on the game; also the zone id every
    //                          bus event carries, and the active zone read once per frame
    //   death, quit to menu    XRLGame.Running and GameManager.CurrentGameView, read once per frame (the engine
    //                          sends no event for the end of a game)
    [HasGameBasedStaticCache]
    [HasCallAfterGameLoaded]
    public static class QcfLifetime
    {
        sealed class ZoneListener : IEventHandler
        {
            public bool HandleEvent(ZoneActivatedEvent E) { QcfLifetime.ZoneActivated(E.Zone); return true; }
        }
        static readonly ZoneListener listener = new ZoneListener();
        static readonly Action<XRLCore> beginTurn = BeginPlayerTurn;
        static volatile XRLGame listening;
        // Unity main thread only
        static XRLGame polledGame; static string polledZone; static bool polledIn;

        internal static void Hook()
        {
            // at every start-up: the game empties its list just before (ModManager.ResetModSensitiveStaticCaches)
            XRLCore.RemoveOnBeginPlayerTurnCallback(beginTurn); XRLCore.RegisterOnBeginPlayerTurnCallback(beginTurn);
        }

        [GameBasedCacheInit]
        public static void GameReset() { listening = null; Void(); }

        [CallAfterGameLoaded]
        public static void GameLoaded()
        {
            Void();
            try { Listen(); } catch (Exception x) { QcfDiagnostics.Fault("zone listener", x); }
        }

        // Every effect and every remembered record is void. Any thread.
        internal static void Void()
        {
            try { QcfDiagnostics.Count(ref QcfDiagnostics.Resets); QcfBusAdapter.Forget(); QcfDirector.Abandon(null, true); }
            catch (Exception x) { QcfDiagnostics.Fault("reset", x); }
        }

        // Turn thread, at the start of a player turn: a new game gets its listener here.
        static void BeginPlayerTurn(XRLCore core)
        {
            try { Listen(); } catch (Exception x) { QcfDiagnostics.Fault("zone listener", x); }
            // v0.5.3: status indicators and summon dispersal, read-only (QcfWatch)
            if (QcfState.Ready) QcfWatch.Turn();
        }
        static void Listen()
        {
            XRLGame game = The.Game;
            if (game == null || ReferenceEquals(game, listening)) return;
            game.RegisterEvent(listener, ZoneActivatedEvent.ID);      // Serialize defaults to false: not written to the save
            listening = game;
        }
        static void ZoneActivated(Zone zone)
        {
            try
            {
                // the event is also sent for zones that are not displayed (the journal's world map)
                if (zone == null || !ReferenceEquals(zone, The.ActiveZone)) return;
                QcfBusAdapter.ZoneIs(zone.ZoneID);
            }
            catch (Exception x) { QcfDiagnostics.Fault("zone change", x); }
        }

        // Unity main thread, once per frame. Reads references only.
        internal static void Poll()
        {
            XRLGame game;
            bool playing = QcfWorld.InGame(out game);
            if (!playing)
            {
                if (polledIn || QcfDirector.Count > 0) Void();
                polledIn = false; polledGame = null; polledZone = null;
                return;
            }
            if (!ReferenceEquals(game, polledGame)) { if (polledGame != null) Void(); polledGame = game; polledZone = null; }
            polledIn = true;
            string zone = QcfWorld.ActiveZoneId(game);
            if (zone != null && zone != polledZone) { polledZone = zone; QcfBusAdapter.ZoneIs(zone); }
        }
    }

    // One component on a GameObject of its own (never on an object of the game or of the library).
    // Update: options, lifetime, the director. Camera.onPostRender: the overlay stamp of the bus, once per frame
    // the map camera really rendered and this mod is able to draw (QcfDirector.Renewing).
    public sealed class QcfDriver : MonoBehaviour
    {
        const int OptionFrames = 32, FaultLimit = 10;
        static QcfDriver instance;
        static readonly Camera.CameraCallback postRender = PostRender;
        int frame, faults, usable;

        // Unity main thread (queued on the game's UI queue at start-up).
        public static void Ensure()
        {
            try
            {
                if (instance == null)
                {
                    var go = new UnityEngine.GameObject("QEB Celestial Effects");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<QcfDriver>();
                }
                instance.Boot();
            }
            catch (Exception x) { QcfDiagnostics.Fault("attach", x); }
        }

        void Boot()
        {
            QcfState.Ready = false; QcfState.Failed = false; faults = 0;
            QcfDirector.Abandon(null, true);
            QcfTable table = QcfTable.Load();
            // the shared noise / atlas first: the warm-up of the probe binds them
            QcfTextures.LoadShared(QcfWorld.OwnModFolder(table == null ? null : table.Path));
            QcfLibrary.Probe(table == null ? (System.Collections.Generic.IEnumerable<string>)new string[0] : table.ShaderNames());
            usable = table == null ? 0 : table.Resolve();
            // v0.5.3 pass 2: the per-matter / motif variant lookup (contract 7a / 7b), cached once from what the probe found
            QcfVariants.Rebuild(table == null ? null : table.OwnShaderNames());
            QcfConfig cfg = QcfConfig.Read();
            QcfState.Table = table; QcfState.Config = cfg; QcfState.Booted = true;
            // v0.5.3 warm-up of the code paths (stage 1b) and, once a map shows, of the library path (stage 2)
            if (table != null && QcfLibrary.Available) { QcfBusAdapter.Rehearse(table, cfg); QcfDirector.ArmLibraryWarmUp(); }
            Apply(cfg);
            string status = "library " + QcfLibrary.Version + (QcfLibrary.Available ? " available (" : " NOT available (") + QcfLibrary.Status + ")";
            QcfDiagnostics.Library = status;
            MetricsManager.LogInfo("QEB Celestial Effects " + QcfWorld.OwnVersion() + ": " + status + "; mapping table " +
                (table == null ? "not loaded" : table.Rows + " rows, " + table.Candidates + " candidates, " + table.Rejected + " rejected, usable: " + table.Usable(true) + " own + " + table.Usable(false) + " stock placeholders" +
                    "; data: " + table.Evolutions + " evolution edges, " + table.DataIds + " generated ids, " + table.DataRejected + " rejected" +
                    " (" + table.DataNote + "; table and data read in " + table.LoadMs.ToString("0") + " ms)" + "; recipe sets: " + RecipeCounts(table) +
                    "; variants: " + QcfVariants.Note + " (" + QcfLibrary.RegisterNote + "), " + table.MotifRows + " motif rows, motif layer from quality " + table.MotifQuality) +
                "; bus API " + QcfBusAdapter.Api + (QcfBusAdapter.ApiOk ? "" : " (unsupported, this mod knows " + QcfBusAdapter.SupportedApi + ")") +
                "; options: " + cfg + "; handler " + (QcfState.Ready ? "installed" : "not installed (the gameplay mod draws its own effects)") + "; " + QcfLibrary.WarmNote + "; " + QcfDiagnostics.Warm2 +
                "; textures: " + QcfDiagnostics.Noise + ".");
        }
        static readonly string[] RecipeSets = { "M1", "M2", "Mo", "P1", "P2", "Mf", "Im", "W2", "LawM1", "LM1", "WMo", "SpM1", "StM1", "StStyle", "EvM1" };
        static string RecipeCounts(QcfTable t)
        {
            var b = new System.Text.StringBuilder();
            foreach (string s in RecipeSets) { if (b.Length > 0) b.Append(' '); b.Append(s).Append('=').Append(t.SetSize(s)); }
            return b.ToString();
        }

        // Installs the handler only while something can be drawn; otherwise the gameplay mod runs as without this mod.
        void Apply(QcfConfig cfg)
        {
            bool want = !QcfState.Failed && QcfLibrary.Available && QcfState.Table != null && usable > 0 && cfg != null && cfg.Active && QcfBusAdapter.ApiOk;
            if (want) { QcfState.Ready = QcfBusAdapter.Install(); return; }
            bool was = QcfState.Ready;
            QcfState.Ready = false;
            QcfBusAdapter.Uninstall();
            if (was || QcfDirector.Count > 0) QcfDirector.Abandon(null, false);
        }

        void Refresh()
        {
            QcfConfig now = QcfConfig.Read(), old = QcfState.Config;
            if (!now.Same(old))
            {
                QcfState.Config = now;
                // effects the new options no longer allow
                QcfDirector.Abandon(delegate (QcfSlot s)
                {
                    return !now.Allows(QcfClasses.Group(s.Class)) || (s.Fx.Warp && now.NoWarp) || (s.Fx.Colour && now.NoColour) || (s.Fx.Flash && now.FlashLimit) ||
                        (!s.Fx.ReducedOk && now.Reduced);
                }, false);
                // the ones that stay get the new strength, reduced motion, flash limit and quality
                QcfDirector.Retune(now, QcfState.Table);
            }
            Apply(now);
        }

        void OnEnable() { Camera.onPostRender += postRender; }
        void OnDisable() { Camera.onPostRender -= postRender; QcfDirector.Renewing = false; }

        void Update()
        {
            if (!QcfState.Booted || QcfState.Failed) return;
            try
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                QcfDiagnostics.Frame = Time.frameCount;
                if (++frame % OptionFrames == 0) Refresh();
                QcfLifetime.Poll();
                QcfDirector.Tick();
                faults = 0;
                float ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency;
                if (ms > QcfDiagnostics.SlowestUpdateMs) QcfDiagnostics.Timed("frame=" + Time.frameCount + " ms=" + ms.ToString("0.00") + " running=" + QcfDirector.Count, ms, false);
                QcfDiagnostics.Mark("update", ms);
            }
            catch (Exception x)
            {
                QcfDiagnostics.Fault("frame", x);
                if (++faults < FaultLimit) return;
                // repeated failure: off for the rest of the session, everything handed back
                QcfState.Failed = true; QcfState.Ready = false; QcfDirector.Renewing = false;
                try { QcfBusAdapter.Uninstall(); QcfDirector.Abandon(null, true); } catch (Exception) { }
                QcfDiagnostics.Note("switched off after " + FaultLimit + " failed frames in a row");
            }
        }

        // After the map camera rendered a frame and before the image effects of that frame run.
        static void PostRender(Camera cam)
        {
            try { if (QcfDirector.Renewing && cam == GameManager.cameraMainCamera) QcfBusAdapter.RenewOverlay(); }
            catch (Exception) { }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            QcfState.Ready = false;
            try { QcfBusAdapter.Uninstall(); QcfDirector.Abandon(null, true); QcfTextures.DestroyAll(); QcfForms.DestroyAll(); } catch (Exception) { }
        }
    }
}
