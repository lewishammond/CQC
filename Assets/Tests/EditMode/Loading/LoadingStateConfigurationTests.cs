using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Loading.Tests
{
    public sealed class LoadingStateConfigurationTests
    {
        private static readonly FieldInfo StatesField = typeof(LoadingStateConfiguration)
            .GetField("states", BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void GetProgress_InterpolatesBetweenConfiguredStates()
        {
            var configuration = CreateConfiguration(
                CreateDefinition(LoadingState.PreparingGame, "Preparing"),
                CreateDefinition(LoadingState.Complete, "Complete"));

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
        public void Definition_GetDescription_UsesDetailOnlyWhenProvided()
        {
            var definition = CreateDefinition(LoadingState.LoadingLevelScene, "Loading {0}");

            Assert.That(definition.GetDescription("Arena"), Is.EqualTo("Loading Arena"));
            Assert.That(definition.GetDescription(null), Is.EqualTo("Loading {0}"));
        }

        private static LoadingStateConfiguration CreateConfiguration(
            params LoadingStateDefinition[] definitions)
        {
            var configuration = ScriptableObject.CreateInstance<LoadingStateConfiguration>();
            StatesField.SetValue(configuration, definitions);
            return configuration;
        }

        private static LoadingStateDefinition CreateDefinition(
            LoadingState state, string description)
        {
            var definition = new LoadingStateDefinition();
            typeof(LoadingStateDefinition)
                .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValueDirect(__makeref(definition), state);
            typeof(LoadingStateDefinition)
                .GetField("description", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValueDirect(__makeref(definition), description);
            return definition;
        }
    }
}
