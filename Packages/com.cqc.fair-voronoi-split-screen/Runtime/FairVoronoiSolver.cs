using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.FairVoronoiSplitScreen
{
    [Serializable]
    public struct FairVoronoiSolverSettings
    {
        [Min(1)] public int iterations;
        [Min(0.001f)] public float convergence;
        [Min(0.001f)] public float weightStep;
        [Min(0.01f)] public float maxWeight;

        public static FairVoronoiSolverSettings Default => new FairVoronoiSolverSettings
        {
            iterations = 160,
            convergence = 0.0025f,
            weightStep = 0.18f,
            maxWeight = 2f
        };
    }

    public readonly struct FairVoronoiCell
    {
        public readonly int playerIndex;
        public readonly Vector2[] polygon;
        public readonly float area;

        public FairVoronoiCell(int playerIndex, Vector2[] polygon, float area)
        {
            this.playerIndex = playerIndex;
            this.polygon = polygon;
            this.area = area;
        }
    }

    /// <summary>
    /// Builds a clipped power diagram, then adjusts the power weights until each
    /// active cell has the same area. Coordinates are normalized to [0, 1].
    /// </summary>
    public static class FairVoronoiSolver
    {
        private const float Epsilon = 0.000001f;

        public static bool Solve(IReadOnlyList<Vector2> sites, IList<FairVoronoiCell> cells,
            FairVoronoiSolverSettings settings)
        {
            if (sites == null || cells == null || sites.Count < 1 || sites.Count > 4)
                return false;

            settings = Sanitize(settings);
            var count = sites.Count;
            var weights = new float[count];
            var polygons = new List<Vector2>[count];
            var targetArea = 1f / count;

            for (var iteration = 0; iteration < settings.iterations; iteration++)
            {
                var maxError = 0f;
                for (var i = 0; i < count; i++)
                {
                    polygons[i] = BuildCell(sites, weights, i);
                    var area = PolygonArea(polygons[i]);
                    maxError = Mathf.Max(maxError, Mathf.Abs(area - targetArea));
                }

                if (maxError <= settings.convergence)
                    break;

                // The power weight is subtracted from the distance, so increasing
                // it increases that player's cell. Keep the weights centered to
                // remove the otherwise arbitrary common offset.
                var meanError = 0f;
                for (var i = 0; i < count; i++)
                    meanError += targetArea - PolygonArea(polygons[i]);
                meanError /= count;

                var meanWeight = 0f;
                for (var i = 0; i < count; i++)
                {
                    weights[i] += settings.weightStep * (targetArea - PolygonArea(polygons[i]) - meanError);
                    weights[i] = Mathf.Clamp(weights[i], -settings.maxWeight, settings.maxWeight);
                    meanWeight += weights[i];
                }
                meanWeight /= count;
                for (var i = 0; i < count; i++)
                    weights[i] -= meanWeight;
            }

            cells.Clear();
            for (var i = 0; i < count; i++)
            {
                var polygon = polygons[i] ?? BuildCell(sites, weights, i);
                cells.Add(new FairVoronoiCell(i, polygon.ToArray(), PolygonArea(polygon)));
            }
            return true;
        }

        public static bool Solve(IReadOnlyList<Vector2> sites, IList<FairVoronoiCell> cells)
        {
            return Solve(sites, cells, FairVoronoiSolverSettings.Default);
        }

        private static List<Vector2> BuildCell(IReadOnlyList<Vector2> sites, IReadOnlyList<float> weights, int cellIndex)
        {
            var polygon = new List<Vector2>(4)
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            var site = sites[cellIndex];
            for (var j = 0; j < sites.Count && polygon.Count > 0; j++)
            {
                if (j == cellIndex)
                    continue;

                var other = sites[j];
                var normal = 2f * (other - site);
                var limit = other.sqrMagnitude - site.sqrMagnitude + weights[cellIndex] - weights[j];
                polygon = Clip(polygon, normal, limit);
            }
            return polygon;
        }

        private static List<Vector2> Clip(List<Vector2> polygon, Vector2 normal, float limit)
        {
            var result = new List<Vector2>(polygon.Count + 1);
            if (polygon.Count == 0)
                return result;

            var previous = polygon[polygon.Count - 1];
            var previousInside = Vector2.Dot(normal, previous) <= limit + Epsilon;
            for (var i = 0; i < polygon.Count; i++)
            {
                var current = polygon[i];
                var currentInside = Vector2.Dot(normal, current) <= limit + Epsilon;
                if (currentInside != previousInside)
                {
                    var previousValue = Vector2.Dot(normal, previous) - limit;
                    var currentValue = Vector2.Dot(normal, current) - limit;
                    var denominator = previousValue - currentValue;
                    var t = Mathf.Abs(denominator) < Epsilon ? 0f : previousValue / denominator;
                    result.Add(Vector2.Lerp(previous, current, Mathf.Clamp01(t)));
                }
                if (currentInside)
                    result.Add(current);
                previous = current;
                previousInside = currentInside;
            }
            return result;
        }

        private static float PolygonArea(IList<Vector2> polygon)
        {
            if (polygon == null || polygon.Count < 3)
                return 0f;
            var twiceArea = 0f;
            for (var i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                twiceArea += a.x * b.y - b.x * a.y;
            }
            return Mathf.Abs(twiceArea) * 0.5f;
        }

        private static FairVoronoiSolverSettings Sanitize(FairVoronoiSolverSettings settings)
        {
            if (settings.iterations < 1) settings.iterations = 1;
            if (settings.convergence <= 0f) settings.convergence = 0.0025f;
            if (settings.weightStep <= 0f) settings.weightStep = 0.8f;
            if (settings.maxWeight <= 0f) settings.maxWeight = 2f;
            return settings;
        }
    }
}
