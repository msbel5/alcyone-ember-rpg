using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.WorldDirector
{
    public enum HouseThing { Bed, Table, Crate }

    /// <summary>A piece of furniture, in metres from the middle of its house.</summary>
    public readonly struct HousePiece
    {
        public HousePiece(HouseThing thing, float x, float z, float sizeX, float sizeZ)
        {
            Thing = thing;
            X = x;
            Z = z;
            SizeX = sizeX;
            SizeZ = sizeZ;
        }

        public HouseThing Thing { get; }
        public float X { get; }
        public float Z { get; }
        public float SizeX { get; }
        public float SizeZ { get; }
    }

    /// <summary>
    /// The one plan of a place. The scene is built from it, people walk around the same walls and through the
    /// same doors, and the rooms behind them are where they live and work. Cells are offsets in metres from the
    /// middle of the settlement.
    /// </summary>
    public sealed class TownPlan
    {
        public const float DoorWidth = 1.6f;
        public const float InnerDoorWidth = 1.2f;
        public const float WingReach = 1.04f; // of the wall it stands against, from the middle of the house
        public const float WingSpan = 0.52f;
        public const float BackRoomDepth = 0.20f;
        public const float WallThickness = 0.25f;
        public const int FieldSide = 5, PlotStep = 3;

        /// <summary>What the first three houses are for; residents live in the others.</summary>
        public const int Tavern = 0, Temple = 1, Shop = 2, Services = 3;

        private const float HalfCell = 0.5f; // someone standing closer than this to a wall would be in it
        private const float Elbow = 0.25f; // and closer than this to a table
        private const int FreeFloor = 5; // cells a front room keeps for its people, and one for an anvil
        private const float Plaza = 8f;
        private const int FlatGround = 48;

        // What stands on the square, as the middle and half the size with room for a body: the long table with its
        // benches (people eat on the cells round it), the well, the banner, and where the trade cart stops.
        private static readonly (float X, float Z, float HalfX, float HalfZ)[] Square =
        {
            (0f, 0f, 1.8f, 1.5f), (4.6f, 3.8f, 1.1f, 1.1f), (3.2f, 3.2f, 0.4f, 0.4f), (-4.2f, 4.2f, 1.5f, 1.1f), (-2.3f, 4.2f, 1f, 0.4f),
        };

        private readonly List<HousePiece>[] _furniture;
        private readonly GridPosition? _bench;

        private TownPlan(RegionTile tile, SettlementKind kind, uint seed, SettlementLayout layout)
        {
            Tile = tile;
            Kind = kind;
            Seed = seed;
            Layout = layout;
            // A delve digs its rooms under the middle of the tile, houses there would block the way in.
            Buildings = kind == SettlementKind.Dungeon ? Array.Empty<BuildingPlacement>() : layout.Buildings;
            _furniture = new List<HousePiece>[Buildings.Count];
            for (int i = 0; i < _furniture.Length; i++) _furniture[i] = Furniture(Buildings[i]);
            if (Buildings.Count > 0) _bench = FindBench();
        }

        public RegionTile Tile { get; }
        public SettlementKind Kind { get; }
        public uint Seed { get; }
        public SettlementLayout Layout { get; }
        public IReadOnlyList<BuildingPlacement> Buildings { get; }

        public static TownPlan At(OverlandMap map, GridPosition tile)
        {
            if (map == null) return null;
            if (!map.TryGetTile(tile.X, tile.Y, out var home)) home = map.TileAt(map.Width / 2, map.Height / 2);
            var kind = SettlementKind.Village; // standing on open land → treat as a small village hub
            for (int i = 0; i < map.Settlements.Count; i++)
                if (map.Settlements[i].TilePosition.Equals(tile)) { kind = map.Settlements[i].Kind; break; }
            uint seed = home.PropVariationSeed == 0u ? 1u : home.PropVariationSeed;
            return new TownPlan(home, kind, seed,
                SettlementLayoutStrategyFactory.For(kind).Plan(new SettlementContext(string.Empty, kind, home.Biome, seed)));
        }

        /// <summary>Is there a wall or a thing in that spot? Doorways and the floor of rooms are open.</summary>
        public bool IsWall(int x, int z)
        {
            for (int i = 0; i < Buildings.Count; i++)
                if (IsSolid(i, x, z)) return true;
            return IsTaken(x, z);
        }

        private bool IsSolid(int index, int x, int z)
        {
            var house = Buildings[index];
            return IsWall(house, x - house.OriginX, z - house.OriginZ) || IsUnder(_furniture[index], x - house.OriginX, z - house.OriginZ);
        }

        /// <summary>Only the walls of the houses hide anything, all else that stands about is low.</summary>
        public void BlockWalls(GridPosition centre, BlockedCellSet cells)
        {
            for (int i = 0; i < Buildings.Count; i++)
                ForCells(Buildings[i], (x, z) =>
                {
                    if (IsSolid(i, x, z)) cells.Add(centre.Translate(x, z), low: !IsWall(Buildings[i], x - Buildings[i].OriginX, z - Buildings[i].OriginZ));
                });
            for (int z = (int)-Plaza; z <= Plaza; z++)
                for (int x = (int)-Plaza; x <= Plaza; x++)
                    if (IsTaken(x, z)) cells.Add(centre.Translate(x, z), low: true);
            if (_bench.HasValue) cells.Add(centre.Translate(_bench.Value.X, _bench.Value.Y), low: true);
        }

        /// <summary>The free floor of the front room, the spot nearest its middle first.</summary>
        public List<GridPosition> Room(int index)
        {
            var house = Buildings[index];
            var floor = new List<GridPosition>();
            ForCells(house, (x, z) =>
            {
                if (IsInside(house, x - house.OriginX, z - house.OriginZ) && !IsUnder(_furniture[index], x - house.OriginX, z - house.OriginZ)
                    && !(_bench?.Equals(new GridPosition(x, z)) ?? false)) floor.Add(new GridPosition(x, z));
            });
            floor.Sort((a, b) =>
            {
                int byMiddle = FromMiddle(house, a).CompareTo(FromMiddle(house, b));
                return byMiddle != 0 ? byMiddle : a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y);
            });
            return floor;
        }

        /// <summary>Houses people live in, the ones nearest the square first. A hamlet with no spare house shares.</summary>
        public List<int> Homes()
        {
            var homes = new List<int>();
            for (int i = Buildings.Count > Services ? Services : 0; i < Buildings.Count; i++) homes.Add(i);
            homes.Sort((a, b) =>
            {
                int byDistance = FromSquare(Buildings[a]).CompareTo(FromSquare(Buildings[b]));
                return byDistance != 0 ? byDistance : a.CompareTo(b);
            });
            return homes;
        }

        /// <summary>Where the anvil stands: in the workshop, or in the open where there is none. One works at it
        /// from the cells beside it.</summary>
        public GridPosition Bench => _bench ?? default;

        private GridPosition FindBench()
        {
            if (Buildings.Count <= Shop) return Free(new GridPosition(-6, 5));
            // The counter has the middle, the furniture the back wall. Beside the door, in the corner away from the
            // side room if there is one, the anvil neither shuts a way nor cuts the room in two.
            var shop = Buildings[Shop];
            var room = Room(Shop);
            var bench = room[0];
            (bool Clear, float Aside, float Depth) best = default;
            foreach (var cell in room)
            {
                Measure(shop, cell.X - shop.OriginX, cell.Y - shop.OriginZ, out float depth, out float side, out _, out _);
                var corner = (side * shop.WingSide <= 0f, Math.Abs(side), depth);
                if (depth < 0f || Math.Abs(side) < HalfCell || corner.CompareTo(best) <= 0) continue;
                best = corner;
                bench = cell;
            }
            return bench;
        }

        /// <summary>What stands along the wall opposite the door, stable for the spot the house is on. Pieces never
        /// overlap, keep the way to a back room free and leave its people a floor to stand on.</summary>
        public static List<HousePiece> Furniture(BuildingPlacement house)
        {
            uint dice = unchecked(((uint)(int)Math.Round(house.OriginX * 10f) * 73856093u) ^ ((uint)(int)Math.Round(house.OriginZ * 10f) * 19349663u)) | 1u;
            int Roll(int sides)
            {
                unchecked { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; }
                return (int)(dice % (uint)sides);
            }

            bool alongX = house.DoorX != 0; // the depth of the house runs along x
            float back = (alongX ? house.SizeX : house.SizeZ) / 2f - WallThickness / 2f;
            float right = (alongX ? house.SizeZ : house.SizeX) / 2f - WallThickness / 2f - 0.05f, left = -right;
            var pieces = new List<HousePiece>();
            for (int i = 2 + Roll(2); i > 0; i--)
                if (!TryPlace((HouseThing)Roll(3))) TryPlace(HouseThing.Crate);
            return pieces;

            bool TryPlace(HouseThing thing)
            {
                var (width, depth) = thing == HouseThing.Bed ? (1.8f, 0.95f) : thing == HouseThing.Table ? (1.15f, 0.75f) : (0.72f, 0.72f);
                bool atTheRight = pieces.Count % 2 == 1;
                float newLeft = atTheRight ? left : left + width + 0.1f, newRight = atTheRight ? right - width - 0.1f : right;
                if (house.HasBackRoom ? newLeft > -0.7f || newRight < 0.7f : newRight - newLeft < 0.9f) return false;
                float side = atTheRight ? right - width / 2f : left + width / 2f;
                float away = -(back - 0.05f - depth / 2f);
                pieces.Add(alongX ? new HousePiece(thing, away * house.DoorX, side, depth, width) : new HousePiece(thing, side, away * house.DoorZ, width, depth));
                int free = 0;
                ForCells(house, (x, z) =>
                {
                    if (IsInside(house, x - house.OriginX, z - house.OriginZ) && !IsUnder(pieces, x - house.OriginX, z - house.OriginZ)) free++;
                });
                if (free < FreeFloor)
                {
                    pieces.RemoveAt(pieces.Count - 1);
                    return false;
                }
                left = newLeft;
                right = newRight;
                return true;
            }
        }

        private static bool IsUnder(List<HousePiece> pieces, float x, float z)
        {
            foreach (var piece in pieces)
                if (Math.Abs(x - piece.X) < piece.SizeX / 2f + Elbow && Math.Abs(z - piece.Z) < piece.SizeZ / 2f + Elbow) return true;
            return false;
        }

        /// <summary>In the street in front of a house.</summary>
        public GridPosition Doorstep(int index)
        {
            var house = Buildings[index];
            float out_ = (house.DoorX != 0 ? house.SizeX : house.SizeZ) / 2f + 2f;
            return Free(new GridPosition((int)Math.Round(house.OriginX + house.DoorX * out_), (int)Math.Round(house.OriginZ + house.DoorZ * out_)));
        }

        /// <summary>The nearest spot under the open sky.</summary>
        public GridPosition Free(GridPosition wish) => Nearest(wish, (x, z) => !IsBuilt(x, z) && !IsTaken(x, z));

        /// <summary>The middle of the unbuilt patch nearest to a wished-for spot, off the square and on level ground.</summary>
        public GridPosition OpenGround(GridPosition wish, int half) => Nearest(wish, (x, z) => IsOpen(x, z, half));

        /// <summary>First plot of the town's field; the others follow every <see cref="PlotStep"/> metres.</summary>
        public GridPosition FieldCorner
        {
            get
            {
                const int reach = (FieldSide - 1) * PlotStep / 2;
                var wish = new GridPosition(((Seed >> 8) & 1u) == 0u ? -20 : 20, ((Seed >> 9) & 1u) == 0u ? -20 : 20);
                return OpenGround(wish, reach + 2).Translate(-reach, -reach);
            }
        }

        private static GridPosition Nearest(GridPosition wish, Func<int, int, bool> fits)
        {
            for (int ring = 0; ring <= FlatGround * 2; ring++)
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x += Math.Abs(z) == ring ? 1 : Math.Max(1, ring * 2))
                        if (fits(wish.X + x, wish.Y + z)) return wish.Translate(x, z);
            return wish;
        }

        private bool IsTaken(int x, int z)
        {
            if (Kind == SettlementKind.Dungeon) return false;
            foreach (var thing in Square)
                if (Math.Abs(x - thing.X) < thing.HalfX && Math.Abs(z - thing.Z) < thing.HalfZ) return true;
            return _bench?.Equals(new GridPosition(x, z)) ?? false;
        }

        private bool IsBuilt(int x, int z)
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                Measure(Buildings[i], x - Buildings[i].OriginX, z - Buildings[i].OriginZ, out float depth, out float side, out float halfDepth, out float halfSide);
                if (Math.Abs(depth) <= halfDepth + HalfCell && Math.Abs(side) <= halfSide + HalfCell
                    || IsWing(Buildings[i], depth, side, halfDepth, halfSide)) return true;
            }
            return false;
        }

        private bool IsOpen(int x, int z, int half)
        {
            int far = Math.Max(Math.Abs(x), Math.Abs(z));
            if (far - half < Plaza || far + half > FlatGround) return false;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var house = Buildings[i];
                float room = half + 1.5f + (house.WingSide == 0 ? 0.5f : WingReach) * Math.Max(house.SizeX, house.SizeZ);
                if (Math.Abs(x - house.OriginX) < room && Math.Abs(z - house.OriginZ) < room) return false;
            }
            return true;
        }

        private static bool IsWall(BuildingPlacement house, float x, float z)
        {
            Measure(house, x, z, out float depth, out float side, out float halfDepth, out float halfSide);
            float farDepth = Math.Abs(depth), farSide = Math.Abs(side);
            if (farDepth <= halfDepth + HalfCell && farSide <= halfSide + HalfCell)
            {
                if (depth >= halfDepth - HalfCell && farSide <= HalfCell) return false; // farther aside a shoulder meets the post
                if (farDepth >= halfDepth - HalfCell || farSide >= halfSide - HalfCell) return true;
                return house.HasBackRoom && farSide > HalfCell
                    && Math.Abs(depth + halfDepth * 2f * BackRoomDepth) < HalfCell;
            }
            // shortcut: the side room counts as solid because nobody lives there, open it when someone should.
            return IsWing(house, depth, side, halfDepth, halfSide);
        }

        private static bool IsWing(BuildingPlacement house, float depth, float side, float halfDepth, float halfSide)
        {
            float along = side * house.WingSide;
            return along > 0f && along <= halfSide * 2f * WingReach + HalfCell && Math.Abs(depth) <= halfDepth * WingSpan + HalfCell;
        }

        private static bool IsInside(BuildingPlacement house, float x, float z)
        {
            Measure(house, x, z, out float depth, out float side, out float halfDepth, out float halfSide);
            return Math.Abs(depth) < halfDepth - HalfCell && Math.Abs(side) < halfSide - HalfCell
                && (!house.HasBackRoom || depth >= HalfCell - halfDepth * 2f * BackRoomDepth);
        }

        // Depth grows toward the door, side runs across it.
        private static void Measure(BuildingPlacement house, float x, float z,
            out float depth, out float side, out float halfDepth, out float halfSide)
        {
            bool alongX = house.DoorX != 0;
            depth = alongX ? x * house.DoorX : z * house.DoorZ;
            side = alongX ? z : x;
            halfDepth = (alongX ? house.SizeX : house.SizeZ) / 2f;
            halfSide = (alongX ? house.SizeZ : house.SizeX) / 2f;
        }

        private static void ForCells(BuildingPlacement house, Action<int, int> visit)
        {
            int reach = (int)Math.Ceiling(Math.Max(house.SizeX, house.SizeZ) * WingReach) + 1;
            int midX = (int)Math.Round(house.OriginX), midZ = (int)Math.Round(house.OriginZ);
            for (int z = midZ - reach; z <= midZ + reach; z++)
                for (int x = midX - reach; x <= midX + reach; x++)
                    visit(x, z);
        }

        private static float FromMiddle(BuildingPlacement house, GridPosition cell)
        {
            float x = cell.X - house.OriginX, z = cell.Y - house.OriginZ;
            return x * x + z * z;
        }

        private static float FromSquare(BuildingPlacement house)
            => house.OriginX * house.OriginX + house.OriginZ * house.OriginZ;
    }
}
