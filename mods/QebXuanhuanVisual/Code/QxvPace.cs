// QEB Xuanhuan Visual Overhaul - when to search the loaded objects (v0.7.1, FX-001).
//
// UnityEngine's FindObjects... calls look through every loaded object. Measured in the game (v0.9.3.1, 1920x1080, 165
// frames per second): about 9.5 ms for one search. The interface tiles did it every 12 frames, 14 times a second here,
// and the theme did three or four in one frame twice a second (32 to 50 ms).
// Now a search is made when something that shows new objects has happened (another screen, a turn, a new tile sprite),
// not more often than MinGap; on the map with nothing happening only every Idle seconds. A screen other than the map
// can add rows without any sign, so there it is made every MinGap.
using XRL.Core;

namespace QebXuanhuanVisual
{
    public sealed class QxvPace
    {
        public readonly float MinGap, Idle;
        string view; long sign; int left = 2; float last = float.NegativeInfinity;   // left: searches still owed to the last sign

        public QxvPace(float minGap, float idle) { MinGap = minGap; Idle = idle; }

        /// <summary>Make the next question answer yes.</summary>
        public void Now() { left = 2; last = float.NegativeInfinity; }

        /// <summary>True when a search is due; the caller makes it. A sign seen inside MinGap is kept, not lost.</summary>
        public bool Due(string nowView, long nowSign, float now)
        {
            bool other = nowView != view;
            if (other || nowSign != sign) { view = nowView; sign = nowSign; left = 2; }   // two: rows can appear a moment after their sign
            float since = now - last;
            if (!other && since < MinGap) return false;
            if (left == 0 && nowView == "Stage" && since < Idle) return false;
            if (left > 0) left--;
            last = now; return true;
        }

        // ---- what the game shows now (interface thread; plain reads) -------------------------------------------
        public static string View { get { GameManager gm = GameManager.Instance; return gm == null ? null : gm.CurrentGameView; } }
        public static long Turn { get { XRLCore core = XRLCore.Core; return core == null || core.Game == null ? -1L : core.Game.Segments; } }
    }
}
