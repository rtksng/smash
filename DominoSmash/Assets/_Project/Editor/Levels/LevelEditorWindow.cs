using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DominoSmash.App;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SessionState = UnityEditor.SessionState;

namespace DominoSmash.EditorTools.Content
{
    /// <summary>
    /// Level editor (Domino Smash ▸ Level Editor). Opens a shipped, candidate or validated level, shows it as a live
    /// preview in the open scene (built by the game's own LevelBuilder), and edits it through the inspector or with the
    /// Scene view's move/rotate tools. Validate runs the Play Mode validator (stability, solver, aim tolerance,
    /// deterministic replay) on this one level; Play and Replay Solution start the real game on it.
    /// The preview objects are never saved into the scene (HideFlags.DontSave).
    /// </summary>
    public sealed class LevelEditorWindow : EditorWindow
    {
        private const string VisualLibraryPath = "Assets/_Project/Data/VisualLibrary.asset";
        private const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        private const string PendingKey = "DominoSmash.LevelEditor.PendingValidation";
        private const string PendingTimeKey = "DominoSmash.LevelEditor.PendingValidationTicks";
        private const string StartSceneKey = "DominoSmash.LevelEditor.ResetStartScene";
        private const int UndoDepth = 60;

        private static readonly string[] Roles = { ObjectRoles.Auto, ObjectRoles.Scenery, ObjectRoles.Target, ObjectRoles.Protected };
        private static readonly string[] Themes = { "workshop", "glacier", "garden", "canyon", "harbor", "factory", "lab", "festival" };
        private static readonly string[] Modes = { LevelModes.Classic, LevelModes.PerfectReaction, LevelModes.Precision, LevelModes.Expert };
        private static readonly string[] Projectiles = { "standard", "heavy", "bouncy" };
        private static readonly string[] Tabs = { "Objects", "Level", "Links", "Validation" };

        [SerializeField] private string _json = "";
        [SerializeField] private string _path = "";
        [SerializeField] private bool _dirty;
        [SerializeField] private string _selectedId = "";
        [SerializeField] private string _status = "Open a level or create a new one.";
        [SerializeField] private string _report = "";
        [SerializeField] private int _tab;
        [SerializeField] private Vector2 _listScroll;
        [SerializeField] private Vector2 _panelScroll;
        [SerializeField] private bool _showPath = true;
        [SerializeField] private List<string> _undo = new List<string>();

        private LevelDefinition _level;
        private GameObject _previewRoot;
        private BuiltLevel _built;
        private MeshCache _meshes;
        private readonly Dictionary<string, Transform> _transforms = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Pose> _poses = new Dictionary<string, Pose>();
        private string[] _files = Array.Empty<string>();
        private string[] _fileLabels = Array.Empty<string>();
        private int _fileIndex;
        private List<string> _problems = new List<string>();

        [MenuItem("Domino Smash/Level Editor", false, 0)]
        public static void Open()
        {
            GetWindow<LevelEditorWindow>("Level Editor").Show();
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            minSize = new Vector2(520f, 420f);
            if (!string.IsNullOrEmpty(_json) && LevelSerializer.TryParse(_json, out LevelDefinition level, out _))
            {
                _level = level;
                _json = LevelSerializer.ToJson(level, false);
            }

            RefreshFiles();
            RefreshProblems();
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SceneView.duringSceneGui += OnSceneGui;
            Selection.selectionChanged += OnSelectionChanged;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) RebuildPreview();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            SceneView.duringSceneGui -= OnSceneGui;
            Selection.selectionChanged -= OnSelectionChanged;
            DestroyPreview();
        }

