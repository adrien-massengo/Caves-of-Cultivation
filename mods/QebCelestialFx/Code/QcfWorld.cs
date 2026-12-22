using System;
using System.Threading;
using XRL;
using XRL.Core;
using XRL.World;

namespace QebCelestialFx
{
    // The few engine reads this mod makes. Read-only; nothing here changes a game object.
    internal static class QcfWorld
    {
        public static bool OnMainThread
        {
            get { GameManager gm = GameManager.Instance; return gm != null && gm.uiQueue != null && gm.uiQueue.threadContext == Thread.CurrentThread; }
        }
        // Runs now when already on the Unity main thread, otherwise on the next pass of the game's UI queue.
        public static void RunOnMain(Action a)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.uiQueue == null) return;
            if (gm.uiQueue.threadContext == Thread.CurrentThread) a(); else gm.uiQueue.queueTask(a);
        }

        public static bool HasMapCamera { get { return GameManager.MainCamera != null; } }
        // The map view is showing (not a full-screen page, not the main menu).
        public static bool OnStage { get { GameManager gm = GameManager.Instance; return gm != null && gm.CurrentGameView == Options_StageView; } }
        const string Options_StageView = "Stage";      // XRL.UI.Options.StageViewID

        // A game is being played: an instance exists, it runs, and the main menu is not the current view.
        public static bool InGame(out XRLGame game)
        {
            game = The.Game;
            if (game == null || !game.Running) return false;
            GameManager gm = GameManager.Instance;
            return gm == null || gm.CurrentGameView != "MainMenu";
        }
        public static string ActiveZoneId(XRLGame game)
        {
            Zone z = game == null || game.ZoneManager == null ? null : game.ZoneManager.ActiveZone;
            return z == null ? null : z.ZoneID;
        }

        // Called on the thread that raised the bus event only.
        public static GameObject Player() { return The.Player; }

        // The folder of Qud Evolution Benchmark: the mod whose assembly holds the bus (XRL.ModManager.GetMod(Assembly)),
        // else the mod registered under its ID (ModInfo.ID is the manifest ID without '.'). Null when unknown.
        public const string GameplayModId = "qebmodevolutionbenchmark";
        public static string GameplayModFolder()
        {
            ModInfo mod = ModManager.GetMod(QcfBusAdapter.GameplayAssembly) ?? ModManager.GetMod(GameplayModId);
            return mod == null || string.IsNullOrEmpty(mod.Path) ? null : mod.Path;
        }
        public static bool OnTurnThread { get { return XRLCore.IsCoreThread; } }

        // Unity main thread, once per frame for each status indicator: its creature still exists in that zone
        // (IsValid: Physics and the graveyard flag; CurrentCell: Physics.CurrentCell; fields only). Sight is decided
        // once per turn by QcfWatch: the zone's visibility array is rebuilt on the turn thread and is not read here.
        public static bool FollowSeen(GameObject o, string zone)
        {
            if (o == null) return true;
            try
            {
                if (!o.IsValid()) return false;
                Cell c = o.CurrentCell;
                return c != null && c.ParentZone != null && c.ParentZone.ZoneID == zone;
            }
            catch (Exception) { return true; }
        }

        // The version of the manifest, for the log.
        public static string OwnVersion()
        {
            try { ModInfo mod = ModManager.GetMod(typeof(QcfWorld).Assembly); if (mod != null && mod.Manifest != null) return mod.Manifest.Version.ToString(); }
            catch (Exception) { }
            return "(version unknown)";
        }

        // This mod's own folder (Textures/qeb_noise.png): the mod of this assembly, else the folder of the table.
        public static string OwnModFolder(string tablePath)
        {
            try
            {
                ModInfo mod = ModManager.GetMod(typeof(QcfWorld).Assembly);
                if (mod != null && !string.IsNullOrEmpty(mod.Path)) return mod.Path;
            }
            catch (Exception) { }
            return string.IsNullOrEmpty(tablePath) ? null : System.IO.Path.GetDirectoryName(tablePath);
        }
    }
}
