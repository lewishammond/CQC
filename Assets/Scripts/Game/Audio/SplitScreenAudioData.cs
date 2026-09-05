using Unity.Mathematics;

namespace CQC.Game.Audio
{
    internal struct SplitScreenAudioListenerData
    {
        public float2 Position;
        public float2 Right;
        public float4 Viewport;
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
