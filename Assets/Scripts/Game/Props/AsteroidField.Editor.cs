#if UNITY_EDITOR
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Props
{
    public sealed partial class AsteroidField
    {
        private void OnDrawGizmos()
        {
            Color colour = Superficial35Palette.Apricot;
            colour.a = 0.6f;
            Handles.color = colour;
            Handles.DrawWireDisc(transform.position, Vector3.forward, radius, 1.5f);
        }
    }
}
#endif
