#if SMASH_PREVIEW
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DominoSmash.Levels;
using DominoSmash.Physics;
using DominoSmash.Gameplay;
using UnityEngine;

namespace DominoSmash.App
{
    public sealed partial class AppRoot
    {
        private IEnumerator PreviewRun()
        {
            var args = Environment.GetCommandLineArgs();
            string folder = Path.Combine(Application.dataPath, "../QA");
            Directory.CreateDirectory(folder);
            string list = Environment.GetEnvironmentVariable("SMASH_LIST") ?? "3,11,16,18,20";
            var ids = Catalog.OrderedLevelIds();
            Application.targetFrameRate = -1;
            _time.SlowMotionEnabled = false;
            Debug.Log($"VIEW {Screen.width}x{Screen.height}");
            bool taps = Array.IndexOf(args, "-taps") >= 0;
            bool live = Array.IndexOf(args, "-live") >= 0;
            bool capture = Array.IndexOf(args, "-movie") >= 0;
            var scene = capture ? new RenderTexture(540, 960, 24, RenderTextureFormat.ARGB32) : null;
            var panel = capture ? new RenderTexture(540, 960, 0, RenderTextureFormat.ARGB32) : null;
            if (capture)
            {
                _camera.targetTexture = scene;
                _config.Panel.clearColor = true;
                _config.Panel.colorClearValue = Color.clear;
                _config.Panel.targetTexture = panel;
            }
            int frames = 0;
            var events = new List<string>();
            if (capture) AudioService.PreviewVoice = (name, volume, pitch, pan) =>
                events.Add(FormattableString.Invariant($"{frames},{name},{volume},{pitch},{pan}"));
            var memory = new Meta.MemorySaveStorage();
            var save = new Meta.SaveSystem(memory);
            var progress = save.Load();
            progress.levels.Add(new Meta.LevelProgress { id = ids[0], stars = 3, completed = true });
            progress.wallet.coins = 518;
            progress.ownedProducts.Add("remove_ads");
            progress.processedTransactions.Add("qa-receipt");
            save.MarkDirty();
            save.Flush();
            var reloaded = new Meta.SaveSystem(memory).Load();
            bool saved = reloaded.wallet.coins == 518 && reloaded.FindLevel(ids[0])?.stars == 3 &&
                reloaded.ownedProducts.Contains("remove_ads") && reloaded.processedTransactions.Contains("qa-receipt");
            Debug.Log("SAVE " + saved);
            bool allPassed = saved;
            if (Array.IndexOf(args,"-campaign") >= 0)
            {
                _meta.SetConsent(false,false,false);
                PlayCampaignLevel(ids[0]);
                yield return new WaitForSecondsRealtime(1.1f);
                var block = _session.Context.FindById("piece1");
                bool launched = _session.Tap(_camera.WorldToScreenPoint(block.transform.position));
                float deadline = Time.realtimeSinceStartup + 10;
                while (!(_ui.Router.Current is UI.VictoryScreen) && Time.realtimeSinceStartup < deadline) yield return null;
                bool won = _session.State == SessionState.Victory && _ui.Router.Current is UI.VictoryScreen;
                _meta.SaveSystem.Flush();
                bool unlocked = _meta.Progression.IsUnlocked(ids[1]);
                if (unlocked) NextLevel();
                yield return new WaitForSecondsRealtime(1.1f);
                bool nextLevel = _session.Level.id == ids[1];
                Debug.Log($"CAMPAIGN launched={launched} won={won} unlocked={unlocked} next={nextLevel}");
                Application.Quit(launched && won && unlocked && nextLevel ? 0 : 1);
                yield break;
            }
            foreach (var number in list.Split(','))
            {
                int n = int.Parse(number);
                var level = _levels.Load(ids[n - 1]);
                var sol = level.solution;
                if (!LevelValidator.IsCurrent(level))
                {
                    Debug.LogError("Stale or missing validation for " + level.id);
                    allPassed = false;
                }
                if (taps)
                {
                    Time.captureDeltaTime = 1f/60f;
                    PlayCustomLevel(level, false);
                    _session.SkipIntro();
                    if (frames++ == 0) yield return new WaitForSecondsRealtime(0.55f);
                    for (int j=0;j<45;j++) yield return null;
                    for (int j=0; j<240 && _ui.Router.IsWiping; j++) yield return null;
                    bool ok = !_session.Tap(new Vector2(0,0));
                    _time.SetPaused(true);
                    ok &= !_session.Fire();
                    _time.SetPaused(false);
                    int next = 0;
                    for (int j=0;j<720 && _session.IsPlaying;j++)
                    {

                        if (_session.CanLaunch && next < sol.shots.Count && _session.ShotStep >= sol.shots[next].step)
                        {
                            var obj = _session.Context.FindById(sol.shots[next++].target);
                            if (obj == null || obj.Removed)
                            {
                                Debug.Log("MISSING " + n + " " + sol.shots[next-1].target);
                                break;
                            }
                            Vector3 screen = _camera.WorldToScreenPoint(obj.transform.position);
                            bool selected = _session.Tap(screen);
                            bool twice = _session.Tap(screen);
                            Debug.Log($"INPUT {n} first={selected} twice={twice} turn={_session.Turning} ready={_session.CanLaunch} wipe={_ui.Router.IsWiping} pos={screen} step={_session.ShotStep}");
                            ok &= selected && !twice;
                            if (!selected) Debug.Log($"BLOCKED {n} {obj.ObjectId} {screen} ui={_deps.IsOverUi(screen)}");
                        }
                        yield return null;
                    }
                    ok &= _session.State == SessionState.Victory;
                    Debug.Log($"TAPTEST {n} {ok} {_session.State} step={_session.ShotStep} {_session.ShotsUsed} {_session.Context.TargetsCleared}/{_session.Context.TargetsTotal}");
                    allPassed &= ok;
                    _session.Restart();
                    allPassed &= _session.ShotsUsed == 0 && _session.ShotsAvailable == level.ballLimit;
                    continue;
                }
                if (live)
                {
                    var rate = int.Parse(Environment.GetEnvironmentVariable("SMASH_RATE") ?? "30");
                    Time.captureDeltaTime = 1f / rate;
                    _inBackdrop = true;
                    _session.AimLocked = _session.HoldIntro = false;
                    _session.Load(level, new SessionOptions { PlayIntro = false, HighDetail = rate != 60, ShowTrajectory = false });
                    yield return null;
                    bool started = _session.PlayRecording();
                    bool duplicate = _session.Fire();
                    int max = rate * 32;
                    while (started && _session.IsPlaying && --max > 0) yield return null;
                    bool won = started && !duplicate && _session.State == SessionState.Victory && _session.ShotsUsed <= level.ballLimit;
                    if (!won) allPassed = false;
                    Debug.Log($"LIVE {rate} {n} {level.id} win={won} fired={_session.ShotsUsed} targets={_session.Context.TargetsCleared}/{_session.Context.TargetsTotal} guard={_session.Context.ProtectedLost} current={LevelValidator.IsCurrent(level)}");
                    continue;
                }
                if (!capture)
                {
                    var problems = LevelValidation.Validate(level);
                    var stability = LevelValidator.ColdStability(level,4);
                    var shot = new ShotSpec(sol.yaw, sol.pitch, sol.power);
                    ShotOutcome a, b;
                    using (var solver = new LevelSolver()) a = solver.Simulate(level,shot);
                    using (var solver = new LevelSolver()) b = solver.Simulate(level,shot);
                    bool passed = problems.Count == 0 && stability.Stable && a.Result.Victory && b.Result.Victory &&
                        a.StateHash == b.StateHash && level.cannon.projectile == "standard";
                    Debug.Log($"CHECK {n} {level.id} {passed} stable={stability.Stable} {stability.WorstObject} {a.Result} {a.Steps} steps {string.Join(",",problems)}");
                    if (!passed) allPassed = false;
                    yield return null;
                    continue;
                }
                Time.captureFramerate = 30;
                PlayCustomLevel(level,false);
                _session.SkipIntro();
                Debug.Log($"CLIP {n} start={frames}");
                int wonAt = -1;
                for (int f=0, k=0; f<210; f++)
                {
                    if (f>=24 && _session.CanLaunch && k<sol.shots.Count && _session.ShotStep >= sol.shots[k].step)
                    {
                        var target = _session.Context.FindById(sol.shots[k++].target);
                        if (target != null && !target.Removed)
                        {
                            var pos = _deps.Camera.Camera.WorldToScreenPoint(target.transform.position);
                            Debug.Log("TAP "+n+" "+pos+" "+_session.Tap(pos));
                        }
                    }
                    yield return new WaitForEndOfFrame();
                    _camera.Render();
                    var tex = new Texture2D(540,960,TextureFormat.RGBA32,false);
                    var before = RenderTexture.active;
                    RenderTexture.active = scene;
                    tex.ReadPixels(new Rect(0,0,540,960),0,0);
                    Color32[] rgb = tex.GetPixels32();
                    RenderTexture.active = panel;
                    tex.ReadPixels(new Rect(0,0,540,960),0,0);
                    Color32[] pixels = tex.GetPixels32();
                    for (int i=0;i<pixels.Length;i++)
                    {
                        Color32 c = pixels[i];
                        if (c.a == 0) continue;
                        Color32 bg = rgb[i];
                        int a = 255 - c.a;
                        rgb[i] = new Color32((byte)Math.Min(255,c.r + bg.r*a/255),(byte)Math.Min(255,c.g + bg.g*a/255),(byte)Math.Min(255,c.b + bg.b*a/255),255);
                    }
                    tex.SetPixels32(rgb);
                    RenderTexture.active = before;
                    File.WriteAllBytes(Path.Combine(folder,"clip"+(frames++).ToString("D5")+".jpg"),tex.EncodeToJPG(91));
                    Destroy(tex);
                    if (_session.State==SessionState.Victory && wonAt < 0) wonAt = f;
                    if (wonAt >= 0 && f >= wonAt + 10) break;
                }
            }
            if (taps)
            {
                var testLevel = _levels.Load(ids[0]);
                PlayCustomLevel(testLevel,false);
                _session.SkipIntro();
                _session.Aim.Set(testLevel.cannon.maxYaw, testLevel.cannon.maxPitch, 1f);
                bool earlyLoss = false;
                for (int f=0;f<900 && _session.IsPlaying;f++)
                {
                    if (_session.CanLaunch) _session.Fire();
                    if (_session.State == SessionState.Failure && _session.ShotsUsed < testLevel.ballLimit) earlyLoss = true;
                    yield return null;
                }
                bool loss = !earlyLoss && _session.State == SessionState.Failure && _session.ShotsUsed == testLevel.ballLimit;
                allPassed &= loss;
                Debug.Log($"MISSTEST loss={loss} shots={_session.ShotsUsed}");
            }
            if (capture)
            {
                File.WriteAllLines(Path.Combine(folder, "sounds.csv"), events);
                Debug.Log($"FRAMES {frames} SOUNDS {events.Count}");
            }
            Debug.Log("COMPLETE " + allPassed);
            Application.Quit(allPassed ? 0 : 1);
        }
    }
}
#endif
