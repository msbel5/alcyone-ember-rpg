using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Simulation.Forge;
using UnityEngine;
using UnityEngine.Networking;

namespace EmberCrpg.Presentation.Ember.Forge
{
    /// <summary>
    /// Fetches a model into the player's own folder, only after the player pressed the button for it. A file is
    /// written beside its place and becomes a model file once its length and hash are right. Cancelling or a
    /// failure throws that part away; files that were already complete stay.
    /// shortcut: a cancelled file starts again from its first byte, resume it when a pack ships in larger files.
    /// </summary>
    public sealed class ModelBootstrap : MonoBehaviour
    {
        private const long KeepFree = 1000000000L; // a full system drive breaks more than this game

        private readonly HashSet<string> _checked = new HashSet<string>();
        private CancellationTokenSource _stop;

        public bool Busy => _stop != null;

        /// <summary>The pack being worked on, empty when idle.</summary>
        public string Pack { get; private set; } = string.Empty;
        public string Message { get; private set; } = string.Empty;

        /// <summary>Every byte of this pack was compared with the list in this session.</summary>
        public bool IsChecked(string pack) => _checked.Contains(pack);

        public void Cancel() => _stop?.Cancel();

        private void OnDestroy() => Cancel();

        public Task<bool> Check(string pack, IReadOnlyList<ModelEntry> files, string root) => Work(pack, "Every file is whole and unchanged.", async stop =>
        {
            Message = "Reading every file once...";
            var wrong = await Task.Run(() => ModelManifest.VerifyAllPresent(files, root, stop));
            return wrong.Count == 0 ? null : "Damaged or missing: " + string.Join(", ", wrong.Select(file => file.Path));
        });

        public Task<bool> Install(string pack, IReadOnlyList<ModelEntry> files, string root) => Work(pack, "Installed and checked.", async stop =>
        {
            Message = "Looking for files that are already here...";
            var missing = await Task.Run(() => ModelManifest.VerifyAllPresent(files, root, stop));
            if (missing.Any(file => file.Url.Length == 0)) return "This model is not offered for download. Copy it from the full game.";
            long bytes = missing.Sum(file => file.Size), done = 0;
            if (FreeBytes(root) < bytes + KeepFree) return "Not enough room on the disk: " + Size(bytes + KeepFree) + " needed, " + Size(FreeBytes(root)) + " free.";

            foreach (var file in missing)
            {
                string part = ModelManifest.ResolvePath(root, file.Path) + ".part";
                Directory.CreateDirectory(Path.GetDirectoryName(part));
                try
                {
                    string problem = await Download(file.Url, part, stop, received =>
                        Message = "Downloading " + file.Path + ", " + (done + received) * 100 / Math.Max(1, bytes) + " %");
                    if (problem != null) return "The download stopped: " + problem;
                    Message = "Checking " + file.Path + "...";
                    problem = await Task.Run(() => ModelManifest.Accept(file, part, root, stop));
                    if (problem != null) return file.Path + " arrived " + problem + " and was thrown away.";
                    done += file.Size;
                }
                finally
                {
                    File.Delete(part);
                }
            }
            return null;
        });

        private static async Task<string> Download(string url, string part, CancellationToken stop, Action<long> received)
        {
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(part), null))
            {
                request.SendWebRequest();
                while (!request.isDone)
                {
                    if (stop.IsCancellationRequested) request.Abort();
                    received((long)request.downloadedBytes);
                    await Task.Yield();
                }
                stop.ThrowIfCancellationRequested();
                return request.result == UnityWebRequest.Result.Success ? null : request.error;
            }
        }

        private async Task<bool> Work(string pack, string success, Func<CancellationToken, Task<string>> work)
        {
            if (Busy) return false;
            _stop = new CancellationTokenSource();
            Pack = pack;
            try
            {
                string problem = await work(_stop.Token);
                Message = problem ?? success;
                if (problem == null) _checked.Add(pack);
                else _checked.Remove(pack);
                return problem == null;
            }
            catch (OperationCanceledException)
            {
                Message = "Cancelled.";
                return false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Message = "The model folder could not be read or written.";
                return false;
            }
            finally
            {
                _stop.Dispose();
                _stop = null;
                Pack = string.Empty;
            }
        }

        public static long FreeBytes(string root) => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))).AvailableFreeSpace;

        public static string Size(long bytes) => bytes >= 1000000000L
            ? (bytes / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
            : (bytes / 1e6).ToString("0", CultureInfo.InvariantCulture) + " MB";
    }
}
