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
            public string Figure, Folder, Path;
            public Color32[] Dots;
            public float[] Picture; // as the model is shown it
            public int Width, Height;
            public byte[] Face;
            public readonly TaskCompletionSource<Sculpture> Made = new TaskCompletionSource<Sculpture>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        internal static int Generation { get; private set; }
        private static readonly Queue<Job> Line = new Queue<Job>();
        private static readonly EmberLogger Log = EmberLog.For("Figures");
        private static volatile Func<OnnxFigureModel> _open; // null without its files
        private static volatile bool _ends;
        private static bool _works;
        private static volatile string _waits;
        private static int _made, _left;
        private const int AtOnce = 8; // two megabytes each, from the look until the body is made

        /// <summary>Whether bodies can be made here at all. Those that were made before can be had without it.</summary>
        public static bool HasModel => _open != null;

        /// <summary>How far it is, in words for the player.</summary>
        public static string State
        {
            get
            {
                if (!HasModel) return "their model is not installed";
                int left = Volatile.Read(ref _left);
                return _waits != null ? "waiting for room on the graphics card" : left > 0 ? $"{_made} made, {left} to go" : _made > 0 ? $"{_made} made" : "made here out of their pictures";
            }
        }

        internal static void Use(string root)
        {
            Generation++;
            _ends = false;
            bool card = EmberForgeFactory.UseCuda;
            if (card) EmberForgeFactory.AddCudaProviderDirectoryToPath();
            _open = File.Exists(ModelManifest.ResolvePath(root, OnnxFigureModel.Large)) ? () => new OnnxFigureModel(root, card ? new PictureRoom(new UnityResourceProbe()) : null) : (Func<OnnxFigureModel>)null;
            Application.quitting -= End;
            Application.quitting += End;
        }

        private static void End() => _ends = true;

        /// <summary>The body of the figure in that picture, as soon as there is one. The task fails where none can be made.</summary>
        /// <param name="face">Its head as it was painted larger, row by row from below, or null.</param>
        public static Task<Sculpture> Of(string figure, Texture2D picture, byte[] face = null)
        {
            var job = new Job { Figure = figure, Face = face, Folder = Path.Combine(Application.persistentDataPath, "forge-cache", "figures"), Dots = picture.GetPixels32(), Width = picture.width, Height = picture.height };
            Interlocked.Increment(ref _left);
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
                var row = new List<Job>();
                Gather(row);
                if (row.Count == 0)
                {
                    lock (Line)
                    {
                        if (!_ends && Line.Count > 0) continue;
                        if (model == null)
                        {
                            _works = false;
                            return;
                        }
                    }
                    model.Dispose(); // it is not kept open for nothing
                    model = null;
                    continue;
                }
                try
                {
                    var shapes = Look(row, ref model);
                    for (int i = 0; i < shapes.Length; i++)
                    {
                        var (job, shape) = (row[i], shapes[i]);
                        IsDone(job, () => Make(job, shape));
                    }
                }
                catch (Exception e)
                {
                    foreach (var job in row) IsDone(job, () => throw e);
                }
            }
        }

        // Takes whoever waits. Those who were made before are done with that.
        private static void Gather(List<Job> row)
        {
            while (row.Count < AtOnce)
            {
                Job job;
                lock (Line)
                {
                    if (_ends || Line.Count == 0) return;
                    job = Line.Dequeue();
                }
                if (!IsDone(job, () => Read(job))) row.Add(job);
            }
        }

        // Whether that was the end of it: there is a body, or there will be none.
        private static bool IsDone(Job job, Func<Sculpture> body)
        {
            if (job.Made.Task.IsCompleted) return true;
            try
            {
                var made = body();
                if (made == null) return false;
                job.Made.SetResult(made);
                _made++;
            }
            catch (Exception e)
            {
                if (!_ends) Log.Info($"no body figure:{job.Figure} because:{e.GetType().Name}");
                job.Made.SetException(e);
            }
            Interlocked.Decrement(ref _left);
            return true;
        }

        // Null where it has to be made. Then all is ready for the model to look at it.
        private static Sculpture Read(Job job)
        {
            using var sha = SHA256.Create();
            // Pixel-identical files may have different dimensions, facing or rig recipes.
            var recipe = System.Text.Encoding.UTF8.GetBytes($"figure-v9/{job.Width}/{job.Height}/{job.Figure}/{FigureLooks.TurnedOf(job.Figure):R}/");
            var pixels = DotsOf(job);
            sha.TransformBlock(pixels, 0, pixels.Length, pixels, 0);
            if (job.Face != null) sha.TransformBlock(job.Face, 0, job.Face.Length, job.Face, 0);
            sha.TransformFinalBlock(recipe, 0, recipe.Length);
            var print = sha.Hash;
            job.Path = Path.Combine(job.Folder, BitConverter.ToString(print, 0, 12).Replace("-", string.Empty) + ".body");
            try
            {
                if (File.Exists(job.Path))
                {
                    using var file = File.OpenRead(job.Path);
                    var body = Sculpture.Read(file);
                    Log.Info($"body loaded figure:{job.Figure} faces:{body.Faces.Length / 3}");
                    return body;
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException) { } // half of one. It is made again
            job.Picture = FigureSculptor.ForTheModel(DotsOf(job), job.Width, job.Height);
            return null;
        }

        private static byte[] DotsOf(Job job) => MemoryMarshal.AsBytes(job.Dots.AsSpan()).ToArray();

        // Shows all of them to the model, as soon as the card has room for it.
        private static IFigureShape[] Look(List<Job> row, ref OnnxFigureModel model)
        {
            var open = _open ?? throw new FileNotFoundException("the model is not installed");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (bool told = false; ; told = true)
            {
                try
                {
                    // Its turn may be long in coming, and others have come meanwhile.
                    var shapes = (model ??= open()).See(() =>
                    {
                        Gather(row);
                        return row.ConvertAll(job => job.Picture);
                    });
                    _waits = null;
                    Log.Info($"looked at {shapes.Length} pictures ms:{clock.ElapsedMilliseconds}");
                    return shapes;
                }
                catch (InsufficientMemoryException why)
                {
                    if (!told) Log.Info($"{row.Count} bodies wait because:{why.Message}");
                    _waits = why.Message;
                    for (int i = 0; i < 20 && !_ends; i++) Thread.Sleep(250);
                    if (_ends) throw;
                    Gather(row); // whoever lies on disk already needs no room
                }
            }
        }

        private static Sculpture Make(Job job, IFigureShape shape)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var made = FigureSculptor.Sculpt(DotsOf(job), job.Width, job.Height, FigureLooks.TurnedOf(job.Figure), _ => shape, job.Face);
            Directory.CreateDirectory(job.Folder);
            using (var file = File.Create(job.Path + ".part")) made.Write(file);
            if (File.Exists(job.Path)) File.Delete(job.Path);
            File.Move(job.Path + ".part", job.Path);
            Log.Info($"body made figure:{job.Figure} faces:{made.Faces.Length / 3} legs:{made.Strides} ms:{clock.ElapsedMilliseconds}");
            return made;
        }
    }
}
