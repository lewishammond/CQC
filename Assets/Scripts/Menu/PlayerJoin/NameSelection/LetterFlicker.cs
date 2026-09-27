using System;
using CQC.Game.Utils.Shapes;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    /// <summary>
    /// Changes a single letter of the callsign. Letters roll like the drum of a slot machine: the old and new
    /// characters sit on opposite sides of a virtual cylinder, are squashed towards its edges and are clipped to the slot.
    /// </summary>
    public class LetterFlicker : MonoBehaviour
    {
        private enum Direction
        {
            Up,
            Down
        }

        private const float QuarterTurn = 90f * Mathf.Deg2Rad;

        [SerializeField] private TMP_Text letterText;
        [Tooltip("Second text used for the incoming character. Cloned from Letter Text at runtime if left empty.")]
        [SerializeField] private TMP_Text incomingText;
        [SerializeField] private ValidCharactersReference charactersReference;
        [SerializeField] private PlayerInput input;
        [SerializeField, Min(0.01f)] private float duration = 0.15f;
        [SerializeField] private Ease ease = Ease.OutCubic;
        [Tooltip("Radius of the virtual drum as a multiple of half the slot height.")]
        [SerializeField, Min(0.1f)] private float radiusScale = 1f;
        [Tooltip("Darken letters as they turn away from the viewer.")]
        [SerializeField] private bool shade = true;
        [Tooltip("Extra room around the slot before letters are clipped, in pixels.")]
        [SerializeField, Min(0f)] private float clipPadding;
        [Tooltip("Characters taller than this reference character (e.g. accented letters) are shrunk to match its height.")]
        [SerializeField] private char referenceChar = 'H';
        [Header("Arrow Outline")]
        [Tooltip("Found by the name 'UpArrow' next to Letter Text if left empty.")]
        [SerializeField] private ShapesRoundedTriangle upArrow;
        [Tooltip("Found by the name 'DownArrow' next to Letter Text if left empty.")]
        [SerializeField] private ShapesRoundedTriangle downArrow;
        [SerializeField] private Color outlineColor = new Color32(0x83, 0xDB, 0xCE, 0xFF);
        [SerializeField, Min(0f)] private float outlineThickness = 8f;
        [SerializeField, Min(0.01f)] private float outlineDuration = 0.3f;
        [SerializeField] private Ease outlineEase = Ease.OutQuad;
        [Header("Hold To Repeat")]
        [Tooltip("Pause after the instant first change before repeating starts.")]
        [SerializeField, Min(0f)] private float repeatDelay = 0.4f;
        [Tooltip("Time between the first repeated changes.")]
        [SerializeField, Min(0.01f)] private float repeatInterval = 0.15f;
        [Tooltip("Fastest time between changes while holding.")]
        [SerializeField, Min(0.01f)] private float minRepeatInterval = 0.04f;
        [Tooltip("Each repeat multiplies the interval by this, until the minimum interval is reached.")]
        [SerializeField, Range(0.1f, 1f)] private float repeatAcceleration = 0.85f;
        [Tooltip("Axis magnitude needed to count as held.")]
        [SerializeField, Range(0.05f, 1f)] private float deadzone = 0.5f;
        private bool isSelected;
        private Color upArrowColor = Color.white;
        private Color downArrowColor = Color.white;

        private InputAction changeLetter;
        private bool waitForRelease;
        private int heldSign;
        private float nextRepeatTime;
        private float currentInterval;
        private char currentChar;
        private float drumRadius;
        private float referenceHeight;
        private float slotWidth;
        private float letterFit = 1f;
        private float incomingFit = 1f;
        private Tween roll;
        private Tween upOutline;
        private Tween downOutline;

        public bool IsSelected => isSelected;

        public char CurrentChar => currentChar;

        /// <summary>Raised when input rolls this slot to a new character (not by <see cref="SetChar"/>).</summary>
        public event Action<char> CharChanged;

        /// <summary>Shows <paramref name="c"/> immediately without rolling. Needs the slot to have awoken.</summary>
        public void SetChar(char c)
        {
            CompleteRoll();
            currentChar = c;
            letterText.text = c.ToString();
            letterFit = FitScale(letterText, c);
            SetOnDrum(letterText, 0f);
            HideIncoming();
        }

        private void Awake()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInput>();
            changeLetter = input.actions["ChangeLetter"];

            var slot = letterText.transform.parent;
            if (upArrow == null && slot != null)
                upArrow = FindArrow(slot, "UpArrow");
            if (downArrow == null && slot != null)
                downArrow = FindArrow(slot, "DownArrow");
            if (upArrow != null)
                upArrowColor = upArrow.FillColor;
            if (downArrow != null)
                downArrowColor = downArrow.FillColor;

            currentChar = letterText.text.Length > 0 ? letterText.text[0] : '\0';
            drumRadius = letterText.rectTransform.rect.height * 0.5f * radiusScale;

            slotWidth = letterText.rectTransform.rect.width - clipPadding * 2f;
            referenceHeight = MeasureGlyphSize(letterText, referenceChar.ToString()).y;
            letterFit = FitScale(letterText, currentChar);

            var clip = CreateClip(letterText.rectTransform);
            Stretch(letterText.rectTransform, clip);

            if (incomingText == null)
            {
                incomingText = Instantiate(letterText, clip);
                incomingText.name = $"{letterText.name} (Incoming)";
            }
            else
            {
                incomingText.rectTransform.SetParent(clip, false);
            }

            Stretch(incomingText.rectTransform, clip);
            HideIncoming();
        }

        private void OnDisable()
        {
            heldSign = 0;
            waitForRelease = false;
            CompleteRoll();
            KillOutline(ref upOutline, upArrow);
            KillOutline(ref downOutline, downArrow);
        }

        private void OnDestroy()
        {
            roll?.Kill();
            upOutline?.Kill();
            downOutline?.Kill();
        }

        /// <summary>Highlights or dims this slot. Only the selected slot reacts to input.</summary>
        public void SetSelected(bool selected, Color letterColor, Color deselectedArrowColor)
        {
            isSelected = selected;
            letterText.color = letterColor;
            if (incomingText != null)
                incomingText.color = letterColor;

            if (upArrow != null)
                upArrow.FillColor = selected ? upArrowColor : deselectedArrowColor;
            if (downArrow != null)
                downArrow.FillColor = selected ? downArrowColor : deselectedArrowColor;

            if (!selected)
            {
                heldSign = 0;
                CompleteRoll();
                KillOutline(ref upOutline, upArrow);
                KillOutline(ref downOutline, downArrow);
                return;
            }

            // Ignore a direction that is already held so it doesn't instantly roll the newly selected letter.
            var value = changeLetter.ReadValue<float>();
            heldSign = Mathf.Abs(value) >= deadzone ? (int)Mathf.Sign(value) : 0;
            currentInterval = repeatInterval;
            nextRepeatTime = Time.unscaledTime + repeatDelay;
        }

        /// <summary>
        /// Ignores ChangeLetter until its controls are released, so the press that opened the panel doesn't roll the letter.
        /// </summary>
        public void WaitForRelease()
        {
            waitForRelease = true;
            heldSign = 0;
        }

        private void Update()
        {
            if (!isSelected)
                return;

            if (waitForRelease)
            {
                if (AnyBoundControlHeld())
                    return;
                waitForRelease = false;
            }

            var value = changeLetter.ReadValue<float>();
            var sign = Mathf.Abs(value) >= deadzone ? (int)Mathf.Sign(value) : 0;
            var now = Time.unscaledTime;

            if (sign != heldSign)
            {
                // Fresh press, or the direction flipped while held: change instantly, then wait before repeating.
                heldSign = sign;
                if (sign == 0)
                    return;

                currentInterval = repeatInterval;
                nextRepeatTime = now + repeatDelay;
                MoveLetter(sign > 0 ? Direction.Up : Direction.Down, duration);
            }
            else if (sign != 0 && now >= nextRepeatTime)
            {
                nextRepeatTime = now + currentInterval;
                // Finish each drum turn before the next step is due, so fast repeats stay readable.
                MoveLetter(sign > 0 ? Direction.Up : Direction.Down, Mathf.Min(duration, currentInterval * 0.9f));
                currentInterval = Mathf.Max(minRepeatInterval, currentInterval * repeatAcceleration);
            }
        }

        // Reads device state directly: right after the action map is enabled, the action's own value lags a frame.
        private bool AnyBoundControlHeld()
        {
            foreach (var control in changeLetter.controls)
            {
                if (control.EvaluateMagnitude() >= deadzone)
                    return true;
            }

            return false;
        }

        private void MoveLetter(Direction dir, float rollDuration)
        {
            CompleteRoll();

            char nextChar;
            switch (dir)
            {
                case Direction.Up:
                    nextChar = charactersReference.GetPrevious(currentChar);
                    break;
                case Direction.Down:
                    nextChar = charactersReference.GetNext(currentChar);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(dir), dir, null);
            }

            currentChar = nextChar;
            CharChanged?.Invoke(nextChar);
            incomingText.text = nextChar.ToString();
            incomingFit = FitScale(incomingText, nextChar);

            if (dir == Direction.Up)
                FlashOutline(ref upOutline, upArrow);
            else
                FlashOutline(ref downOutline, downArrow);

            // Up brings the new letter in from above (old exits below); Down is the reverse.
            var sign = dir == Direction.Up ? 1f : -1f;
            Apply(0f, sign);

            roll = DOVirtual.Float(0f, 1f, rollDuration, progress => Apply(progress, sign))
                .SetEase(ease)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(Settle);
        }

        /// <summary>Places both letters on the drum. <paramref name="progress"/> 0 = old letter facing us, 1 = new letter facing us.</summary>
        private void Apply(float progress, float sign)
        {
            var turn = progress * QuarterTurn;
            SetOnDrum(letterText, -sign * turn);
            SetOnDrum(incomingText, sign * (QuarterTurn - turn));
        }

        /// <summary>Angle 0 faces us; +/-90 degrees is the top/bottom edge of the drum.</summary>
        private void SetOnDrum(TMP_Text text, float angle)
        {
            var facing = Mathf.Cos(angle);
            var rect = text.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, drumRadius * Mathf.Sin(angle));
            var fit = text == incomingText ? incomingFit : letterFit;
            rect.localScale = new Vector3(fit, fit * Mathf.Max(facing, 0f), 1f);
            text.alpha = shade ? facing : 1f;
        }

        /// <summary>Shows the arrow's outline at full strength, then shrinks and fades it out.</summary>
        private void FlashOutline(ref Tween tween, ShapesRoundedTriangle arrow)
        {
            if (arrow == null)
                return;

            tween?.Kill();
            tween = DOVirtual.Float(1f, 0f, outlineDuration, strength =>
                {
                    var color = outlineColor;
                    color.a *= strength;
                    arrow.SetOutline(strength > 0f, color, outlineThickness * strength);
                })
                .SetEase(outlineEase)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        private static void KillOutline(ref Tween tween, ShapesRoundedTriangle arrow)
        {
            tween?.Kill();
            tween = null;
            if (arrow != null)
                arrow.SetOutline(false);
        }

        private static ShapesRoundedTriangle FindArrow(Transform slot, string arrowName)
        {
            var arrow = slot.Find(arrowName);
            return arrow != null ? arrow.GetComponent<ShapesRoundedTriangle>() : null;
        }

        /// <summary>Scale that shrinks characters taller than the reference character (accents, rings) or wider than the slot (W).</summary>
        private float FitScale(TMP_Text text, char c)
        {
            if (referenceHeight <= 0f || char.IsWhiteSpace(c))
                return 1f;

            var size = MeasureGlyphSize(text, c.ToString());
            var fit = 1f;
            if (size.y > referenceHeight)
                fit = referenceHeight / size.y;
            if (slotWidth > 0f && size.x * fit > slotWidth)
                fit = slotWidth / size.x;
            return fit;
        }

        /// <summary>Size of the rendered glyph for <paramref name="value"/>, leaving the text's content unchanged.</summary>
        private static Vector2 MeasureGlyphSize(TMP_Text text, string value)
        {
            var previous = text.text;
            text.text = value;
            text.ForceMeshUpdate();

            var size = Vector2.zero;
            var info = text.textInfo;
            if (info.characterCount > 0 && info.characterInfo[0].isVisible)
                size = info.characterInfo[0].topRight - info.characterInfo[0].bottomLeft;

            text.text = previous;
            text.ForceMeshUpdate();
            return size;
        }

        /// <summary>Snaps any in-flight roll to its end state.</summary>
        private void CompleteRoll()
        {
            if (roll != null && roll.IsActive())
                roll.Complete(true);
            roll = null;
        }

        private void Settle()
        {
            letterText.text = currentChar.ToString();
            letterFit = incomingFit;
            SetOnDrum(letterText, 0f);
            HideIncoming();
        }

        private void HideIncoming()
        {
            SetOnDrum(incomingText, QuarterTurn);
            incomingText.alpha = 0f;
        }

        /// <summary>Creates a masked container with the same rect as <paramref name="source"/>, in its place in the hierarchy.</summary>
        private RectTransform CreateClip(RectTransform source)
        {
            var clipObject = new GameObject($"{source.name} Clip", typeof(RectTransform), typeof(RectMask2D));
            var clip = (RectTransform)clipObject.transform;
            clip.SetParent(source.parent, false);
            clip.SetSiblingIndex(source.GetSiblingIndex());
            clip.anchorMin = source.anchorMin;
            clip.anchorMax = source.anchorMax;
            clip.pivot = source.pivot;
            clip.anchoredPosition = source.anchoredPosition;
            clip.sizeDelta = source.sizeDelta + Vector2.one * (clipPadding * 2f);
            clip.localRotation = source.localRotation;
            clip.localScale = source.localScale;
            return clip;
        }

        /// <summary>Fills the slot rect inside <paramref name="clip"/> (ignoring the clip's padding).</summary>
        private void Stretch(RectTransform rect, RectTransform clip)
        {
            rect.SetParent(clip, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.one * clipPadding;
            rect.offsetMax = Vector2.one * -clipPadding;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }
    }
}
