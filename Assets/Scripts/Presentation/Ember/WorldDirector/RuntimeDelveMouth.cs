using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Bootstrap;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The way down into a delve for one who has come over land: a ring of stones round a shaft with a ladder.
    /// Whoever steps up to it climbs down, and is in the same first room as one who came by the road.</summary>
    public sealed class RuntimeDelveMouth : MonoBehaviour
    {
        private const float Reach = 1.8f;
        private SettlementId _delve;
        private Transform _player;
        private bool _down;

        public static GameObject Build(Transform land, DomainSimulationAdapter adapter, SettlementId delve)
        {
            var (east, north) = WorldSpot.At(adapter.BillboardOriginCell()).To(adapter.MiddleOf(delve), adapter.Overland);
            var root = new GameObject("DelveMouth");
            root.transform.position = new Vector3((float)east, adapter.HeightAt((float)east, (float)north), (float)north);
            root.transform.SetParent(land, worldPositionStays: true);
            var stone = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.35f, 0.33f));
            var dark = RuntimeMaterialPalette.Solid(new Color(0.04f, 0.04f, 0.05f));
            var wood = RuntimeMaterialPalette.Solid(new Color(0.42f, 0.31f, 0.18f));
            for (int i = 0; i < 8; i++)
            {
                float turn = i * 45f;
                Slab("Stone", Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0.3f, 1.5f), new Vector3(1.1f, 0.6f + 0.2f * (i % 3), 0.5f), turn, stone);
            }
            Slab("Shaft", new Vector3(0f, 0.03f, 0f), new Vector3(2.4f, 0.06f, 2.4f), 0f, dark);
            Slab("PostL", new Vector3(-0.3f, 0.7f, 0.9f), new Vector3(0.1f, 1.4f, 0.1f), 0f, wood);
            Slab("PostR", new Vector3(0.3f, 0.7f, 0.9f), new Vector3(0.1f, 1.4f, 0.1f), 0f, wood);
            for (int i = 0; i < 4; i++) Slab("Rung", new Vector3(0f, 0.25f + 0.32f * i, 0.9f), new Vector3(0.6f, 0.07f, 0.07f), 0f, wood);
            root.AddComponent<RuntimeDelveMouth>()._delve = delve;
            Debug.Log($"[OpenLand] the mouth of a delve at {root.transform.position}.");
            return root;

            void Slab(string part, Vector3 at, Vector3 size, float turn, Material material)
            {
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = part;
                slab.transform.SetParent(root.transform, worldPositionStays: false);
                slab.transform.localPosition = at;
                slab.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
                slab.transform.localScale = size;
                slab.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        private void Update()
        {
            if (_down || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)) return;
            if (_player == null) _player = GameObject.Find("PlayerRig")?.transform;
            if (_player == null || Vector3.Distance(_player.position, transform.position) > Reach + 0.7f || adapter.IsPursued(out _)) return;
            _down = true;
            adapter.ClimbDown(_delve);
            EmberWorldContinuity.Carry(adapter);
            UnityEngine.SceneManagement.SceneManager.LoadScene(EmberScenes.GeneratedWorld);
        }
    }
}
