// A power-up's hologram, drawn on a quad inside its buoy by PowerUpBuoyView: a dashed circle around the effect's icon
// (or, while recharging, a countdown arc in the icon's place), with CRT scanlines, a rolling band, flicker and row glitches. _PowerOn runs the old-TV switch: 1 is
// fully on, falling to 0.5 squashes it to a bright horizontal line, and on to 0 shrinks the line to a dot and out.
// Additive, so it glows under bloom. Colour is only ever _Tint (a palette swatch); ghosts are offset copies, not an
// RGB split, so nothing leaves the palette.
Shader "CQC/PowerUp/Hologram"
{
    Properties
    {
        [NoScaleOffset] _IconTex ("Icon (alpha mask)", 2D) = "white" {}
        _Tint ("Tint", Color) = (0.51, 0.86, 0.81, 1)
        _Emission ("Emission (HDR multiplier)", Float) = 3
        _PowerOn ("Power On", Range(0, 1)) = 1
        _Glitch ("Glitch", Range(0, 1)) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _Dim ("Frame Alpha", Range(0, 1)) = 1
        _IconAlpha ("Icon Alpha", Range(0, 1)) = 1
        _Recharge ("Recharge Progress", Range(0, 1)) = 0
        _RechargeAlpha ("Recharge Arc Alpha", Range(0, 1)) = 0

        [Header(Layout)]
        _FrameRadius ("Frame Radius (quad = 0.5)", Range(0.1, 0.5)) = 0.44
        _FrameWidth ("Frame Half-Width", Range(0.002, 0.05)) = 0.018
        _DashCount ("Dash Count", Float) = 16
        _DashFill ("Dash Fill", Range(0.1, 1)) = 0.6
        _DashSpin ("Dash Crawl Speed", Float) = 0.04
        _IconScale ("Icon Size (quad = 1)", Range(0.1, 1)) = 0.5
        _PanelAlpha ("Panel Fill Alpha", Range(0, 0.3)) = 0.02
        _ArcRadius ("Recharge Arc Radius (quad = 0.5)", Range(0.05, 0.45)) = 0.2
        _ArcWidth ("Recharge Arc Half-Width", Range(0.005, 0.08)) = 0.03
        _ArcTrack ("Recharge Track Alpha", Range(0, 1)) = 0.2

        [Header(CRT)]
        _ScanlineCount ("Scanlines", Float) = 34
        _ScanlineStrength ("Scanline Strength", Range(0, 1)) = 0.45
        _ScanlineSpeed ("Scanline Scroll", Float) = 1.5
        _BandSpeed ("Rolling Band Speed", Float) = 0.35
        _BandStrength ("Rolling Band Strength", Range(0, 1)) = 0.35
        _Flicker ("Flicker", Range(0, 1)) = 0.12
        _GhostOffset ("Ghost Offset", Range(0, 0.1)) = 0.02
        _GhostAlpha ("Ghost Alpha", Range(0, 1)) = 0.3
        _CollapseBoost ("Collapsed Line Brightness", Float) = 1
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

            TEXTURE2D(_IconTex);
            SAMPLER(sampler_IconTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Emission;
                float _PowerOn;
                float _Glitch;
                float _Flash;
                float _Dim;
                float _IconAlpha;
                float _Recharge;
                float _RechargeAlpha;
                float _FrameRadius;
                float _FrameWidth;
                float _DashCount;
                float _DashFill;
                float _DashSpin;
                float _IconScale;
                float _PanelAlpha;
                float _ArcRadius;
                float _ArcWidth;
                float _ArcTrack;
                float _ScanlineCount;
                float _ScanlineStrength;
                float _ScanlineSpeed;
                float _BandSpeed;
                float _BandStrength;
                float _Flicker;
                float _GhostOffset;
                float _GhostAlpha;
                float _CollapseBoost;
            CBUFFER_END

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

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float IconMask(float2 c)
            {
                float2 uv = c / _IconScale + 0.5;
                float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                return SAMPLE_TEXTURE2D(_IconTex, sampler_IconTex, saturate(uv)).a * inside;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;

                // CRT switch: squash vertically to a line first, then shrink the line to a dot.
                float power = saturate(_PowerOn);
                float scaleY = lerp(0.012, 1.0, smoothstep(0.5, 1.0, power));
                float scaleX = smoothstep(0.0, 0.5, power);
                float2 c = input.uv - 0.5;
                c.x /= max(scaleX, 1e-4);
                c.y /= scaleY;
                // Everything stays inside the circle, so the squashed picture is a lens-shaped line, never the quad.
                float screenEdge = _FrameRadius + _FrameWidth * 2.0;
                float screenDist = length(c);
                float screenAa = max(fwidth(screenDist), 1e-4);
                float onScreen = 1.0 - smoothstep(screenEdge - screenAa, screenEdge + screenAa, screenDist);
                clip(onScreen - 1e-3);

                // Row glitch: a few rows jump sideways for a frame or two.
                float row = floor((c.y + 0.5) * 24.0);
                float rowHit = step(1.0 - _Glitch * 0.6, Hash(float2(row * 3.1, floor(t * 14.0))));
                c.x += (Hash(float2(row, floor(t * 30.0))) - 0.5) * 0.3 * _Glitch * rowHit;

                // Dashed circle frame; dashes crawl slowly around it.
                float r = length(c);
                float d = r - _FrameRadius;
                float aa = max(fwidth(d), 1e-4);
                float frame = 1.0 - smoothstep(_FrameWidth - aa, _FrameWidth + aa, abs(d));
                float around = atan2(c.y, c.x) / 6.2831853 + 0.5;
                float dashPhase = frac(around * _DashCount + t * _DashSpin * _DashCount);
                float dashAa = max(fwidth(around * _DashCount), 1e-4);
                frame *= smoothstep(_DashFill + dashAa, _DashFill - dashAa, dashPhase);

                float panel = (1.0 - smoothstep(-aa, aa, d)) * _PanelAlpha;

                // Icon plus two faint offset ghosts that widen while glitching.
                float ghost = _GhostOffset * (1.0 + _Glitch * 4.0);
                float icon = IconMask(c);
                icon += _GhostAlpha * (IconMask(c + float2(ghost, 0.0)) + IconMask(c - float2(ghost, 0.0))) * 0.5;
                icon *= _IconAlpha;

                // Recharge countdown where the icon sits: fills clockwise from the top over a faint track.
                float clockwise = frac(0.25 - atan2(c.y, c.x) / 6.2831853);
                float arcAa = max(fwidth(r), 1e-4);
                float arcBand = 1.0 - smoothstep(_ArcWidth - arcAa, _ArcWidth + arcAa, abs(r - _ArcRadius));
                float arc = arcBand * max(step(clockwise, _Recharge), _ArcTrack) * _RechargeAlpha;

                float alpha = (frame + panel) * _Dim + icon + arc;

                // Scanlines, a slow bright band rolling down, and flicker.
                float scan = 1.0 - _ScanlineStrength * (0.5 + 0.5 * sin((c.y + 0.5) * _ScanlineCount * 6.2831853 + t * _ScanlineSpeed));
                float bandY = frac(-t * _BandSpeed);
                float bandDist = abs((c.y + 0.5) - bandY);
                float band = 1.0 + _BandStrength * exp(-bandDist * bandDist * 400.0);
                float flicker = 1.0 - _Flicker * Hash(float2(floor(t * 20.0), 7.0));
                alpha *= scan * band * flicker;

                // While squashed the whole picture becomes one solid, over-bright line.
                float collapse = 1.0 - scaleY;
                alpha = lerp(alpha, 1.0, collapse * collapse) * onScreen;
                float brightness = _Emission * (1.0 + _Flash * 2.0) * (1.0 + collapse * _CollapseBoost);

                return half4(_Tint.rgb * brightness, saturate(alpha) * _Tint.a);
            }
            ENDHLSL
        }
    }
}
