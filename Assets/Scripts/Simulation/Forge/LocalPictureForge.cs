using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Simulation.Diagnostics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// The picture models of this computer, best first. None is opened before a picture is asked for: that
    /// picture shows whether the model works here. A model that cannot make its first picture is left for the
    /// next one for the rest of the session; after a success a failed picture is only a failed picture.
    /// Used by one request at a time (see <see cref="GenerationManager"/>).
    /// </summary>
    public sealed class LocalPictureForge : IAssetForge
    {
        private readonly IReadOnlyList<(string Name, IAssetForge Forge)> _models;
        private readonly PictureRoom _room;
        private volatile string _waits; // why the next picture is not begun
        private volatile int _current;
        private volatile bool _drawing;
        private volatile string _failure;
        private int _made;
        private long _lastMilliseconds;

        /// <param name="room">Watches over the graphics card. Without one every model is simply tried.</param>
        public LocalPictureForge(IReadOnlyList<(string Name, IAssetForge Forge)> models, PictureRoom room = null)
        {
            _room = room;
            _models = models != null && models.Count > 0 ? models : throw new ArgumentException("No picture model.", nameof(models));
        }

        public bool IsAvailable() => _models.Skip(_current).Any(model => model.Forge.IsAvailable());

        /// <summary>Whether the next picture may be begun. Asks the card and opens nothing. A model the card is too small for
        /// is passed over for good, any other one waits.</summary>
        public bool HasRoom()
        {
            while (true)
            {
                int index = Pick();
                var parts = (_models[index].Forge as IGraphicsLoad)?.Parts;
                if (_room == null || parts == null || parts.Count == 0) { _waits = null; return true; }
                var (fits, ever, why) = _room.For(parts);
                if (fits) { _waits = null; return true; }
                if (!ever && index < _models.Count - 1)
                {
                    EmberLog.For("Pictures").Info($"{_models[index].Name} is too large for this card: {why}.");
                    _current = index + 1;
                    continue;
                }
                if (_waits == null) EmberLog.For("Pictures").Info($"{_models[index].Name} waits: {why}.");
                _waits = why;
                return false;
            }
        }

        /// <summary>What is really known about the local pictures: the model in use, how far it came, and why or how fast.</summary>
        public (ModelStage Stage, string Model, string Detail) Status()
        {
            if (!IsAvailable()) return (_failure == null ? ModelStage.NotInstalled : ModelStage.Failed, string.Empty, _failure ?? string.Empty);
            string model = _models[Pick()].Name;
            if (_waits is { } why && !_drawing) return (ModelStage.Waiting, model, why);
            if (_failure != null && _made == 0 && !_drawing) return (ModelStage.Failed, model, _failure);
            if (_made > 0) return (ModelStage.Working, model, (_lastMilliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s");
            return (_drawing ? ModelStage.Started : ModelStage.Installed, model, string.Empty);
        }

        public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
        {
            while (true)
            {
                int index = Pick();
                var (name, forge) = _models[index];
                AssetGenerationResult result;
                _drawing = true;
                try
                {
                    result = await forge.GenerateAsync(request, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    _drawing = false;
                }

                var log = EmberLog.For("Pictures");
                if (result.IsPlaceholder) return result; // no model here at all
                if (result.FailureReason == PictureRoom.TooLittle)
                {
                    // The model is well, only its place was taken. It is asked again when there is room.
                    _room?.Pause();
                    HasRoom();
                    log.Info($"{name} put {request.RequestId} off: {_waits}.");
                    return result;
                }
                if (result.Success)
                {
                    _failure = null;
                    _made++;
                    _lastMilliseconds = result.GenerationTimeMs;
                    log.Info(FormattableString.Invariant(
                        $"{name} drew {request.RequestId} in {result.GenerationTimeMs / 1000.0:0.0} s, memory {ProcessMemory.MegaBytes()} MB"));
                    return new AssetGenerationResult(result.RequestId, result.ImageBytes, result.MimeType,
                        result.GenerationTimeMs, true, string.Empty, source: name);
                }

                _failure = result.FailureReason;
                log.Warn(name + " could not draw " + request.RequestId + ": " + _failure);
                if (_made > 0 || !_models.Skip(index + 1).Any(model => model.Forge.IsAvailable())) return result;
                _current = index + 1;
            }
        }

        // The last one answers for all when no files are there: it says so with a marked placeholder.
        private int Pick()
        {
            int index = _current;
            while (index < _models.Count - 1 && !_models[index].Forge.IsAvailable()) index++;
            return index;
        }
    }
}
