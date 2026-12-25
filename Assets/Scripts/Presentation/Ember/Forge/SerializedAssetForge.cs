using System;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Simulation.Forge;

namespace EmberCrpg.Presentation.Ember.Forge
{
    public sealed class SerializedAssetForge : IAssetForge, IDisposable
    {
        private readonly IAssetForge _innerForge;
        private readonly GenerationManager _manager;

        public SerializedAssetForge(IAssetForge innerForge, IResourceProbe resourceProbe, Func<bool> holdBackground = null, Func<bool> hasRoom = null)
        {
            _innerForge = innerForge ?? throw new ArgumentNullException(nameof(innerForge));
            _manager = new GenerationManager(_innerForge, resourceProbe: resourceProbe ?? new NullResourceProbe(), holdBackground: holdBackground, hasRoom: hasRoom);
        }

        public Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
        {
            return _manager.GenerateAsync(request,
                request != null && request.IsAwaited ? AssetForgePriority.PlayerFacing : AssetForgePriority.Background, cancellationToken);
        }

        public void CancelAll() => _manager.CancelAll();

        public bool IsAvailable()
        {
            return _innerForge.IsAvailable();
        }

        public void Dispose()
        {
            _manager.Dispose();
        }
    }
}
