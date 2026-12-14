using System;
using System.Collections;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DominoSmash.App
{
    /// <summary>
    /// Loads the level catalog and every level JSON through Addressables into a <see cref="JsonLevelRepository"/>.
    /// Levels are parsed lazily on first use. In the editor, a missing Addressables setup falls back to reading the
    /// JSON files from disk so a fresh checkout is playable before the content build has run.
    /// </summary>
    public sealed class LevelContentLoader
    {
        public const string EditorContentFolder = "_Project/Content/Levels";

        public JsonLevelRepository Repository { get; } = new JsonLevelRepository();
        public string Error { get; private set; }
        public float Progress { get; private set; }
        public List<string> Warnings { get; } = new List<string>();

        public IEnumerator Load(string catalogAddress, string levelLabel)
        {
            Error = null;
            Progress = 0f;
#if SMASH_PREVIEW
            if (LoadFromDisk()) yield break;
#endif
            AsyncOperationHandle<TextAsset> catalogHandle = default;
            bool started = true;
            try
            {
                catalogHandle = Addressables.LoadAssetAsync<TextAsset>(catalogAddress);
            }
            catch (Exception e)
            {
                started = false;
                Error = "Addressables failed to start: " + e.Message;
            }

            if (started)
            {
                while (!catalogHandle.IsDone)
                {
                    Progress = 0.2f * catalogHandle.PercentComplete;
                    yield return null;
                }
            }

            if (!started || catalogHandle.Status != AsyncOperationStatus.Succeeded || catalogHandle.Result == null)
            {
                if (started)
                {
                    Error = "Level catalog '" + catalogAddress + "' could not be loaded: " + (catalogHandle.OperationException != null ? catalogHandle.OperationException.Message : "missing");
                    if (catalogHandle.IsValid()) Addressables.Release(catalogHandle);
                }
#if UNITY_EDITOR
                if (LoadFromDisk()) yield break;
#endif
                yield break;
            }

            LevelCatalog catalog;
            try
            {
                catalog = LevelSerializer.ParseCatalog(catalogHandle.Result.text);
            }
            catch (Exception e)
            {
                Error = "Level catalog is invalid: " + e.Message;
                Addressables.Release(catalogHandle);
                yield break;
            }

            Addressables.Release(catalogHandle);
            AsyncOperationHandle<IList<TextAsset>> levelsHandle = Addressables.LoadAssetsAsync<TextAsset>(levelLabel, null);
            while (!levelsHandle.IsDone)
            {
                Progress = 0.2f + 0.75f * levelsHandle.PercentComplete;
                yield return null;
            }

            if (levelsHandle.Status != AsyncOperationStatus.Succeeded || levelsHandle.Result == null)
            {
                Error = "Levels with label '" + levelLabel + "' could not be loaded: " + (levelsHandle.OperationException != null ? levelsHandle.OperationException.Message : "none found");
                if (levelsHandle.IsValid()) Addressables.Release(levelsHandle);
                yield break;
            }

            foreach (TextAsset asset in levelsHandle.Result)
            {
                if (asset != null) Repository.AddLevelJson(asset.name, asset.text);
            }

            Addressables.Release(levelsHandle);
            Finish(catalog);
        }

        private void Finish(LevelCatalog catalog)
        {
            // Drop catalog entries without content so progression never points at a level that cannot load.
            for (int w = 0; w < catalog.worlds.Count; w++)
            {
                List<string> ids = catalog.worlds[w].levels;
                for (int i = ids.Count - 1; i >= 0; i--)
                {
                    if (Repository.Contains(ids[i])) continue;
                    Warnings.Add("Catalog lists '" + ids[i] + "' but no level content was found.");
                    ids.RemoveAt(i);
                }
            }

            if (catalog.dailyPool != null) catalog.dailyPool.RemoveAll(id => !Repository.Contains(id));
            for (int i = 0; i < Warnings.Count; i++) Log.Warn("Content", Warnings[i]);
            Repository.SetCatalog(catalog);
            Repository.MarkReady();
            if (catalog.TotalLevels == 0) Error = "The level catalog is empty.";
            Progress = 1f;
        }

#if UNITY_EDITOR || SMASH_PREVIEW
        private bool LoadFromDisk()
        {
            string folder = System.IO.Path.Combine(Application.dataPath, EditorContentFolder);
            string catalogPath = System.IO.Path.Combine(folder, "catalog.json");
            if (!System.IO.File.Exists(catalogPath)) return false;
            try
            {
                LevelCatalog catalog = LevelSerializer.ParseCatalog(System.IO.File.ReadAllText(catalogPath));
                foreach (string file in System.IO.Directory.GetFiles(folder, "*.json", System.IO.SearchOption.AllDirectories))
                {
                    string id = System.IO.Path.GetFileNameWithoutExtension(file);
                    if (id == "catalog") continue;
                    Repository.AddLevelJson(id, System.IO.File.ReadAllText(file));
                }

                if (Error != null) Log.Warn("Content", "Addressables content unavailable (" + Error + "); loaded levels from disk.");
                Error = null;
                Finish(catalog);
                return true;
            }
            catch (Exception e)
            {
                Error = "Editor fallback failed: " + e.Message;
                return false;
            }
        }
#endif
    }
}
