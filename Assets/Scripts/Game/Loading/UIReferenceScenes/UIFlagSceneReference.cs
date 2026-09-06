using UnityEngine;
using System.Collections.Generic;
using CQC.Game.GameModes;

namespace CQC.Game.Loading.UI.SceneReference
{
    [UnityEngine.CreateAssetMenu(fileName = "New UI Scene Reference", menuName = "CQC/Loading/UI Scene Reference", order = 9999)]
    internal class UIFlagSceneReference : UnityEngine.ScriptableObject
    {
        [field: SerializeField] public Eflatun.SceneReference.SceneReference[] AlwaysLoadScenes { get; private set; }
        [field: SerializeField] public Dictionary<IGameModeDescription.UIFlags, Eflatun.SceneReference.SceneReference[]> FlagToScene { get; private set; }
    }
}
