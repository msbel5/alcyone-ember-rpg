using System;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// One building shell to realize: a box footprint centred at (OriginX, OriginZ) on the ground plane,
    /// in metres of world XZ. Engine-free on purpose — the deterministic plan stays unit-testable; the
    /// presentation builder turns this into actual geometry. MaterialIndex is an abstract palette slot the
    /// presentation layer maps to a wall colour (keeps UnityEngine.Color out of the deterministic layer).
    /// </summary>
    public readonly struct BuildingPlacement
    {
        /// <param name="stair">The side its stair lies at, 1 or -1, or 0 for a house of one floor.</param>
        /// <param name="upperAddress">Only for the upper floor of a house, which is a house of its own over the lower one.</param>
        public BuildingPlacement(float originX, float originZ, float sizeX, float sizeZ, float height, int materialIndex, HouseStyle? style = null, int stair = 0, int upperAddress = 0)
        {
            Stair = stair;
            _upperAddress = upperAddress;
            Style = style;
            OriginX = originX;
            OriginZ = originZ;
            SizeX = sizeX;
            SizeZ = sizeZ;
            Height = height;
            MaterialIndex = materialIndex;
        }

        public float OriginX { get; }
        public float OriginZ { get; }
        public float SizeX { get; }
        public float SizeZ { get; }
        public float Height { get; }
        public int MaterialIndex { get; }

        /// <summary>Null for a house of the older towns.</summary>
        public HouseStyle? Style { get; }
        public int Stair { get; }
        public int Floor => _upperAddress == 0 ? 0 : 1;
        private readonly int _upperAddress;

        /// <summary>The ground it stands on in one number: decimetres from the middle of the settlement, up to two hundred
        /// metres each way. No two houses share it, and it is the same however the plan lists them.</summary>
        public int Address => _upperAddress != 0 ? _upperAddress : ((int)Math.Round(OriginX * 10f) + 2048 & 0xFFF) << 12 | ((int)Math.Round(OriginZ * 10f) + 2048 & 0xFFF);

        /// <summary>The way out of the door: one of these is 1 or -1, the other 0. It looks at its street, in an older town
        /// toward the middle of the settlement.</summary>
        public int DoorX => Style?.DoorX ?? (Math.Abs(OriginX) > Math.Abs(OriginZ) ? (OriginX >= 0f ? -1 : 1) : 0);
        public int DoorZ => Style?.DoorZ ?? (DoorX != 0 ? 0 : OriginZ >= 0f ? -1 : 1);

        /// <summary>Big enough for an inner wall with a doorway and a back room behind it.</summary>
        public bool HasBackRoom => Floor == 0 && SizeX > 4.8f && SizeZ > 4.8f;

        /// <summary>Which silhouette the house gets, stable for its spot. Through int, because casting a negative
        /// float straight to uint is undefined.</summary>
        public uint Variation => unchecked(((uint)(int)(OriginX * 4f) * 2654435761u) ^ ((uint)(int)(OriginZ * 4f) * 40503u)) | 1u;

        /// <summary>0 without a side room, else the end of the side axis (across the door) it stands on.</summary>
        public int WingSide
        {
            get
            {
                if (Floor != 0) return 0;
                if (Style is { } own) return own.Wing;
                uint pick = Variation % 100u;
                bool wing = pick >= 30u && pick < 55u || pick < 30u && !(SizeX > 4f && SizeZ > 4f);
                return !wing ? 0 : ((Variation >> 4) & 1u) == 0u ? 1 : -1;
            }
        }
    }
}
