using System;
using System.IO;
using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Meta;
using DominoSmash.UI;
using UnityEngine;

namespace DominoSmash.App
{
    /// <summary>Test and tooling seams: data-folder override, custom (non-campaign) levels and editor launches.</summary>
    public sealed partial class AppRoot
    {
        /// <summary>Tests redirect save, analytics and diagnostics files here (null: Application.persistentDataPath).</summary>
        public static string DataRootOverride;

        private static string DataRoot => string.IsNullOrEmpty(DataRootOverride) ? Application.persistentDataPath : DataRootOverride;

        private bool _replayPending;

        /// <summary>
        /// Plays a level outside the campaign (level editor, QA): nothing is recorded in progression or rewards.
        /// With <paramref name="replaySolution"/> the cannon takes the recorded solution's aim and fires once aiming starts.
        /// </summary>
        public void PlayCustomLevel(LevelDefinition level, bool replaySolution)
        {
            if (!_booted || level == null) return;
            _play.Mode = PlayModes.Custom;
            _play.Modifier = ChallengeModifier.None;
            _play.Endless = null;
            _play.FailStreak = 0;
            _play.WorldNumber = level.world;
            _play.IndexInWorld = level.index;
            _play.WorldName = "Level editor";
            StartLevel(level);
            _replayPending = replaySolution && level.solution != null && level.solution.hasSolution;
        }

        private void TickReplay()
        {
            if (!_replayPending || _session == null) return;
            if (_session.State == SessionState.Intro)
            {
                _session.SkipIntro();
                return;
            }

            if (_session.State != SessionState.Aiming) return;
            _replayPending = false;
            SolutionDefinition solution = _session.Level.solution;
            _session.Aim.Set(solution.yaw, solution.pitch, solution.power);
            _session.RefreshPreview();
            _session.Fire();
        }

#if UNITY_EDITOR
        [Serializable]
        private sealed class DevLaunchRequest
        {
            public string levelPath = "";
            public bool replaySolution;
        }

        /// <summary>Written by the Level Editor window ("Play in game", "Replay solution"); read once after boot, then deleted.</summary>
        public static string DevLaunchPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "DominoSmash", "editor", "dev-launch.json"));

        private bool TryDevLaunch()
        {
            string path = DevLaunchPath;
            if (!File.Exists(path)) return false;
            try
            {
                var request = JsonUtility.FromJson<DevLaunchRequest>(File.ReadAllText(path));
                File.Delete(path);
                if (request == null || string.IsNullOrEmpty(request.levelPath) || !File.Exists(request.levelPath)) return false;
                if (!LevelSerializer.TryParse(File.ReadAllText(request.levelPath), out LevelDefinition level, out string error))
                {
                    Log.Error("Dev", "Level editor launch failed: " + error);
                    return false;
                }

                PlayCustomLevel(level, request.replaySolution);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("Dev", "Level editor launch failed: " + e.Message);
                return false;
            }
        }
#else
        private bool TryDevLaunch()
        {
            return false;
        }
#endif
    }
}
