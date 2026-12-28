using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Forge
{
    /// <summary>
    /// Bodies in the round for painted figures, made on this computer out of their own pictures: one after the other, beside the game, and
    /// each only once, for what is made lies on disk with the pictures of the forge. Without the model there is none, and while the graphics
    /// card has no room for it whoever asked goes on waiting.
    /// </summary>
    public static class FigureForge
    {
        private sealed class Job
        {
            public string Figure, Folder;
            public Color32[] Dots;
            public int Width, Height;
            public readonly TaskCompletionSource<Sculpture> Made = new TaskCompletionSource<Sculpture>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static readonly Dictionary<Texture2D, Task<Sculpture>> Known = new Dictionary<Texture2D, Task<Sculpture>>();
        private static readonly Queue<Job> Line = new Queue<Job>();
        private static readonly EmberLogger Log = EmberLog.For("Figures");
        private static volatile Func<OnnxFigureModel> _open; // null without its files
        private static volatile bool _ends;
        private static bool _works;
        private static volatile string _waits;
        private static int _made;

        /// <summary>Whether bodies can be made here at all. Those that were made before can be had without it.</summary>
        public static bool HasModel => _open != null;

        /// <summary>How far it is, in words for the player.</summary>
        public static string State
        {
            get
            {
                if (!HasModel) return "their model is not installed";
                int left;
                lock (Line) left = Line.Count + (_works ? 1 : 0);
                return _waits != null ? "waiting for room on the graphics card" : left > 0 ? $"{_made} made, {left} to go" : _made > 0 ? $"{_made} made" : "made here out of their pictures";
            }
        }

        internal static void Use(string root)
        {
            bool card = EmberForgeFactory.HasCudaRuntimeArtifacts();
            if (card) EmberForgeFactory.AddCudaProviderDirectoryToPath();
            _open = File.Exists(ModelManifest.ResolvePath(root, OnnxFigureModel.Large)) ? () => new OnnxFigureModel(root, card ? new PictureRoom(new UnityResourceProbe()) : null) : (Func<OnnxFigureModel>)null;
            Application.quitting -= End;
            Application.quitting += End;
        }

        private static void End() => _ends = true;

        /// <summary>The body of the figure in that picture, as soon as there is one. The task fails where none can be made.</summary>
        public static Task<Sculpture> Of(string figure, Texture2D picture)
        {
            if (Known.TryGetValue(picture, out var known)) return known;
            var job = new Job { Figure = figure, Folder = Path.Combine(Application.persistentDataPath, "forge-cache", "figures"), Dots = picture.GetPixels32(), Width = picture.width, Height = picture.height };
            Known.Add(picture, job.Made.Task);
            lock (Line)
            {
                Line.Enqueue(job);
                if (!_works) new Thread(Work) { IsBackground = true, Name = "Figure forge", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
                _works = true;
            }
            return job.Made.Task;
        }

        private static void Work()
        {
            OnnxFigureModel model = null;
            while (true)
            {
                Job job = null;
                lock (Line)
                    if (!_ends && Line.Count > 0) job = Line.Dequeue();
                    else if (model == null)
                    {
                        _works = false;
                        return;
                    }
                if (job == null) // it is not kept open for nothing
                {
                    model.Dispose();
                    model = null;
                    continue;
                }
                try
                {
                    job.Made.SetResult(Read(job, out string path) ?? Make(job, path, ref model));
                    _made++;
                }
                catch (Exception e)
                {
                    if (!_ends) Log.Info($"no body figure:{job.Figure} because:{e.GetType().Name}");
                    job.Made.SetException(e);
                }
            }
        }

        private static Sculpture Read(Job job, out string path)
        {
            using var sha = SHA256.Create();
            // Pixel-identical files may have different dimensions, facing or rig recipes.
            var recipe = System.Text.Encoding.UTF8.GetBytes($"figure-v2/{job.Width}/{job.Height}/{job.Figure}/{FigureLooks.TurnedOf(job.Figure):R}/");
            var pixels = MemoryMarshal.AsBytes(job.Dots.AsSpan()).ToArray();
            sha.TransformBlock(pixels, 0, pixels.Length, pixels, 0);
            sha.TransformFinalBlock(recipe, 0, recipe.Length);
            var print = sha.Hash;
            path = Path.Combine(job.Folder, BitConverter.ToString(print, 0, 12).Replace("-", string.Empty) + ".body");
            if (!File.Exists(path)) return null;
            try
            {
                using var file = File.OpenRead(path);
                return Sculpture.Read(file);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException)
            {
                return null; // half of one. It is made again
            }
        }

        private static Sculpture Make(Job job, string path, ref OnnxFigureModel model)
        {
            var open = _open ?? throw new FileNotFoundException("the model is not installed");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (bool told = false; ; told = true)
            {
                try
                {
                    var with = model ??= open();
                    _waits = null;
                    var made = FigureSculptor.Sculpt(MemoryMarshal.AsBytes(job.Dots.AsSpan()).ToArray(), job.Width, job.Height, FigureLooks.TurnedOf(job.Figure), with.See);
                    Directory.CreateDirectory(job.Folder);
                    using (var file = File.Create(path + ".part")) made.Write(file);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(path + ".part", path);
                    Log.Info($"body made figure:{job.Figure} faces:{made.Faces.Length / 3} legs:{made.Strides} ms:{clock.ElapsedMilliseconds}");
                    return made;
                }
                catch (InsufficientMemoryException why)
                {
                    if (!told) Log.Info($"body waits figure:{job.Figure} because:{why.Message}");
                    _waits = why.Message;
                    for (int i = 0; i < 20 && !_ends; i++) Thread.Sleep(250);
                    if (_ends) throw;
                }
            }
        }
    }
}
