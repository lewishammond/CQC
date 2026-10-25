using System;
using DG.Tweening;
using Shapes;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A few reusable world-space shockwave rings and point lights for one ship's effects. They live outside the ship so
    /// they stay where they were fired when the ship moves or hides. Tweens use the ring or light as their id.
    /// </summary>
    internal sealed class WorldFxPool : IDisposable
    {
        private readonly Transform m_Root;
        private readonly Disc[] m_Rings;
        private readonly Light2D[] m_Lights;
        private readonly int m_SortingOrder;
        private int m_NextRing;
        private int m_NextLight;

        /// <param name="scene">The scene to live in: the ship's, so a loading scene unloading doesn't take the effects with it.</param>
        public WorldFxPool(string name, Scene scene, int rings, int lights, int sortingOrder)
        {
            m_Root = new GameObject(name).transform;
            SceneManager.MoveGameObjectToScene(m_Root.gameObject, scene);
            m_Rings = new Disc[rings];
            m_Lights = new Light2D[lights];
            m_SortingOrder = sortingOrder;
        }

        public void Dispose()
        {
            foreach (var ring in m_Rings)
                DOTween.Kill(ring);
            foreach (var light in m_Lights)
                DOTween.Kill(light);
            if (m_Root != null)
                Object.Destroy(m_Root.gameObject);
        }

        /// <summary>Expands a ring from <paramref name="from"/> to <paramref name="to"/> metres while it thins and fades.</summary>
        public void Ring(Vector2 point, float from, float to, float stroke, Color colour, float time, float delay, Ease ease)
        {
            var ring = m_Rings[m_NextRing] ??= BuildRing();
            m_NextRing = (m_NextRing + 1) % m_Rings.Length;

            DOTween.Kill(ring);
            ring.transform.position = point;
            ring.enabled = false;
            float progress = 0f;
            DOTween.To(() => progress, v =>
                {
                    progress = v;
                    ring.Radius = Mathf.Lerp(from, to, v);
                    ring.Thickness = Mathf.Max(0.001f, stroke * (1f - v));
                    ring.Color = new Color(colour.r, colour.g, colour.b, colour.a * (1f - v * v));
                }, 1f, time)
                .SetEase(ease).SetDelay(delay).SetId(ring)
                .OnStart(() => ring.enabled = true)
                .OnComplete(() => ring.enabled = false);
        }

        /// <summary>Rises to <paramref name="intensity"/> over <paramref name="rise"/> seconds, then fades over <paramref name="fall"/>.</summary>
        public void Light(Vector2 point, Color colour, float intensity, float radius, float rise, float fall, float delay)
        {
            var light = m_Lights[m_NextLight] ??= BuildLight();
            m_NextLight = (m_NextLight + 1) % m_Lights.Length;

            DOTween.Kill(light);
            light.transform.position = point;
            light.color = colour;
            light.pointLightOuterRadius = radius;
            light.intensity = 0f;
            DOTween.Sequence().SetId(light).SetDelay(delay)
                .OnStart(() => light.enabled = true)
                .Append(DOTween.To(() => light.intensity, v => light.intensity = v, intensity, rise).SetEase(Ease.InQuad))
                .Append(DOTween.To(() => light.intensity, v => light.intensity = v, 0f, fall).SetEase(Ease.OutCubic))
                .OnComplete(() => light.enabled = false);
        }

        private Disc BuildRing()
        {
            var go = new GameObject("Shockwave");
            go.transform.SetParent(m_Root, false);
            var disc = go.AddComponent<Disc>();
            disc.Type = DiscType.Ring;
            disc.RadiusSpace = ThicknessSpace.Meters;
            disc.ThicknessSpace = ThicknessSpace.Meters;
            disc.SortingOrder = m_SortingOrder;
            disc.ZTest = UnityEngine.Rendering.CompareFunction.Always;
            disc.enabled = false;
            return disc;
        }

        private Light2D BuildLight()
        {
            var go = new GameObject("Flash Light");
            go.transform.SetParent(m_Root, false);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.intensity = 0f;
            light.pointLightInnerRadius = 0f;
            var layers = SortingLayer.layers;
            var ids = new int[layers.Length];
            for (int i = 0; i < layers.Length; i++)
                ids[i] = layers[i].id;
            light.targetSortingLayers = ids;
            light.enabled = false;
            return light;
        }
    }
}
