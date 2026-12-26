using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.WorldDirector
{
    public enum HouseThing { Bed, Table, Crate, Stair }

    /// <summary>What a house is for. Somebody of the town works in each kind but the last three, and it is there only where
    /// such a person lives.</summary>
    public enum HouseUse { Home, Inn, Temple, Shop, Market, Granary, Watch, Study, Farm, Harbour, Empty, Ruin, Upstairs }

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

        /// <summary>Its place in the house as a number, to a quarter of a metre. It does not depend on what else stands there.</summary>
        public int Number => NumberAt(X, Z);
        public static int NumberAt(float x, float z) => ((int)Math.Round(x * 4f) + 32 & 63) << 6 | ((int)Math.Round(z * 4f) + 32 & 63);
    }

    /// <summary>Where one person lies at night: a bed, or a mat on the floor. In metres from the middle of the settlement,
    /// with the free cell from which one lies down and to which one gets up again.</summary>
    public sealed class Berth
    {
        public const float Length = 1.8f, Width = 0.7f;

        public Berth(GridPosition beside, float x, float z, bool alongX, bool isBed)
        {
            Beside = beside;
            X = x;
            Z = z;
            AlongX = alongX;
            IsBed = isBed;
        }

        public GridPosition Beside { get; }
        public float X { get; }
        public float Z { get; }
        public bool AlongX { get; }
        public bool IsBed { get; }
    }

    /// <summary>
    /// The one plan of a place. The scene is built from it, people walk around the same walls and through the
    /// same doors, and the rooms behind them are where they live and work. Cells are offsets in metres from the
    /// middle of the settlement.
    /// </summary>
    public sealed class TownPlan
    {
        public const float DoorWidth = 1.6f;
        public const float InnerDoorWidth = 1.5f;
        public const float WingReach = 1.04f; // of the wall it stands against, from the middle of the house
        public const float WingSpan = 0.52f;
        public const float BackRoomDepth = 0.20f;
        public const float WallThickness = 0.25f;
        public const int FieldSide = 5, PlotStep = 3;

        // In the towns of older games the first three houses are inn, temple and workshop, whoever lives there.
        private static readonly HouseUse[] FirstOfOld = { HouseUse.Inn, HouseUse.Temple, HouseUse.Shop };

        /// <summary>What this house is for.</summary>
        public HouseUse UseOf(int house) => _usedNow != null && _usedNow.TryGetValue(house, out var now) ? now : FoundedAs(house);

        /// <summary>What it was for when the town was laid out. Who lives where follows from that, whoever has moved since.</summary>
        public HouseUse FoundedAs(int house) => house < 0 || house >= Buildings.Count ? HouseUse.Home
            : Buildings[house].Floor != 0 ? HouseUse.Upstairs : Layout.Grown != null ? Layout.Grown.Uses[house] : house < FirstOfOld.Length ? FirstOfOld[house] : HouseUse.Home;

        private volatile Dictionary<int, HouseUse> _usedNow; // only of houses whose people have moved out or in

        /// <summary>From now on it is used for something else. See FamilyStores.</summary>
        public void UseNowAs(int house, HouseUse use)
        {
            var now = _usedNow == null ? new Dictionary<int, HouseUse>() : new Dictionary<int, HouseUse>(_usedNow);
            now[house] = use;
            _usedNow = now;
        }

        /// <summary>The first house of that use, by its number, or -1 where the town has none.</summary>
        public int First(HouseUse use)
        {
            for (int i = 0; i < Buildings.Count; i++) if (UseOf(i) == use) return i;
            return -1;
        }

        /// <summary>The house an upper floor belongs to, and every other house itself.</summary>
        public int GroundOf(int house) => house >= _grounds ? _below[house - _grounds] : house;

        /// <summary>The upper floor of this house, or -1.</summary>
        public int UpperOf(int house)
        {
            int upper = _below.IndexOf(house);
            return upper < 0 ? -1 : _grounds + upper;
        }

        private readonly List<int> _below = new List<int>();
        private readonly int _grounds;

        /// <summary>The floor somebody stands on whose feet are so high over the ground of the town. On a stair one is on the way up
        /// from its second step.</summary>
        public int FloorAt(float x, float y, float z)
        {
            int house = y < 0.3f || _below.Count == 0 ? -1 : HouseAt(x, z);
            if (house < 0 || Buildings[house].Stair == 0) return 0;
            return y > HouseStair.Storey / 2f || new HouseStair(Buildings[house]).IsOn(x - Buildings[house].OriginX, z - Buildings[house].OriginZ) ? 1 : 0;
        }

        /// <summary>How high over the ground of the town that cell is.</summary>
        public float HeightOf(GridPosition cell)
        {
            int house = cell.Floor == 0 ? -1 : HouseAt(cell.X, cell.Y, cell.Floor);
            return house < 0 ? cell.Floor * HouseStair.Storey : new HouseStair(Buildings[house]).HeightAt(cell.X - Buildings[house].OriginX, cell.Y - Buildings[house].OriginZ);
        }

        /// <summary>Open to everybody by day: one goes in without being asked.</summary>
        public bool IsPublic(int house)
        {
            var use = UseOf(GroundOf(house));
            return use >= HouseUse.Inn && use <= HouseUse.Study;
        }

        /// <summary>Somebody sells something there over a counter.</summary>
        public bool HasCounter(int house)
        {
            var use = UseOf(house);
            return use == HouseUse.Inn || use == HouseUse.Temple || use == HouseUse.Shop || use == HouseUse.Market || use == HouseUse.Study;
        }

        public int Tavern => First(HouseUse.Inn);
        public int Temple => First(HouseUse.Temple);
        public int Shop => First(HouseUse.Shop);

        internal const float HalfCell = 0.5f; // someone standing closer than this to a wall would be in it
        private const float Elbow = 0.25f; // and closer than this to a table
        private const float Shoulder = 0.5f; // out of doors people cut corners
        private const int FreeFloor = 5; // cells a front room keeps for its people, and one for an anvil
        private const float Plaza = 8f;
        private const int FlatGround = 48;

        // What stands on the square, as the middle and half the size with room for a body: the long table with its
        // benches (people eat on the cells round it), the well, the banner, and where the trade cart stops.
        private static readonly (SquareThing Thing, float X, float Z, float HalfX, float HalfZ)[] Square =
        {
            (SquareThing.Table, 0f, 0f, 1.8f, 1.5f), (SquareThing.Well, 4.6f, 3.8f, 1.1f, 1.1f), (SquareThing.Banner, 3.2f, 3.2f, 0.4f, 0.4f),
            (SquareThing.Cart, -4.2f, 4.2f, 1.5f, 1.1f), (SquareThing.Cart, -2.3f, 4.2f, 1f, 0.4f), (SquareThing.Landmark, LandmarkX, LandmarkZ, 1.2f, 1.2f),
        };

        public const float LandmarkX = -4.6f, LandmarkZ = -4.2f;
        private const float FarOff = 18f; // no house reaches so far from its middle

        /// <summary>Where something on the square stands in this town. Each has turned its square another way.</summary>
        public (float X, float Z) OnTheSquare(float x, float z, SquareThing thing = SquareThing.Table)
        {
            for (int turn = TurnOf(thing); turn > 0; turn--) (x, z) = (-z, x);
            return (x, z);
        }

        /// <summary>The quarter turns by which it stands otherwise than in the oldest towns.</summary>
        public int TurnOf(SquareThing thing) => Layout.Grown == null ? 0 : (Layout.Grown.SquareTurn + Layout.Grown.Mark.TurnOf(thing)) & 3;

        private const int MostBerths = 6;
        private const float BedReach = 1.6f;

        private readonly List<HousePiece>[] _furniture;
        private GridPosition? _bench;
        private bool _benchSought;
        private readonly List<Berth>[] _berths;

        private TownPlan(RegionTile tile, SettlementKind kind, uint seed, SettlementLayout layout)
        {
            Tile = tile;
            Kind = kind;
            Seed = seed;
            Layout = layout;
            // A delve digs its rooms under the middle of the tile, houses there would block the way in.
            var houses = kind == SettlementKind.Dungeon ? Array.Empty<BuildingPlacement>() : layout.Buildings;
            _grounds = houses.Count;
            var all = new List<BuildingPlacement>(houses);
            for (int i = 0; i < _grounds; i++)
                if (houses[i].Stair != 0)
                {
                    var below = houses[i];
                    int address = below.Address ^ 0x800800; // so far off that no house of a town has it
                    while (all.Exists(other => other.Address == address)) address ^= 0x800;
                    all.Add(new BuildingPlacement(below.OriginX, below.OriginZ, below.SizeX, below.SizeZ, HouseStair.Upstairs, below.MaterialIndex, below.Style, below.Stair, address));
                    _below.Add(i);
                }
            Buildings = all;
            _furniture = new List<HousePiece>[Buildings.Count];
            _berths = new List<Berth>[Buildings.Count];
        }

        // Worked out house by house when somebody asks. Whoever looks for one free bed needs no more of a town than that.
        // What stands in the side room comes last, the rest lies where it lay before that room was open.
        private List<HousePiece> Pieces(int index)
        {
            if (_furniture[index] != null) return _furniture[index];
            if (UseOf(index) == HouseUse.Ruin) return _furniture[index] = new List<HousePiece>(); // burnt
            if (Buildings[index].Floor != 0) return _furniture[index] = Upstairs(Buildings[index]);
            var pieces = _furniture[index] = Furniture(Buildings[index]);
            if (Buildings[index].Stair != 0) pieces.Add(new HouseStair(Buildings[index]).Below);
            pieces.AddRange(HouseSideRoom.Things(Buildings[index], store: UseOf(index) == HouseUse.Shop));
            return pieces;
        }

        /// <summary>Everything that stands in a house, the side room included.</summary>
        public IReadOnlyList<HousePiece> Things(int index) => Pieces(index);

        private GridPosition? Anvil
        {
            get
            {
                if (_benchSought) return _bench;
                _benchSought = true; // its room is looked over as if it were not there yet
                if (Buildings.Count > 0) _bench = FindBench();
                return _bench;
            }
        }

        public RegionTile Tile { get; }
        public SettlementKind Kind { get; }
        public uint Seed { get; }
        public SettlementLayout Layout { get; }
        public IReadOnlyList<BuildingPlacement> Buildings { get; }

        // A grown town is laid out once and asked by everybody who has to do with it.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OverlandMap, Dictionary<Domain.Worldgen.SettlementId, TownPlan>> Known =
            new System.Runtime.CompilerServices.ConditionalWeakTable<OverlandMap, Dictionary<Domain.Worldgen.SettlementId, TownPlan>>();

        /// <summary>The plan of one settlement. Two of an older world may lie on one tile, so the tile does not name it.</summary>
        public static TownPlan Of(OverlandMap map, Domain.Worldgen.SettlementId id)
        {
            if (map == null || !map.TryGetSettlement(id, out var place)) return null;
            if (!(map.FactsOf(id) is { } facts)) return map.SharesThePlanOfItsTile(id) ? At(map, place.TilePosition) : Lay(map.TileAt(place.TilePosition.X, place.TilePosition.Y), place.Kind, null);
            lock (Known)
            {
                var plans = Known.GetOrCreateValue(map);
                if (!plans.TryGetValue(id, out var plan)) plans[id] = plan = Lay(map.TileAt(place.TilePosition.X, place.TilePosition.Y), place.Kind, facts, map.Rules >= OverlandMap.DryTowns, TownMarks.Of(map, id));
                return plan;
            }
        }

        private static TownPlan Lay(RegionTile home, SettlementKind kind, TownFacts facts, bool stairs = false, TownMark mark = default)
        {
            uint seed = home.PropVariationSeed == 0u ? 1u : home.PropVariationSeed;
            var context = new SettlementContext(string.Empty, kind, home.Biome, seed, facts, stairs);
            var layout = SettlementLayoutStrategyFactory.For(context).Plan(context);
            if (layout.Grown != null) layout.Grown.Mark = mark;
            return new TownPlan(home, kind, seed, layout);
        }

        /// <summary>The plan of whatever stands on that tile. Open land counts as a small village.</summary>
        public static TownPlan At(OverlandMap map, GridPosition tile)
        {
            if (map == null) return null;
            if (!map.TryGetTile(tile.X, tile.Y, out var home)) home = map.TileAt(map.Width / 2, map.Height / 2);
            var kind = SettlementKind.Village; // standing on open land → treat as a small village hub
            for (int i = 0; i < map.Settlements.Count; i++)
                if (map.Settlements[i].TilePosition.Equals(tile))
                {
                    if (map.FactsOf(map.Settlements[i].Id) != null) return Of(map, map.Settlements[i].Id);
                    kind = map.Settlements[i].Kind;
                    break;
                }
            return Lay(home, kind, null);
        }

        /// <summary>Is there a wall or a thing in that spot? Doorways and the floor of rooms are open.</summary>
        public bool IsWall(int x, int z)
        {
            for (int i = 0; i < Buildings.Count; i++)
                if (IsSolid(i, x, z)) return true;
            return IsTaken(x, z) || Layout.Grown != null && Layout.Grown.IsInWall(x, z);
        }

        private bool IsSolid(int index, int x, int z)
        {
            var house = Buildings[index];
            float inX = x - house.OriginX, inZ = z - house.OriginZ;
            if (house.Floor != 0 || Math.Abs(inX) + Math.Abs(inZ) > FarOff) return false;
            return IsWall(house, inX, inZ) || IsUnder(Pieces(index), inX, inZ) && !HouseSideRoom.IsWayIn(house, inX, inZ) || HouseFront.IsUnder(house, UseOf(index), inX, inZ, Shoulder);
        }

        /// <summary>Only the walls of the houses hide anything, all else that stands about is low.</summary>
        public void BlockWalls(GridPosition centre, BlockedCellSet cells)
        {
            for (int i = 0; i < Buildings.Count; i++)
                ForCells(Buildings[i], (x, z) =>
                {
                    if (IsSolid(i, x, z)) cells.Add(centre.Translate(x, z), low: !IsWall(Buildings[i], x - Buildings[i].OriginX, z - Buildings[i].OriginZ));
                });
            for (int i = _grounds; i < Buildings.Count; i++)
            {
                var house = Buildings[i];
                var stair = new HouseStair(house);
                ForCells(house, (x, z) =>
                {
                    float inX = x - house.OriginX, inZ = z - house.OriginZ;
                    if (IsInside(house, inX, inZ)) cells.AddUpstairs(centre.Plus(new GridPosition(x, z, house.Floor)), !IsUnder(Pieces(i), inX, inZ) && !stair.IsRailing(inX, inZ));
                });
                cells.Join(centre.Plus(stair.Cell(0, 0)), centre.Plus(stair.Cell(1, 1)));
            }
            for (int z = (int)-Plaza; z <= Plaza; z++)
                for (int x = (int)-Plaza; x <= Plaza; x++)
                    if (IsTaken(x, z)) cells.Add(centre.Translate(x, z), low: true);
            foreach (var piece in Layout.Grown?.Wall ?? new List<Lane>())
                for (float along = 0f; along <= piece.Length; along += 0.5f)
                {
                    var (atX, atZ) = piece.At(along);
                    for (int z = (int)Math.Floor(atZ) - 1; z <= atZ + 2f; z++)
                        for (int x = (int)Math.Floor(atX) - 1; x <= atX + 2f; x++)
                            if (Layout.Grown.IsInWall(x, z)) cells.Add(centre.Translate(x, z));
                }
            if (Anvil is { } anvil) cells.Add(centre.Translate(anvil.X, anvil.Y), low: true);
        }

        /// <summary>The free floor of the front room, the spot nearest its middle first.</summary>
        public List<GridPosition> Room(int index)
        {
            var house = Buildings[index];
            var floor = new List<GridPosition>();
            ForCells(house, (x, z) =>
            {
                if (IsInside(house, x - house.OriginX, z - house.OriginZ) && !IsUnder(Pieces(index), x - house.OriginX, z - house.OriginZ)
                    && !(Anvil?.Equals(new GridPosition(x, z)) ?? false) && !IsOnTheStair(house, x, z)) floor.Add(new GridPosition(x, z, house.Floor));
            });
            floor.Sort((a, b) =>
            {
                int byMiddle = FromMiddle(house, a).CompareTo(FromMiddle(house, b));
                return byMiddle != 0 ? byMiddle : a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y);
            });
            return floor;
        }

        // Upstairs: nobody stays on the steps or in the railing.
        private static bool IsOnTheStair(BuildingPlacement house, int x, int z)
        {
            if (house.Floor == 0) return false;
            var stair = new HouseStair(house);
            return stair.IsOn(x - house.OriginX, z - house.OriginZ) || stair.IsRailing(x - house.OriginX, z - house.OriginZ);
        }

        // Three beds along the wall across from the stair, a chest under the back window and a table under the front one.
        private static List<HousePiece> Upstairs(BuildingPlacement house)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            const float wall = WallThickness / 2f + 0.05f, bedLong = 1.8f, bedWide = 0.95f;
            var pieces = new List<HousePiece>();
            void Put(HouseThing thing, float depth, float side, float deep, float wide)
            {
                var (x, z) = HouseShape.Place(house, depth, side);
                pieces.Add(house.DoorX != 0 ? new HousePiece(thing, x, z, deep, wide) : new HousePiece(thing, x, z, wide, deep));
            }
            for (int i = 0; i < 3; i++) Put(HouseThing.Bed, -halfDepth + wall + bedLong / 2f + i * (bedLong + 0.45f), -house.Stair * (halfSide - wall - bedWide / 2f), bedLong, bedWide);
            Put(HouseThing.Crate, -halfDepth + wall + 0.36f, 0f, 0.72f, 0.72f);
            Put(HouseThing.Table, halfDepth - wall - 0.38f, 0f, 0.75f, 1.15f);
            return pieces;
        }

        /// <summary>Where the people of a house sleep: its beds first, then mats where the floor has room for one. Nobody
        /// shares, and every one is reached from a free cell of its own.</summary>
        public IReadOnlyList<Berth> Berths(int index)
        {
            if (_berths[index] != null) return _berths[index];
            var berths = _berths[index] = new List<Berth>();
            var house = Buildings[index];
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            bool deepAlongX = house.DoorX != 0;
            float partition = house.HasBackRoom ? -halfDepth * 2f * BackRoomDepth : float.NegativeInfinity;
            float Depth(float x, float z) => deepAlongX ? x * house.DoorX : z * house.DoorZ;

            foreach (var piece in Pieces(index))
                if (piece.Thing == HouseThing.Bed && Beside(piece.X, piece.Z) is { } side)
                    berths.Add(new Berth(side, house.OriginX + piece.X, house.OriginZ + piece.Z, piece.SizeX > piece.SizeZ, isBed: true));
            if (house.Floor != 0) return berths; // nobody lies on the landing

            // Mats lie along the walls and away from the door, so one can still walk in.
            float inner = WallThickness / 2f + 0.05f, front = halfDepth - inner - 0.7f;
            float back = house.HasBackRoom ? partition + 0.15f : inner - halfDepth;
            int elsewhere = berths.FindAll(berth => HouseShape.IsInSideRoom(house, berth.X - house.OriginX, berth.Z - house.OriginZ, 0f)).Count;
            while (berths.Count - elsewhere < MostBerths)
            {
                Berth best = null;
                float bestScore = float.NegativeInfinity;
                foreach (bool deep in new[] { true, false }) // the body lies along the depth of the house, or across it
                {
                    float halfD = (deep ? Berth.Length : Berth.Width) / 2f, halfS = (deep ? Berth.Width : Berth.Length) / 2f;
                    for (float depth = back + halfD; depth <= front - halfD; depth += 0.25f)
                        for (float aside = halfSide - inner - halfS; aside >= 0f; aside -= 0.25f)
                            for (int hand = -1; hand <= 1; hand += 2)
                            {
                                float score = aside - depth / 2f;
                                float x = deepAlongX ? depth * house.DoorX : aside * hand, z = deepAlongX ? aside * hand : depth * house.DoorZ;
                                if (score <= bestScore || !IsClear(x, z, deep == deepAlongX) || !(Beside(x, z) is { } cell)) continue;
                                bestScore = score;
                                best = new Berth(cell, house.OriginX + x, house.OriginZ + z, deep == deepAlongX, isBed: false);
                            }
                }
                if (best == null) break;
                berths.Add(best);
            }
            return berths;

            GridPosition? Beside(float x, float z)
            {
                GridPosition? nearest = null;
                float least = house.Floor == 0 ? BedReach * BedReach : 2f * 2f; // up there the beds stand in a row and the floor before them is free
                bool sideRoom = HouseShape.IsInSideRoom(house, x, z, 0f);
                ForCells(house, (cellX, cellZ) =>
                {
                    float atX = cellX - house.OriginX, atZ = cellZ - house.OriginZ;
                    float far = (atX - x) * (atX - x) + (atZ - z) * (atZ - z);
                    var cell = new GridPosition(cellX, cellZ, house.Floor);
                    if (far >= least || IsOnTheStair(house, cellX, cellZ) || (sideRoom ? !HouseShape.IsInSideRoom(house, atX, atZ, HouseSideRoom.Clear) : !HouseShape.IsInMainRoom(house, atX, atZ, 0f))
                        || Depth(atX, atZ) < partition != Depth(x, z) < partition // not through the inner wall
                        || (sideRoom ? IsSolid(index, cellX, cellZ) : IsWallOfMainRoom(house, atX, atZ) || IsUnder(Pieces(index), atX, atZ)) || (Anvil?.Equals(cell) ?? false) || berths.Exists(b => b.Beside.Equals(cell))) return;
                    least = far;
                    nearest = cell;
                });
                return nearest;
            }

            bool IsClear(float x, float z, bool alongX)
            {
                float halfX = (alongX ? Berth.Length : Berth.Width) / 2f, halfZ = (alongX ? Berth.Width : Berth.Length) / 2f;
                bool Meets(float otherX, float otherZ, float otherHalfX, float otherHalfZ)
                    => Math.Abs(x - otherX) < halfX + otherHalfX + 0.05f && Math.Abs(z - otherZ) < halfZ + otherHalfZ + 0.05f;
                foreach (var piece in Pieces(index))
                    if (Meets(piece.X, piece.Z, piece.SizeX / 2f, piece.SizeZ / 2f)) return false;
                if (Anvil is { } anvil && Meets(anvil.X - house.OriginX, anvil.Y - house.OriginZ, HalfCell, HalfCell)) return false;
                foreach (var other in berths)
                    if (Meets(other.X - house.OriginX, other.Z - house.OriginZ, (other.AlongX ? Berth.Length : Berth.Width) / 2f,
                        (other.AlongX ? Berth.Width : Berth.Length) / 2f)) return false;
                return true;
            }
        }

        /// <summary>The bed or mat one reaches from this cell, or null.</summary>
        public Berth BerthBeside(GridPosition cell)
        {
            int house = HouseAt(cell.X, cell.Y, cell.Floor); // one gets into bed from the floor of the same house
            if (house >= 0) foreach (var berth in Berths(house)) if (berth.Beside.Equals(cell)) return berth;
            return null;
        }

        /// <summary>The house whose walls are round this spot, or -1.</summary>
        public int HouseAt(float x, float z, int floor = 0)
        {
            for (int i = 0; i < Buildings.Count; i++)
                if (Buildings[i].Floor == floor && HouseShape.IsInside(Buildings[i], x - Buildings[i].OriginX, z - Buildings[i].OriginZ, 0f)) return i;
            return -1;
        }

        /// <summary>Houses people live in, the ones nearest the square first. A hamlet with no spare house shares its workplaces.</summary>
        public List<int> Homes()
        {
            var homes = new List<int>();
            for (int i = 0; i < Buildings.Count; i++) if (FoundedAs(i) == HouseUse.Home || FoundedAs(i) == HouseUse.Farm) homes.Add(i);
            for (int i = 0; homes.Count == 0 && i < Buildings.Count; i++) homes.Add(i); // nothing but workplaces: they live over them
            homes.Sort((a, b) =>
            {
                int byDistance = FromSquare(Buildings[a]).CompareTo(FromSquare(Buildings[b]));
                return byDistance != 0 ? byDistance : a.CompareTo(b);
            });
            return homes;
        }

        /// <summary>Where the anvil stands: in the workshop, or in the open where there is none. One works at it
        /// from the cells beside it.</summary>
        public GridPosition Bench => Anvil ?? default;

        private GridPosition FindBench()
        {
            int workshop = Shop;
            if (workshop < 0) return Free(new GridPosition(-6, 5));
            // The counter has the middle, the furniture the back wall. Beside the door, in the corner away from the
            // side room if there is one, the anvil neither shuts a way nor cuts the room in two.
            var shop = Buildings[workshop];
            var room = Room(workshop);
            var bench = room[0];
            (bool Clear, float Aside, float Depth) best = default;
            foreach (var cell in room)
            {
                HouseShape.Measure(shop, cell.X - shop.OriginX, cell.Y - shop.OriginZ, out float depth, out float side, out _, out _);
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
                if (IsUnder(piece, x, z)) return true;
            return false;
        }

        internal static bool IsUnder(HousePiece piece, float x, float z)
            => Math.Abs(x - piece.X) < piece.SizeX / 2f + Elbow && Math.Abs(z - piece.Z) < piece.SizeZ / 2f + Elbow;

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
                if (Layout.Grown is { } grown) return new GridPosition((int)grown.Field.X - reach, (int)grown.Field.Z - reach);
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
            var grown = Layout.Grown;
            foreach (var thing in Square)
            {
                if (thing.Thing == SquareThing.Landmark && (grown == null || grown.Mark.Landmark == Landmark.None)) continue;
                var (atX, atZ) = OnTheSquare(thing.X, thing.Z, thing.Thing);
                bool turned = (TurnOf(thing.Thing) & 1) != 0 && thing.X != 0f;
                if (Math.Abs(x - atX) < (turned ? thing.HalfZ : thing.HalfX) && Math.Abs(z - atZ) < (turned ? thing.HalfX : thing.HalfZ)) return true;
            }
            return Anvil?.Equals(new GridPosition(x, z)) ?? false;
        }

        private bool IsBuilt(int x, int z)
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                HouseShape.Measure(Buildings[i], x - Buildings[i].OriginX, z - Buildings[i].OriginZ, out float depth, out float side, out float halfDepth, out float halfSide);
                if (Math.Abs(depth) <= halfDepth + HalfCell && Math.Abs(side) <= halfSide + HalfCell
                    || IsWing(Buildings[i], depth, side, halfDepth, halfSide)
                    || HouseFront.IsUnder(Buildings[i], UseOf(i), x - Buildings[i].OriginX, z - Buildings[i].OriginZ, Shoulder)) return true;
            }
            return false;
        }

        private bool IsOpen(int x, int z, int half)
        {
            int far = Math.Max(Math.Abs(x), Math.Abs(z));
            if (far - half < Plaza || far + half > (Layout.Grown == null ? FlatGround : Layout.GroundRadius)) return false;
            for (int i = 0; i < Buildings.Count; i++)
            {
                var house = Buildings[i];
                float room = half + 1.5f + (house.WingSide == 0 ? 0.5f : WingReach) * Math.Max(house.SizeX, house.SizeZ);
                if (Math.Abs(x - house.OriginX) < room && Math.Abs(z - house.OriginZ) < room) return false;
            }
            return true;
        }

        private static bool IsWall(BuildingPlacement house, float x, float z)
            => IsWallOfMainRoom(house, x, z) && !HouseSideRoom.IsFloor(house, x, z) && !HouseSideRoom.IsWayIn(house, x, z);

        // As if the side room were filled in. Beds of the main room are given out by this rule, and saves know them by their cell.
        private static bool IsWallOfMainRoom(BuildingPlacement house, float x, float z)
        {
            HouseShape.Measure(house, x, z, out float depth, out float side, out float halfDepth, out float halfSide);
            float farDepth = Math.Abs(depth), farSide = Math.Abs(side);
            if (farDepth <= halfDepth + HalfCell && farSide <= halfSide + HalfCell)
            {
                if (house.Floor == 0 && depth >= halfDepth - HalfCell && farSide <= HalfCell) return false; // farther aside a shoulder meets the post
                if (farDepth >= halfDepth - HalfCell || farSide >= halfSide - HalfCell) return true;
                return house.HasBackRoom && farSide > HalfCell
                    && Math.Abs(depth + halfDepth * 2f * BackRoomDepth) < HalfCell;
            }
            return IsWing(house, depth, side, halfDepth, halfSide);
        }

        private static bool IsWing(BuildingPlacement house, float depth, float side, float halfDepth, float halfSide)
        {
            // People stand nearer to these walls inside, so farther from them outside: the wall is never thinner than one step.
            const float outside = 1f - HouseSideRoom.Clear;
            float along = side * house.WingSide;
            return along > 0f && along <= halfSide * 2f * WingReach + outside && Math.Abs(depth) <= halfDepth * WingSpan + outside;
        }

        private static bool IsInside(BuildingPlacement house, float x, float z)
        {
            HouseShape.Measure(house, x, z, out float depth, out float side, out float halfDepth, out float halfSide);
            return Math.Abs(depth) < halfDepth - HalfCell && Math.Abs(side) < halfSide - HalfCell
                && (!house.HasBackRoom || depth >= HalfCell - halfDepth * 2f * BackRoomDepth);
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
