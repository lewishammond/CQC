using System.Reflection;
using CQC.Game.Loading;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Splitscreen.Tests
{
    public sealed class SplitscreenPlayerCountSetupTests
    {
        private static readonly FieldInfo PlayerCountField = typeof(SplitscreenController)
            .GetField("playerCount", BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void SetupForPlayers_AppliesPlayerCountBeforeAwake()
        {
            var controllerObject = new GameObject("Inactive Splitscreen Controller Test");
            controllerObject.SetActive(false);

            try
            {
                var controller = controllerObject.AddComponent<SplitscreenController>();

                ((IRequiresPlayerCountSetup)controller).SetupForPlayers(4);

                Assert.That(PlayerCountField, Is.Not.Null);
                Assert.That(PlayerCountField.GetValue(controller), Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(controllerObject);
            }
        }
    }
}
