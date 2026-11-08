using System;
using CQC.Game.Localization;
using CQC.Game.Ship;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CQC.Game.ShipDefinition
{
    public interface IShipDefinition
    {
        AssetReferenceGameObject ShipGameObject { get; }
    }
    
    [CreateAssetMenu(fileName = "ShipDefinition", menuName = "CQC/Ship/Ship Definition", order = -980)]
    public partial class ShipDefinition : ScriptableObject, IShipDefinition
    {
        [Header("Visuals")]
        [Tooltip("Menu preview. Can be a sprite, or an .aseprite file with the sprite picked as its sub-object.")]
        [SerializeField] private AssetReferenceShipPreview previewSpriteRef;

        [Header("Display")]
        [Tooltip("Name shown in the ship browser. Edit the text in the Content string table.")]
        [SerializeField] private LocalizedString displayNameText = new();
        [Tooltip("Auto-rated from the ship prefab's real profiles against every other ship. Edits here are overwritten.")]
        [SerializeField] private ShipDisplayStats stats;

        [Header("Runtime")]
        [SerializeField] private AssetReferenceGameObject shipGameObject;
        [SerializeField, HideInInspector] private ShipMovementProfile shipMovement;

        [Header("Release")]
        [Tooltip("When off, this ship and its content are stripped from Demo builds (CQC_DEMO).")]
        [SerializeField] private bool includeInDemo = true;


        public AssetReferenceGameObject ShipGameObject => shipGameObject;
        public AssetReferenceShipPreview PreviewSprite => previewSpriteRef;
        public string DisplayName => displayNameText.Resolve();
        /// <summary>False when no table entry is picked for the ship's name.</summary>
        public bool HasDisplayName => displayNameText.IsSet();
        public ShipDisplayStats Stats => stats;
        public bool IncludeInDemo => includeInDemo;

        /// <summary>False for ships excluded from the Demo when running a Demo build.</summary>
        public bool IsAvailableInCurrentRelease
        {
            get
            {
#if CQC_DEMO
                return includeInDemo;
#else
                return true;
#endif
            }
        }
    }
}
