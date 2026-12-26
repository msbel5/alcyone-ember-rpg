using System.Collections.Generic;
using System.Diagnostics;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The houses of the place the player is in. A small one stands there whole. Of a big one every house has its walls, its
    /// roof and a painted front, and only those near the body have doors that open and rooms with something in them. What was
    /// touched is kept by the world and not by these objects, so a house that is fitted out again is as it was left.
    /// </summary>
    public sealed class RuntimeHouses : MonoBehaviour
    {
        /// <summary>A place with no more houses than this is built in one go.</summary>
        public const int Whole = 45;
        private const float Near = 40f, Gone = 60f, AtOnce = 60f, FittedAtOnce = 22f;
        private const float Budget = 3f; // milliseconds of a frame

        private sealed class House
        {
            public int Index;
            public HouseUse Use; // as it was built
            public Vector3 At;
            public GameObject Shell, Front, Fittings;
        }

        private readonly List<House> _houses = new List<House>();
        private readonly Stopwatch _clock = new Stopwatch();
        private TownPlan _plan;
        private DomainSimulationAdapter _game;
        private RuntimeHouseLights _lights;
        private ulong _town;
        private Transform _player;
        private int _shells;
        private bool _whole;
        private float _nextLook;

        /// <summary>Houses with rooms in them now, for whoever measures.</summary>
        public int Fitted { get; private set; }
        public int Standing => _shells;

        internal static void Begin(GameObject place, TownPlan plan, DomainSimulationAdapter game)
        {
            var houses = place.AddComponent<RuntimeHouses>();
            houses._plan = plan;
            houses._game = game;
            houses._town = game?.CurrentSettlementKey ?? 0UL;
            houses._lights = place.AddComponent<RuntimeHouseLights>();
            for (int i = 0; i < plan.Buildings.Count; i++)
                houses._houses.Add(new House { Index = i, At = new Vector3(plan.Buildings[i].OriginX, 0f, plan.Buildings[i].OriginZ) });
            var body = houses.Body();
            bool whole = houses._whole = plan.Buildings.Count <= Whole;
            foreach (var house in houses._houses)
            {
                float far = Far(house, body);
                if (!whole && far > AtOnce) continue;
                houses.Raise(house);
                if (whole || far < FittedAtOnce) houses.FitOut(house);
            }
            houses._houses.Sort((a, b) => Far(a, body).CompareTo(Far(b, body)));
        }

        // Before the player is put into the scene they are about to stand on the square.
        private Vector3 Body()
        {
            if (_player == null) _player = GameObject.Find("PlayerRig")?.transform;
            return _player == null ? Vector3.zero : transform.InverseTransformPoint(_player.position);
        }

        private static float Far(House house, Vector3 body) => new Vector2(house.At.x - body.x, house.At.z - body.z).magnitude;

        private void Update()
        {
            if (Time.time >= _nextLook)
            {
                _nextLook = Time.time + 2f;
                foreach (var house in _houses) if (house.Shell != null && house.Use != _plan.UseOf(house.Index)) BuildAnew(house); // its people have left it
            }
            if (_whole) return;
            var body = Body();
            _clock.Restart();
            for (int i = 0; _shells < _houses.Count && i < _houses.Count && _clock.Elapsed.TotalMilliseconds < Budget; i++)
                if (_houses[i].Shell == null) Raise(_houses[i]);
            House next = null;
            float nearest = Near;
            foreach (var house in _houses)
            {
                float far = Far(house, body);
                if (house.Fittings != null && far > Gone) Clear(house);
                else if (house.Fittings == null && house.Shell != null && far < nearest) (next, nearest) = (house, far);
            }
            if (next != null && _clock.Elapsed.TotalMilliseconds < Budget) FitOut(next);
        }

        private void BuildAnew(House house)
        {
            Destroy(house.Shell);
            if (house.Fittings != null) Fitted--;
            (house.Shell, house.Front, house.Fittings) = (null, null, null);
            _shells--;
            Raise(house);
            if (_whole) FitOut(house);
        }

        private void Raise(House house)
        {
            var place = _plan.Buildings[house.Index];
            house.Use = _plan.UseOf(house.Index);
            house.Shell = RuntimeBuildingBuilder.Shell(transform, _plan, house.Index,
                _game == null ? (System.Func<float, float, float>)null : (x, z) => _game.HeightAt(place.OriginX + x, place.OriginZ + z));
            RuntimeHouseSigns.Hang(house.Shell, _plan, house.Index);
            _shells++;
            if (_whole) return;
            house.Front = new GameObject("Front");
            house.Front.transform.SetParent(house.Shell.transform, worldPositionStays: false);
            RuntimeHouseFittings.PaintFront(house.Front.transform, place, _plan.UseOf(house.Index));
            _lights.Watch(house.Index, house.Shell);
        }

        private void FitOut(House house)
        {
            if (house.Front != null) house.Front.SetActive(false);
            house.Fittings = new GameObject("Fittings");
            house.Fittings.transform.SetParent(house.Shell.transform, worldPositionStays: false);
            RuntimeBuildingBuilder.Fit(house.Fittings.transform, _plan, house.Index, _town);
            Fitted++;
            _lights.Watch(house.Index, house.Fittings);
        }

        private void Clear(House house)
        {
            Destroy(house.Fittings);
            house.Fittings = null;
            Fitted--;
            house.Front.SetActive(true);
            _lights.Watch(house.Index, house.Front);
        }
    }
}
