using System;
using CQC.Game.Ship;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
#if UNITY_EDITOR
    public partial class ShipDefinition
    {
        private void OnValidate()
        {
            SyncMovementProfile();
        }

        private void SyncMovementProfile()
        {
            if (shipGameObject == null || shipGameObject.editorAsset == null)
                return;

            var newMovement = shipGameObject.editorAsset.GetComponentInChildren<ShipMovement>().MovementProfile;

            if (newMovement != shipMovement)
            {
                EditorUtility.SetDirty(this);
            }

            if (shipMovement == null)
            {
                Debug.LogError("Ship movement has no movement profile!!");
            }
        }
    }
#endif

}