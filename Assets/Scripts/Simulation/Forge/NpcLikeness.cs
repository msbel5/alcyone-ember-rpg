using System;
using System.Globalization;
using System.Linq;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Forge
{
    // Only immutable visual traits belong here. Changing a speaker's mood, position,
    // reputation, day or the active image provider must not replace their face.
    public sealed class NpcLikeness
    {
        public AssetGenerationRequest Portrait { get; }
        public string SpriteRole { get; }
        /// <summary>The same shade lies on the figure in the street.</summary>
        public (float R, float G, float B) Tint { get; }
        public string Key => Portrait.RequestId;
        /// <summary>So that the voice fits the face.</summary>
        public bool Woman { get; }

        public static int VisualSeed(uint worldSeed, int personalitySeed, ulong actorId)
        {
            unchecked
            {
                uint h = (2166136261u ^ worldSeed) * 16777619u;
                h = (h ^ (uint)personalitySeed) * 16777619u;
                h = (h ^ (uint)(actorId >> 32)) * 16777619u;
                h = (h ^ (uint)actorId) * 16777619u;
                h ^= h >> 16;
                return (int)(h & 0x7fffffffu) | 1;
            }
        }

        /// <param name="figure">File name of the figure this person wears in the street.</param>
        /// <param name="land">The land of their home town.</param>
        public NpcLikeness(WorldProfile world, int personalitySeed, ulong actorId, string spriteRole,
            string figure = null, BiomeKind? land = null)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            SpriteRole = spriteRole ?? string.Empty;
            int seed = VisualSeed(world.Seed, personalitySeed, actorId);
            var (person, clothes) = FigureLooks.Of(figure ?? SpriteRole);
            Woman = person.Contains("woman");
            string subject = string.Join(", ", new[]
            {
                PictureWords.A(person), "wearing " + clothes, PictureWords.Weather(land),
                Details[(seed >> 13) % Details.Length], Expressions[(seed >> 7) % Expressions.Length], PictureWords.Age(world.Style),
            }.Where(words => words != null));
            Tint = AiDm.NpcVariantTintService.TintFor((ulong)seed);
            Portrait = PromptComposers.Of(string.Format(CultureInfo.InvariantCulture, "portrait_npc_{0:x8}_{1:x8}_{2:x16}",
                world.Seed, personalitySeed, actorId), AssetKind.Portrait, subject, world.Style, world.Genre, world.MoodKeyword, (uint)seed,
                PromptComposers.BaseNegative + ", " + PromptComposers.PortraitNegative);
        }

        private static readonly string[] Expressions =
            { "pensive", "watchful", "laugh lines", "weary eyes", "a crooked smile", "quiet resolve" };

        // Only what a small figure in the street cannot contradict.
        private static readonly string[] Details =
            { "freckled cheeks", "a broken nose", "heavy brows", "a scar across one eyebrow", "deep crow's feet", "sunburned cheeks" };
    }
}
