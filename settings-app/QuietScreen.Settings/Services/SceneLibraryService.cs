using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using QuietScreen;

namespace QuietScreenSettings.Services
{
    internal sealed class SceneLibraryService
    {
        private readonly object _sync = new object();
        private SceneLibrary _library;
        private string _libraryPath;

        internal SceneLibraryService(
            SceneLibrary library,
            string libraryPath)
        {
            if (library == null)
            {
                throw new ArgumentNullException("library");
            }

            if (String.IsNullOrWhiteSpace(libraryPath))
            {
                throw new ArgumentException(
                    "场景库路径不能为空。",
                    "libraryPath");
            }

            _library = library;
            _libraryPath = libraryPath;
        }

        internal event EventHandler Changed;

        internal string LibraryPath
        {
            get { return _libraryPath; }
        }

        internal SceneDefinition GetActiveScene()
        {
            lock (_sync)
            {
                return _library.GetActiveScene().Clone();
            }
        }

        internal IReadOnlyList<SceneDefinition> GetScenesSnapshot()
        {
            lock (_sync)
            {
                return _library.Scenes
                    .Where(scene => scene != null)
                    .Select(scene => scene.Clone())
                    .ToList();
            }
        }

        internal SceneDefinition GetSceneClone(string sceneId)
        {
            lock (_sync)
            {
                SceneDefinition scene = _library.FindScene(sceneId);
                return scene == null ? null : scene.Clone();
            }
        }

        internal BehaviorSettings GetBehaviorClone()
        {
            lock (_sync)
            {
                return _library.Behavior == null
                    ? BehaviorSettings.CreateDefault()
                    : _library.Behavior.Clone();
            }
        }

        internal bool IsKnownScene(string sceneId)
        {
            lock (_sync)
            {
                return _library.FindKnownScene(sceneId) != null;
            }
        }

        internal void SetActiveScene(string sceneId)
        {
            SceneLibrary candidate;

            lock (_sync)
            {
                candidate = _library.Clone();
                SceneDefinition scene = candidate.FindKnownScene(sceneId);
                if (scene == null)
                {
                    throw new InvalidOperationException(
                        "该场景类型不受支持，不能设为当前场景。");
                }

                candidate.ActiveSceneId = scene.Id;
                SceneLibraryStore.Save(_libraryPath, candidate);
                _library = candidate;
            }

            RaiseChanged();
        }

        internal void DuplicateScene(string sceneId)
        {
            SceneLibrary candidate;

            lock (_sync)
            {
                candidate = _library.Clone();
                SceneDefinition original =
                    candidate.FindKnownScene(sceneId);
                if (original == null)
                {
                    throw new InvalidOperationException(
                        "该场景类型不受支持，不能复制。");
                }

                string duplicateName = CreateDuplicateName(
                    candidate,
                    original.Name);
                SceneDefinition duplicate =
                    original.CloneWithNewIdentity(
                        duplicateName,
                        DateTimeOffset.Now);
                candidate.Scenes.Add(duplicate);

                SceneLibraryStore.Save(_libraryPath, candidate);
                _library = candidate;
            }

            RaiseChanged();
        }

        internal void DeleteScene(string sceneId)
        {
            SceneLibrary candidate;

            lock (_sync)
            {
                candidate = _library.Clone();
                int removedIndex = FindSceneIndex(candidate, sceneId);
                if (removedIndex < 0)
                {
                    throw new InvalidOperationException(
                        "找不到要删除的场景。");
                }

                bool deletingActive = String.Equals(
                    candidate.ActiveSceneId,
                    candidate.Scenes[removedIndex].Id,
                    StringComparison.OrdinalIgnoreCase);
                candidate.Scenes.RemoveAt(removedIndex);

                if (deletingActive)
                {
                    SceneDefinition next =
                        candidate.FindMostRecentKnown();
                    if (next == null)
                    {
                        next = SceneDefinition.CreateDefaultFlipClock();
                        candidate.Scenes.Add(next);
                    }

                    candidate.ActiveSceneId = next.Id;
                }

                SceneLibraryStore.Save(_libraryPath, candidate);
                _library = candidate;
            }

            RaiseChanged();
        }

