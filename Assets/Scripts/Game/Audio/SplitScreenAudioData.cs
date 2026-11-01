using Unity.Mathematics;

namespace CQC.Game.Audio
{
    internal struct SplitScreenAudioListenerData
    {
        public float2 Position;
        public float2 Right;
        public float4 Viewport;
        /// <summary>Half the visible width of this view in world units; 0 = unknown (use the emitter's stereo width).</summary>
        public float HalfWidth;
    }

    internal struct SplitScreenAudioEmitterData
    {
        public float2 Position;
        public float MinDistance;
        public float MaxDistance;
        public float StereoWidth;
        public int RolloffOffset;
    }
}
