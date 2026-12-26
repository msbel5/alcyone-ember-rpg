using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>What houses of a grown town are made of, by its climate, and how big a house its use asks for.</summary>
    internal sealed class HouseLook
    {
        private const int Timber = 0, Stone = 1, Clay = 2, Slate = 3, Frame = 4; // walls, the last of plaster between beams
        private const int Thatch = 0, Slates = 1, Tiles = 2, Shingles = 3; // roofs

        private readonly XorShiftRng _dice;
        private readonly int _common, _rare, _roofing;
        private readonly HouseRoof _roof;

        public HouseLook(BiomeKind biome, SettlementKind kind, TownFacts facts, XorShiftRng dice)
        {
            _dice = dice;
            bool city = kind == SettlementKind.City, other = dice.NextInt(2) == 0;
            (_common, _rare, _roofing, _roof) =
                biome == BiomeKind.Desert || facts.IsHotAndDry ? (Clay, other ? Clay : Stone, Tiles, HouseRoof.Flat)
                : biome == BiomeKind.Forest ? (Timber, city ? Stone : Frame, Shingles, HouseRoof.Gable)
                : biome == BiomeKind.Coast || facts.Water != 0 && facts.Warmth > 45 ? (other ? Stone : Frame, other ? Frame : Timber, Tiles, other ? HouseRoof.Hip : HouseRoof.Gable)
                : biome == BiomeKind.Mountain ? (Stone, Slate, Slates, HouseRoof.Gable)
                : biome == BiomeKind.Swamp ? (Timber, Timber, Thatch, HouseRoof.Gable)
                : biome == BiomeKind.Tundra ? (Slate, Stone, Thatch, HouseRoof.Hip)
                : biome == BiomeKind.Ash ? (Slate, Slate, Slates, HouseRoof.Hip)
                : facts.Hills >= 2 ? (Stone, other ? Timber : Slate, Slates, HouseRoof.Gable)
                : facts.Woods >= 4 ? (Timber, Frame, Shingles, other ? HouseRoof.Gable : HouseRoof.Hip)
                : facts.Warmth < 35 ? (other ? Slate : Timber, other ? Timber : Slate, Thatch, HouseRoof.Hip)
                : facts.Warmth >= 68 || city ? (city ? Stone : Clay, other ? Stone : Frame, Tiles, HouseRoof.Hip)
                : other ? (Frame, Timber, Thatch, HouseRoof.Gable) : (Timber, Clay, Thatch, HouseRoof.Hip);
        }

        public int Wall(HouseUse use) => use == HouseUse.Temple || use == HouseUse.Watch ? _common == Clay ? Clay : Stone
            : use == HouseUse.Granary || use == HouseUse.Farm ? _common == Clay ? Clay : Timber : _dice.NextInt(100) < 72 ? _common : _rare;

        public int Roofing(HouseUse use) => use == HouseUse.Temple ? _roofing == Thatch ? Slates : _roofing : _roofing;

        public HouseRoof Roof(HouseUse use) => use == HouseUse.Ruin ? HouseRoof.Open : use == HouseUse.Watch ? HouseRoof.Battlement
            : _roof == HouseRoof.Flat ? HouseRoof.Flat : use == HouseUse.Study || use == HouseUse.Market ? HouseRoof.Hip : use == HouseUse.Temple || use == HouseUse.Granary ? HouseRoof.Gable : _roof;

        public static bool HasStairs(HouseUse use) => use == HouseUse.Inn || use == HouseUse.Temple;

        public static bool HasWing(HouseUse use) => use == HouseUse.Inn || use == HouseUse.Shop || use == HouseUse.Farm || use == HouseUse.Harbour;

        /// <summary>Metres along the street, from it, and up to the roof or to the floor above.</summary>
        public static (float Wide, float Deep, float High) SizeOf(HouseUse use, bool stairs)
        {
            if (stairs && HasStairs(use)) return (6.8f, HouseStair.Depth, HouseStair.Storey);
            switch (use)
            {
                case HouseUse.Inn: return (6.8f, 6.2f, 3.4f);
                case HouseUse.Temple: return (6.2f, 7.2f, 4.6f);
                case HouseUse.Shop: return (6f, 5.6f, 3f);
                case HouseUse.Market: return (7.2f, 5.2f, 3f);
                case HouseUse.Granary: return (5.2f, 6.6f, 4f);
                case HouseUse.Watch: return (5f, 5f, 6.4f);
                case HouseUse.Study: return (5.2f, 5.2f, 4.2f);
                case HouseUse.Farm: return (6f, 5.2f, 2.8f);
                default: return (6.8f, 5.6f, 3.4f);
            }
        }
    }
}
