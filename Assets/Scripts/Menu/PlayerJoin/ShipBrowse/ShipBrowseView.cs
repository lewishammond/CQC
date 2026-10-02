using CQC.Game.ShipDefinition;
using CQC.Game.Utils.Shapes;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin.ShipBrowse
{
    /// <summary>
    /// One JoinUI layout's ship browser: preview image, ship names and stat bars. Driven by
    /// <see cref="ShipBrowseFlow"/>. Changing ship flies the preview off the top, swaps the sprite, and
    /// brings the new ship in from the bottom.
    /// </summary>
    /// <remarks>
    /// The preview's pose is computed every frame from a few tweened scalars (<c>flight</c>, <c>turbulence</c>)
    /// plus Perlin noise, instead of tweening its transform directly. That is what lets turbulence build
    /// during flight, decay on landing and carry on as a gentle hover while the ship is at rest.
    /// </remarks>
    public class ShipBrowseView : MonoBehaviour
    {
        [Header("Preview")]
        [SerializeField] private Image shipImage;

        [Header("Names")]
        [SerializeField] private TMP_Text shipName;
        [Tooltip("Pill bound to the NextShip action; shows the ship that action selects.")]
        [SerializeField] private TMP_Text nextName;
        [Tooltip("Pill bound to the PrevShip action; shows the ship that action selects.")]
        [SerializeField] private TMP_Text prevName;

        [Header("Stats")]
        [SerializeField] private ShapesBlipBar speedBar;
        [SerializeField] private ShapesBlipBar agilityBar;
        [SerializeField] private ShapesBlipBar damageBar;
        [SerializeField] private ShapesBlipBar fireRateBar;
        [SerializeField] private ShapesBlipBar hpBar;

        [Header("Flight")]
        [Tooltip("How far the preview travels from its resting position when leaving and arriving.")]
        [SerializeField, Min(0f)] private float offscreenOffset = 600f;
        [Tooltip("Engine burn: the ship dips back before it launches (InBack) and overshoots when it lands (OutBack).")]
        [SerializeField, Min(0.01f)] private float exitDuration = 0.35f;
        [SerializeField, Min(0.01f)] private float enterDuration = 0.7f;
        [Tooltip("Max sideways swing (UI units) the flight path curves by, picked at random per pass.")]
        [SerializeField, Min(0f)] private float flightCurve = 160f;
        [Tooltip("Max bank (degrees) while leaving and arriving, picked at random per pass.")]
        [SerializeField, Min(0f)] private float flightBank = 28f;
        [Tooltip("Scale change at the far ends of the flight: bigger flying off, smaller coming in. Gives depth.")]
        [SerializeField, Range(0f, 0.5f)] private float flightScale = 0.18f;

        [Header("Turbulence")]
        [Tooltip("Noise displacement (UI units) at full turbulence.")]
        [SerializeField, Min(0f)] private float turbulenceDrift = 34f;
        [Tooltip("Noise roll (degrees) at full turbulence.")]
        [SerializeField, Min(0f)] private float turbulenceRoll = 9f;
        [Tooltip("Noise speed in cycles per second.")]
        [SerializeField, Min(0f)] private float turbulenceFrequency = 2.2f;
        [Tooltip("Turbulence left while the ship is at rest (0 = perfectly still, 1 = as rough as flight).")]
        [SerializeField, Range(0f, 1f)] private float idleTurbulence = 0.14f;

        [Header("Stats Animation")]
        [SerializeField, Min(0.01f)] private float statDuration = 0.25f;
        [SerializeField, Min(0f)] private float statStagger = 0.03f;

        private readonly ShipPreviewSprites previews = new();
        private RectTransform shipRect;
        private Vector2 restPosition;
        private Vector3 restScale;
        private float restRoll;
        private bool restCached;
        private Sequence shipSequence;
        private Tween[] statTweens;
        private ShapesBlipBar[] bars;

        // Pose inputs. flight: 0 at rest, +1 off the top, -1 off the bottom. lateral/bank are the sideways swing
        // and roll at |flight| = 1.
        private float flight;
        private float lateral;
        private float bank;
        private float noiseSeed;

        // The roster index the preview should end up showing, and whether the exit phase has handed over to it.
        private int targetIndex = -1;
        private bool swapReached = true;

        private void Awake()
        {
            CacheRest();
            noiseSeed = Random.value * 100f;
        }

        private void OnEnable()
        {
            previews.Loaded += OnPreviewLoaded;
        }

        private void OnDisable()
        {
            previews.Loaded -= OnPreviewLoaded;
            KillTweens();
            if (restCached)
            {
                flight = 0f;
                SetShipAlpha(1f);
                ApplyPose();
            }
        }

        private void OnDestroy()
        {
            previews.Dispose();
        }

        private void LateUpdate()
        {
            if (restCached && shipImage != null)
                ApplyPose();
        }

        /// <summary>
        /// Displays the ship at <paramref name="cursor"/>. <paramref name="instant"/> skips every animation.
        /// </summary>
        public void Show(ShipRoster roster, ShipRosterCursor cursor, bool instant)
        {
            CacheRest();

            if (roster == null || roster.Count == 0)
            {
                Debug.LogWarning("Ship browse needs a ShipRoster with at least one ship.", this);
                gameObject.SetActive(false);
                return;
            }

            previews.Load(roster);
            ShowNames(roster, cursor);
            ShowStats(roster[cursor.Index].Stats, instant);
            ShowShip(cursor.Index, instant);
        }

        private void ShowNames(ShipRoster roster, ShipRosterCursor cursor)
        {
            SetText(shipName, roster[cursor.Index].DisplayName);
            SetText(nextName, roster[cursor.NextIndex].DisplayName);
            SetText(prevName, roster[cursor.PrevIndex].DisplayName);
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null)
                text.text = value;
        }

        private void ShowStats(ShipDisplayStats stats, bool instant)
        {
            bars ??= new[] { speedBar, agilityBar, damageBar, fireRateBar, hpBar };
            statTweens ??= new Tween[bars.Length];

            for (var i = 0; i < bars.Length; i++)
            {
                var bar = bars[i];
                if (bar == null)
                    continue;

                statTweens[i]?.Kill();
                statTweens[i] = null;

                var target = StatFor(stats, i);
                if (instant)
                {
                    bar.ActivatedCount = target;
                    continue;
                }

                statTweens[i] = DOTween.To(() => bar.ActivatedCount, value => bar.ActivatedCount = value,
                        target, statDuration)
                    .SetDelay(i * statStagger)
                    .SetEase(Ease.OutQuad)
                    .SetLink(gameObject);
            }
        }

        // Index order matches the bars array.
        private static int StatFor(ShipDisplayStats stats, int index) => index switch
        {
            0 => stats.speed,
            1 => stats.agility,
            2 => stats.damage,
            3 => stats.fireRate,
            _ => stats.hp,
        };

        private void ShowShip(int index, bool instant)
        {
            if (shipImage == null)
                return;

            shipSequence?.Kill();
            shipSequence = null;
            targetIndex = index;

            if (instant)
            {
                flight = 0f;
                SetShipAlpha(1f);
                swapReached = true;
                ApplyPose();
                ApplyPreview();
                return;
            }

            // Interrupted mid-flight, the ship carries on from where it is: only a ship at rest picks a new curve,
            // otherwise the path would jump.
            if (Mathf.Abs(flight) < 0.01f)
            {
                lateral = RandomSigned(flightCurve);
                bank = RandomSigned(flightBank);
            }

            swapReached = false;
            shipSequence = DOTween.Sequence()
                // Launch: dips back (InBack), then burns off the top, getting rougher as it goes.
                .Append(DOTween.To(() => flight, value => flight = value, 1f, exitDuration).SetEase(Ease.InBack))
                .Join(shipImage.DOFade(0f, exitDuration))
                .AppendCallback(() =>
                {
                    swapReached = true;
                    flight = -1f;
                    lateral = RandomSigned(flightCurve);
                    bank = RandomSigned(flightBank);
                    ApplyPreview();
                })
                // Arrival: swings in from below on a new curve and overshoots its landing (OutBack).
                .Append(DOTween.To(() => flight, value => flight = value, 0f, enterDuration).SetEase(Ease.OutBack))
                .Join(shipImage.DOFade(1f, enterDuration * 0.4f))
                .SetLink(gameObject);
        }

        private static float RandomSigned(float magnitude) => Random.Range(-magnitude, magnitude);

        /// <summary>Writes the preview's position, roll and scale from the current flight and noise state.</summary>
        private void ApplyPose()
        {
            var t = flight;

            // Turbulence follows how far the ship is from rest, so it is roughest mid-flight and has already
            // calmed to the idle hover by the time the ship stops - there is no separate rumble at the end.
            var away = Mathf.Clamp01(Mathf.Abs(t));
            var turbulence = Mathf.Lerp(idleTurbulence, 1f, away * away * (3f - 2f * away));

            var time = Time.unscaledTime * turbulenceFrequency;
            var noiseX = Noise(time, 0f) * turbulence;
            var noiseY = Noise(time, 17.3f) * turbulence;
            var noiseRoll = Noise(time, 41.9f) * turbulence;

            // The path curves sideways the further the ship is from rest, and banks into the swing.
            var position = restPosition;
            position.x += lateral * t * t + noiseX * turbulenceDrift;
            position.y += t * offscreenOffset + noiseY * turbulenceDrift * 0.6f;

            shipRect.anchoredPosition = position;
            shipRect.localEulerAngles = new Vector3(0f, 0f, restRoll + bank * t + noiseRoll * turbulenceRoll);
            shipRect.localScale = restScale * (1f + flightScale * t);
        }

        /// <summary>Smooth noise in [-1, 1].</summary>
        private float Noise(float time, float channel) =>
            Mathf.PerlinNoise(noiseSeed + channel, time) * 2f - 1f;

        /// <summary>Puts the target ship's sprite on the preview, or hides it until that sprite has loaded.</summary>
        private void ApplyPreview()
        {
            if (previews.TryGet(targetIndex, out var sprite))
            {
                shipImage.sprite = sprite;
                shipImage.enabled = true;
            }
            else
            {
                shipImage.enabled = false;
            }
        }

        private void OnPreviewLoaded(int index)
        {
            if (index == targetIndex && swapReached && shipImage != null)
                ApplyPreview();
        }

        private void SetShipAlpha(float alpha)
        {
            if (shipImage == null)
                return;

            var color = shipImage.color;
            color.a = alpha;
            shipImage.color = color;
        }

        private void CacheRest()
        {
            if (restCached || shipImage == null)
                return;

            shipRect = shipImage.rectTransform;
            restPosition = shipRect.anchoredPosition;
            restScale = shipRect.localScale;
            // Preview art is expected to face up already; roll is applied on top of whatever the image is authored at.
            restRoll = shipRect.localEulerAngles.z;
            restCached = true;
        }

        private void KillTweens()
        {
            shipSequence?.Kill();
            shipSequence = null;

            if (statTweens == null)
                return;

            for (var i = 0; i < statTweens.Length; i++)
            {
                statTweens[i]?.Kill();
                statTweens[i] = null;
            }
        }
    }
}
