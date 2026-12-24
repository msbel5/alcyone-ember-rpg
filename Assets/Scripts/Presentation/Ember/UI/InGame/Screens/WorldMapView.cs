using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Simulation.Overland;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>
    /// The known places. A click only selects one; the pane then says where it is, how long the road takes and
    /// asks for the journey with one button. Places are told apart by settlement id, never by name.
    /// </summary>
    public sealed class WorldMapView
    {
        private readonly VisualElement _overlay;
        private readonly OverlandMap _map;
        private readonly Func<ulong, string> _travel;
        private readonly Dictionary<ulong, VisualElement> _rows = new Dictionary<ulong, VisualElement>();
        private readonly MapLocationData[] _locations;
        private readonly MapLocationData _here;
        private readonly VisualElement _area, _frame, _pins, _detail;
        private MapLocationData _selected;
        private float _zoom;

        /// <param name="current">Id of the settlement the player stands in.</param>
        /// <param name="travel">Starts the journey. Returns why it did not start, or null when it did.</param>
        public WorldMapView(VisualElement stageCanvas, Action onClose, ulong current = 0, Func<ulong, string> travel = null)
        {
            _travel = travel;
            _overlay = IgModal.Build("World Map", true, () => { Close(); onClose?.Invoke(); }, out var content);
            content.style.flexDirection = FlexDirection.Row;
            stageCanvas.Add(_overlay);

            _map = EmberDomainAdapterLocator.WorldViewReadModel?.Overland;
            if (_map == null || _map.Settlements.Count == 0)
            {
                content.Add(EmptyState("World Map", "You know of no other places yet."));
                return;
            }

            _locations = BuildLocations(_map, current);
            _here = Array.Find(_locations, place => place.IsCurrent) ?? _locations[0];
            _selected = _here;
            _zoom = FirstZoom(_locations);

            _area = new VisualElement();
            _area.style.flexGrow = 1;
            _area.style.overflow = Overflow.Hidden;
            _area.style.backgroundColor = WorldSea;
            _frame = new VisualElement();
            _frame.style.position = Position.Absolute;
            _area.Add(_frame);
            var image = new Image { image = MapTexture(_map), scaleMode = ScaleMode.StretchToFill };
            image.style.position = Position.Absolute;
            image.style.left = 0; image.style.right = 0; image.style.top = 0; image.style.bottom = 0;
            _frame.Add(image);
            AddGrid(_frame);
            _pins = new VisualElement();
            _pins.style.position = Position.Absolute;
            _pins.style.left = 0; _pins.style.right = 0; _pins.style.top = 0; _pins.style.bottom = 0;
            _frame.Add(_pins);
            var help = Text("Scroll to zoom. Click a place to read about it.", Sans, 13, ParchDim);
            help.pickingMode = PickingMode.Ignore;
            help.style.position = Position.Absolute;
            help.style.left = 16; help.style.bottom = 16;
            help.style.paddingLeft = 12; help.style.paddingRight = 12;
            help.style.paddingTop = 6; help.style.paddingBottom = 6;
            help.style.backgroundColor = Alpha(VoidWarm, 0.78f);
            Radius(help, 8);
            _area.Add(help);
            _area.RegisterCallback<GeometryChangedEvent>(_ => FitMapFrame());
            _area.RegisterCallback<WheelEvent>(wheel =>
            {
                _zoom = Mathf.Clamp(_zoom * (wheel.delta.y < 0f ? 1.25f : 0.8f), 1f, MaxZoom);
                FitMapFrame();
                wheel.StopPropagation();
            });
            content.Add(_area);

            var side = new VisualElement();
            side.style.width = 380;
            side.style.flexShrink = 0;
            side.style.borderLeftWidth = 1;
            side.style.borderLeftColor = PA(0.10f);
            side.style.paddingTop = 18; side.style.paddingBottom = 18;
            side.style.paddingLeft = 18; side.style.paddingRight = 18;
            _detail = new VisualElement();
            _detail.style.flexShrink = 0;
            side.Add(_detail);
            side.Add(BuildLegend());
            var list = new ScrollView();
            list.style.flexGrow = 1;
            foreach (var place in _locations) list.Add(BuildRow(place));
            side.Add(list);
            content.Add(side);

            Select(_here);
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        private void Select(MapLocationData place)
        {
            _selected = place;
            foreach (var row in _rows)
            {
                bool active = row.Key == place.Id;
                row.Value.style.backgroundColor = active ? GA(0.12f) : Dark(0.55f);
                Border(row.Value, active ? Gold : PA(0.10f), active ? 2 : 1);
            }
            _pins.Clear();
            foreach (var other in _locations)
                if (other != _selected) AddPin(other);
            AddPin(_selected); // last, so nothing covers it
            FitMapFrame();
            ShowDetail(null);
        }

        private void ShowDetail(string refusal)
        {
            _detail.Clear();
            var name = Text(_selected.Name, Serif, 22, Parch, FontStyle.Bold);
            name.style.whiteSpace = WhiteSpace.Normal;
            _detail.Add(name);
            _detail.Add(Text(LocationIcon(_selected.Kind) + " " + _selected.Kind, Sans, 14, LocationColor(_selected.Kind)));
            if (_selected.IsCurrent)
            {
                _detail.Add(Line("You are here.", Gold));
                return;
            }

            string road = Days(_selected.Days);
            _detail.Add(Line("You are in " + _here.Name + ".", ParchDim));
            _detail.Add(Line("Direction: " + DirectionTo(_selected), Parch));
            _detail.Add(Line("On the road: " + road, Parch));
            if (_travel == null) return;
            ulong target = _selected.Id;
            Button go = null;
            go = new Button(() =>
            {
                go.SetEnabled(false); // one journey for a double click
                var reason = _travel(target);
                if (reason != null) ShowDetail(reason);
            }) { text = "TRAVEL · " + road.ToUpperInvariant() };
            ResetButton(go);
            go.style.height = 44;
            go.style.marginTop = 14;
            go.style.backgroundColor = Gold;
            go.style.color = Ink;
            go.style.fontSize = Px(15);
            go.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(go, Sans);
            Radius(go, 9);
            _detail.Add(go);
            if (refusal != null) _detail.Add(Line(refusal, EmberGlow));
        }

        private static Label Line(string text, Color color)
        {
            var line = Text(text, Sans, 15, color);
            line.style.whiteSpace = WhiteSpace.Normal;
            line.style.marginTop = 8;
            return line;
        }

        private static string Days(int days) => days + (days == 1 ? " day" : " days");

        private string DirectionTo(MapLocationData place) => DomainSimulationAdapter.OverlandDirection(
            place.Tile.X - _here.Tile.X, place.Tile.Y - _here.Tile.Y);

        private VisualElement BuildRow(MapLocationData place)
        {
            var row = new Button(() => Select(place));
            ResetButton(row);
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 6;
            row.style.paddingTop = 10; row.style.paddingBottom = 10;
            row.style.paddingLeft = 12; row.style.paddingRight = 12;
            Radius(row, 9);
            row.Add(Text(LocationIcon(place.Kind), Sans, 14, LocationColor(place.Kind)));
            var name = Text(place.Name, Sans, 14, Parch, FontStyle.Bold);
            name.style.marginLeft = 8;
            name.style.flexShrink = 1;
            name.style.whiteSpace = WhiteSpace.Normal;
            row.Add(name);
            var far = Text(place.IsCurrent ? "HERE" : Days(place.Days), Sans, 13, place.IsCurrent ? Gold : PA(0.70f));
            far.style.marginLeft = StyleKeyword.Auto;
            row.Add(far);
            _rows[place.Id] = row;
            return row;
        }

        private static VisualElement BuildLegend()
        {
            var legend = Row();
            legend.style.flexWrap = Wrap.Wrap;
            legend.style.flexShrink = 0;
            legend.style.marginTop = 16;
            legend.style.marginBottom = 10;
            foreach (SettlementKind kind in Enum.GetValues(typeof(SettlementKind)))
            {
                if (LocationIcon(kind) == UnknownIcon) continue;
                var item = Text(LocationIcon(kind) + " " + kind, Sans, 12, LocationColor(kind));
                item.style.marginRight = 12;
                legend.Add(item);
            }
            return legend;
        }

        private void AddPin(MapLocationData place)
        {
            var pin = new VisualElement { pickingMode = PickingMode.Ignore };
            pin.style.position = Position.Absolute;
            pin.style.left = Length.Percent(place.XPercent);
            pin.style.top = Length.Percent(place.YPercent);
            _pins.Add(pin);

            bool active = place == _selected;
            bool dungeon = place.Kind == SettlementKind.Dungeon;
            float size = place.IsCurrent || active ? 22f : dungeon ? 18f : 14f;
            var dot = new Button(() => Select(place));
            ResetButton(dot);
            dot.style.position = Position.Absolute;
            dot.style.left = -size * 0.5f; dot.style.top = -size * 0.5f;
            dot.style.width = size; dot.style.height = size;
            dot.style.backgroundColor = place.IsCurrent ? Gold : Alpha(LocationColor(place.Kind), 0.88f);
            Border(dot, active ? Bone : place.IsCurrent ? Amber : LocationColor(place.Kind), active ? 3 : 1);
            Radius(dot, size);
            pin.Add(dot);

            // Hamlets and inns stay unnamed until picked, or a large world is a wall of labels.
            bool named = place.Kind == SettlementKind.City || place.Kind == SettlementKind.Town || dungeon;
            if (!place.IsCurrent && !active && !named) return;
            // The place you stand in is named above its pin and the others below, so two neighbours stay readable.
            var label = Text(place.IsCurrent ? place.Name + " (you)" : place.Name, Sans, 13,
                place.IsCurrent ? Gold : Parch, FontStyle.Bold);
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            if (place.IsCurrent) label.style.bottom = size * 0.5f + 4f;
            else label.style.top = size * 0.5f + 4f;
            label.style.left = -110; label.style.width = 220;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.backgroundColor = new Color(0.05f, 0.04f, 0.03f, 0.78f);
            pin.Add(label);
        }

        private const float MaxZoom = 12f;

        // A world of two neighbours opens close enough to tell them apart, a continent opens whole.
        private static float FirstZoom(MapLocationData[] places)
        {
            float minX = 100f, maxX = 0f, minY = 100f, maxY = 0f;
            foreach (var place in places)
            {
                minX = Mathf.Min(minX, place.XPercent); maxX = Mathf.Max(maxX, place.XPercent);
                minY = Mathf.Min(minY, place.YPercent); maxY = Mathf.Max(maxY, place.YPercent);
            }
            return Mathf.Clamp(35f / Mathf.Max(maxX - minX, maxY - minY, 0.01f), 1f, MaxZoom);
        }

        private void FitMapFrame()
        {
            var bounds = _area.contentRect;
            if (!(bounds.width > 1f) || !(bounds.height > 1f)) return;
            float aspect = _map.Width / (float)_map.Height;
            float width = Mathf.Min(bounds.width, bounds.height * aspect) * _zoom;
            float height = width / aspect;
            _frame.style.width = width;
            _frame.style.height = height;
            _frame.style.left = Slide(bounds.width, width, _selected.XPercent);
            _frame.style.top = Slide(bounds.height, height, _selected.YPercent);
        }

        // Centres the picked place, but never slides the map past its own edge.
        private static float Slide(float view, float map, float percent)
            => map <= view ? (view - map) * 0.5f : Mathf.Clamp(view * 0.5f - map * percent * 0.01f, view - map, 0f);

        private static void AddGrid(VisualElement area)
        {
            for (int x = 0; x < 100; x += 6)
            {
                var line = new VisualElement();
                line.style.position = Position.Absolute;
                line.style.left = Length.Percent(x);
                line.style.top = 0;
                line.style.bottom = 0;
                line.style.width = 1;
                line.style.backgroundColor = WA(0.03f);
                area.Add(line);
            }

            for (int y = 0; y < 100; y += 6)
            {
                var line = new VisualElement();
                line.style.position = Position.Absolute;
                line.style.left = 0;
                line.style.right = 0;
                line.style.top = Length.Percent(y);
                line.style.height = 1;
                line.style.backgroundColor = WA(0.03f);
                area.Add(line);
            }
        }

        // One world has one picture: opening the map again neither draws it again nor leaves a texture behind.
        private static OverlandMap _drawnMap;
        private static Texture2D _drawn;

        private static Texture2D MapTexture(OverlandMap map)
        {
            if (_drawn != null && ReferenceEquals(_drawnMap, map)) return _drawn;
            if (_drawn != null) UnityEngine.Object.Destroy(_drawn);
            _drawnMap = map;
            return _drawn = CreateMapTexture(map);
        }

        private static Texture2D CreateMapTexture(OverlandMap map)
        {
            // Authoritative in-game map. Prefer the rich planet-sourced render (organic icosphere sampling —
            // the pre-projection look) and fall back to the blocky overland raster only for legacy worlds.
            // Both share the SAME equirect tile-space as the markers, so dots/ring cannot drift.
            byte[] rgba;
            int width, height;
            FilterMode filter;
            if (PlanetAtlas.TryRender(map, 1024, 512, out var planetImage))
            {
                rgba = planetImage.Rgba;
                width = planetImage.Width;
                height = planetImage.Height;
                filter = FilterMode.Bilinear; // organic planet render reads as a painting, not a tile grid
            }
            else
            {
                var image = OverlandMapImageSampler.Sample(map, 1024, 512);
                rgba = image.RgbaBytes;
                width = image.Width;
                height = image.Height;
                filter = FilterMode.Point; // crisp tiles so coastal land reads clearly under the markers
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
                name = "InGameWorldMap"
            };
            texture.LoadRawTextureData(rgba);
            texture.Apply(false, true);
            return texture;
        }

        private static MapLocationData[] BuildLocations(OverlandMap map, ulong current)
        {
            map.TryGetSettlement(new EmberCrpg.Domain.Worldgen.SettlementId(current), out var home);
            var locations = new MapLocationData[map.Settlements.Count];
            for (int i = 0; i < locations.Length; i++)
            {
                var place = map.Settlements[i];
                locations[i] = new MapLocationData
                {
                    Id = place.Id.Value,
                    Name = place.Name,
                    Kind = place.Kind,
                    Tile = place.TilePosition,
                    IsCurrent = place.Id.Value == current,
                    XPercent = AnchorXPercent(map, place.TilePosition),
                    YPercent = AnchorYPercent(map, place.TilePosition),
                    // The same distance rule TryBeginTravel charges.
                    Days = home == null ? 0 : Math.Max(1, OverlandMap.ChebyshevDistance(home.TilePosition, place.TilePosition)),
                };
            }
            Array.Sort(locations, CompareLocations);
            return locations;
        }

        // Here first, then the delves, then the nearest places.
        private static int CompareLocations(MapLocationData a, MapLocationData b)
        {
            if (a.IsCurrent != b.IsCurrent) return a.IsCurrent ? -1 : 1;
            bool ad = a.Kind == SettlementKind.Dungeon, bd = b.Kind == SettlementKind.Dungeon;
            if (ad != bd) return ad ? -1 : 1;
            return a.Days != b.Days ? a.Days.CompareTo(b.Days) : string.CompareOrdinal(a.Name, b.Name);
        }

        private static float ToPercent(int coordinate, int size)
        {
            if (size <= 0) return 50f;
            return OverlandMapProjection.TileCenterPercent(coordinate, size);
        }

        // ONE map truth: pins anchor to the icosphere tile their overland cell maps to (PlanetAtlas), so a
        // dot can never sit on a neighbouring ocean tile's pixels. Cell-centre fallback for legacy worlds.
        private static float AnchorXPercent(OverlandMap map, GridPosition tile)
            => PlanetAtlas.TryGetTileAnchorPercent(map, tile.X, tile.Y, out var x, out _) ? x : ToPercent(tile.X, map.Width);

        private static float AnchorYPercent(OverlandMap map, GridPosition tile)
            => PlanetAtlas.TryGetTileAnchorPercent(map, tile.X, tile.Y, out _, out var y) ? y : ToPercent(tile.Y, map.Height);

        private const string UnknownIcon = "◈";

        private static string LocationIcon(SettlementKind kind)
        {
            switch (kind)
            {
                case SettlementKind.City: return "◉";
                case SettlementKind.Town: return "⊙";
                case SettlementKind.Village: return "◌";
                case SettlementKind.Hamlet: return "•";
                case SettlementKind.Inn: return "⌂";
                case SettlementKind.Shrine: return "✦";
                case SettlementKind.Dungeon: return "▼";
                default: return UnknownIcon;
            }
        }

        private static Color LocationColor(SettlementKind kind)
        {
            switch (kind)
            {
                case SettlementKind.City: return Gold;
                case SettlementKind.Town: return Parch;
                case SettlementKind.Village: return ParchDim;
                case SettlementKind.Hamlet: return WA(0.76f);
                case SettlementKind.Inn: return Orange;
                case SettlementKind.Shrine: return Violet;
                case SettlementKind.Dungeon: return Health;
                default: return Amber;
            }
        }

        private sealed class MapLocationData
        {
            public ulong Id;
            public string Name;
            public SettlementKind Kind;
            public GridPosition Tile;
            public bool IsCurrent;
            public float XPercent, YPercent;
            public int Days;
        }
    }
}
