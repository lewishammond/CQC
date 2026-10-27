using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        /// <summary>The baked destruction map; null makes every pixel fully destructible.</summary>
        public Texture2D DestructionMapTexture => destructionMapTexture;

        /// <summary>
        /// Points this object at its renderer, collider and destruction map, and sets the bake settings, for tools
        /// that build destructible objects from data (level props). Call before Awake, or in the editor.
        /// </summary>
        public void Configure(SpriteRenderer renderer, PhysicsArea area, Texture2D destructionMap, float falloff, float core)
        {
            spriteRenderer = renderer;
            targetArea = area;
            destructionMapTexture = destructionMap;
            edgeFalloff = Mathf.Clamp01(falloff);
            indestructibleCore = Mathf.Clamp01(core);
        }
    }
}
