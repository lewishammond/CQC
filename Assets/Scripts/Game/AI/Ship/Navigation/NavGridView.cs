using Unity.Collections;
using Unity.Mathematics;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// Read-only view of the navigation grid, usable from jobs and the main thread: square cells over the arena, each
    /// holding its clearance (metres from the cell centre to the nearest static obstacle or the arena edge; 0 inside
    /// one). <see cref="HardClearance"/> is the same but ignores small rocks (see <see cref="NavObstacles.IsSmall"/>),
    /// so it says how much room is left for a ship willing to brush past them. Built by <see cref="NavWorld"/>.
    /// </summary>
    public readonly struct NavGridView
    {
        public readonly float2 Origin;
        public readonly float CellSize;
        public readonly int Width;
        public readonly int Height;
        [ReadOnly] public readonly NativeArray<float> Clearance;
        [ReadOnly] public readonly NativeArray<float> HardClearance;

        public NavGridView(float2 origin, float cellSize, int width, int height, NativeArray<float> clearance)
            : this(origin, cellSize, width, height, clearance, clearance)
        {
        }

        public NavGridView(float2 origin, float cellSize, int width, int height, NativeArray<float> clearance,
            NativeArray<float> hardClearance)
        {
            Origin = origin;
            CellSize = cellSize;
            Width = width;
            Height = height;
            Clearance = clearance;
            HardClearance = hardClearance.IsCreated && hardClearance.Length == clearance.Length ? hardClearance : clearance;
        }

        public bool IsCreated => Clearance.IsCreated && Width > 0 && Height > 0;

        public int2 CellOf(float2 position) => (int2)math.floor((position - Origin) / CellSize);

        public bool InBounds(int2 cell) => cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;

        public int IndexOf(int2 cell) => cell.y * Width + cell.x;

        public int2 CellAt(int index) => new(index % Width, index / Width);

        public float2 CentreOf(int2 cell) => Origin + ((float2)cell + 0.5f) * CellSize;

        /// <summary>Clearance at <paramref name="position"/>; 0 outside the grid.</summary>
        public float ClearanceAt(float2 position) => ClearanceAt(position, hard: false);

        /// <summary>Clearance at <paramref name="position"/>, ignoring small rocks when <paramref name="hard"/>; 0 outside the grid.</summary>
        public float ClearanceAt(float2 position, bool hard)
        {
            int2 cell = CellOf(position);
            if (!InBounds(cell))
                return 0f;
            int index = IndexOf(cell);
            return hard ? HardClearance[index] : Clearance[index];
        }

        /// <summary>
        /// True when a ship needing <paramref name="required"/> metres of clearance can fly the straight line from
        /// <paramref name="from"/> to <paramref name="to"/>. The first <paramref name="graceDistance"/> metres are not
        /// checked, so a ship already hugging a wall can still leave it. With <paramref name="hard"/>, small rocks
        /// don't count.
        /// </summary>
        public bool SegmentClear(float2 from, float2 to, float required, float graceDistance = 0f, bool hard = false)
        {
            float2 delta = to - from;
            float length = math.length(delta);
            if (length < 1e-4f)
                return ClearanceAt(from, hard) >= required || graceDistance > 0f;

            float step = CellSize * 0.5f;
            int samples = (int)math.ceil(length / step);
            for (int i = 0; i <= samples; i++)
            {
                float travelled = math.min(length, i * step);
                if (travelled < graceDistance)
                    continue;
                if (ClearanceAt(from + delta * (travelled / length), hard) < required)
                    return false;
            }
            return true;
        }
    }
}
