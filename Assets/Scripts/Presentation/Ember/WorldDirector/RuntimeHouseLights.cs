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
            public bool Lit;
        }

        private readonly List<House> _houses = new List<House>();
        private float _next;

        internal static void Begin(GameObject place, IEnumerable<GameObject> houses)
        {
            var lights = place.AddComponent<RuntimeHouseLights>();
            foreach (var house in houses)
                lights._houses.Add(new House
                {
                    Fire = house.transform.Find(RuntimeHouseFittings.HearthName).GetComponent<Light>(),
                    Lamp = house.transform.Find(RuntimeHouseFittings.HearthName).GetChild(0).gameObject,
                    Panes = house.GetComponentsInChildren<MeshRenderer>(includeInactive: true).Where(part => part.name == RuntimeHouseFittings.PaneName).ToArray(),
                    Lit = true, // as the builder leaves them
                });
        }

        private void Update()
        {
            if (Time.time < _next || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter game)) return;
            _next = Time.time + Pause;
            ColourPanes();
            var lit = game.LitHouses();
            for (int i = 0; i < _houses.Count; i++)
            {
                var house = _houses[i];
                if (house.Lit == lit.Contains(i)) continue;
                house.Lit = !house.Lit;
                house.Fire.enabled = house.Lit;
                house.Lamp.SetActive(house.Lit);
                foreach (var pane in house.Panes) pane.sharedMaterial = RuntimeMaterialPalette.Glass(house.Lit);
            }
        }

        // The panes know no light of their own. By day all of them are clear.
        private static void ColourPanes()
        {
            float day = Mathf.Clamp01(RenderSettings.ambientLight.grayscale / 0.5f);
            RuntimeMaterialPalette.Glass(lit: false).color = Color.Lerp(new Color(0.03f, 0.05f, 0.10f, 0.55f), new Color(0.72f, 0.82f, 0.92f, 0.16f), day);
            RuntimeMaterialPalette.Glass(lit: true).color = Color.Lerp(new Color(1f, 0.70f, 0.32f, 0.45f), new Color(0.80f, 0.84f, 0.88f, 0.16f), day);
        }
    }
}
