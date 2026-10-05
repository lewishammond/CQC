using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PixelLight.HeightLit2D;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace CQC.Game.Lighting.Tests
{
    /// <summary>
    /// Explosion lights are plain Light2Ds: HeightShadowLights2D on the camera must find them by itself.
    /// </summary>
    public sealed class HeightShadowLightDiscoveryTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private readonly List<Object> m_Objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Objects.Count - 1; i >= 0; i--)
            {
                if (m_Objects[i] != null)
                    Object.DestroyImmediate(m_Objects[i]);
            }

            m_Objects.Clear();
        }

        private HeightShadowLights2D CreateCameraRig()
        {
            var cameraObject = new GameObject("Height Shadow Test Camera");
            m_Objects.Add(cameraObject);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            return cameraObject.AddComponent<HeightShadowLights2D>();
        }

        private Light2D SpawnLight(Light2D.LightType type, Vector3 position, string name = "Spawned Light")
        {
            var lightObject = new GameObject(name);
            m_Objects.Add(lightObject);
            lightObject.transform.position = position;
            Light2D light = lightObject.AddComponent<Light2D>();
            light.lightType = type;
            light.intensity = 1f;
            light.pointLightOuterRadius = 3f;
            return light;
        }

        private static List<Light2D> Active(HeightShadowLights2D shadows)
        {
            return (List<Light2D>)typeof(HeightShadowLights2D).GetField("m_Active", Private).GetValue(shadows);
        }

        private static Light2D Global(HeightShadowLights2D shadows)
        {
            return (Light2D)typeof(HeightShadowLights2D).GetField("m_Global", Private).GetValue(shadows);
        }

        // RebuildLights reallocates this array, so an unchanged reference means no rebuild happened.
        private static bool[] EnabledStates(HeightShadowLights2D shadows)
        {
            return (bool[])typeof(HeightShadowLights2D).GetField("m_Enabled", Private).GetValue(shadows);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        [UnityTest]
        public IEnumerator SpawnedPointLight_IsPickedUpWithoutAComponentOrRefresh()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            yield return Frames(2);

            Light2D light = SpawnLight(Light2D.LightType.Point, new Vector3(1f, 0f, 0f));
            Assert.That(Active(shadows), Has.No.Member(light));
            yield return Frames(2);

            Assert.That(Active(shadows), Has.Member(light));
        }

        [UnityTest]
        public IEnumerator SpawnedSpotLight_IsPickedUp()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            yield return Frames(2);

            Light2D spot = SpawnLight(Light2D.LightType.Point, Vector3.zero, "Spawned Spot");
            spot.pointLightOuterAngle = 60f;
            spot.pointLightInnerAngle = 30f;
            yield return Frames(2);

            Assert.That(Active(shadows), Has.Member(spot));
        }

        [UnityTest]
        public IEnumerator SpawnedNonPointLight_IsNotUsedForShadows()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            yield return Frames(2);

            Light2D freeform = SpawnLight(Light2D.LightType.Freeform, Vector3.zero, "Spawned Freeform");
            freeform.SetShapePath(new[]
            {
                new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, 1f), new Vector3(-1f, 1f)
            });
            yield return Frames(2);

            Assert.That(Active(shadows), Has.No.Member(freeform));
        }

        // The Editor also rebuilds on hierarchyChanged (SetActive fires it), so drive the runtime check directly.
        [UnityTest]
        public IEnumerator PooledLight_ReEnablingAKnownLightDoesNotRequestARebuild()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            Light2D light = SpawnLight(Light2D.LightType.Point, Vector3.zero, "Pooled Light");
            yield return Frames(2);
            Assert.That(Active(shadows), Has.Member(light));

            // A pool returns the explosion (light off) and later reuses it (light on).
            light.gameObject.SetActive(false);
            Assert.That(DetectRequestsRebuild(shadows), Is.False, "Disabling a known light requested a rebuild.");
            light.gameObject.SetActive(true);
            Assert.That(DetectRequestsRebuild(shadows), Is.False, "Re-enabling a known light requested a rebuild.");

            Light2D unseen = SpawnLight(Light2D.LightType.Point, Vector3.one, "Unseen Light");
            Assert.That(DetectRequestsRebuild(shadows), Is.True, "A new light did not request a rebuild.");
            yield return Frames(2);
            Assert.That(Active(shadows), Has.Member(unseen));
        }

        [UnityTest]
        public IEnumerator PooledLight_StaysTrackedThroughDisableAndEnable()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            Light2D light = SpawnLight(Light2D.LightType.Point, Vector3.zero, "Pooled Light");
            yield return Frames(2);

            light.gameObject.SetActive(false);
            yield return Frames(2);
            int index = Active(shadows).IndexOf(light);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "A disabled pooled light was dropped.");
            Assert.That(EnabledStates(shadows)[index], Is.False);

            light.gameObject.SetActive(true);
            yield return Frames(2);
            index = Active(shadows).IndexOf(light);
            Assert.That(index, Is.GreaterThanOrEqualTo(0));
            Assert.That(EnabledStates(shadows)[index], Is.True);
        }

        private static bool DetectRequestsRebuild(HeightShadowLights2D shadows)
        {
            var type = typeof(HeightShadowLights2D);
            FieldInfo dirty = type.GetField("m_Dirty", Private);
            dirty.SetValue(shadows, false);
            type.GetField("m_SeenEnabledCount", Private).SetValue(shadows, -1);
            type.GetMethod("DetectNewLights", Private).Invoke(shadows, null);
            return (bool)dirty.GetValue(shadows);
        }

        [UnityTest]
        public IEnumerator SeveralLightsSpawnedInOneFrame_AreAllPickedUp()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            yield return Frames(2);

            var lights = new List<Light2D>();
            for (int i = 0; i < 5; i++)
                lights.Add(SpawnLight(Light2D.LightType.Point, new Vector3(i, 0f, 0f), $"Burst Light {i}"));
            yield return Frames(2);

            foreach (Light2D light in lights)
                Assert.That(Active(shadows), Has.Member(light));
        }

        [UnityTest]
        public IEnumerator ExplicitLightsList_IgnoresSpawnedLights()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            Light2D listed = SpawnLight(Light2D.LightType.Point, Vector3.zero, "Listed Light");
            var lightsField = typeof(HeightShadowLights2D).GetField("m_Lights", Private);
            ((List<Light2D>)lightsField.GetValue(shadows)).Add(listed);
            HeightShadowLights2D.RefreshLights();
            yield return Frames(2);

            Light2D spawned = SpawnLight(Light2D.LightType.Point, Vector3.one, "Unlisted Light");
            yield return Frames(2);

            Assert.That(Active(shadows), Has.Member(listed));
            Assert.That(Active(shadows), Has.No.Member(spawned));
        }

        [UnityTest]
        public IEnumerator SpawnedGlobalLight_BecomesTheUnshadowedAmbient()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            yield return Frames(2);
            Light2D existing = Global(shadows);

            Light2D global = SpawnLight(Light2D.LightType.Global, Vector3.zero, "Spawned Global");
            yield return Frames(2);

            if (existing == null)
                Assert.That(Global(shadows), Is.SameAs(global));
            else
                Assert.That(Global(shadows), Is.SameAs(existing), "An existing global light must not be replaced.");
        }

        [UnityTest]
        public IEnumerator DestroyedSpawnedLight_IsDroppedOnTheNextRebuild()
        {
            HeightShadowLights2D shadows = CreateCameraRig();
            Light2D light = SpawnLight(Light2D.LightType.Point, Vector3.zero, "Short-lived Light");
            yield return Frames(2);
            Assert.That(Active(shadows), Has.Member(light));

            Object.Destroy(light.gameObject);
            yield return Frames(1);
            Light2D replacement = SpawnLight(Light2D.LightType.Point, Vector3.zero, "Replacement Light");
            yield return Frames(2);

            Assert.That(Active(shadows), Has.Member(replacement));
            Assert.That(Active(shadows).Exists(active => active == null), Is.False, "A destroyed light is still active.");
        }
    }
}
