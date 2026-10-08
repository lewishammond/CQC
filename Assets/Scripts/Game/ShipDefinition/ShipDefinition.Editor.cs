using System;
using CQC.Game.Ship;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
#if UNITY_EDITOR
    public partial class ShipDefinition
    {
        private bool m_SyncQueued;

        private void OnValidate()
        {
            if (m_SyncQueued)
                return;

            m_SyncQueued = true;
            EditorApplication.delayCall += SyncMovementProfileAfterValidation;
        }

        private void SyncMovementProfileAfterValidation()
        {
            m_SyncQueued = false;
            if (this == null)
                return;

            SyncMovementProfile();
        }

        private void SyncMovementProfile()
        {
            if (shipGameObject == null || shipGameObject.editorAsset == null)
                return;

            var newMovement = shipGameObject.editorAsset.GetComponentInChildren<ShipMovement>().MovementProfile;

            if (newMovement != shipMovement)
            {
                shipMovement = newMovement;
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
