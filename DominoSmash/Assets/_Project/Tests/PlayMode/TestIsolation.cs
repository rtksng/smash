using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DominoSmash.Tests
{
    /// <summary>
    /// Keeps PlayMode tests apart. A test that boots the game (the Boot scene) leaves it running, with the frame rate
    /// capped at the game's target; a later test in the same run would then play inside that game, at its pace.
    /// </summary>
    internal static class TestIsolation
    {
        private const string BootScene = "Boot";
        private static int _emptyScenes;

        /// <summary>
        /// Unloads the game if a test booted it (an empty scene takes its place) and puts frame pacing and time back
        /// to Unity's defaults.
        /// </summary>
        public static IEnumerator CloseGame()
        {
            bool booted = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).name == BootScene) booted = true;
            }

            if (booted)
            {
                Scene empty = SceneManager.CreateScene("Empty test scene " + ++_emptyScenes);
                SceneManager.SetActiveScene(empty);
                for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                {
                    Scene scene = SceneManager.GetSceneAt(i);
                    if (scene.name == BootScene && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
                }
            }

            Application.targetFrameRate = -1;
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            yield return null;
        }

        /// <summary>Deletes a test's scratch folder; a file still held open is left for the OS to clean up.</summary>
        public static void DeleteFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                Directory.Delete(path, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
