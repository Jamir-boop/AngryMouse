using AngryMouse.Util;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AngryMouse.Cursors
{
    internal static class CursorRenderPrewarmer
    {
        public static Task PrewarmCollectionAsync(
            string collectionName,
            IProgress<CursorPrewarmProgress> progress,
            CancellationToken cancellationToken)
        {
            var completion = new TaskCompletionSource<object>();
            var thread = new Thread(() =>
            {
                try
                {
                    PrewarmCollection(collectionName, progress, cancellationToken);
                    completion.TrySetResult(null);
                }
                catch (OperationCanceledException)
                {
                    completion.TrySetCanceled();
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            });

            thread.IsBackground = true;
            thread.Name = "AngryMouse cursor prewarm";
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            return completion.Task;
        }

        private static void PrewarmCollection(
            string collectionName,
            IProgress<CursorPrewarmProgress> progress,
            CancellationToken cancellationToken)
        {
            var items = CreatePrewarmItems(collectionName);
            var total = items.Count;
            var completed = 0;

            progress?.Report(new CursorPrewarmProgress(completed, total));

            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    item.Render();
                }
                catch (Exception ex)
                {
                    DebugLog.WriteException("Cursor prewarm item failed: " + item.Name, ex);
                    // Bad cursor file should not stop other cursors from caching.
                }

                completed++;
                progress?.Report(new CursorPrewarmProgress(completed, total));
            }
        }

        private static List<PrewarmItem> CreatePrewarmItems(string collectionName)
        {
            var items = new List<PrewarmItem>();
            var collectionPath = CursorCollectionManager.GetCollectionPath(collectionName);
            var assignments = CursorCollectionManager.LoadAssignments(collectionName);

            foreach (var role in CursorCollectionManager.Roles)
            {
                var roleKey = role.Key;
                items.Add(new PrewarmItem(role.DisplayName, () => CursorVisualCache.GetRuntimeVisual(collectionName, roleKey)));

                string assignedFile;
                if (!assignments.TryGetValue(role.Key, out assignedFile) || string.IsNullOrWhiteSpace(assignedFile))
                {
                    continue;
                }

                var assignedPath = Path.Combine(collectionPath, Path.GetFileName(assignedFile));
                if (!File.Exists(assignedPath))
                {
                    continue;
                }

                items.Add(new PrewarmItem(role.DisplayName + " preview", () => CursorVisualCache.GetPreview(assignedPath)));
            }

            return items;
        }

        private sealed class PrewarmItem
        {
            public PrewarmItem(string name, Action render)
            {
                Name = name;
                Render = render;
            }

            public string Name { get; }

            public Action Render { get; }
        }
    }
}
