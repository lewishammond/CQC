using System;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// A sprite reference for ship previews that, unlike <see cref="AssetReferenceSprite"/>, also accepts
    /// Aseprite files (.aseprite / .ase). Their main asset is not a texture or sprite, so the stock reference
    /// refuses them; the sprite inside is picked as the sub-object, as with a sprite sheet.
    /// </summary>
    [Serializable]
    public class AssetReferenceShipPreview : AssetReferenceT<Sprite>
    {
        public AssetReferenceShipPreview(string guid) : base(guid)
        {
        }

#if UNITY_EDITOR
        public override bool ValidateAsset(UnityEngine.Object obj)
        {
            return IsAseprite(UnityEditor.AssetDatabase.GetAssetPath(obj)) || base.ValidateAsset(obj);
        }

        public override bool ValidateAsset(string path)
        {
            return IsAseprite(path) || base.ValidateAsset(path);
        }

        private static bool IsAseprite(string path)
        {
            return !string.IsNullOrEmpty(path)
                   && (path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase)
                       || path.EndsWith(".ase", StringComparison.OrdinalIgnoreCase));
        }
#endif
    }
}