        private void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) DestroyPreview();
            if (change != PlayModeStateChange.EnteredEditMode) return;
            if (SessionState.GetBool(StartSceneKey, false))
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.EraseBool(StartSceneKey);
            }

            CheckValidationResult();
            RebuildPreview();
            Repaint();
        }

        private void Update()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            CheckValidationResult();
            SyncFromScene();
        }

        // ------------------------------------------------------------------ GUI

        private void OnGUI()
        {
            DrawToolbar();
            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, MessageType.None);
            if (_level == null) return;

            // Every control edits _level in place; comparing the serialized level with the last committed state after
            // drawing catches all edits (including list removals) for undo, the dirty flag and the preview rebuild.
            _tab = GUILayout.Toolbar(_tab, Tabs);
            EditorGUILayout.Space(2f);
            switch (_tab)
            {
                case 0:
                    DrawObjectsTab();
                    break;
                case 1:
                    _panelScroll = EditorGUILayout.BeginScrollView(_panelScroll);
                    DrawLevelSettings();
                    EditorGUILayout.EndScrollView();
                    break;
                case 2:
                    _panelScroll = EditorGUILayout.BeginScrollView(_panelScroll);
                    DrawLinks();
                    EditorGUILayout.EndScrollView();
                    break;
                default:
                    _panelScroll = EditorGUILayout.BeginScrollView(_panelScroll);
                    DrawValidation();
                    EditorGUILayout.EndScrollView();
                    break;
            }

            Commit(true);
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _fileIndex = EditorGUILayout.Popup(_fileIndex, _fileLabels, EditorStyles.toolbarPopup, GUILayout.MinWidth(160f));
                if (GUILayout.Button("Open", EditorStyles.toolbarButton) && _fileIndex >= 0 && _fileIndex < _files.Length)
                {
                    Load(_files[_fileIndex]);
                    GUIUtility.ExitGUI();
                }

                if (GUILayout.Button("↻", EditorStyles.toolbarButton, GUILayout.Width(24f))) RefreshFiles();
                if (GUILayout.Button("New", EditorStyles.toolbarButton))
                {
                    NewLevel();
                    GUIUtility.ExitGUI();
                }

                using (new EditorGUI.DisabledScope(_level == null))
                {
                    if (GUILayout.Button(_dirty ? "Save*" : "Save", EditorStyles.toolbarButton)) Save(false);
                    if (GUILayout.Button("Save as candidate", EditorStyles.toolbarButton)) Save(true);
                    using (new EditorGUI.DisabledScope(_undo.Count == 0))
                    {
                        if (GUILayout.Button("Undo", EditorStyles.toolbarButton))
                        {
                            UndoLast();
                            GUIUtility.ExitGUI();
                        }

                    }

                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Rebuild", EditorStyles.toolbarButton)) RebuildPreview();
                    if (GUILayout.Button("Validate", EditorStyles.toolbarButton)) Validate();
                    if (GUILayout.Button("Play", EditorStyles.toolbarButton)) PlayInGame(false);
                    using (new EditorGUI.DisabledScope(_level == null || _level.solution == null || !_level.solution.hasSolution))
                    {
                        if (GUILayout.Button("Replay solution", EditorStyles.toolbarButton)) PlayInGame(true);
                    }
                }
            }
        }

        private void DrawObjectsTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * 0.38f, 180f, 300f))))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("+ Add", EditorStyles.miniButtonLeft)) ShowAddMenu();
                        using (new EditorGUI.DisabledScope(Selected == null))
                        {
                            if (GUILayout.Button("Duplicate", EditorStyles.miniButtonMid))
                            {
                                Duplicate();
                                GUIUtility.ExitGUI();
                            }

                            if (GUILayout.Button("Delete", EditorStyles.miniButtonRight))
                            {
                                DeleteSelected();
                                GUIUtility.ExitGUI();
                            }

                        }
                    }

                    _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
                    foreach (LevelObjectDefinition o in _level.objects)
                    {
                        string role = o.EffectiveRole;
                        string marker = role == ObjectRoles.Target ? "◆ " : role == ObjectRoles.Protected ? "♥ " : o.chainLink ? "» " : "   ";
                        GUIStyle style = o.id == _selectedId ? EditorStyles.boldLabel : EditorStyles.label;
                        if (GUILayout.Button(marker + o.id + "  ·  " + o.type + (o.isStatic ? " (static)" : ""), style))
                        {
                            Select(o.id, true);
                            GUIUtility.ExitGUI();
                        }

                    }

                    EditorGUILayout.EndScrollView();
                }

                using (new EditorGUILayout.VerticalScope())
                {
                    _panelScroll = EditorGUILayout.BeginScrollView(_panelScroll);
                    LevelObjectDefinition selected = Selected;
                    if (selected == null) EditorGUILayout.HelpBox("Select an object in the list or in the Scene view.", MessageType.Info);
                    else DrawObjectInspector(selected);
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private void DrawObjectInspector(LevelObjectDefinition o)
        {
            string newId = EditorGUILayout.DelayedTextField("Id", o.id);
            if (newId != o.id && !string.IsNullOrWhiteSpace(newId) && _level.FindObject(newId) == null) RenameObject(o, newId.Trim());
            o.type = Popup("Type", o.type, LevelObjectTypes.All);
            o.material = Popup("Material", o.material, MaterialIds.All);
            o.role = Popup("Role", o.role, Roles);
            o.position = EditorGUILayout.Vector3Field("Position (centre)", o.position);
            o.rotation = EditorGUILayout.Vector3Field("Rotation", o.rotation);
            o.size = EditorGUILayout.Vector3Field("Size", o.size);
            o.isStatic = EditorGUILayout.Toggle("Static", o.isStatic);
            o.chainLink = EditorGUILayout.Toggle(new GUIContent("Chain link", "Counts toward the 3rd star: every chain link must activate."), o.chainLink);
            o.colorVariant = EditorGUILayout.IntSlider("Colour", o.colorVariant, 0, 8);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Physics overrides", EditorStyles.boldLabel);
            float mass = EditorGUILayout.DelayedFloatField("Mass multiplier", o.GetFloat("massScale", 1));
            if (mass != o.GetFloat("massScale", 1)) o.Set("massScale", Mathf.Clamp(mass, 0.05f, 20f));
            float friction = EditorGUILayout.DelayedFloatField("Friction (-1 = material)", o.GetFloat("friction", -1));
            if (friction != o.GetFloat("friction", -1)) o.Set("friction", friction < 0 ? -1 : Mathf.Clamp01(friction));
            EditorGUILayout.LabelField("Parameters", EditorStyles.boldLabel);
            int removeParameter = -1;
            for (int i = 0; i < o.parameters.Count; i++)
            {
                ParamEntry p = o.parameters[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    p.key = EditorGUILayout.TextField(p.key, GUILayout.Width(110f));
                    p.value = EditorGUILayout.FloatField(p.value, GUILayout.Width(70f));
                    p.text = EditorGUILayout.TextField(p.text ?? "");
                    o.parameters[i] = p;
                    if (GUILayout.Button("×", GUILayout.Width(22f))) removeParameter = i;
                }
            }

            if (removeParameter >= 0) o.parameters.RemoveAt(removeParameter);

            if (GUILayout.Button("Add parameter", EditorStyles.miniButton, GUILayout.Width(110f))) o.parameters.Add(new ParamEntry { key = "key" });

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Snap onto floor"))
                {
                    o.position.y = o.size.y * 0.5f;
                }

                if (GUILayout.Button("Frame in Scene view")) Frame(o.id);
            }
        }

        private void DrawLevelSettings()
        {
            LevelDefinition l = _level;
            EditorGUILayout.LabelField("Level", EditorStyles.boldLabel);
            l.id = EditorGUILayout.DelayedTextField("Id", l.id);
            l.name = EditorGUILayout.TextField("Name", l.name);
            l.world = EditorGUILayout.IntSlider("World", l.world, 1, 8);
            l.index = EditorGUILayout.IntField("Index", l.index);
            l.mode = Popup("Mode", l.mode, Modes);
            l.difficulty = EditorGUILayout.IntSlider("Difficulty", l.difficulty, 1, 5);
            l.theme = Popup("Theme", l.theme, Themes);
            l.teaches = EditorGUILayout.TextField("Teaches", l.teaches);
            l.hint = EditorGUILayout.TextField("Hint", l.hint);
            l.gravity = EditorGUILayout.FloatField("Gravity", l.gravity);
            l.ballLimit = EditorGUILayout.IntSlider("Cannonballs", l.ballLimit, 1, 20);
            l.shotCooldown = EditorGUILayout.Slider("Reload (seconds)", l.shotCooldown, 0.3f, 5f);
            l.objectives.toppleBlocks = EditorGUILayout.Toggle("Count fallen blocks", l.objectives.toppleBlocks);
            l.campaignNumber = EditorGUILayout.IntField("Campaign number", l.campaignNumber);
            EditorGUILayout.LabelField("Stage", l.DifficultyName);
            EditorGUILayout.LabelField("Estimated difficulty", ContentPipeline.Difficulty(l).ToString("0.00"));

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Cannon", EditorStyles.boldLabel);
            CannonDefinition c = l.cannon;
            c.position = EditorGUILayout.Vector3Field("Position", c.position);
            c.startYaw = EditorGUILayout.FloatField("Start yaw", c.startYaw);
            c.startPitch = EditorGUILayout.FloatField("Start pitch", c.startPitch);
            using (new EditorGUILayout.HorizontalScope())
            {
                c.minYaw = EditorGUILayout.FloatField("Yaw range", c.minYaw);
                c.maxYaw = EditorGUILayout.FloatField(c.maxYaw);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                c.minPitch = EditorGUILayout.FloatField("Pitch range", c.minPitch);
                c.maxPitch = EditorGUILayout.FloatField(c.maxPitch);
            }

            c.speed = EditorGUILayout.FloatField("Speed", c.speed);
            c.projectile = Popup("Projectile", c.projectile, Projectiles);
            c.allowPower = EditorGUILayout.Toggle("Power control", c.allowPower);
            c.previewFraction = 1f;

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Arena", EditorStyles.boldLabel);
            l.arena.size = EditorGUILayout.Vector3Field("Size", l.arena.size);
            l.arena.center = EditorGUILayout.Vector3Field("Centre", l.arena.center);
            l.arena.killY = EditorGUILayout.FloatField("Kill height", l.arena.killY);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Objectives", EditorStyles.boldLabel);
            ObjectiveDefinition ob = l.objectives;
            ob.clearAllTargets = EditorGUILayout.Toggle("Clear all targets", ob.clearAllTargets);
            ob.protectAll = EditorGUILayout.Toggle("Protect all", ob.protectAll);
            ob.requireAllMechanisms = EditorGUILayout.Toggle("Require all mechanisms", ob.requireAllMechanisms);
            ob.minDestruction = EditorGUILayout.Slider("Min destruction", ob.minDestruction, 0f, 1f);
            ob.twoStarDestruction = EditorGUILayout.Slider("2-star destruction", ob.twoStarDestruction, 0f, 1f);
            ob.maxSimulationTime = EditorGUILayout.Slider("Max time (s)", ob.maxSimulationTime, 5f, 45f);
            ob.settleSeconds = EditorGUILayout.Slider("Settle (s)", ob.settleSeconds, 0.3f, 3f);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Camera", EditorStyles.boldLabel);
            l.camera.autoFrame = EditorGUILayout.Toggle("Auto frame", l.camera.autoFrame);
            l.camera.pitch = EditorGUILayout.Slider("Pitch", l.camera.pitch, 5f, 70f);
            l.camera.distanceScale = EditorGUILayout.Slider("Distance", l.camera.distanceScale, 0.5f, 2f);
            l.camera.fieldOfView = EditorGUILayout.Slider("Field of view", l.camera.fieldOfView, 30f, 80f);
        }

        private void DrawLinks()
        {
            EditorGUILayout.HelpBox("A link sends a signal when its source activates (a plate is pressed, a domino falls, a mechanism starts).", MessageType.None);
            string[] ids = _level.objects.Select(o => o.id).ToArray();
            int removeLink = -1;
            for (int i = 0; i < _level.links.Count; i++)
            {
                LinkDefinition link = _level.links[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    link.from = Popup(null, link.from, ids, 110f);
                    GUILayout.Label("→", GUILayout.Width(16f));
                    link.to = Popup(null, link.to, ids, 110f);
                    link.action = EditorGUILayout.TextField(link.action, GUILayout.Width(70f));
                    link.delay = EditorGUILayout.FloatField(link.delay, GUILayout.Width(40f));
                    if (GUILayout.Button("×", GUILayout.Width(22f))) removeLink = i;
                }
            }

            if (removeLink >= 0) _level.links.RemoveAt(removeLink);

            if (GUILayout.Button("Add link", GUILayout.Width(90f)) && ids.Length > 0)
            {
                _level.links.Add(new LinkDefinition { from = ids[0], to = ids[Mathf.Min(1, ids.Length - 1)] });
            }
        }

        private void DrawValidation()
        {
            if (_problems.Count > 0) EditorGUILayout.HelpBox("Structure:\n• " + string.Join("\n• ", _problems), MessageType.Warning);
            else EditorGUILayout.HelpBox("Structure OK.", MessageType.None);

            bool current = LevelValidator.IsCurrent(_level);
            ValidationRecord v = _level.validation;
            EditorGUILayout.LabelField("Validation record", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Status", current ? "Validated for this exact content (validator " + v.validatorVersion + ")" :
                v.validated ? "Stale: the content or the validator changed since validation" : "Not validated");
            if (v.validated)
            {
                EditorGUILayout.LabelField("Validated (UTC)", v.validatedAtUtc);
                EditorGUILayout.LabelField("Aim map success", (v.successRatio * 100f).ToString("0") + "%");
                EditorGUILayout.LabelField("Notes", v.notes);
            }

            SolutionDefinition s = _level.solution;
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Recorded solution", EditorStyles.boldLabel);
            var session = EditorApplication.isPlaying ? UnityEngine.Object.FindAnyObjectByType<LevelSession>() : null;
            using (new EditorGUI.DisabledScope(session == null || session.Level?.id != _level.id ||
                session.State != Gameplay.SessionState.Victory || session.ShotsUsed > _level.ballLimit ||
                session.Options.ProjectileOverride != null || session.Options.ExtraShots != 0))
            {
                if (GUILayout.Button("Capture winning attempt"))
                {
                    var first = session.Recording[0];
                    _level.solution = new SolutionDefinition
                    {
                        hasSolution = true, yaw = first.yaw, pitch = first.pitch, power = first.power,
                        shots = new List<RecordedShot>(session.Recording), recordedBy = "Level editor",
                        recordedAtUtc = DateTime.UtcNow.ToString("s") + "Z"
                    };
                    _level.validation = new ValidationRecord();
                    Commit(false);
                }
            }
            foreach (var shot in _level.solution.shots)
                EditorGUILayout.LabelField("Step " + shot.step, $"{shot.target}   {shot.yaw:F2} / {shot.pitch:F2}");
            if (_level.solution.shots.Count > 0 && GUILayout.Button("Clear sequence and solve again"))
            {
                _level.solution = new SolutionDefinition();
                _level.validation = new ValidationRecord();
                Commit(false);
            }
            if (s != null && s.hasSolution)
            {
                EditorGUILayout.LabelField("Aim", "yaw " + s.yaw.ToString("0.00") + "°, pitch " + s.pitch.ToString("0.00") + "°, power " + s.power.ToString("0.00"));
                EditorGUILayout.LabelField("Tolerance", "±" + s.toleranceDegrees.ToString("0.00") + "°");
                _showPath = EditorGUILayout.Toggle("Show path in Scene view", _showPath);
            }
            else
            {
                EditorGUILayout.LabelField("None yet: Validate finds one.");
            }

            if (!string.IsNullOrEmpty(_report))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Last validation report", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(_report, MessageType.None);
            }
        }

        private static string Popup(string label, string value, string[] options, float width = 0f)
        {
            int index = Array.IndexOf(options, value);
            string[] shown = index >= 0 ? options : options.Concat(new[] { value ?? "" }).ToArray();
            if (index < 0) index = shown.Length - 1;
            int picked = label == null
                ? EditorGUILayout.Popup(index, shown, width > 0f ? GUILayout.Width(width) : GUILayout.ExpandWidth(true))
                : EditorGUILayout.Popup(label, index, shown);
            return shown[picked];
        }

        // ------------------------------------------------------------------ files

        private void RefreshFiles()
        {
            var files = new List<string>();
            var labels = new List<string>();
            AddFiles(files, labels, Path.GetFullPath(ContentPipeline.ContentDir), "Shipped");
            AddFiles(files, labels, ContentPipeline.OutputDir, "Validated");
            AddFiles(files, labels, ContentPipeline.CandidateDir, "Candidates");
            _files = files.ToArray();
            _fileLabels = labels.Count > 0 ? labels.ToArray() : new[] { "(no levels found)" };
            _fileIndex = Mathf.Clamp(Array.IndexOf(_files, _path), 0, Mathf.Max(0, _files.Length - 1));
        }

        private static void AddFiles(List<string> files, List<string> labels, string folder, string group)
        {
            if (!Directory.Exists(folder)) return;
            foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id == "catalog") continue;
                files.Add(Path.GetFullPath(path));
                labels.Add(group + "/" + id);
            }
        }

        private void Load(string path)
        {
            if (_dirty && !EditorUtility.DisplayDialog("Level Editor", "Discard unsaved changes to " + _level.id + "?", "Discard", "Cancel")) return;
            if (!LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error))
            {
                _status = "Could not open " + path + ": " + error;
                return;
            }

            SetLevel(level, path, false);
            _undo.Clear();
            _status = "Opened " + level.id + " from " + path;
        }

        private void NewLevel()
        {
            if (_dirty && _level != null && !EditorUtility.DisplayDialog("Level Editor", "Discard unsaved changes to " + _level.id + "?", "Discard", "Cancel")) return;
            var kit = new LevelKit("custom-" + DateTime.Now.ToString("MMdd-HHmm"), "New Level", 1, 1, "workshop", 1).Cannon();
            kit.Block(0f, 0f, 1f, new Vector3(1.2f, 0.6f, 1.2f));
            kit.Target(0f, 0.6f, 1f);
            SetLevel(kit.Done(), "", true);
            _undo.Clear();
            _status = "New level: add objects, then Save as candidate and Validate.";
        }

        private void Save(bool asCandidate)
        {
            string path = asCandidate || string.IsNullOrEmpty(_path) ? Path.Combine(ContentPipeline.CandidateDir, _level.id + ".json") : _path;
            bool shipped = path.Replace('\\', '/').Contains("/Content/Levels/");
            if (shipped && !LevelValidator.IsCurrent(_level) &&
                !EditorUtility.DisplayDialog("Level Editor", "This level is shipped content and its validation is stale. Builds refuse stale content until it is validated and merged again. Save anyway?", "Save", "Cancel"))
            {
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, LevelSerializer.ToJson(_level));
            if (shipped) AssetDatabase.ImportAsset(ContentPipeline.ContentDir + "/" + Path.GetFileName(path));
            _path = Path.GetFullPath(path);
            _dirty = false;
            RefreshFiles();
            _status = "Saved " + _path;
        }

        // ------------------------------------------------------------------ editing

        private LevelObjectDefinition Selected => _level?.FindObject(_selectedId);

        private void SetLevel(LevelDefinition level, string path, bool dirty)
        {
            _level = level;
            _json = LevelSerializer.ToJson(level, false);
            _path = path;
            _dirty = dirty;
            _selectedId = level.objects.Count > 0 ? level.objects[0].id : "";
            RefreshProblems();
            RebuildPreview();
            Repaint();
        }

        /// <summary>Records the edit since the last commit: undo snapshot, dirty flag, structure check, optional rebuild.</summary>
        private void Commit(bool rebuild)
        {
            string after = LevelSerializer.ToJson(_level, false);
            if (after == _json) return;
            _undo.Add(_json);
            if (_undo.Count > UndoDepth) _undo.RemoveAt(0);
            _json = after;
            _dirty = true;
            RefreshProblems();
            if (rebuild) RebuildPreview();
        }

        private void UndoLast()
        {
            if (_undo.Count == 0) return;
            string json = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            if (!LevelSerializer.TryParse(json, out LevelDefinition level, out _)) return;
            _level = level;
            _json = LevelSerializer.ToJson(level, false);
            _dirty = true;
            RefreshProblems();
            RebuildPreview();
        }

        private void RefreshProblems()
        {
            _problems = _level != null ? LevelValidation.Validate(_level) : new List<string>();
        }

        private void Select(string id, bool syncSceneSelection)
        {
            _selectedId = id;
            if (syncSceneSelection && _transforms.TryGetValue(id, out Transform t) && t != null) Selection.activeGameObject = t.gameObject;
            Repaint();
        }

        private void OnSelectionChanged()
        {
            if (_level == null || Selection.activeTransform == null || _previewRoot == null) return;
            for (Transform t = Selection.activeTransform; t != null && t != _previewRoot.transform; t = t.parent)
            {
                if (_level.FindObject(t.name) == null) continue;
                _selectedId = t.name;
                Repaint();
                return;
            }
        }

        private void Frame(string id)
        {
            if (!_transforms.TryGetValue(id, out Transform t) || t == null) return;
            Selection.activeGameObject = t.gameObject;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        private void RenameObject(LevelObjectDefinition o, string newId)
        {
            string old = o.id;
            o.id = newId;
            foreach (LinkDefinition link in _level.links)
            {
                if (link.from == old) link.from = newId;
                if (link.to == old) link.to = newId;
            }

            foreach (LevelObjectDefinition other in _level.objects)
            {
                for (int i = 0; i < other.parameters.Count; i++)
                {
                    ParamEntry p = other.parameters[i];
                    if (p.text != old) continue;
                    p.text = newId;
                    other.parameters[i] = p;
                }
            }

            if (_selectedId == old) _selectedId = newId;
        }

        private string UniqueId(string wanted)
        {
            string id = wanted;
            for (int n = 2; _level.FindObject(id) != null; n++) id = wanted + "_" + n;
            return id;
        }

        private void ShowAddMenu()
        {
            Vector3 at = Selected != null ? Selected.position + new Vector3(1.2f, 0f, 0f) : new Vector3(0f, 0f, 1f);
            float x = Mathf.Round(at.x * 10f) / 10f;
            float z = Mathf.Round(at.z * 10f) / 10f;
            var menu = new GenericMenu();
            AddItem(menu, "Props/Block", k => k.Block(x, 0f, z, Vector3.one * 0.7f));
            AddItem(menu, "Props/Domino", k => k.Domino(x, 0f, z).chainLink = true);
            AddItem(menu, "Props/Domino row", k => k.DominoRow(new Vector2(x, z), new Vector2(x, z + 3.6f), 5, chainLinks: true));
            AddItem(menu, "Props/Plank", k => k.Plank(x, 0f, z, new Vector3(2f, 0.15f, 0.5f)));
            AddItem(menu, "Props/Pillar", k => k.Pillar(x, 0f, z, 1.6f));
            AddItem(menu, "Props/Ball", k => k.Ball(x, 0f, z, 0.8f));
            AddItem(menu, "Props/Jar", k => k.Jar(x, 0f, z));
            AddItem(menu, "Props/Weight", k => k.Weight(x, 0f, z, Vector3.one * 0.8f));
            AddItem(menu, "Props/Tower (2 floors)", k => k.Tower(x, z, 2));
            AddItem(menu, "Props/Stack (3 cubes)", k => k.Stack(x, z, 3));
            AddItem(menu, "Scenery/Static wall", k => k.StaticBlock(x, 0f, z, new Vector3(3f, 2f, 0.4f)));
            AddItem(menu, "Scenery/Pedestal", k => k.Pedestal(x, z, 0.8f));
            AddItem(menu, "Scenery/Ramp", k => k.Ramp(x, 0f, z, new Vector3(2f, 1f, 3f)));
            AddItem(menu, "Goals/Target crystal", k => k.Target(x, 0f, z));
            AddItem(menu, "Goals/Protected vase", k => k.Vase(x, 0f, z));
            AddItem(menu, "Mechanisms/Pendulum", k => k.Pendulum(new Vector3(x, 4.2f, z), 3.2f, 0f).chainLink = true);
            AddItem(menu, "Mechanisms/Gear", k => k.Gear(new Vector3(x, 2f, z), 1.2f, 0.3f, 12, 1.5f, 200f));
            AddItem(menu, "Mechanisms/Spring pad", k => k.Spring(x, 0f, z));
            AddItem(menu, "Mechanisms/Floor plate", k => k.Plate(x, 0f, z));
            AddItem(menu, "Mechanisms/Button (upright plate)", k => k.Button(x, 1f, z));
            AddItem(menu, "Mechanisms/Conveyor", k => k.Conveyor(x, 0f, z, 4f));
            AddItem(menu, "Mechanisms/Mover", k => k.Mover(x, 0f, z, new Vector3(0.6f, 1f, 1f), new Vector3(1.4f, 0f, 0f)));
            AddItem(menu, "Mechanisms/Magnet", k => k.Magnet(new Vector3(x, 0.5f, z)));
            AddItem(menu, "Mechanisms/Gravity zone", k => k.GravityZone(new Vector3(x, 1.5f, z), new Vector3(3f, 3f, 2f), new Vector3(0f, 10f, 0f), "signal"));
            AddItem(menu, "Mechanisms/Bridge", k => k.Bridge(x, 1.6f, z, 4f));
            AddItem(menu, "Mechanisms/Pop crate", k => k.PopCrate(x, 0f, z));
            LevelObjectDefinition selected = Selected;
            if (selected != null && !selected.isStatic)
            {
                AddItem(menu, "Mechanisms/Rope holding \"" + selected.id + "\"", k => k.Rope(selected.position + Vector3.up * (selected.size.y * 0.5f + 2f), selected.id));
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Mechanisms/Rope (select a dynamic object first)"));
            }

            menu.ShowAsContext();
        }

        private void AddItem(GenericMenu menu, string label, Action<LevelKit> create)
        {
            menu.AddItem(new GUIContent(label), false, () => AddFromKit(create));
        }

        /// <summary>Builds the object(s) with the level DSL (correct sizes and mechanism parameters), then merges them in.</summary>
        private void AddFromKit(Action<LevelKit> create)
        {
            var kit = new LevelKit("scratch", "scratch", _level.world, _level.index, _level.theme, 1);
            create(kit);
            LevelDefinition scratch = kit.Done();
            var renames = new Dictionary<string, string>();
            foreach (LevelObjectDefinition o in scratch.objects)
            {
                string id = _level.FindObject(o.id) == null ? o.id : UniqueId(o.id);
                renames[o.id] = id;
            }

            string last = null;
            foreach (LevelObjectDefinition o in scratch.objects)
            {
                o.id = renames[o.id];
                for (int i = 0; i < o.parameters.Count; i++)
                {
                    ParamEntry p = o.parameters[i];
                    if (p.text != null && renames.TryGetValue(p.text, out string renamed))
                    {
                        p.text = renamed;
                        o.parameters[i] = p;
                    }
                }

                _level.objects.Add(o);
                last = o.id;
            }

            if (last != null) _selectedId = last;
            Commit(true);
            Select(_selectedId, true);
        }

        private void Duplicate()
        {
            LevelObjectDefinition source = Selected;
            if (source == null) return;
            LevelObjectDefinition copy = JsonUtility.FromJson<LevelObjectDefinition>(JsonUtility.ToJson(source));
            copy.id = UniqueId(source.id);
            copy.position += new Vector3(Mathf.Max(0.6f, source.size.x + 0.1f), 0f, 0f);
            _level.objects.Add(copy);
            _selectedId = copy.id;
            Commit(true);
            Select(copy.id, true);
        }

        private void DeleteSelected()
        {
            LevelObjectDefinition o = Selected;
            if (o == null) return;
            _level.objects.Remove(o);
            _level.links.RemoveAll(l => l.from == o.id || l.to == o.id);
            _selectedId = "";
            Commit(true);
        }

        // ------------------------------------------------------------------ preview

        private void RebuildPreview()
        {
            DestroyPreview();
            if (_level == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                _previewRoot = new GameObject("[Level Editor] " + _level.id) { hideFlags = HideFlags.DontSave };
                _meshes = new MeshCache();
                var options = new DominoSmash.Physics.BuildOptions
                {
                    Meshes = _meshes, Seed = 1, Visuals = AssetDatabase.LoadAssetAtPath<VisualLibrary>(VisualLibraryPath), HighDetail = true
                };
                _built = LevelBuilder.Build(_level, _previewRoot.transform, options);
                foreach (Transform t in _previewRoot.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
                Transform root = _built.Root != null ? _built.Root.transform : _previewRoot.transform;
                foreach (LevelObjectDefinition o in _level.objects)
                {
                    Transform t = root.Find(o.id);
                    if (t == null) t = root.Find(o.id + ":bridge"); // a bridge is a container of planks, not one body
                    if (t == null) continue;
                    _transforms[o.id] = t;
                    _poses[o.id] = new Pose(t.position, t.rotation);
                }

                foreach (string warning in _built.Warnings) Debug.LogWarning("[Level Editor] " + warning);
                if (!string.IsNullOrEmpty(_selectedId) && _transforms.TryGetValue(_selectedId, out Transform selected)) Selection.activeGameObject = selected.gameObject;
            }
            catch (Exception e)
            {
                _status = "Preview failed: " + e.Message;
                Debug.LogException(e);
                DestroyPreview();
            }

            SceneView.RepaintAll();
        }

        private void DestroyPreview()
        {
            _transforms.Clear();
            _poses.Clear();
            if (_built != null)
            {
                _built.Context?.Dispose();
                _built.Context = null;
                _built = null;
            }

            if (_previewRoot != null) DestroyImmediate(_previewRoot);
            _previewRoot = null;
            _meshes?.Dispose();
            _meshes = null;
        }

        /// <summary>Applies Scene-view moves and rotations of preview objects back to the definitions (as deltas).</summary>
        private void SyncFromScene()
        {
            // Wait until a Scene-view drag ends, so one drag is one undo step.
            if (_level == null || _transforms.Count == 0 || GUIUtility.hotControl != 0) return;
            bool changed = false;
            foreach (KeyValuePair<string, Transform> pair in _transforms)
            {
                Transform t = pair.Value;
                if (t == null || !_poses.TryGetValue(pair.Key, out Pose pose)) continue;
                bool moved = (t.position - pose.position).sqrMagnitude > 1e-8f;
                bool turned = Quaternion.Angle(t.rotation, pose.rotation) > 0.01f;
                if (!moved && !turned) continue;
                LevelObjectDefinition o = _level.FindObject(pair.Key);
                if (o == null) continue;
                changed = true;
                if (moved) o.position = Round(o.position + (t.position - pose.position), 1000f);
                if (turned) o.rotation = NormalizeEuler((t.rotation * Quaternion.Inverse(pose.rotation) * o.RotationQuaternion).eulerAngles);
                _poses[pair.Key] = new Pose(t.position, t.rotation);
            }

            if (!changed) return;
            Commit(false);
            _status = "Moved in the Scene view. Press Rebuild to re-check attached parts (ropes, posts).";
            Repaint();
        }

        private static Vector3 Round(Vector3 v, float scale)
        {
            return new Vector3(Mathf.Round(v.x * scale) / scale, Mathf.Round(v.y * scale) / scale, Mathf.Round(v.z * scale) / scale);
        }

        private static Vector3 NormalizeEuler(Vector3 e)
        {
            static float N(float a) => Mathf.Round((Mathf.Repeat(a + 180f, 360f) - 180f) * 10f) / 10f;
            return new Vector3(N(e.x), N(e.y), N(e.z));
        }

        private void OnSceneGui(SceneView view)
        {
            if (_level == null || EditorApplication.isPlaying) return;
            Handles.color = new Color(1f, 1f, 1f, 0.35f);
            Handles.DrawWireCube(_level.arena.center + Vector3.down * (_level.arena.size.y * 0.5f), _level.arena.size);
            Handles.color = new Color(1f, 0.55f, 0.2f, 0.9f);
            Handles.DrawWireDisc(_level.cannon.position, Vector3.up, 0.6f);
            Handles.Label(_level.cannon.position + Vector3.up * 1.2f, "Cannon");

            SolutionDefinition s = _level.solution;
            if (_showPath && s != null && s.hasSolution) DrawPath(s);
            if (_transforms.TryGetValue(_selectedId, out Transform selected) && selected != null) Handles.Label(selected.position + Vector3.up * 0.8f, _selectedId);
        }

        /// <summary>Free-flight path of the recorded shot (no collisions, magnets or zones): a guide, not a replay.</summary>
        private void DrawPath(SolutionDefinition s)
        {
            ProjectileDef projectile = ProjectileCatalog.Get(_level.cannon.projectile);
            Vector3 p = CannonRig.MuzzlePosition(_level.cannon, s.yaw, s.pitch);
            Vector3 v = CannonRig.LaunchVelocity(_level.cannon, projectile, s.yaw, s.pitch, s.power);
            var points = new List<Vector3> { p };
            const float dt = 1f / 60f;
            for (int i = 0; i < 180 && p.y > _level.arena.killY; i++)
            {
                v.y += _level.gravity * dt;
                p += v * dt;
                points.Add(p);
            }

            Handles.color = new Color(0.3f, 0.85f, 1f, 0.95f);
            Handles.DrawAAPolyLine(3f, points.ToArray());
        }

        // ------------------------------------------------------------------ validation and play

        private void Validate()
        {
            if (_problems.Count > 0 && !EditorUtility.DisplayDialog("Level Editor", "The level has structural problems:\n• " + string.Join("\n• ", _problems) + "\n\nValidate anyway?", "Validate", "Cancel")) return;
            Directory.CreateDirectory(ContentPipeline.CandidateDir);
            Directory.CreateDirectory(ContentPipeline.OutputDir);
            Directory.CreateDirectory(ContentPipeline.ReportDir);
            string candidate = Path.Combine(ContentPipeline.CandidateDir, _level.id + ".json");
            string output = Path.Combine(ContentPipeline.OutputDir, _level.id + ".json");
            string report = Path.Combine(ContentPipeline.ReportDir, _level.id + ".json");
            File.WriteAllText(candidate, LevelSerializer.ToJson(_level));
            File.WriteAllText(Path.Combine(ContentPipeline.WorkDir, "queue.txt"), candidate + "|" + output + "|" + report + "\n");
            File.WriteAllText(Path.Combine(ContentPipeline.WorkDir, "progress.txt"), "");
            SessionState.SetString(PendingKey, _level.id);
            SessionState.SetString(PendingTimeKey, DateTime.UtcNow.Ticks.ToString());
            _status = "Validating " + _level.id + " in Play Mode (stability, solver, aim map, replays)…";
            if (!ValidationLauncher.Run()) SessionState.EraseString(PendingKey);
        }

        private void CheckValidationResult()
        {
            string id = SessionState.GetString(PendingKey, "");
            if (string.IsNullOrEmpty(id)) return;
            string reportPath = Path.Combine(ContentPipeline.ReportDir, id + ".json");
            if (!File.Exists(reportPath) || !long.TryParse(SessionState.GetString(PendingTimeKey, "0"), out long ticks)) return;
            if (File.GetLastWriteTimeUtc(reportPath).Ticks < ticks) return;
            SessionState.EraseString(PendingKey);
            SessionState.EraseString(PendingTimeKey);

            var r = JsonUtility.FromJson<ValidationReport>(File.ReadAllText(reportPath));
            _report = (r.passed ? "PASSED" : "FAILED") + " in " + r.seconds.ToString("0.0") + " s, " + r.simulations + " simulations\n" +
                      (r.problems != null && r.problems.Count > 0 ? "• " + string.Join("\n• ", r.problems) + "\n" : "") +
                      "Stability: max move " + r.maxDisplacement.ToString("0.000") + " m (" + r.worstObject + ")\n" +
                      "Best shot: yaw " + r.solutionYaw.ToString("0.00") + "°, pitch " + r.solutionPitch.ToString("0.00") + "°, " + r.stars + "★, " +
                      r.targetsCleared + "/" + r.targetsTotal + " targets, destruction " + (r.destruction * 100f).ToString("0") + "%\n" +
                      "Aim tolerance ±" + r.tolerance.ToString("0.00") + "° (" + r.mapWins + "/" + r.mapSamples + " winning aims nearby), deterministic replay: " + r.deterministic + "\n" +
                      "Scene-history replays: " + (r.historyReplays - r.historyLosses) + "/" + r.historyReplays + " won" +
                      (r.replayCandidates > 1 ? " (recorded aim: the map's no. " + r.replayCandidates + " most central)" : "") + "\n" +
                      "Physics step: mean " + r.meanStepMs.ToString("0.00") + " ms, peak " + r.peakStepMs.ToString("0.0") + " ms (desktop editor, not a device measurement)";
            string validated = Path.Combine(ContentPipeline.OutputDir, id + ".json");
            if (r.passed && File.Exists(validated) && LevelSerializer.TryParse(File.ReadAllText(validated), out LevelDefinition level, out _))
            {
                SetLevel(level, Path.GetFullPath(validated), false);
                _status = id + " passed validation. Its solution is recorded; run Domino Smash ▸ Content ▸ Merge Validated Levels to ship it.";
            }
            else
            {
                _status = id + " failed validation: see the Validation tab.";
            }

            _tab = 3;
            Repaint();
        }

        private void PlayInGame(bool replaySolution)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string folder = Path.GetDirectoryName(AppRoot.DevLaunchPath) ?? ".";
            Directory.CreateDirectory(folder);
            string levelPath = Path.Combine(folder, "current.json");
            File.WriteAllText(levelPath, LevelSerializer.ToJson(_level));
            File.WriteAllText(AppRoot.DevLaunchPath, "{\"levelPath\":" + JsonString(levelPath) + ",\"replaySolution\":" + (replaySolution ? "true" : "false") + "}");
            var boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootScenePath);
            if (boot == null)
            {
                _status = "No Boot scene at " + BootScenePath + " (run Domino Smash ▸ Setup ▸ Generate Assets).";
                return;
            }

            EditorSceneManager.playModeStartScene = boot;
            SessionState.SetBool(StartSceneKey, true);
            _status = replaySolution ? "Replaying the recorded solution in the game…" : "Playing " + _level.id + " in the game (nothing is saved to progress).";
            EditorApplication.EnterPlaymode();
        }

        private static string JsonString(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
