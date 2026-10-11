using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Destruction
{
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    [AutoStaticsCleanup]
    public sealed partial class DestructionObjectGlobalSettings : MonoBehaviour
    {
        private static DestructionObjectGlobalSettings s_instance;

        [SerializeField] private DestructionObjectSettings settings;

        public static DestructionObjectGlobalSettings Instance
        {
            get
            {
                if (s_instance != null)
                    return s_instance;

                s_instance = FindAnyObjectByType<DestructionObjectGlobalSettings>(
                    FindObjectsInactive.Include);

                if (s_instance == null)
                {
                    throw new InvalidOperationException(
                        $"A global {nameof(DestructionObjectGlobalSettings)} component must be present in Game.unity.");
                }

                return s_instance;
            }
        }

        public DestructionObjectSettings Settings => settings != null
            ? settings
            : throw new InvalidOperationException(
                $"{nameof(DestructionObjectGlobalSettings)} has no {nameof(DestructionObjectSettings)} asset assigned.");

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(this);
                return;
            }

            s_instance = this;
        }

        private void OnDestroy()
        {
            if (s_instance == this)
                s_instance = null;
        }
    }
}