        internal void SaveScene(
            SceneDefinition scene,
            bool isNew)
        {
            if (scene == null)
            {
                throw new ArgumentNullException("scene");
            }

            SceneLibrary candidate;

            lock (_sync)
            {
                candidate = _library.Clone();
                SceneDefinition working = scene.Clone();
                string normalizedName =
                    SceneText.NormalizeSingleLine(
                        working.Name,
                        SceneText.MaximumNameLength);
                if (String.IsNullOrEmpty(normalizedName))
                {
                    throw new InvalidOperationException(
                        "场景名称不能为空。");
                }

                if (!SceneLibrary.IsKnownType(working.Type))
                {
                    throw new InvalidOperationException(
                        "不支持的场景类型。");
                }

                working.Name = normalizedName;
                working.Normalize();
                working.UpdatedAt = SceneText.TimestampNow();

                if (isNew)
                {
                    if (String.IsNullOrWhiteSpace(working.CreatedAt))
                    {
                        working.CreatedAt = working.UpdatedAt;
                    }

                    if (candidate.FindScene(working.Id) != null)
                    {
                        working.Id = Guid.NewGuid().ToString("D");
                    }

                    candidate.Scenes.Add(working);
                }
                else
                {
                    SceneDefinition target =
                        candidate.FindKnownScene(working.Id);
                    if (target == null)
                    {
                        throw new InvalidOperationException(
                            "要编辑的场景不存在或类型未知。");
                    }

                    int index = FindSceneIndex(candidate, working.Id);
                    if (index < 0)
                    {
                        throw new InvalidOperationException(
                            "要编辑的场景已不存在。");
                    }

                    working.CreatedAt = target.CreatedAt;
                    candidate.Scenes[index] = working;
                }

                candidate.ActiveSceneId = working.Id;
                SceneLibraryStore.Save(_libraryPath, candidate);
                _library = candidate;
            }

            RaiseChanged();
        }

        internal void UpdateBehavior(
            Action<BehaviorSettings> update)
        {
            if (update == null)
            {
                throw new ArgumentNullException("update");
            }

            SceneLibrary candidate;

            lock (_sync)
            {
                candidate = _library.Clone();
                if (candidate.Behavior == null)
                {
                    candidate.Behavior =
                        BehaviorSettings.CreateDefault();
                }

                update(candidate.Behavior);
                candidate.Behavior.IdleMinutes =
                    SceneText.NormalizeIdleMinutes(
                        candidate.Behavior.IdleMinutes);
                SceneLibraryStore.Save(_libraryPath, candidate);
                _library = candidate;
            }

            RaiseChanged();
        }

        private void RaiseChanged()
        {
            EventHandler handler = Changed;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private static int FindSceneIndex(
            SceneLibrary library,
            string sceneId)
        {
            for (int index = 0; index < library.Scenes.Count; index++)
            {
                SceneDefinition scene = library.Scenes[index];
                if (scene != null &&
                    String.Equals(
                        scene.Id,
                        sceneId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }

            return -1;
        }

        private static string CreateDuplicateName(
            SceneLibrary library,
            string originalName)
        {
            string baseName = SceneText.NormalizeSingleLine(
                originalName,
                SceneText.MaximumNameLength);
            HashSet<string> names = new HashSet<string>(
                library.Scenes
                    .Where(scene => scene != null)
                    .Select(scene => scene.Name ?? String.Empty),
                StringComparer.OrdinalIgnoreCase);

            int suffix = 1;
            while (true)
            {
                string suffixText = suffix == 1
                    ? " 副本"
                    : " 副本 " + suffix.ToString(
                        CultureInfo.InvariantCulture);
                int stemLength = Math.Max(
                    1,
                    SceneText.MaximumNameLength - suffixText.Length);
                string stem = SceneText.Truncate(
                    baseName,
                    stemLength).TrimEnd();
                string candidate = SceneText.NormalizeSingleLine(
                    stem + suffixText,
                    SceneText.MaximumNameLength);
                if (!names.Contains(candidate))
                {
                    return candidate;
                }

                suffix++;
            }
        }
    }
}
