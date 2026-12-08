using UnityEngine;

namespace UttVr.BridgePilot
{
    public sealed class BridgeBimIdentity : MonoBehaviour
    {
        [SerializeField] string globalId;
        [SerializeField] Renderer[] renderers;

        public string GlobalId => globalId;
        public Renderer[] Renderers => renderers;
        public string AssetKey { get; private set; }

        internal void BindBusinessIdentity(UttBimAsset asset)
        {
            if (asset == null) return;
            AssetKey = asset.AssetKey;
            gameObject.name = asset.AssetId;
        }

        public void Configure(string id, Renderer[] renderersForId)
        {
            globalId = id;
            renderers = renderersForId;
        }
    }
}
