using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Shows which houses of a place have a light in them (see HouseLights): the fire, the lamp and the panes, which
    /// glow into the street after dark and turn black when it goes out.
    /// </summary>
    public sealed class RuntimeHouseLights : MonoBehaviour
    {
        private const float Pause = 0.5f; // nobody lies down more often than that

        private sealed class House
        {
            public Light Fire;
            public GameObject Lamp;
            public MeshRenderer[] Panes;
            public bool Lit, Glows;
        }

        private readonly Dictionary<int, House> _houses = new Dictionary<int, House>();
        private float _next;

        /// <summary>From now on this is what shows whether the house has a light in it.</summary>
        internal void Watch(int index, GameObject part)
        {
            var hearth = part.transform.Find(RuntimeHouseFittings.HearthName);
            var house = _houses[index] = new House
            {
                Fire = hearth == null ? null : hearth.GetComponent<Light>(),
                Lamp = hearth == null ? null : hearth.GetChild(0).gameObject,
                Panes = part.GetComponentsInChildren<MeshRenderer>(includeInactive: true).Where(pane => pane.name == RuntimeHouseFittings.PaneName).ToArray(),
                Lit = true, Glows = true, // as the builder leaves them
            };
            if (_known != null) Show(house, _known.Contains(index), index == _inside);
        }

        private HashSet<int> _known;
        private int _inside = -1;

        // A lit window glows into the street. Whoever is in that room sees the night through it.
        private static void Show(House house, bool lit, bool fromInside)
        {
            if (house.Lit != lit)
            {
                house.Lit = lit;
                if (house.Fire != null) house.Fire.enabled = lit;
                if (house.Lamp != null) house.Lamp.SetActive(lit);
            }
            bool glows = lit && !fromInside;
            if (house.Glows == glows) return;
            house.Glows = glows;
            foreach (var pane in house.Panes) if (pane != null) pane.sharedMaterial = RuntimeMaterialPalette.Glass(glows);
        }

        private void Update()
        {
            if (Time.time < _next || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter game)) return;
            _next = Time.time + Pause;
            ColourPanes();
            _known = game.LitHouses();
            _inside = game.Hands?.House ?? -1;
            foreach (var house in _houses) Show(house.Value, _known.Contains(house.Key), house.Key == _inside);
        }

        // The panes know no light of their own. By day all of them are clear.
        private static void ColourPanes()
        {
            float day = Mathf.InverseLerp(0.17f, 0.5f, RenderSettings.ambientLight.grayscale);
            RuntimeMaterialPalette.Glass(lit: false).color = Color.Lerp(new Color(0.03f, 0.05f, 0.10f, 0.55f), new Color(0.72f, 0.82f, 0.92f, 0.16f), day);
            RuntimeMaterialPalette.Glass(lit: true).color = Color.Lerp(new Color(1f, 0.70f, 0.32f, 0.45f), new Color(0.80f, 0.84f, 0.88f, 0.16f), day);
        }
    }
}
