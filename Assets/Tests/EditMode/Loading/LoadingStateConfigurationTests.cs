using System.Reflection;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Loading.Tests
{
    [NoAutoStaticsCleanup] // Immutable reflection lookup only.
    public sealed class LoadingStateConfigurationTests
    {
        private static readonly FieldInfo StatesField = typeof(LoadingStateConfiguration)
            .GetField("states", BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void GetProgress_InterpolatesBetweenConfiguredStates()
        {
            var configuration = CreateConfiguration(
                CreateDefinition(LoadingState.PreparingGame),
                CreateDefinition(LoadingState.Complete));

            try
            {
                Assert.That(configuration.GetProgress(0, 0.5f), Is.EqualTo(0.5f).Within(0.0001f));
                Assert.That(configuration.GetProgress(1), Is.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(configuration);
            }
        }

        [Test]
        public void Definition_Format_UsesDetailOnlyWhenProvided()
        {
            Assert.That(LoadingStateDefinition.Format("Loading {0}", "Arena"), Is.EqualTo("Loading Arena"));
            Assert.That(LoadingStateDefinition.Format("Loading {0}", null), Is.EqualTo("Loading {0}"));
            Assert.That(LoadingStateDefinition.Format(string.Empty, "Arena"), Is.EqualTo("Arena"));
        }

        private static LoadingStateConfiguration CreateConfiguration(
            params LoadingStateDefinition[] definitions)
        {
            var configuration = ScriptableObject.CreateInstance<LoadingStateConfiguration>();
            StatesField.SetValue(configuration, definitions);
            return configuration;
        }

        private static LoadingStateDefinition CreateDefinition(LoadingState state)
        {
            var definition = new LoadingStateDefinition();
            typeof(LoadingStateDefinition)
                .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValueDirect(__makeref(definition), state);
            return definition;
        }
    }
}
