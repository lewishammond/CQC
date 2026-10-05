using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Fracture.Tests
{
    public sealed class CropFragmentHeightsJobTests
    {
        // 8x4 opaque sprite split down the middle: piece 0 on the left, piece 1 on the right.
        private const int Width = 8;
        private const int Height = 4;
        private const int SplitX = 4;
        private const byte SourceHeight = 200;

        private struct CropRun
        {
            public Color32[] Pixels;
            public Color32[] Heights;
        }

        private static Color32[] SourcePixels()
        {
            var pixels = new Color32[Width * Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)(40 + i), 120, 220, 255);
            return pixels;
        }

        private static Color32[] SourceHeights()
        {
            var heights = new Color32[Width * Height];
            for (int i = 0; i < heights.Length; i++)
                heights[i] = new Color32(SourceHeight, SourceHeight, SourceHeight, 255);
            return heights;
        }

        private static int[] SplitLabels()
        {
            var labels = new int[Width * Height];
            for (int i = 0; i < labels.Length; i++)
                labels[i] = i % Width < SplitX ? 0 : 1;
            return labels;
        }

        private static CropRun Crop(int pieceIndex, int2 offset, int cropWidth, int cropHeight, Color32[] heights, float darkening)
        {
            using var sourcePixels = new NativeArray<Color32>(SourcePixels(), Allocator.TempJob);
            using var labels = new NativeArray<int>(SplitLabels(), Allocator.TempJob);
            using var sourceHeights = heights != null
                ? new NativeArray<Color32>(heights, Allocator.TempJob)
                : new NativeArray<Color32>(0, Allocator.TempJob);
            using var croppedPixels = new NativeArray<Color32>(cropWidth * cropHeight, Allocator.TempJob);
            using var croppedHeights = new NativeArray<Color32>(heights != null ? cropWidth * cropHeight : 0, Allocator.TempJob);

            new CropFragmentPixelsJob
            {
                SourcePixels = sourcePixels,
                Labels = labels,
                PieceIndex = pieceIndex,
                SourceWidth = Width,
                SourceHeight = Height,
                CropOffset = offset,
                CropWidth = cropWidth,
                ExposedEdgeDarkening = darkening,
                ExposedEdgeWidthPixels = 1,
                SourceHeights = sourceHeights,
                CroppedPixels = croppedPixels,
                CroppedHeights = croppedHeights
            }.Schedule(croppedPixels.Length, 4).Complete();

            return new CropRun { Pixels = croppedPixels.ToArray(), Heights = croppedHeights.ToArray() };
        }

        [Test]
        public void Execute_CopiesThePieceHeightsAndClearsOtherPieces()
        {
            // Crop the whole sprite for piece 0, so the right half belongs to another piece.
            CropRun run = Crop(0, int2.zero, Width, Height, SourceHeights(), 0f);

            for (int i = 0; i < run.Heights.Length; i++)
            {
                bool ownPiece = i % Width < SplitX;
                byte expected = ownPiece ? SourceHeight : (byte)0;
                Assert.That(run.Heights[i].r, Is.EqualTo(expected), $"Height {i}");
                Assert.That(run.Pixels[i].a, Is.EqualTo(ownPiece ? 255 : 0), $"Alpha {i}");
            }
        }

        [Test]
        public void Execute_SinksCutEdgeHeightsByTheExposedEdgeDarkening()
        {
            const float darkening = 0.25f;
            CropRun run = Crop(0, int2.zero, SplitX, Height, SourceHeights(), darkening);
            byte sunk = (byte)math.round(SourceHeight * (1f - darkening));

            for (int i = 0; i < run.Heights.Length; i++)
            {
                // Only the column beside the split touches the other piece; the outer silhouette is not a cut.
                bool cutEdge = i % SplitX == SplitX - 1;
                Assert.That(run.Heights[i].r, Is.EqualTo(cutEdge ? sunk : SourceHeight), $"Height {i}");
            }
        }

        [Test]
        public void Execute_CutEdgeSinkMatchesTheAlbedoDarkening()
        {
            const float darkening = 0.4f;
            Color32[] source = SourcePixels();
            CropRun run = Crop(1, new int2(SplitX, 0), Width - SplitX, Height, SourceHeights(), darkening);

            for (int i = 0; i < run.Pixels.Length; i++)
            {
                int sourceIndex = i / (Width - SplitX) * Width + i % (Width - SplitX) + SplitX;
                bool darkened = run.Pixels[i].r != source[sourceIndex].r;
                bool sunk = run.Heights[i].r != SourceHeight;
                Assert.That(sunk, Is.EqualTo(darkened), $"Pixel {i}: height and albedo disagree about the cut edge.");
            }
        }

        [Test]
        public void Execute_WithoutHeightsLeavesTheAlbedoCropUnchanged()
        {
            CropRun withHeights = Crop(1, new int2(SplitX, 0), Width - SplitX, Height, SourceHeights(), 0.3f);
            CropRun withoutHeights = Crop(1, new int2(SplitX, 0), Width - SplitX, Height, null, 0.3f);

            Assert.That(withoutHeights.Heights, Is.Empty);
            Assert.That(withHeights.Pixels, Is.EqualTo(withoutHeights.Pixels));
        }

        [Test]
        public void Execute_KeepsPerPixelHeightDetail()
        {
            var heights = new Color32[Width * Height];
            for (int i = 0; i < heights.Length; i++)
                heights[i] = new Color32((byte)(i * 8), 0, 0, 255);

            CropRun run = Crop(1, new int2(SplitX, 0), Width - SplitX, Height, heights, 0f);

            for (int i = 0; i < run.Heights.Length; i++)
            {
                int sourceIndex = i / (Width - SplitX) * Width + i % (Width - SplitX) + SplitX;
                Assert.That(run.Heights[i], Is.EqualTo(heights[sourceIndex]), $"Height {i}");
            }
        }
    }
}
