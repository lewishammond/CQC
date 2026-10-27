// Fullscreen lens warp plus VHS scan look, drawn by VhsWarpRendererFeature for cameras with a VhsWarpEffect.
// Values come in as globals set per camera: _VhsWarp (weight, view extents x/y, panini distance),
// _VhsScan (scanlines, scanline count, line wobble, tracking band), _VhsTape (colour bleed, static,
// desaturate, vignette), _VhsTime (seconds, seed, crop scale). Every strength is scaled by the weight.
Shader "Hidden/CQC/VhsWarp"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "VhsWarp"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _VhsWarp;
            float4 _VhsScan;
            float4 _VhsTape;
            float4 _VhsTime;

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Hash1(float x)
            {
                return frac(sin(x * 127.1) * 43758.5453);
            }

            // Panini projection, from URP's PaniniProjection.shader (generic distance d).
            float2 Panini(float2 view_pos, float d)
            {
                float view_dist = 1.0 + d;
                float view_hyp_sq = view_pos.x * view_pos.x + view_dist * view_dist;

                float isect_D = view_pos.x * d;
                float isect_discrim = view_hyp_sq - isect_D * isect_D;

                float cyl_dist_minus_d = (-isect_D * view_pos.x + view_dist * sqrt(isect_discrim)) / view_hyp_sq;
                float cyl_dist = cyl_dist_minus_d + d;

                float2 cyl_pos = view_pos * (cyl_dist / view_dist);
                return cyl_pos / max(cyl_dist - d, 1e-4);
            }

            // extents: the virtual lens' view extents; scale: crop-to-fit, so the picture fills the view.
            float2 WarpUV(float2 uv, float2 extents, float d, float scale)
            {
                float2 view_pos = (uv * 2.0 - 1.0) * extents * scale;
                float2 ndc = Panini(view_pos, d) / extents;
                return ndc * 0.5 + 0.5;
            }

            half3 SampleSource(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv)).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float weight = _VhsWarp.x;
                float time = _VhsTime.x;
                float seed = _VhsTime.y;
                float2 uv = input.texcoord;

                // Panini lens warp; its breathing is worked out on the CPU.
                float2 warped = lerp(uv, WarpUV(uv, _VhsWarp.yz, _VhsWarp.w, _VhsTime.z), weight);

                // Tracking band rolling up the screen: a soft strip where lines tear sideways and static rises.
                float bandY = frac(-time * 0.12 + seed);
                float band = saturate(1.0 - abs(warped.y - bandY) * 14.0);
                band *= band * _VhsScan.w * weight;

                // Per-line sideways wobble, changing a few times a second, plus the band's tear.
                float lineIndex = floor(warped.y * _VhsScan.y);
                float tick = floor(time * 12.0);
                float wobble = (Hash1(lineIndex + tick * 31.7 + seed) - 0.5) * 0.004 * _VhsScan.z * weight;
                wobble += band * 0.02 * (Hash1(lineIndex * 0.37 + tick + seed) - 0.3);
                warped.x += wobble;

                // Colour bleed: red and blue pulled apart sideways, wider towards the edges.
                float bleed = _VhsTape.x * weight * (0.002 + 0.004 * abs(warped.x - 0.5) * 2.0);
                half3 col;
                col.r = SampleSource(warped + float2(bleed, 0.0)).r;
                col.g = SampleSource(warped).g;
                col.b = SampleSource(warped - float2(bleed, 0.0)).b;

                // Wash the colours out towards black and white.
                half luma = dot(col, half3(0.2126, 0.7152, 0.0722));
                col = lerp(col, luma.xxx, _VhsTape.z * weight);

                // Scan lines.
                float scan = 0.5 + 0.5 * cos(warped.y * _VhsScan.y * 6.2831853);
                col *= 1.0 - _VhsScan.x * weight * scan;

                // Static grain, stronger in the tracking band.
                float grain = Hash(floor(warped * _ScreenParams.xy * 0.5) + frac(time * 37.0 + seed) * 100.0) - 0.5;
                col += grain * (_VhsTape.y * weight * 0.25 + band * 0.6) * max(luma, 0.15);
                col += band * 0.08;

                // Vignette.
                float2 v = warped * 2.0 - 1.0;
                col *= 1.0 - _VhsTape.w * weight * saturate(dot(v, v) * 0.5);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
