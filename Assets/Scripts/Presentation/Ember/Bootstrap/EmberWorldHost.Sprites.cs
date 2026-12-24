using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.UI;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Bootstrap
{
    public sealed partial class EmberWorldHost
    {
        private readonly NpcPortraitGallery _speakers = new NpcPortraitGallery();

        public Sprite GetSprite(string name)
        {
            if (_adapter is DomainSimulationAdapter adapter && adapter.SpeakerLikeness is { } speaker
                && speaker.Key == name)
                return _speakers.Look(speaker.Portrait, () => NpcPortraitGallery.SketchOf(speaker)).Picture;

            // Generic item lookup maps unknown strings to the inventory bag. Never use it for a face.
            return DialogPortraitKey.IsPortraitKey(name)
                ? GeneratedCoreSpriteLoader.TryLoadPortrait(name)
                : GeneratedCoreSpriteLoader.TryLoadByName(name) ?? GeneratedCoreSpriteLoader.TryLoadPortrait(name);
        }

        /// <summary>
        /// Audit (eighth pass D-P2): static convenience for UI panels that
        /// don't hold a reference to the host but want to resolve a sprite
        /// by name (e.g. DialogBoxPanel portrait lookup).
        /// </summary>
        public static Sprite GetSpriteFromHost(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var host = Object.FindFirstObjectByType<EmberWorldHost>(FindObjectsInactive.Include);
            return host != null ? host.GetSprite(name) : null;
        }

    }
}
