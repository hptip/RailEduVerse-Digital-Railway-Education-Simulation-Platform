using UnityEngine;
public sealed class BimAssetProxy : MonoBehaviour
{
    public string assetID;
    public string AssetKey { get; private set; }

    internal void Bind(string legacyId, UttBimAsset asset)
    {
        assetID = legacyId;
        AssetKey = asset?.AssetKey;
        if (asset != null) gameObject.name = asset.AssetId;
    }
}
