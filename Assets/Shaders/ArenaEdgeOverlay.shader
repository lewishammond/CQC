Shader "CQC/ArenaEdgeOverlay"
{
    // The arena's edge drawn over gameplay: a pixel-snapped band of hazard tape laid just outside the radius (its
    // inner edge is the kill line), with everything beyond it dithered towards a dark tint. Drawn on the background
    // plane's mesh by a second renderer sorted above ships and props; every value comes from SpaceBackground's
    // property block, so it always matches the sky's art-pixel grid and dimming. Radius 0 = draws nothing.
    Properties
    {
        [HideInInspector] _PixelSize ("Art Pixel Size (world units)", Float) = 0.08
        [HideInInspector] _Dimming ("Dimming", Range(0, 1)) = 0
        [HideInInspector] _ArenaCenter ("Arena Centre", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ArenaRadius ("Arena Radius", Float) = 0
        [HideInInspector] _ArenaEdge ("Arena Edge", Color) = (0.31, 0.655, 0.722, 1)
        [HideInInspector] _ArenaEdgeNear ("Arena Edge Near Ship", Color) = (0.514, 0.859, 0.808, 1)
        [HideInInspector] _ArenaOutsideTint ("Arena Outside Tint", Color) = (0.035, 0.035, 0.059, 1)
        [HideInInspector] _ArenaShape ("Arena Edge Width px / Stripe px / Base Alpha / Proximity Range", Vector) = (16, 16, 0.9, 18)
        [HideInInspector] _ArenaOutside ("Arena Outside Dim / Fade / Near Glow / Pulse", Vector) = (0.55, 0, 2.5, 0.6)
        [HideInInspector] _ArenaShipCount ("Arena Ship Count", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ArenaEdgeOverlay"
            // The plane sits behind gameplay, so ignore depth; dithered pixels are either fully drawn or clipped.
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelSize, _Dimming;
                float4 _ArenaCenter;
                float _ArenaRadius;
                half4 _ArenaEdge, _ArenaEdgeNear, _ArenaOutsideTint;
                float4 _ArenaShape, _ArenaOutside;
                float _ArenaShipCount;
            CBUFFER_END

            // Ship positions (xy) the arena edge brightens near; set from script, so kept out of the material.
            float4 _ArenaShips[8];

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            static const uint kBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            // 4x4 Bayer threshold in [0,1), anchored to the art-pixel grid.
            float Bayer(float2 p)
            {
                uint2 q = uint2(int2(p) & 3);
                return (kBayer[q.y * 4 + q.x] + 0.5) / 16.0;
            }

            // Where the camera ray through this plane pixel crosses the gameplay plane (the arena centre's Z), in xy,
            // and how much nearer that plane is (z). The plane sits behind gameplay, so with a perspective camera its
            // own XY would draw the ring shrunk and far away; scaling the art pixel by z keeps the ring's pixels the
            // size of the sky's on screen.
            float3 GameplayPlane(float3 positionWS)
            {
                if (unity_OrthoParams.w > 0.5)
                    return float3(positionWS.xy, 1.0);

                float3 ray = positionWS - _WorldSpaceCameraPos;
                if (abs(ray.z) < 1e-5)
                    return float3(positionWS.xy, 1.0);

                float t = (_ArenaCenter.z - _WorldSpaceCameraPos.z) / ray.z;
                return float3(_WorldSpaceCameraPos.xy + ray.xy * t, t);
            }

            // Locked to the gameplay plane (no parallax) so the ring sits exactly where ships self-destruct.
            // The ring is hazard tape laid just outside the radius: its inner edge is the kill line, diagonal
            // stripes alternate the edge colour with the outside tint between solid edge-colour borders, and it
            // pulses. The tint starts right at the tape's outer border. Near ships the tape fills in and blooms.
            // Returns false where nothing is drawn (inside the arena, or an untinted dither pixel outside it).
            bool ArenaEdge(float2 world, float pixelSize, out half3 col)
            {
                col = _ArenaOutsideTint.rgb;
                float2 p = floor(world / pixelSize);
                float2 fromCentre = (p + 0.5) * pixelSize - _ArenaCenter.xy;
                float pastPx = (length(fromCentre) - _ArenaRadius) / pixelSize;
                float widthPx = _ArenaShape.x;
                float b = Bayer(p);

                if (pastPx < 0.0) return false;
                if (pastPx >= widthPx) {
                    float fade = _ArenaOutside.y > 0.0 ? saturate((pastPx - widthPx) * pixelSize / _ArenaOutside.y) : 1.0;
                    return b < _ArenaOutside.x * fade;
                }

                // Whole number of stripes around the ring so there's no seam where atan2 wraps.
                float stripes = max(1.0, round(6.2831853 * _ArenaRadius / (pixelSize * max(_ArenaShape.y, 2.0))));
                float along = atan2(fromCentre.y, fromCentre.x) * (1.0 / 6.2831853) * stripes;
                bool border = pastPx < 1.0 || pastPx >= widthPx - 1.0;
                bool stripe = border || frac(along + pastPx / max(_ArenaShape.y, 2.0)) < 0.5;
                if (!stripe) return true;

                float near = 0.0;
                int count = (int)_ArenaShipCount;
                for (int i = 0; i < 8; i++) {
                    if (i >= count) break;
                    float d = distance(_ArenaShips[i].xy, world);
                    near = max(near, saturate(1.0 - d / max(_ArenaShape.w, 0.01)));
                }
                float alpha = saturate(_ArenaShape.z + near * (1.0 - _ArenaShape.z));
                if (b >= alpha) return true;
                col = near > 0.5 + (b - 0.5) * 0.3 ? _ArenaEdgeNear.rgb : _ArenaEdge.rgb;
                float pulse = 0.5 + 0.5 * sin(_Time.y * 6.2831853 * 1.25);
                col *= lerp(1.0, _ArenaOutside.z, near) * (1.0 + _ArenaOutside.w * pulse);   // HDR: blooms near ships, and pulses
                return true;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_ArenaRadius <= 0.0) discard;

                float3 gameplay = GameplayPlane(input.positionWS);
                half3 col;
                if (!ArenaEdge(gameplay.xy, _PixelSize * gameplay.z, col)) discard;

                // Same uniform darkening as the sky, so the edge and tint keep their look against it.
                return half4(col * (1.0 - saturate(_Dimming)), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
