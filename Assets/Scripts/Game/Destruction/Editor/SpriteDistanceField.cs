using System;

namespace CQC.Game.Destruction.Editor
{
    /// <summary>
    /// Exact Euclidean signed distance field of a solid/empty mask, in texels: positive inside (distance to the
    /// nearest empty texel), negative outside (distance to the nearest solid texel). Uses the separable
    /// Felzenszwalb-Huttenlocher distance transform, measured between texel centres.
    /// </summary>
    public static class SpriteDistanceField
    {
        private const float k_Infinity = 1e20f;

        /// <summary>Signed distances for a <paramref name="width"/> x <paramref name="height"/> row-major mask.</summary>
        public static float[] Compute(bool[] solid, int width, int height)
        {
            if (solid == null)
                throw new ArgumentNullException(nameof(solid));
            if (solid.Length != width * height)
                throw new ArgumentException("Mask size does not match width x height.", nameof(solid));

            // Texels beyond the mask count as empty, so a solid texel on the border is one texel from the edge.
            float[] toEmpty = SquaredDistances(solid, width, height, findSolid: false);
            float[] toSolid = SquaredDistances(solid, width, height, findSolid: true);

            var result = new float[solid.Length];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = solid[i]
                    ? MathF.Sqrt(toEmpty[i])
                    : -MathF.Sqrt(toSolid[i]);
            }

            return result;
        }

        // Squared distance from every texel to the nearest texel whose solidity equals findSolid,
        // with a one-texel border of empty texels around the mask.
        private static float[] SquaredDistances(bool[] solid, int width, int height, bool findSolid)
        {
            int paddedWidth = width + 2;
            int paddedHeight = height + 2;
            var grid = new float[paddedWidth * paddedHeight];
            for (int y = 0; y < paddedHeight; y++)
            {
                for (int x = 0; x < paddedWidth; x++)
                {
                    bool inside = x > 0 && y > 0 && x <= width && y <= height && solid[(y - 1) * width + (x - 1)];
                    grid[y * paddedWidth + x] = inside == findSolid ? 0f : k_Infinity;
                }
            }

            int longest = Math.Max(paddedWidth, paddedHeight);
            var line = new float[longest];
            var output = new float[longest];
            var vertices = new int[longest];
            var boundaries = new float[longest + 1];

            for (int x = 0; x < paddedWidth; x++)
            {
                for (int y = 0; y < paddedHeight; y++)
                    line[y] = grid[y * paddedWidth + x];
                Transform1D(line, paddedHeight, output, vertices, boundaries);
                for (int y = 0; y < paddedHeight; y++)
                    grid[y * paddedWidth + x] = output[y];
            }

            for (int y = 0; y < paddedHeight; y++)
            {
                Array.Copy(grid, y * paddedWidth, line, 0, paddedWidth);
                Transform1D(line, paddedWidth, output, vertices, boundaries);
                Array.Copy(output, 0, grid, y * paddedWidth, paddedWidth);
            }

            var result = new float[width * height];
            for (int y = 0; y < height; y++)
                Array.Copy(grid, (y + 1) * paddedWidth + 1, result, y * width, width);
            return result;
        }

        // Lower envelope of parabolas rooted at each sample (Felzenszwalb & Huttenlocher 2012).
        private static void Transform1D(float[] f, int n, float[] d, int[] v, float[] z)
        {
            int k = 0;
            v[0] = 0;
            z[0] = -k_Infinity;
            z[1] = k_Infinity;
            for (int q = 1; q < n; q++)
            {
                float s = Intersection(f, v[k], q);
                while (s <= z[k])
                {
                    k--;
                    s = Intersection(f, v[k], q);
                }

                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = k_Infinity;
            }

            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q)
                    k++;
                float offset = q - v[k];
                d[q] = offset * offset + f[v[k]];
            }
        }

        private static float Intersection(float[] f, int p, int q)
        {
            return ((f[q] + q * q) - (f[p] + p * p)) / (2f * q - 2f * p);
        }
    }
}
