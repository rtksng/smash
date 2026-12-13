using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DominoSmash.EditorTools.Content;
using DominoSmash.Levels;
using NUnit.Framework;
using UnityEngine;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>
    /// Drives the level editor window's own (private) methods headlessly: the edit-mode preview of every shipped
    /// level must give each object a handle that can be dragged in the Scene view, edits must be undoable, and
    /// closing the editor must leave nothing in the scene.
    /// </summary>
    public sealed class LevelEditorWindowTests
    {
        private const string LevelFolder = "Assets/_Project/Content/Levels";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private LevelEditorWindow _window;

        [SetUp]
        public void SetUp()
        {
            _window = ScriptableObject.CreateInstance<LevelEditorWindow>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_window != null) Object.DestroyImmediate(_window);
        }

        [Test]
        public void Preview_OfEveryShippedLevel_GivesEachObjectASceneHandle()
        {
            var failures = new List<string>();
            int levels = 0;
            foreach (string path in Directory.GetFiles(LevelFolder, "*.json"))
            {
                if (Path.GetFileName(path) == "catalog.json") continue;
                Assert.IsTrue(LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error), path + ": " + error);
                Call("SetLevel", level, path, false);
                levels++;
                var handles = Get<Dictionary<string, Transform>>("_transforms");
                if (Get<GameObject>("_previewRoot") == null)
                {
                    failures.Add(level.id + ": no preview was built");
                    continue;
                }

                foreach (LevelObjectDefinition o in level.objects)
                {
                    if (!handles.ContainsKey(o.id)) failures.Add(level.id + ": no Scene-view handle for '" + o.id + "' (" + o.type + ")");
                }
            }

            Assert.That(levels, Is.GreaterThan(0), "no shipped levels found");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void Edits_AreUndoable_AndRebuildThePreview()
        {
            string path = Path.Combine(LevelFolder, "w1-01.json");
            Assert.IsTrue(LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error), error);
            Call("SetLevel", level, path, false);
            LevelDefinition edited = Get<LevelDefinition>("_level");
            LevelObjectDefinition first = edited.objects[0];
            Vector3 before = first.position;

            first.position = before + new Vector3(0.5f, 0f, 0f);
            Call("Commit", true);
            Assert.That(Get<List<string>>("_undo").Count, Is.EqualTo(1), "an edit records one undo step");
            Assert.IsTrue(Get<bool>("_dirty"));

            Call("UndoLast");
            LevelDefinition restored = Get<LevelDefinition>("_level");
            Assert.That(Vector3.Distance(restored.FindObject(first.id).position, before), Is.LessThan(1e-4f), "undo restores the previous position");
            Assert.That(Get<List<string>>("_undo").Count, Is.EqualTo(0));
            Assert.IsNotNull(Get<GameObject>("_previewRoot"), "undo rebuilds the preview");
        }

        [Test]
        public void ClosingTheEditor_RemovesThePreviewFromTheScene()
        {
            string path = Path.Combine(LevelFolder, "w1-01.json");
            Assert.IsTrue(LevelSerializer.TryParse(File.ReadAllText(path), out LevelDefinition level, out string error), error);
            Call("SetLevel", level, path, false);
            GameObject root = Get<GameObject>("_previewRoot");
            Assert.IsNotNull(root);
            Assert.That(root.hideFlags & HideFlags.DontSave, Is.EqualTo(HideFlags.DontSave), "the preview is never saved into the scene");

            Object.DestroyImmediate(_window);
            _window = null;
            Assert.IsTrue(root == null, "the preview root survived closing the editor");
        }

        private void Call(string method, params object[] args)
        {
            MethodInfo info = typeof(LevelEditorWindow).GetMethod(method, Private);
            Assert.IsNotNull(info, "LevelEditorWindow." + method + " not found");
            info.Invoke(_window, args);
        }

        private T Get<T>(string field)
        {
            FieldInfo info = typeof(LevelEditorWindow).GetField(field, Private);
            Assert.IsNotNull(info, "LevelEditorWindow." + field + " not found");
            return (T)info.GetValue(_window);
        }
    }
}
