using System;
using System.Collections.Generic;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>Something solid that a trade has put out into the street before its house.</summary>
    public readonly struct FrontPiece
    {
        public FrontPiece(string name, float aside, float off, float wide, float deep, float from, float high)
        {
            Name = name;
            Aside = aside;
            Off = off;
            Wide = wide;
            Deep = deep;
            From = from;
            High = high;
        }

        public string Name { get; }
        /// <summary>Metres beside the middle of the door, and from the wall to the middle of the thing.</summary>
        public float Aside { get; }
        public float Off { get; }
        public float Wide { get; }
        public float Deep { get; }
        public float From { get; }
        public float High { get; }
    }

    /// <summary>What stands before the houses of a grown town. People walk round it, so the plan knows it as the scene does. The
    /// way to the door stays free.</summary>
    public static class HouseFront
    {
        public static IEnumerable<FrontPiece> Of(BuildingPlacement house, HouseUse use)
        {
            if (house.Style == null) yield break;
            float half = (house.DoorX != 0 ? house.SizeZ : house.SizeX) / 2f;
            switch (use)
            {
                case HouseUse.Granary:
                    for (int i = 0; i < 2; i++)
                    {
                        yield return new FrontPiece("Sack", 1.8f + i * 0.55f, 0.4f, 0.5f, 0.4f, 0.02f, 0.4f);
                        yield return new FrontPiece("Sack", 1.85f + i * 0.5f, 0.4f, 0.48f, 0.38f, 0.42f, 0.4f);
                    }
                    break;
                case HouseUse.Farm:
                    for (int i = 0; i < 3; i++) yield return new FrontPiece("Straw", 0.6f - half, 0.42f, 1.1f - i * 0.3f, 0.5f - i * 0.02f, 0.02f + i * 0.45f, 0.45f);
                    break;
                case HouseUse.Market:
                    yield return new FrontPiece("StallTable", 2.55f, 0.5f, 1.9f, 0.5f, 0f, 0.9f);
                    yield return new FrontPiece("StallTable", -2.55f, 0.5f, 1.9f, 0.5f, 0f, 0.9f);
                    break;
                case HouseUse.Harbour:
                    for (int i = 0; i < 5; i++) yield return new FrontPiece("Crate", 1.85f + i % 3 * 0.68f, 0.45f, 0.64f, 0.64f, 0.01f + i / 3 * 0.66f, 0.64f);
                    break;
                case HouseUse.Inn:
                    yield return new FrontPiece("StreetBench", 2.5f, 0.38f, 1.6f, 0.38f, 0f, 0.46f);
                    break;
                case HouseUse.Shop:
                    yield return new FrontPiece("CoalBin", 0.75f - half, 0.4f, 1.2f, 0.45f, 0f, 0.6f);
                    break;
            }
        }

        /// <summary>The middle of a piece and half its size, in metres from the middle of the house.</summary>
        public static (float X, float Z, float HalfX, float HalfZ) Place(BuildingPlacement house, FrontPiece piece)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out _);
            var (x, z) = HouseShape.Place(house, halfDepth + piece.Off, piece.Aside);
            return house.DoorX != 0 ? (x, z, piece.Deep / 2f, piece.Wide / 2f) : (x, z, piece.Wide / 2f, piece.Deep / 2f);
        }

        internal static bool IsUnder(BuildingPlacement house, HouseUse use, float x, float z, float elbow)
        {
            foreach (var piece in Of(house, use))
            {
                var (atX, atZ, halfX, halfZ) = Place(house, piece);
                if (Math.Abs(x - atX) < halfX + elbow && Math.Abs(z - atZ) < halfZ + elbow) return true;
            }
            return false;
        }
    }
}
