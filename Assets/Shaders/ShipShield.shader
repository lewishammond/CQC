// A ship's shield bubble, drawn on a quad around the ship by ShipShieldFx. Invisible at rest: each impact lights a thin
// arc of the rim around where it landed, fading out to the sides, and _Flash lights the whole rim when the shield comes
// back online. Only the rim ever draws, never the inside. Additive, so it glows under bloom without hiding the ship.
Shader "CQC/Ship/Shield"
{
    Properties
    {
        [HDR] _Color ("Rim Colour", Color) = (0.31, 0.65, 0.72, 1)
        [HDR] _CoreColor ("Impact Colour", Color) = (0.51, 0.86, 0.81, 1)
        _Extent ("Quad Half-Size (bubble radii)", Float) = 1.25
        _RimWidth ("Rim Half-Width (bubble radii)", Range(0.005, 0.3)) = 0.05
        _ArcWidth ("Impact Arc Half-Width (radians)", Range(0.1, 3.14)) = 0.7
        _ArcGrowth ("Arc Growth As It Fades", Range(0, 2)) = 0.6
        _Flash ("Flash", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define HIT_COUNT 4

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                float _Extent;
                float _RimWidth;
                float _ArcWidth;
                float _ArcGrowth;
                float _Flash;
            CBUFFER_END

            // Per ship, from a MaterialPropertyBlock: xy = unit direction from the centre to the impact, z = age 0..1
            // (1 or more = unused), w = strength.
            float4 _Hits[HIT_COUNT];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Bubble space: the rim sits at radius 1.
                float2 p = (input.uv * 2.0 - 1.0) * _Extent;
                float r = length(p);
                float2 n = r > 1e-4 ? p / r : float2(0.0, 1.0);

                // A thin band with soft edges, brightest on the rim line; it swells while the online flash lasts.
                float rim = saturate(1.0 - abs(r - 1.0) / (_RimWidth * (1.0 + _Flash)));
                rim *= rim;
                clip(rim - 1e-3);

                float glow = _Flash;
                float core = 0.0;
                [unroll]
                for (int i = 0; i < HIT_COUNT; i++)
                {
                    float4 hit = _Hits[i];
                    float age = saturate(hit.z);
                    float life = 1.0 - age;
                    float angle = acos(clamp(dot(n, hit.xy), -1.0, 1.0));

                    // Brightest at the impact, falling off smoothly along the rim; spreads a little as it fades.
                    float arc = saturate(1.0 - angle / (_ArcWidth * (1.0 + age * _ArcGrowth)));
                    arc = arc * arc * (3.0 - 2.0 * arc);
                    glow += arc * life * hit.w;
                    core += arc * arc * life * hit.w;
                }

                half3 colour = lerp(_Color.rgb, _CoreColor.rgb, saturate(core));
                return half4(colour, saturate(rim * glow) * _Color.a);
            }
            ENDHLSL
        }
    }
}
