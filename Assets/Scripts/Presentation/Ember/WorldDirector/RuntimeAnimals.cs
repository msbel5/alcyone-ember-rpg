using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>One body for each animal of the world that lives in this place, and none for any other. When the place is
    /// left the bodies go, the animals stay.</summary>
    public sealed class RuntimeAnimals : MonoBehaviour
    {
        private const float Pause = 0.3f;
        private readonly Dictionary<ulong, RuntimeAnimal> _shown = new Dictionary<ulong, RuntimeAnimal>();
        private GameObject _trace;
        private WorldEvent _theft;
        private float _next;

        private void Update()
        {
            if (Time.time < _next || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter game) || game.Town == null) return;
            _next = Time.time + Pause;
            var site = Residents.SiteOf(game.Town.Town);
            var here = game.World.Critters.Where(animal => animal != null && animal.SiteId.Equals(site) && BeastTurn.Knows(animal.Kind)).ToList();
            foreach (ulong gone in _shown.Keys.Where(id => !here.Exists(animal => animal.Id == id)).ToList())
            {
                Destroy(_shown[gone].gameObject);
                _shown.Remove(gone);
            }
            foreach (var animal in here)
                if (!_shown.ContainsKey(animal.Id)) _shown.Add(animal.Id, RuntimeAnimal.Build(transform, game, animal));
            ShowTheTrace(game, site);
        }

        // Whoever looks that way at that moment. Everybody else finds the torn sack.
        private bool IsSeen(DomainSimulationAdapter game, WorldEvent theft)
        {
            var eye = UnityEngine.Camera.main;
            var rat = _shown.Values.FirstOrDefault(animal => theft.Reason.EndsWith("critter:" + animal.AnimalId, System.StringComparison.Ordinal));
            if (eye == null || rat == null || game.World.Time.TotalMinutes - theft.Tick.TotalMinutes > 2L) return false;
            var gap = rat.transform.position + Vector3.up * 0.1f - eye.transform.position;
            return gap.magnitude < 14f && Vector3.Angle(eye.transform.forward, gap) < 45f && !Physics.Raycast(eye.transform.position, gap, gap.magnitude - 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        // What a rat left of a sack lies by the table as long as anybody would talk about it.
        private void ShowTheTrace(DomainSimulationAdapter game, SiteId site)
        {
            var theft = AnimalRules.TraceOf(game.World, site);
            if (theft != null && !ReferenceEquals(theft, _theft) && IsSeen(game, theft)) game.LogCombat("A rat drags grain out of the sack and is gone with it.");
            _theft = theft;
            if ((theft != null) == (_trace != null)) return;
            if (theft == null)
            {
                Destroy(_trace);
                return;
            }
            var spot = game.Town.Plan.Free(new Domain.Actors.GridPosition(-3, 2));
            _trace = new GameObject("GnawedSack");
            _trace.transform.SetParent(transform, worldPositionStays: false);
            _trace.transform.localPosition = new Vector3(spot.X, 0.05f, spot.Y);
            var sack = RuntimeGoods.Build(_trace.transform, "wheat").transform;
            sack.localScale = Vector3.one * 2.4f;
            sack.localRotation = Quaternion.Euler(0f, 0f, 78f); // it has been pulled over
            for (int i = 0; i < 5; i++)
            {
                var grain = RuntimeGoods.Build(_trace.transform, "whetstone").transform; // spilled over the stones
                grain.localScale = new Vector3(0.35f, 0.5f, 0.12f);
                grain.localPosition = new Vector3(0.35f + 0.13f * i, 0f, 0.12f * (i % 3 - 1));
                grain.localRotation = Quaternion.Euler(0f, 57f * i, 0f);
            }
            _trace.AddComponent<RuntimeGnawedSack>();
        }
    }

    /// <summary>The sack a rat has been at. It tells what a careful eye finds, not what nobody saw.</summary>
    public sealed class RuntimeGnawedSack : InteractProp
    {
        public override string Prompt => "Look at the torn sack";
        public override bool InReach(Vector3 player) => (transform.position - player).sqrMagnitude < 2.2f * 2.2f;
        public override void Use() => (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.LogCombat("The cloth is gnawed through near the bottom, and small droppings lie between the grain. A rat has been at the town's store.");
    }

    /// <summary>
    /// The body of one animal. It goes where the world says the animal is, about this spot for a while and on to the next.
    /// Rats and deer run from whoever comes near and come back when it is quiet: that is the body only, the animal has its
    /// place in the world.
    /// </summary>
    public sealed class RuntimeAnimal : InteractProp
    {
        private AmbientCritter _animal;
        private DomainSimulationAdapter _game;
        private readonly List<Vector3> _way = new List<Vector3>();
        private Vector3 _goal;
        private Transform _player;
        private Bounds _size; // over its feet, as GeneratedNpcAccessibilityGuard takes it
        private Vector3 _feet, _aside, _asideGoal;
        private float _nextIdle, _nextLook, _floor;
        private long _seenAt;

        public ulong AnimalId => _animal.Id;
        public string Kind => _animal.Kind;

        internal static RuntimeAnimal Build(Transform place, DomainSimulationAdapter game, AmbientCritter animal)
        {
            var root = new GameObject("Animal " + animal.Kind);
            root.transform.SetParent(place, worldPositionStays: false);
            var picture = new GameObject("Picture");
            picture.transform.SetParent(root.transform, worldPositionStays: false);
            var skin = picture.AddComponent<SpriteRenderer>();
            skin.sortingOrder = 10;
            RuntimeFigureLight.On(skin, root.transform);
            picture.AddComponent<CameraFacingBillboard>();
            var body = root.AddComponent<BoxCollider>();
            float high = animal.Kind == "rat" ? 0.14f : animal.Kind == "cat" ? 0.4f : animal.Kind == "goat" ? 1.1f : 1.6f;
            body.center = new Vector3(0f, high / 2f, 0f);
            body.size = new Vector3(high * 0.8f, high, high * 0.8f);
            body.isTrigger = true;
            var view = root.AddComponent<RuntimeAnimal>();
            view._game = game;
            view._animal = animal;
            view._size = new Bounds(new Vector3(0f, high * 0.55f, 0f), new Vector3(high * 0.8f, high * 0.7f, high * 0.8f));
            view._feet = view._goal = view.Spot();
            root.transform.position = view._goal;
            view._floor = view._goal.y;
            view._seenAt = game.World.Time.TotalMinutes;
            var turn = BeastTurn.Attach(picture, animal.Kind, new Vector3(Mathf.Sin(animal.Id * 1.7f), 0f, Mathf.Cos(animal.Id * 1.7f)));
            RuntimeBeastBody.On(root, skin, turn, animal.Kind, animal.Kind == "goat" || animal.Kind == "cat" ? CoatOf(game.World.WorldProfile?.Seed ?? 0u, animal.Id) : 0); // what lives wild looks like its kind
            return view;
        }

        /// <summary>The same animal of the same world always wears the same coat.</summary>
        public static int CoatOf(uint world, ulong animal) => 1 + (int)(Fnv1a.Fold32(unchecked(world * Fnv1a.Prime32 ^ (uint)animal), "coat") % 240u);

        public override string Prompt => _game.OfferOf(AnimalRules.IdOf(_game.Town, _animal)).Prompt ?? string.Empty;
        public override string Obstacle => _game.OfferOf(AnimalRules.IdOf(_game.Town, _animal)).Obstacle;
        public override bool KnowsItsWalls => true;
        public override bool InReach(Vector3 player) => AnimalRules.IsTame(_animal) && (transform.position - player).sqrMagnitude < 2.4f * 2.4f && _game.Hands is { } at && AnimalRules.IsInReach(at, _animal);
        public override void Use()
        {
            var id = AnimalRules.IdOf(_game.Town, _animal);
            RuntimeThing.Do(new DeedCommand(_game.OfferOf(id).Verb, id));
        }

        private Vector3 Spot()
        {
            var middle = _game.Town.Centre;
            return transform.parent.TransformPoint(new Vector3(_animal.Cell.X - middle.X, 0f, _animal.Cell.Y - middle.Y));
        }

        // What has far to go trots, or it would be seen for an hour where it is not any more.
        private float Speed => _animal.Led ? 5f : _way.Count > 12 ? 3.5f : _animal.Kind == "rat" ? 2.2f : _animal.Kind == "cat" ? 1.1f : _animal.Kind == "goat" ? 0.8f : 1.2f;

        private void Update()
        {
            if (_game.Town == null) return;
            if (_player == null) _player = GameObject.Find("PlayerRig")?.transform;
            var spot = Spot();
            long minutes = _game.World.Time.TotalMinutes, slept = minutes - _seenAt;
            _seenAt = minutes;
            if (slept > 20L) // whoever waits or sleeps finds it where it has gone meanwhile
            {
                _way.Clear();
                _goal = spot;
                _feet = new Vector3(spot.x, _feet.y, spot.z);
            }
            bool flees = Flees(out var away);
            if ((spot - _goal).sqrMagnitude > 0.01f) Go(_goal = spot);
            else if (flees && _way.Count == 0) System.Array.Exists(WaysOut, turn => Go(_feet + Quaternion.Euler(0f, turn, 0f) * away));
            else if (!flees && _way.Count == 0 && Time.time > _nextIdle) // a step or two about the spot
            {
                _nextIdle = Time.time + 2.5f + Random.value * 6f;
                var aside = Random.insideUnitCircle * (_animal.Kind == "deer" ? 3f : 1.1f);
                Go(spot + new Vector3(aside.x, 0f, aside.y));
            }
            float left = Time.deltaTime * Speed * (flees ? 2.6f : 1f);
            var at = _feet;
            while (_way.Count > 0 && left > 0f)
            {
                var next = new Vector3(_way[0].x, at.y, _way[0].z);
                float gap = Vector3.Distance(at, next);
                at = Vector3.MoveTowards(at, next, left);
                left -= gap;
                if (left >= 0f) _way.RemoveAt(0);
            }
            if (Time.time > _nextLook)
            {
                _nextLook = Time.time + 0.2f;
                // It walks on what people walk on, and not up a table that stands in its way.
                if (BillboardGroundingView.TryFindFloor(transform, at, out float floor)) _floor = floor;
                _asideGoal = GeneratedNpcAccessibilityGuard.StepAside(this, at, _size);
            }
            at.y = Mathf.MoveTowards(at.y, _floor, Time.deltaTime * 2f);
            _feet = at;
            _aside = Vector3.MoveTowards(_aside, _asideGoal, Time.deltaTime);
            transform.position = at + _aside;
        }

        // Straight away from whoever comes. Where a wall is behind it, past them.
        private static readonly float[] WaysOut = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };

        private bool Flees(out Vector3 away)
        {
            away = default;
            float near = _animal.Kind == "rat" ? 3f : _animal.Kind == "deer" ? 14f : _animal.ShyUntil > _game.World.Time.TotalMinutes ? 3.5f : 0f;
            if (_player == null || near == 0f) return false;
            var gap = _feet - _player.position;
            gap.y = 0f;
            if (gap.sqrMagnitude > near * near) return false;
            away = (gap.sqrMagnitude > 0.01f ? gap.normalized : Vector3.forward) * near;
            return true;
        }

        // Round walls and through doorways like everybody else. Where there is no way it stays.
        private bool Go(Vector3 to)
        {
            var from = _feet;
            _way.Clear();
            var cells = _game.WayBetween(transform.parent.InverseTransformPoint(from), transform.parent.InverseTransformPoint(to));
            if (cells == null)
            {
                if ((to - from).sqrMagnitude > 26f * 26f) _feet = new Vector3(to.x, from.y, to.z); // hours went by
                return false;
            }
            foreach (var cell in cells) _way.Add(transform.parent.TransformPoint(cell));
            if (_way.Count == 0 && ((Domain.Core.IWorldNavigability)_game.World).IsWalkable(_game.Town.CellAt(to.x, to.z))
                && GeneratedNpcAccessibilityGuard.IsFree(this, new Vector3(to.x, _floor, to.z), _size)) _way.Add(to);
            return _way.Count > 0;
        }
    }
}
