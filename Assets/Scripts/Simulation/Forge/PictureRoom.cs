using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using EmberCrpg.Domain.Forge;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>One part of a picture model: the megabytes of its weights, and what it takes on top while it works.</summary>
    public readonly struct PicturePart
    {
        public PicturePart(string name, long weightsMb, long workingMb)
        {
            Name = name;
            WeightsMb = weightsMb;
            WorkingMb = workingMb;
        }

        public string Name { get; }
        public long WeightsMb { get; }
        public long WorkingMb { get; }
    }

    /// <summary>A painter and what it opens on the graphics card, one part after the other. Nothing when it works elsewhere.</summary>
    public interface IGraphicsLoad
    {
        IReadOnlyList<PicturePart> Parts { get; }
    }

    /// <summary>
    /// Whether a part of a picture model may be opened on the graphics card now. The card is shared with the picture on
    /// screen and with every other program, and a driver without room ends the whole game, which no code can catch. So the
    /// card is asked before, and a part that has no room is not tried.
    /// </summary>
    public sealed class PictureRoom
    {
        /// <summary>The reason of a picture that was put off, not failed.</summary>
        public const string TooLittle = "too_little_graphics_memory";

        /// <summary>One model of ours on the card at a time. Two of them push each other and the place on screen out of its memory: the game stood still
        /// for four seconds. And each of them would take what the other has for its own.</summary>
        public static readonly SemaphoreSlim Turn = new SemaphoreSlim(1, 1);

        private const long SceneMb = 384; // what the place on screen may still need meanwhile
        private readonly IResourceProbe _probe;
        private readonly Dictionary<string, long> _seen = new Dictionary<string, long>(); // what a part really took on top
        private readonly HashSet<string> _tooLittle = new HashSet<string>(); // parts that ran out of room
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _pausedUntil, _shortSince = -1L, _waivedUntil;

        public PictureRoom(IResourceProbe probe) => _probe = probe ?? throw new ArgumentNullException(nameof(probe));

        /// <summary>How long nothing is tried after room was taken away in the middle of a picture.</summary>
        public float PauseSeconds { get; set; } = 20f;

        /// <summary>How long a part that fits waits for more than it needs by its estimate. What the place on screen may still need is a courtesy,
        /// and what seemed to be taken may have been another program. For want of that nobody should wait for ever.</summary>
        public float PatienceSeconds { get; set; } = 10f;

        /// <returns>Whether all of them fit now, one at a time, whether they ever could on this card, and why not.</returns>
        public (bool Fits, bool Ever, string Why) For(params PicturePart[] parts) => For((IReadOnlyList<PicturePart>)parts);

        public (bool Fits, bool Ever, string Why) For(IReadOnlyList<PicturePart> parts)
        {
            var card = _probe.Video();
            if (!card.IsKnown) return (false, true, "the free memory of the graphics card cannot be read");
            long need = 0L, least = 0L, now = _clock.ElapsedMilliseconds;
            bool fits;
            lock (_seen)
            {
                foreach (var part in parts)
                {
                    long working = _seen.TryGetValue(part.Name, out long seen) ? seen : part.WorkingMb;
                    need = Math.Max(need, part.WeightsMb + working + SceneMb);
                    least = Math.Max(least, part.WeightsMb + (_tooLittle.Contains(part.Name) ? working : Math.Min(working, part.WorkingMb)));
                }
                fits = need <= card.Free;
                if (least > card.Free) _shortSince = -1L; // it does not fit at all
                else if (!fits && now >= _waivedUntil)
                {
                    if (_shortSince < 0L) _shortSince = now;
                    // One picture opens several parts one after the other. All of them may go without the margin then.
                    if (now - _shortSince >= PatienceSeconds * 1000f) (_shortSince, _waivedUntil) = (-1L, now + 60000L);
                }
                fits |= now < _waivedUntil && least <= card.Free;
            }
            return (fits && now >= _pausedUntil, need <= card.Card,
                $"{InWords(card.Free)} GB of the graphics card is free and it takes {InWords(need)} GB. Another program may be using it. It goes on by itself");
        }

        /// <summary>The most a part may take for itself, so that it fails alone instead of taking the game with it.</summary>
        public long LimitMb => Math.Max(0L, _probe.Video().Free - SceneMb / 2);

        public long UsedMb => _probe.Video().Used;

        /// <summary>A part has done its work and is still open. What it took counts from now on instead of the estimate.</summary>
        public void Learn(PicturePart part, long usedBeforeMb)
        {
            var card = _probe.Video();
            if (card.IsKnown) Took(part, card.Used - usedBeforeMb - part.WeightsMb);
        }

        /// <summary>A part wanted more than there was. How much more nobody knows, so half a gigabyte is added each time.</summary>
        public void LearnTooLittle(PicturePart part)
        {
            Took(part, _probe.Video().Free - part.WeightsMb + 512L);
            lock (_seen) _tooLittle.Add(part.Name);
        }

        private void Took(PicturePart part, long workingMb)
        {
            lock (_seen) _seen[part.Name] = Math.Max(workingMb, _seen.TryGetValue(part.Name, out long before) ? before : 0L);
        }

        public void Pause() => _pausedUntil = _clock.ElapsedMilliseconds + (long)(PauseSeconds * 1000f);

        private static string InWords(long mb) => (mb / 1024d).ToString("0.0", CultureInfo.InvariantCulture);
    }
}
