using System.Collections.Generic;
using CQC.Game.UI.Palette;
using DG.Tweening;
using Shapes;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CQC.Game.UI.MatchIntro
{
    /// <summary>
    /// A ring on every ship: a spinning dashed ring in the pilot's colour over a faint solid one, a shockwave as it
    /// lands, the slot label above and the callsign rolling in below. Rings stay through the intro and burst outwards
    /// on GO. Rings are Shapes components (they render reliably under the 2D renderer); the text is immediate-mode.
    /// Everything stays upright on the XY play plane whatever the ship's heading.
    /// </summary>
    public sealed class ShipIntroTagDrawer : ImmediateModeShapeDrawer
    {
        private const int SortingOrder = 500;
        private const float InnerRadius = 0.86f;
        private const float InnerAlpha = 0.35f;

        private sealed class Reticle
        {
            public Transform Ship;
            public string Label;
            public TextRoll Callsign;
            public Color Color;
            public float Radius;

            // Animated by tweens.
            public float RingScale;
            public float Alpha;
            public float SpinSpeed;
            public float Angle;
            public float Shockwave;
            public float LabelRise;
            public float TextAlpha;
            public float Roll;

            public GameObject Root;
            public Disc Ring;
            public Disc Inner;
            public Disc Shock;
            public Transform[] Orbiters;
            public Light2D[] OrbitLights;
            public float OrbitAngle;
        }

        private readonly List<Reticle> m_Reticles = new();
        private MatchIntroJuice m_Juice;
        private float m_Presence = 1f;
        private bool m_DestroyWhenDone;

        public object TweenId => this;

        public void Configure(MatchIntroJuice juice)
        {
            m_Juice = juice;
        }

        /// <summary>
        /// Lands a ring on <paramref name="ship"/> after <paramref name="delay"/> seconds: it spins down onto the ship,
        /// a shockwave rolls out, the label rises and the callsign rolls in. Returns the time it lands, from now.
        /// </summary>
        public float Lock(Transform ship, string label, string callsign, Color color, float shipRadius, float delay,
            System.Action onLock)
        {
            var j = m_Juice;
            var reticle = new Reticle
            {
                Ship = ship,
                Label = label,
                Callsign = new TextRoll(callsign),
                Color = color,
                Radius = Mathf.Max(0.1f, shipRadius) * j.reticleRadius,
                RingScale = j.reticleRingFrom,
                SpinSpeed = 540f,
            };
            CreateVisuals(reticle);
            m_Reticles.Add(reticle);

            float lockAt = delay + j.partIn * 0.7f;
            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true).SetLink(gameObject);
            seq.Insert(delay, DOTween.To(() => reticle.Alpha, v => reticle.Alpha = v, 1f, j.partIn * 0.4f));
            seq.Insert(delay, DOTween.To(() => reticle.RingScale, v => reticle.RingScale = v, 1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(delay, DOTween.To(() => reticle.SpinSpeed, v => reticle.SpinSpeed = v, j.reticleIdleSpin, j.partIn * 2f)
                .SetEase(Ease.OutCubic));
            seq.InsertCallback(lockAt, () =>
            {
                PulseLight(reticle);
                onLock?.Invoke();
            });
            seq.Insert(lockAt, DOTween.To(() => reticle.Shockwave, v => reticle.Shockwave = v, 1f, j.reticleShockwave)
                .SetEase(Ease.OutCubic));
            seq.Insert(lockAt, DOTween.To(() => reticle.LabelRise, v => reticle.LabelRise = v, 1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(lockAt, DOTween.To(() => reticle.TextAlpha, v => reticle.TextAlpha = v, 1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(lockAt, DOTween.To(() => reticle.Roll, v => reticle.Roll = v, 1f, j.callsignRoll).SetEase(Ease.Linear));
            return lockAt;
        }

        private static Light2D CreateLight(Transform parent, string objectName, Color color, float radius)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = 0f;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = 0f;
            var layers = SortingLayer.layers;
            var ids = new int[layers.Length];
            for (int i = 0; i < layers.Length; i++)
                ids[i] = layers[i].id;
            light.targetSortingLayers = ids;
            return light;
        }

        // A brief light in the pilot's colour as the ring lands; lights lit sprites around the ship.
        private void PulseLight(Reticle reticle)
        {
            var j = m_Juice;
            if (!j.landingLight || reticle.Root == null)
                return;

            var light = CreateLight(reticle.Root.transform, "Landing Light", reticle.Color,
                reticle.Radius * j.landingLightRadius);
            var go = light.gameObject;

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true).SetLink(go);
            seq.Append(DOTween.To(() => light.intensity, v => light.intensity = v, j.landingLightIntensity, 0.05f));
            seq.Append(DOTween.To(() => light.intensity, v => light.intensity = v, 0f, j.landingLightDuration).SetEase(Ease.OutCubic));
            seq.OnComplete(() => Destroy(go));
        }

        /// <summary>
        /// GO: every ring expands outwards and fades, while the names stay with their ships a little longer before
        /// fading. Returns how long the rings take; the names outlast it.
        /// </summary>
        public float Burst()
        {
            var j = m_Juice;
            float duration = j.partIn * 1.5f;
            foreach (var reticle in m_Reticles)
            {
                var r = reticle;
                var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);
                seq.Insert(0f, DOTween.To(() => r.RingScale, v => r.RingScale = v, 2.2f, duration).SetEase(Ease.OutCubic));
                seq.Insert(0f, DOTween.To(() => r.Alpha, v => r.Alpha = v, 0f, duration).SetEase(Ease.InCubic));
                seq.Insert(j.nameLinger, DOTween.To(() => r.TextAlpha, v => r.TextAlpha = v, 0f, j.partIn).SetEase(Ease.InCubic));
                seq.OnComplete(() =>
                {
                    m_Reticles.Remove(r);
                    Destroy(r.Root);
                });
            }
            return duration;
        }

        /// <summary>Fades every ring and name towards <paramref name="presence"/> (1 = fully shown).</summary>
        public void SetPresence(float presence, float duration)
        {
            DOTween.To(() => m_Presence, v => m_Presence = v, presence, duration)
                .SetEase(Ease.OutCubic).SetId(TweenId).SetUpdate(true);
        }

        /// <summary>Removes this drawer once its last name has faded, so names can outlive the intro.</summary>
        public void DestroyWhenDone() => m_DestroyWhenDone = true;

        public void Clear()
        {
            DOTween.Kill(TweenId);
            foreach (var reticle in m_Reticles)
                Destroy(reticle.Root);
            m_Reticles.Clear();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var reticle in m_Reticles)
            {
                reticle.Angle += reticle.SpinSpeed * dt;
                reticle.OrbitAngle += m_Juice.orbitSpeed * dt;
            }
        }

        private void LateUpdate()
        {
            foreach (var reticle in m_Reticles)
                ApplyVisuals(reticle);
            if (m_DestroyWhenDone && m_Reticles.Count == 0)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            DOTween.Kill(TweenId);
        }

        private void CreateVisuals(Reticle reticle)
        {
            reticle.Root = new GameObject("Intro Ring");
            reticle.Root.transform.SetParent(transform, false);

            reticle.Ring = CreateRing(reticle.Root.transform, "Ring");
            reticle.Ring.Dashed = true;
            reticle.Ring.DashType = DashType.Basic;
            reticle.Ring.DashSpace = DashSpace.FixedCount;
            reticle.Ring.DashSize = m_Juice.reticleDashes;
            reticle.Ring.DashSpacing = 0.45f;
            reticle.Ring.DashSnap = DashSnapping.Tiling;
            reticle.Inner = CreateRing(reticle.Root.transform, "Inner");
            reticle.Shock = CreateRing(reticle.Root.transform, "Shockwave");

            int orbiters = m_Juice.orbitLights ? m_Juice.orbitCount : 0;
            reticle.Orbiters = new Transform[orbiters];
            reticle.OrbitLights = new Light2D[orbiters];
            for (int i = 0; i < orbiters; i++)
            {
                // Light only: nothing visible orbits, the ship is just swept by its colour.
                var light = CreateLight(reticle.Root.transform, $"Orbit Light {i}", reticle.Color,
                    reticle.Radius * m_Juice.orbitLightRadius);
                reticle.Orbiters[i] = light.transform;
                reticle.OrbitLights[i] = light;
            }
            ApplyVisuals(reticle);
        }

        private static Disc CreateRing(Transform parent, string objectName)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var disc = go.AddComponent<Disc>();
            disc.Type = DiscType.Ring;
            disc.RadiusSpace = ThicknessSpace.Meters;
            disc.ThicknessSpace = ThicknessSpace.Meters;
            disc.SortingOrder = SortingOrder;
            disc.ZTest = UnityEngine.Rendering.CompareFunction.Always;
            return disc;
        }

        private void ApplyVisuals(Reticle reticle)
        {
            if (reticle.Root == null)
                return;
            if (reticle.Ship == null)
            {
                reticle.Root.SetActive(false);
                return;
            }

            var j = m_Juice;
            reticle.Root.transform.SetPositionAndRotation(reticle.Ship.position, Quaternion.identity);
            float radius = reticle.Radius * reticle.RingScale;
            float stroke = reticle.Radius * j.reticleStroke;

            reticle.Ring.transform.localRotation = Quaternion.Euler(0f, 0f, -reticle.Angle);
            reticle.Ring.Radius = radius;
            reticle.Ring.Thickness = stroke;
            reticle.Ring.Color = WithAlpha(Glow(reticle.Color, j.reticleGlowStops), reticle.Alpha * m_Presence);

            // A faint solid ring inside gives the spinning dashes something to read against.
            reticle.Inner.Radius = radius * InnerRadius;
            reticle.Inner.Thickness = stroke * 0.3f;
            reticle.Inner.Color = WithAlpha(reticle.Color, reticle.Alpha * InnerAlpha * m_Presence);

            bool shockOn = reticle.Shockwave > 0f && reticle.Shockwave < 1f;
            reticle.Shock.enabled = shockOn;
            reticle.Shock.Radius = reticle.Radius * Mathf.Lerp(1f, j.reticleShockwaveScale, reticle.Shockwave);
            reticle.Shock.Thickness = Mathf.Max(0.001f, stroke * (1f - reticle.Shockwave) * 0.6f);
            reticle.Shock.Color = WithAlpha(reticle.Color, (1f - reticle.Shockwave) * 0.8f * reticle.Alpha * m_Presence);

            // Coloured lights orbiting along the ring; they ride the ring's scale, so they fly out with the GO burst.
            float orbit = radius * j.orbitRadius;
            float visible = reticle.Alpha * m_Presence;
            for (int i = 0; i < reticle.Orbiters.Length; i++)
            {
                float angle = (-reticle.OrbitAngle + i * 360f / reticle.Orbiters.Length) * Mathf.Deg2Rad;
                reticle.Orbiters[i].localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * orbit;
                reticle.OrbitLights[i].intensity = j.orbitLightIntensity * visible;
            }
        }

        /// <summary>
        /// Whether the tags draw into <paramref name="cam"/>: on-screen game views (the players' split-screen cameras)
        /// and the Scene view. Off-screen cameras are skipped. The minimap renders through a renderer without the
        /// Shapes feature, so a command queued for it never executes and its pooled text is never released (the pool
        /// fills up and Shapes starts throwing); the speed-line occlusion camera would bake the text into its mask.
        /// </summary>
        public static bool ShouldDrawTo(Camera cam)
        {
            if (cam == null)
                return false;
            if (cam.cameraType == CameraType.SceneView)
                return true;
            // Render-request cameras stay disabled; render-texture cameras are never a player's view.
            return cam.cameraType == CameraType.Game && cam.enabled && cam.targetTexture == null;
        }

        public override void DrawShapes(Camera cam)
        {
            if (m_Reticles.Count == 0 || m_Juice == null || !ShouldDrawTo(cam))
                return;

            using (Draw.Command(cam))
            {
                Draw.ResetAllDrawStates();
                Draw.ZTest = UnityEngine.Rendering.CompareFunction.Always;
                if (m_Juice.headingFont != null)
                    Draw.Font = m_Juice.headingFont;

                foreach (var reticle in m_Reticles)
                {
                    if (reticle.Ship != null && reticle.TextAlpha > 0f)
                        DrawText(reticle);
                }
            }
        }

        private void DrawText(Reticle reticle)
        {
            var j = m_Juice;
            Vector3 centre = reticle.Ship.position;
            // TMP sizes are ~10 per world unit; text clears the ring by a small gap.
            float labelHeight = reticle.Radius * j.reticleLabelSize;
            float callsignHeight = reticle.Radius * j.reticleCallsignSize;
            float edge = reticle.Radius * 1.2f;
            float rise = Mathf.Lerp(-0.3f, 0f, reticle.LabelRise) * labelHeight;

            Vector3 above = centre + Vector3.up * (edge + labelHeight * 0.5f + rise);
            Vector3 below = centre - Vector3.up * (edge + callsignHeight * 0.5f);
            Draw.Text(above, Quaternion.identity, reticle.Label, TextAlign.CenterGeoAligned, labelHeight * 10f,
                WithAlpha(Glow(reticle.Color, j.reticleGlowStops), reticle.TextAlpha * m_Presence));
            Draw.Text(below, Quaternion.identity, reticle.Callsign.Evaluate(reticle.Roll), TextAlign.CenterGeoAligned,
                callsignHeight * 10f, WithAlpha(Superficial35Palette.White, reticle.TextAlpha * m_Presence));
        }

        // Pushes rgb into HDR by stops so it catches the match's bloom; alpha is untouched.
        private static Color Glow(Color color, float stops)
        {
            float k = Mathf.Pow(2f, stops);
            return new Color(color.r * k, color.g * k, color.b * k, color.a);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }
    }
}
