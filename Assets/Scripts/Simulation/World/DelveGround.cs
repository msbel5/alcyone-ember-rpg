using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.World
{
    /// <summary>A straight corridor between two rooms.</summary>
    public readonly struct DelvePassage
    {
        public DelvePassage(int id, bool deeper, float x, float z, float span, bool isSealed)
        {
            Id = id;
            Deeper = deeper;
            X = x;
            Z = z;
            Span = span;
            Sealed = isSealed;
        }

        public int Id { get; }
        /// <summary>It runs along z. Otherwise it runs along x.</summary>
        public bool Deeper { get; }
        /// <summary>The middle between the two walls it joins, <see cref="Span"/> metres apart.</summary>
        public float X { get; }
        public float Z { get; }
        public float Span { get; }
        /// <summary>A way into the last room.</summary>
        public bool Sealed { get; }
    }

    /// <summary>
    /// The one plan of a delve. The scene is built from it and creatures walk on the same floor, so nothing steps
    /// through a wall that is drawn. Spots are metres from the middle of the first room, which is the middle of the
    /// place; <see cref="ToTown"/> turns them the way the seed turned the delve.
    /// </summary>
    public sealed class DelveGround
    {
        public const float Pitch = 16f; // from one room to the next, the widest is 12
        public const float DoorGap = 2.6f;

        private const float HalfCell = 0.5f; // someone standing closer than this to a wall would be in it
        private const float HalfLane = 0.85f; // together wider than the diagonal of a cell, so a turned corridor has no gaps
        private const float HalfSeal = 0.75f; // together longer than a diagonal step, so nobody steps over it

        private readonly double _ux, _uz;

        private DelveGround(uint seed)
        {
            Seed = seed;
            Layout = new MultiRoomDungeonGenerator().Generate(unchecked((int)seed));
            AngleDeg = seed % 360u;
            _ux = Math.Cos(AngleDeg * Math.PI / 180.0);
            _uz = Math.Sin(AngleDeg * Math.PI / 180.0);
            First = Layout.FindRoom(Layout.StartRoomId);
            Last = Layout.FindRoom(DelvePlan.BossRoomId(Layout));
            KeyRoom = Layout.FindRoom(DelvePlan.KeyRoomId(Layout));

            var passages = new List<DelvePassage>();
            foreach (var door in Layout.Doors)
            {
                var a = Layout.FindRoom(door.FromRoomId);
                var b = Layout.FindRoom(door.ToRoomId);
                bool deeper = a.GridX != b.GridX;
                var from = Middle(a);
                var to = Middle(b);
                float start = deeper ? from.Z : from.X, end = deeper ? to.Z : to.X;
                int way = Math.Sign(end - start);
                start += way * (deeper ? a.Height : a.Width) / 2f;
                end -= way * (deeper ? b.Height : b.Width) / 2f;
                float middle = (start + end) / 2f;
                passages.Add(new DelvePassage(door.Id, deeper, deeper ? from.X : middle, deeper ? middle : from.Z,
                    Math.Abs(end - start), door.FromRoomId == Last.Id || door.ToRoomId == Last.Id));
            }
            Passages = passages;
        }

        public static DelveGround For(uint seed) => new DelveGround(seed);

        public uint Seed { get; }
        public float AngleDeg { get; }
        public GeneratedDungeonLayout Layout { get; }
        public DungeonRoom First { get; }
        public DungeonRoom Last { get; }
        public DungeonRoom KeyRoom { get; }
        public IReadOnlyList<DelvePassage> Passages { get; }

        /// <summary>The corridor with the crushing plate: the first one that does not lead to the sealed room.</summary>
        public DelvePassage Trapped
        {
            get
            {
                foreach (var passage in Passages)
                    if (!passage.Sealed) return passage;
                return Passages[0];
            }
        }

        /// <summary>The generator's x digs deeper, away from the player who looks along z.</summary>
        public (float X, float Z) Middle(DungeonRoom room) => (room.GridY * Pitch, -room.GridX * Pitch);

        /// <summary>The way out, in the corner of the first room.</summary>
        public (float X, float Z) Ladder => (1.3f - First.Width / 2f, 1.3f - First.Height / 2f);

        /// <summary>In the first room it stands clear of every doorway, in the last one at the back.</summary>
        public (float X, float Z) Chest(bool inFirstRoom)
            => inFirstRoom ? (First.Width * 0.26f, First.Height * 0.26f) : AtTheBack(1.6f, 0f);

        public (float X, float Z) Warden => AtTheBack(2.8f, 1.8f);

        /// <summary>What holds up the roof of the last room, with a way past it on either side. A rush stops at it, and nobody sees
        /// through it. The short adventure has its duel without one.</summary>
        public (float X, float Z) Pillar => Middle(Last);
        public const float PillarWidth = 1.2f;

        public (float X, float Z) Key
        {
            get
            {
                var middle = Middle(KeyRoom);
                return (middle.X - KeyRoom.Width / 4f, middle.Z - KeyRoom.Height / 4f);
            }
        }

        /// <summary>None to two for a room between the first and the last. The first of those always has one.</summary>
        public List<(float X, float Z)> Dwellers()
        {
            var spots = new List<(float X, float Z)>();
            uint hash = unchecked(Seed * 2654435761u);
            int next = Layout.Doors[0].FromRoomId == First.Id ? Layout.Doors[0].ToRoomId : Layout.Doors[0].FromRoomId;
            foreach (var room in Layout.Rooms)
            {
                if (room.Id == First.Id || room.Id == Last.Id) continue;
                int count = (int)((hash >> (room.Id % 16)) % 3u);
                if (room.Id == next && count == 0) count = 1;
                var middle = Middle(room);
                for (int k = 0; k < count && spots.Count < 9; k++)
                    spots.Add((middle.X + (k == 0 ? -1f : 1f) * room.Width / 4f, middle.Z + (k == 0 ? 1f : -1f) * room.Height / 4f));
            }
            return spots;
        }

        // Against the wall that faces the door, so nobody meets the Warden or the hoard in the doorway.
        private (float X, float Z) AtTheBack(float fromWall, float aside)
        {
            var middle = Middle(Last);
            foreach (var passage in Passages)
            {
                if (!passage.Sealed) continue;
                if (passage.Deeper) return (middle.X + aside, middle.Z + Math.Sign(middle.Z - passage.Z) * (Last.Height / 2f - fromWall));
                return (middle.X + Math.Sign(middle.X - passage.X) * (Last.Width / 2f - fromWall), middle.Z + aside);
            }
            return middle;
        }

        /// <summary>The same spot in metres from the middle of the settlement.</summary>
        public (float X, float Z) ToTown((float X, float Z) spot)
            => ((float)(_ux * spot.Z + _uz * spot.X), (float)(_uz * spot.Z - _ux * spot.X));

        public GridPosition Cell(GridPosition centre, (float X, float Z) spot)
        {
            var town = ToTown(spot);
            return centre.Translate((int)Math.Round(town.X), (int)Math.Round(town.Z));
        }

        /// <summary>Whether that cell lies in the last room itself and not in the way to it.</summary>
        public bool IsInLast(GridPosition centre, GridPosition cell)
        {
            float x = cell.X - centre.X, z = cell.Y - centre.Y;
            var middle = Middle(Last);
            return Math.Abs(x * _uz - z * _ux - middle.X) <= Last.Width / 2f && Math.Abs(x * _ux + z * _uz - middle.Z) <= Last.Height / 2f;
        }

        /// <summary>Everything round the floor is solid, the things that stand on it too, and the seal while it is shut.</summary>
        public void BlockWalls(GridPosition centre, BlockedCellSet cells, bool sealOpen, bool chestInFirstRoom)
        {
            var floor = Floor(sealOpen);
            var things = new HashSet<GridPosition>(CellsIn(Chest(chestInFirstRoom), 1.05f, 1.05f));
            things.UnionWith(CellsIn(Ladder, 0.55f, 0.55f));
            things.UnionWith(CellsIn(Key, 0.45f, 0.45f));
            things.IntersectWith(floor);
            floor.ExceptWith(things);
            if (!chestInFirstRoom) floor.ExceptWith(CellsIn(Pillar, PillarWidth / 2f + 0.35f, PillarWidth / 2f + 0.35f)); // as high as the walls
            foreach (var cell in floor)
                for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++)
                    {
                        var beside = cell.Translate(x, z);
                        if (!floor.Contains(beside)) cells.Add(centre.Translate(beside.X, beside.Y), low: things.Contains(beside));
                    }
        }

        private HashSet<GridPosition> Floor(bool sealOpen)
        {
            var floor = new HashSet<GridPosition>();
            foreach (var room in Layout.Rooms)
                floor.UnionWith(CellsIn(Middle(room), room.Width / 2f - HalfCell, room.Height / 2f - HalfCell));
            foreach (var passage in Passages)
                floor.UnionWith(CellsIn(passage, passage.Span / 2f + 3f)); // well into both rooms
            if (!sealOpen)
                foreach (var passage in Passages)
                    if (passage.Sealed) floor.ExceptWith(CellsIn(passage, HalfSeal));
            return floor;
        }

        private IEnumerable<GridPosition> CellsIn(DelvePassage passage, float half)
            => CellsIn((passage.X, passage.Z), passage.Deeper ? HalfLane : half, passage.Deeper ? half : HalfLane);

        private IEnumerable<GridPosition> CellsIn((float X, float Z) middle, float halfX, float halfZ)
        {
            var town = ToTown(middle);
            int reach = (int)Math.Ceiling(Math.Sqrt(halfX * halfX + halfZ * halfZ)) + 1;
            int midX = (int)Math.Round(town.X), midZ = (int)Math.Round(town.Z);
            for (int z = midZ - reach; z <= midZ + reach; z++)
                for (int x = midX - reach; x <= midX + reach; x++)
                    if (Math.Abs(x * _uz - z * _ux - middle.X) <= halfX && Math.Abs(x * _ux + z * _uz - middle.Z) <= halfZ)
                        yield return new GridPosition(x, z);
        }
    }
}
