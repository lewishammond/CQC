// Unlit outline drawn just outside a sprite's opaque texels, so a ship stays readable against busy backgrounds while
// its own height lighting is untouched. Driven per renderer by ShipOutline through a MaterialPropertyBlock.
Shader "CQC/ShipOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        // Global on/off for every ship outline (all ships share this material). Read by ShipOutline, not the shader.
        [ToggleUI] _OutlineEnabled ("Enabled", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_OUTLINE_TEXELS 4

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _OutlineColor;   // rgb may be HDR; a scales the whole outline
            float4 _OutlineUVRect;  // sprite's rect in the texture: xy min, zw max
            float4 _OutlineTexel;   // xy: one texel in UV, z: one texel in object units, w: thickness in screen pixels
            float4 _OutlineCenter;  // xy: sprite bounds centre in object space

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float alpha : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                // Grow the full-rect quad outwards so the outline has room past the sprite's edge.
                float2 side = sign(input.positionOS.xy - _OutlineCenter.xy);
                // Thickness is in screen pixels; zoomed out, one pixel spans more than one texel, so leave spare room.
                float pad = _OutlineTexel.w * 2;
                float3 position = input.positionOS;
                position.xy += side * pad * _OutlineTexel.z;

                Varyings output;
                output.positionCS = TransformObjectToHClip(position);
                output.uv = input.uv + side * pad * _OutlineTexel.xy;
                output.alpha = input.color.a;
                return output;
            }

            float AlphaAt(float2 uv)
            {
                if (any(uv < _OutlineUVRect.xy) || any(uv > _OutlineUVRect.zw))
                    return 0;
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Work in screen pixels around the silhouette as drawn: a rotated ship at about one art pixel per
                // screen pixel would break an art-pixel-wide band into dots. Neighbours are stepped one screen pixel
                // at a time through the UV derivatives, and the point-sampled sprite matches the hull's own pixels.
                float2 uv = input.uv;
                if (AlphaAt(uv) > 0.5)
                    discard;

                float2 stepX = ddx(uv);
                float2 stepY = ddy(uv);
                float thickness = _OutlineTexel.w;
                float covered = 0;
                [unroll]
                for (int y = -MAX_OUTLINE_TEXELS; y <= MAX_OUTLINE_TEXELS; y++)
                {
                    [unroll]
                    for (int x = -MAX_OUTLINE_TEXELS; x <= MAX_OUTLINE_TEXELS; x++)
                    {
                        // Rounded reach, so corners don't grow square blobs.
                        if (x * x + y * y > thickness * thickness + 0.5)
                            continue;
                        covered = max(covered, AlphaAt(uv + stepX * x + stepY * y));
                    }
                }
                if (covered <= 0.5)
                    discard;

                return half4(_OutlineColor.rgb, _OutlineColor.a * input.alpha);
            }
            ENDHLSL
        }
    }
}
