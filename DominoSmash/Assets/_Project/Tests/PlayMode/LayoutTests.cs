using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DominoSmash.App;
using DominoSmash.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace DominoSmash.Tests
{
    /// <summary>
    /// Every screen and modal, on phone and tablet shapes, with and without a notch: no tappable control reaches outside
    /// the safe area, overlaps another or is too small to hit, and no text is cut off (<see cref="LayoutAudit"/>).
    /// The panel renders into a texture of each shape, so the test does not depend on the editor's window size and
    /// also runs in batch mode. The walk through the screens is the screen tour's (<see cref="ScreenWalk"/>).
    /// </summary>
    public sealed class LayoutTests
    {
        private struct Shape
        {
            public string Name;
            public int Width;
            public int Height;
            public float Top;
            public float Bottom;
        }

        private static readonly Shape[] Shapes =
        {
            new Shape { Name = "phone 16:9", Width = 1080, Height = 1920 },
            new Shape { Name = "phone 20:9", Width = 1080, Height = 2400 },
            // 1179 x 2556 pixels with a 59 pt notch and a 34 pt home indicator (3 px per pt).
            new Shape { Name = "notched phone 19.5:9", Width = 1179, Height = 2556, Top = 177f, Bottom = 102f },
            new Shape { Name = "tablet 4:3", Width = 1536, Height = 2048, Top = 48f, Bottom = 40f }
        };

        private string _dataRoot;

        [SetUp]
        public void SetUp()
        {
            _dataRoot = Path.Combine(Path.GetTempPath(), "DominoSmashTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dataRoot);
            AppRoot.DataRootOverride = _dataRoot;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Close the game this test booted before its data folder goes, and so that later tests do not run inside it.
            yield return TestIsolation.CloseGame();
            AppRoot.DataRootOverride = null;
            TestIsolation.DeleteFolder(_dataRoot);
        }

        [UnityTest]
        [Category("Layout")]
        [Timeout(900000)]
        public IEnumerator EveryScreen_FitsPhonesAndTablets()
        {
            SceneManager.LoadScene("Boot", LoadSceneMode.Single);
            AppRoot app = null;
            float deadline = Time.realtimeSinceStartup + 90f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (app == null) app = UnityEngine.Object.FindAnyObjectByType<AppRoot>();
                if (app != null && app.IsBooted) break;
                yield return null;
            }

            Assert.IsTrue(app != null && app.IsBooted, "The game did not boot");
            var document = UnityEngine.Object.FindAnyObjectByType<UIDocument>();
            Assert.IsNotNull(document, "No UIDocument in the Boot scene");
            PanelSettings panel = document.panelSettings;
            var issues = new List<string>();
            int screens = 0;
            try
            {
                foreach (Shape shape in Shapes)
                {
                    var texture = new RenderTexture(shape.Width, shape.Height, 0) { name = "Layout test " + shape.Name };
                    panel.targetTexture = texture;
                    yield return null;
                    yield return null;

                    // Expand scaling: the layout keeps at least 1080 x 1920 units.
                    float scale = Mathf.Min(shape.Width / 1080f, shape.Height / 1920f);
                    Rect size = document.rootVisualElement.panel.visualTree.worldBound;
                    Assert.AreEqual(shape.Width / scale, size.width, 2f, shape.Name + ": the panel did not take the test shape's width");
                    Assert.AreEqual(shape.Height / scale, size.height, 2f, shape.Name + ": the panel did not take the test shape's height");
                    app.Ui.Router.SetSafeInsets(0f, shape.Top / scale, 0f, shape.Bottom / scale);

                    var walk = new ScreenWalk(app, (screen, settle) =>
                    {
                        screens++;
                        return Audit(app, shape.Name, screen, settle, issues);
                    }, problem => issues.Add(shape.Name + ": " + problem));
                    yield return walk.Run();

                    panel.targetTexture = null;
                    texture.Release();
                    UnityEngine.Object.Destroy(texture);
                }
            }
            finally
            {
                panel.targetTexture = null;
                app.Ui.Router.SetSafeInsets(0f, 0f, 0f, 0f);
            }

            TestContext.WriteLine(screens + " screens checked on " + Shapes.Length + " shapes");
            Assert.Greater(screens, Shapes.Length * 15, "The walk reached too few screens");
            Assert.IsEmpty(issues, issues.Count + " layout problem(s):\n" + string.Join("\n", issues));
        }

        private static IEnumerator Audit(AppRoot app, string shape, string screen, float settle, List<string> issues)
        {
            yield return ScreenWalk.Wait(settle);
            foreach (string issue in LayoutAudit.Check(app.Ui.Router)) issues.Add(shape + " / " + screen + ": " + issue);
        }
    }
}
