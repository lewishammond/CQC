using System.Reflection;
using CQC.Game.GameModes;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Loading.Tests
{
    public sealed class SceneSetupReceiver : MonoBehaviour, IRequiresPlayerCountSetup, IRequiresCombatantCountSetup, IRequiresUIFlagsSetup
    {
        public int PlayerCount { get; private set; }
        public int CombatantCount { get; private set; }
        public IGameModeDescription.UIFlags UIFlags { get; private set; }

        public void SetupForPlayers(int count)
        {
            PlayerCount = count;
        }

        public void SetupForCombatants(int count)
        {
            CombatantCount = count;
        }

        public void SetupForUIFlags(IGameModeDescription.UIFlags flags)
        {
            UIFlags = flags;
        }
    }

    [NoAutoStaticsCleanup] // Immutable reflection lookup only.
    public sealed class SceneSetupTests
    {
        private static readonly MethodInfo InitializeSceneSetupMethod = typeof(GameStartupCoordinator)
            .GetMethod("InitializeSceneSetup", BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void InitializeSceneSetup_ConfiguresReceiversOnInactiveObjects()
        {
            var coordinatorObject = new GameObject("Scene Setup Test Coordinator");
            var receiverObject = new GameObject("Inactive Scene Setup Receiver");

            try
            {
                receiverObject.SetActive(false);

                var coordinator = coordinatorObject.AddComponent<GameStartupCoordinator>();
                var receiver = receiverObject.AddComponent<SceneSetupReceiver>();
                var uiFlags = IGameModeDescription.UIFlags.MatchUI | IGameModeDescription.UIFlags.TimerUI;

                Assert.That(InitializeSceneSetupMethod, Is.Not.Null);
                InitializeSceneSetupMethod.Invoke(coordinator, new object[] { 4, 6, uiFlags });

                Assert.That(receiver.PlayerCount, Is.EqualTo(4));
                Assert.That(receiver.CombatantCount, Is.EqualTo(6), "Players plus bots.");
                Assert.That(receiver.UIFlags, Is.EqualTo(uiFlags));
            }
            finally
            {
                Object.DestroyImmediate(receiverObject);
                Object.DestroyImmediate(coordinatorObject);
            }
        }
    }
}
