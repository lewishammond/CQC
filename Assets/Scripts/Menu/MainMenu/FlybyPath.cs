using UnityEngine;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>The kinds of pass the menu's background traffic flies.</summary>
    public enum FlybyPassKind
    {
        /// <summary>One ship crosses alone.</summary>
        Single,
        /// <summary>A lead and its wingman in loose formation.</summary>
        Pair,
        /// <summary>A lead with another ship on its tail.</summary>
        Chase,
    }

    /// <summary>
    /// One gently curved pass across the view, on the XY plane: a quadratic Bézier from a point outside one edge to a
    /// point outside the opposite edge. Pure data, so it can be tested without a scene.
    /// </summary>
    public readonly struct FlybyPath
    {
        private const int LengthSamples = 12;

        public readonly Vector2 Start;
        public readonly Vector2 Control;
        public readonly Vector2 End;
        public readonly float Length;

        public FlybyPath(Vector2 start, Vector2 control, Vector2 end)
        {
            Start = start;
            Control = control;
            End = end;
            float length = 0f;
            var previous = start;
            for (int i = 1; i <= LengthSamples; i++) {
                var point = Evaluate(start, control, end, i / (float)LengthSamples);
                length += Vector2.Distance(previous, point);
                previous = point;
            }
            Length = Mathf.Max(0.001f, length);
        }

        /// <summary>Point at <paramref name="t"/> (0 = start, 1 = end). Outside 0..1 it carries on in a straight line.</summary>
        public Vector2 Evaluate(float t)
        {
            if (t < 0f)
                return Start + Tangent(0f) * (t * Length);
            if (t > 1f)
                return End + Tangent(1f) * ((t - 1f) * Length);
            return Evaluate(Start, Control, End, t);
        }

        /// <summary>Unit direction of travel at <paramref name="t"/>.</summary>
        public Vector2 Tangent(float t)
        {
            t = Mathf.Clamp01(t);
            var d = 2f * (1f - t) * (Control - Start) + 2f * t * (End - Control);
            return d.sqrMagnitude > 1e-8f ? d.normalized : (End - Start).normalized;
        }

        private static Vector2 Evaluate(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }
    }

    /// <summary>Picks passes and their paths. Every random choice comes in as a 0..1 roll, so results are reproducible.</summary>
    public static class FlybyPaths
    {
        /// <summary>
        /// A pass entering through one edge of <paramref name="view"/> and leaving through the opposite one, starting and
        /// ending <paramref name="margin"/> outside it and bowing sideways by <paramref name="curve"/> of its length.
        /// </summary>
        /// <param name="edgeRoll">Picks the entry edge.</param>
        /// <param name="entryRoll">Where along the entry edge it starts.</param>
        /// <param name="exitRoll">Where along the exit edge it ends.</param>
        /// <param name="bowRoll">Which way, and how much, it bows.</param>
        public static FlybyPath Create(Rect view, float margin, float curve, float edgeRoll, float entryRoll, float exitRoll,
            float bowRoll)
        {
            var outer = new Rect(view.xMin - margin, view.yMin - margin, view.width + margin * 2f, view.height + margin * 2f);
            int edge = Mathf.Clamp((int)(edgeRoll * 4f), 0, 3);
            // Keep entry and exit in the middle 80% of their edges so passes don't just clip a corner.
            float a = Mathf.Lerp(0.1f, 0.9f, entryRoll);
            float b = Mathf.Lerp(0.1f, 0.9f, exitRoll);
            Vector2 start, end;
            switch (edge) {
                case 0: // Left to right.
                    start = new Vector2(outer.xMin, Mathf.Lerp(outer.yMin, outer.yMax, a));
                    end = new Vector2(outer.xMax, Mathf.Lerp(outer.yMin, outer.yMax, b));
                    break;
                case 1: // Right to left.
                    start = new Vector2(outer.xMax, Mathf.Lerp(outer.yMin, outer.yMax, a));
                    end = new Vector2(outer.xMin, Mathf.Lerp(outer.yMin, outer.yMax, b));
                    break;
                case 2: // Bottom to top.
                    start = new Vector2(Mathf.Lerp(outer.xMin, outer.xMax, a), outer.yMin);
                    end = new Vector2(Mathf.Lerp(outer.xMin, outer.xMax, b), outer.yMax);
                    break;
                default: // Top to bottom.
                    start = new Vector2(Mathf.Lerp(outer.xMin, outer.xMax, a), outer.yMax);
                    end = new Vector2(Mathf.Lerp(outer.xMin, outer.xMax, b), outer.yMin);
                    break;
            }

            var chord = end - start;
            var side = new Vector2(-chord.y, chord.x).normalized;
            float bow = (bowRoll * 2f - 1f) * curve * chord.magnitude;
            // A quadratic's midpoint sits halfway to its control point, so double the offset for the bow we want.
            var control = (start + end) * 0.5f + side * (bow * 2f);
            return new FlybyPath(start, control, end);
        }

        /// <summary>Picks a pass kind by weight; <paramref name="roll"/> is 0..1.</summary>
        public static FlybyPassKind PickKind(float singleWeight, float pairWeight, float chaseWeight, float roll)
        {
            singleWeight = Mathf.Max(0f, singleWeight);
            pairWeight = Mathf.Max(0f, pairWeight);
            chaseWeight = Mathf.Max(0f, chaseWeight);
            float total = singleWeight + pairWeight + chaseWeight;
            if (total <= 0f)
                return FlybyPassKind.Single;
            float pick = Mathf.Clamp01(roll) * total;
            if (pick < singleWeight)
                return FlybyPassKind.Single;
            if (pick < singleWeight + pairWeight)
                return FlybyPassKind.Pair;
            if (chaseWeight > 0f)
                return FlybyPassKind.Chase;
            // A roll of exactly 1 lands past the end: give it to the last kind that has weight.
            return pairWeight > 0f ? FlybyPassKind.Pair : FlybyPassKind.Single;
        }
    }
}
