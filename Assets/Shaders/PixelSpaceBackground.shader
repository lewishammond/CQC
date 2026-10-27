// Palette-locked, pixel-snapped space backdrop. Every layer is evaluated on an integer
// "art pixel" grid in world XY (offset per layer for parallax), so it stays crisp and lines up
// with the pixel-art sprites. Colours only ever come from the material's palette swatches;
// gradients are done with 4x4 Bayer ordered dither instead of blending.
// Driven by CQC.Game.Background.SpaceBackground + SpaceBackgroundTheme.
Shader "CQC/PixelSpaceBackground"
{
    Properties
    {
        [Header(Grid)]
        _PixelSize ("Art Pixel Size (world units)", Float) = 0.08
        _Seed ("Seed", Float) = 1
        _Dimming ("Dimming (whole background)", Range(0, 1)) = 0
        _FeatureScale ("Feature Scale (zoom of clouds/band/galaxy)", Range(0.5, 8)) = 2.5

        [Header(Space)]
        _Space0 ("Space Deep", Color) = (0.035, 0.035, 0.059, 1)
        _Space1 ("Space Haze", Color) = (0.106, 0.102, 0.169, 1)
        _SpaceHaze ("Space Haze Amount", Range(0, 1)) = 0.35

        [Header(Nebula)]
        _Neb0 ("Nebula Ramp 0 (outer)", Color) = (0.196, 0.196, 0.4, 1)
        _Neb1 ("Nebula Ramp 1", Color) = (0.278, 0.149, 0.302, 1)
        _Neb2 ("Nebula Ramp 2", Color) = (0.541, 0.271, 0.463, 1)
        _Neb3 ("Nebula Ramp 3 (core)", Color) = (0.871, 0.506, 0.675, 1)
        _NebAccent0 ("Accent Ramp 1", Color) = (0.161, 0.376, 0.502, 1)
        _NebAccent1 ("Accent Ramp 2", Color) = (0.31, 0.655, 0.722, 1)
        _NebulaScale ("Nebula Scale", Float) = 0.012
        _NebulaCoverage ("Nebula Coverage", Range(0, 1)) = 0.5
        _NebulaWarp ("Nebula Warp", Range(0, 8)) = 3.5
        _NebulaRim ("Nebula Rim Light", Range(0, 8)) = 3
        _NebulaDither ("Nebula Dither Width", Range(0, 1.5)) = 0.7
        _AccentAmount ("Accent Amount", Range(0, 1)) = 0.35
        _DriftSpeed ("Drift Speed", Float) = 0.003
        _DriftFps ("Drift Step Rate (fps)", Float) = 6
        _NebulaParallax ("Nebula Parallax", Range(0, 1)) = 0.08

        [Header(Galactic Band)]
        _LaneEnabled ("Band Enabled", Float) = 1
        _Lane0 ("Band Glow", Color) = (0.106, 0.102, 0.169, 1)
        _Lane1 ("Band Core", Color) = (0.196, 0.196, 0.4, 1)
        _LaneDust ("Dust", Color) = (0.035, 0.035, 0.059, 1)
        _LaneAngle ("Band Angle (deg)", Float) = 28
        _LaneOffset ("Band Offset (art px)", Float) = 0
        _LaneWidth ("Band Width (art px)", Float) = 70
        _LaneDustAmount ("Dust Amount", Range(0, 1)) = 0.6
        _LaneStars ("Band Star Density", Range(0, 1)) = 0
        _LaneParallax ("Band Parallax", Range(0, 1)) = 0.03

        [Header(Galaxy)]
        _GalaxyEnabled ("Galaxy Enabled", Float) = 1
        _GalaxyArm ("Galaxy Arms", Color) = (0.278, 0.149, 0.302, 1)
        _GalaxyMid ("Galaxy Inner", Color) = (0.541, 0.271, 0.463, 1)
        _GalaxyCore ("Galaxy Core", Color) = (0.98, 0.89, 0.863, 1)
        _GalaxyPos ("Galaxy Position (art px, x y)", Vector) = (-150, 70, 0, 0)
        _GalaxySize ("Galaxy Radius (art px)", Float) = 26
        _GalaxyTilt ("Galaxy Tilt (0..1)", Range(0.15, 1)) = 0.45
        _GalaxyAngle ("Galaxy Angle (deg)", Float) = -25
        _GalaxyWind ("Galaxy Arm Wind", Float) = 2.6

        [Header(Stars)]
        _StarFar ("Far Star", Color) = (0.459, 0.459, 0.459, 1)
        _StarMid ("Mid Star", Color) = (0.78, 0.878, 0.89, 1)
        _StarTintA ("Star Tint A", Color) = (1, 0.737, 0.341, 1)
        _StarTintB ("Star Tint B", Color) = (0.514, 0.859, 0.808, 1)
        _StarHero ("Hero Star", Color) = (1, 1, 1, 1)
        _StarDensityFar ("Far Star Density", Range(0, 1)) = 0
        _StarDensityMid ("Mid Star Density", Range(0, 1)) = 0.35
        _StarDensityHero ("Hero Star Density", Range(0, 1)) = 0.25
        _TwinkleFps ("Twinkle Step Rate (fps)", Float) = 1.5
        _TwinkleAmount ("Twinkling Star Fraction", Range(0, 1)) = 0.12
        _HeroBloom ("Hero Core Bloom Boost", Range(1, 3)) = 1.35
        _StarParallax ("Star Parallax (far, mid, hero)", Vector) = (0.12, 0.2, 0.32, 0)

        [Header(Mid Layer Dust (3 layers far to near, per channel x y z))]
        _Dust0 ("Dust Far", Color) = (0.196, 0.196, 0.4, 1)
        _DustEdge0 ("Dust Far Lit Edge", Color) = (0.278, 0.149, 0.302, 1)
        _Dust1 ("Dust Mid", Color) = (0.192, 0.157, 0.212, 1)
        _DustEdge1 ("Dust Mid Lit Edge", Color) = (0.278, 0.149, 0.302, 1)
        _Dust2 ("Dust Near", Color) = (0.035, 0.035, 0.059, 1)
        _DustEdge2 ("Dust Near Lit Edge", Color) = (0.192, 0.157, 0.212, 1)
        _DustAmount ("Dust Amount (far, mid, near)", Vector) = (0.3, 0.28, 0.22, 0)
        _DustScale ("Dust Scale (far, mid, near)", Vector) = (0.009, 0.007, 0.005, 0)
        _DustParallax ("Dust Parallax (far, mid, near)", Vector) = (0.38, 0.52, 0.7, 0)

        [Header(Mid Layer Asteroids)]
        _RockEnabled ("Asteroids Enabled", Float) = 0
        _RockShadow ("Asteroid Shadow", Color) = (0.035, 0.035, 0.059, 1)
        _RockBase ("Asteroid Base", Color) = (0.192, 0.157, 0.212, 1)
        _RockLight ("Asteroid Lit", Color) = (0.569, 0.533, 0.569, 1)
        _RockDensity ("Asteroid Density", Range(0, 1)) = 0.14
        _RockSize ("Asteroid Radius Min/Max (art px)", Vector) = (3, 9, 0, 0)
        _RockSpinFps ("Asteroid Spin Steps/sec", Float) = 1
        _RockParallax ("Asteroid Parallax", Range(0, 1)) = 0.65

        // Arena edge: set per level by ArenaBounds through SpaceBackground.SetArena. Radius 0 = no edge.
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
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "PixelSpaceBackground"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelSize, _Seed, _FeatureScale, _Dimming;
                half4 _Space0, _Space1;
                float _SpaceHaze;
                half4 _Neb0, _Neb1, _Neb2, _Neb3, _NebAccent0, _NebAccent1;
                float _NebulaScale, _NebulaCoverage, _NebulaWarp, _NebulaRim, _NebulaDither, _AccentAmount;
                float _DriftSpeed, _DriftFps, _NebulaParallax;
                float _LaneEnabled;
                half4 _Lane0, _Lane1, _LaneDust;
                float _LaneAngle, _LaneOffset, _LaneWidth, _LaneDustAmount, _LaneStars, _LaneParallax;
                float _GalaxyEnabled;
                half4 _GalaxyArm, _GalaxyMid, _GalaxyCore;
                float4 _GalaxyPos;
                float _GalaxySize, _GalaxyTilt, _GalaxyAngle, _GalaxyWind;
                half4 _StarFar, _StarMid, _StarTintA, _StarTintB, _StarHero;
                float _StarDensityFar, _StarDensityMid, _StarDensityHero, _TwinkleFps, _TwinkleAmount, _HeroBloom;
                float4 _StarParallax;
                half4 _Dust0, _DustEdge0, _Dust1, _DustEdge1, _Dust2, _DustEdge2;
                float4 _DustAmount, _DustScale, _DustParallax;
                float _RockEnabled;
                half4 _RockShadow, _RockBase, _RockLight;
                float _RockDensity;
                float4 _RockSize;
                float _RockSpinFps, _RockParallax;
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

            // ---------- hashing & noise (all on integer art-pixel coords) ----------

            uint4 Pcg4(uint4 v)
            {
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
                v ^= v >> 16u;
                v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
                return v;
            }

            float4 Hash4(float2 cell, float salt)
            {
                uint4 v = uint4(asuint(int2(cell)), asuint(int(_Seed * 7919.0 + salt)), 0x9E3779B9u);
                return float4(Pcg4(v)) * (1.0 / 4294967295.0);
            }

            float Hash1(float2 cell, float salt) { return Hash4(cell, salt).x; }

            float ValueNoise(float2 x, float salt)
            {
                float2 i = floor(x);
                float2 f = x - i;
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash1(i, salt);
                float b = Hash1(i + float2(1, 0), salt);
                float c = Hash1(i + float2(0, 1), salt);
                float d = Hash1(i + float2(1, 1), salt);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Bigger features get extra octaves so they keep detail down to the art pixel.
            float Fbm(float2 x, float salt)
            {
                float sum = 0.0, amp = 0.5, norm = 0.0;
                // Rotate each octave to hide the lattice.
                const float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);
                int octaves = clamp(5 + (int)round(log2(max(_FeatureScale, 0.1))), 5, 8);
                [loop] for (int o = 0; o < octaves; o++) {
                    sum += amp * ValueNoise(x, salt + o * 17.0);
                    norm += amp;
                    x = mul(rot, x) * 2.03 + 11.7;
                    amp *= 0.5;
                }
                return sum / norm;
            }

            float Fbm3(float2 x, float salt)
            {
                float sum = 0.0, amp = 0.5, norm = 0.0;
                const float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);
                [unroll] for (int o = 0; o < 3; o++) {
                    sum += amp * ValueNoise(x, salt + o * 17.0);
                    norm += amp;
                    x = mul(rot, x) * 2.03 + 11.7;
                    amp *= 0.5;
                }
                return sum / norm;
            }

            static const uint kBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            // 4x4 Bayer threshold in [0,1), anchored to the art-pixel grid.
            float Bayer(float2 p)
            {
                uint2 q = uint2(int2(p) & 3);
                return (kBayer[q.y * 4 + q.x] + 0.5) / 16.0;
            }

            // Art-pixel coordinate of this fragment on a layer with the given parallax
            // (0 = locked to the camera / infinitely far, 1 = locked to the world).
            float2 LayerPixel(float2 worldXY, float parallax)
            {
                float2 sky = worldXY - _WorldSpaceCameraPos.xy * (1.0 - parallax);
                return floor(sky / _PixelSize);
            }

            float SteppedTime(float fps) { return floor(_Time.y * fps) / max(fps, 0.001); }

            // ---------- stars ----------

            // Twinkle state for one star: 0 steady, 1 dimmed, 2 flared (hero only).
            // Only _TwinkleAmount of stars twinkle; each blinks for one step every 5-10 steps.
            int TwinkleState(float4 h, bool allowFlare)
            {
                if (frac(h.w * 7.31 + h.y * 3.17) >= _TwinkleAmount) return 0;
                float period = 5.0 + floor(frac(h.z * 5.73) * 6.0);
                float step = fmod(floor(_Time.y * _TwinkleFps + h.y * period), period);
                if (step == 0.0) return 1;
                if (allowFlare && step == floor(period * 0.5)) return 2;
                return 0;
            }

            // Single-pixel star; false when there is none (or it twinkled out). `cellSize` in art pixels.
            bool FarOrMidStar(float2 p, float cellSize, float density, float salt, bool mid, out half3 col)
            {
                col = 0;
                float2 cell = floor(p / cellSize);
                float4 h = Hash4(cell, salt);
                if (h.x > density) return false;
                float2 sp = floor(h.yz * cellSize);
                if (any(p - cell * cellSize != sp)) return false;
                if (!mid) { col = _StarFar.rgb; return true; }
                col = h.w < 0.18 ? _StarTintA.rgb : (h.w < 0.32 ? _StarTintB.rgb : _StarMid.rgb);
                if (TwinkleState(h, false) == 1) return false;
                return true;
            }

            // Hand-pixelled hero stars: 3x3 plus, 5x5 long plus, or diamond; occasional stepped twinkle.
            bool HeroStar(float2 p, float cellSize, float density, float salt, out half3 col)
            {
                col = 0;
                float2 cell = floor(p / cellSize);
                float4 h = Hash4(cell, salt);
                if (h.x > density) return false;
                float2 sp = floor(h.yz * (cellSize - 6.0)) + 3.0;
                float2 d = p - cell * cellSize - sp;
                float2 ad = abs(d);
                if (ad.x > 2.5 || ad.y > 2.5) return false;

                int state = TwinkleState(h, true);
                int dim = state == 1 ? 1 : 0;
                bool flare = state == 2;
                float shape = floor(h.w * 3.0);               // 0 plus, 1 long plus, 2 diamond
                float armLen = shape == 1.0 ? 2.0 : 1.0;
                if (flare) armLen += 1.0;
                armLen = max(armLen - dim, 0.0);

                half3 tint = h.w < 0.33 ? _StarTintA.rgb : (h.w < 0.5 ? _StarTintB.rgb : _StarMid.rgb);
                bool centre = ad.x == 0 && ad.y == 0;
                if (centre) {
                    col = dim >= 2 ? _StarFar.rgb : dim == 1 ? _StarMid.rgb : _StarHero.rgb * _HeroBloom;
                    return true;
                }
                if (dim >= 2) return false;

                bool onAxis = (ad.x == 0 || ad.y == 0);
                float r = ad.x + ad.y;
                if (shape == 2.0 && dim == 0) {
                    // Diamond: centre + 4 axis neighbours in tint, diagonals dim, tips on flare.
                    if (ad.x == 1 && ad.y == 1) { col = _StarFar.rgb; return true; }
                    if (onAxis && r <= 1.0) { col = tint; return true; }
                    if (onAxis && r <= 2.0 && flare) { col = _StarFar.rgb; return true; }
                    return false;
                }
                if (onAxis && r <= 1.0 && armLen >= 1.0) { col = flare ? _StarMid.rgb : tint; return true; }
                if (onAxis && r <= armLen) { col = (r == armLen && armLen > 1.0) ? _StarFar.rgb : tint; return true; }
                return false;
            }

            float2 Rotate(float2 v, float deg)
            {
                float s, c; sincos(radians(deg), s, c);
                return float2(c * v.x - s * v.y, s * v.x + c * v.y);
            }

            // ---------- arena edge ----------

            // Where the camera ray through this sky pixel crosses the gameplay plane (the arena centre's Z), in xy,
            // and how much nearer that plane is (z). The sky sits behind gameplay, so with a perspective camera its own
            // XY would draw the ring shrunk and far away; scaling the art pixel by z keeps the ring's pixels the size
            // of the sky's on screen.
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
            // pulses. The tinted sky starts right at the tape's outer border. Near ships the tape fills in and blooms.
            void ArenaEdge(float2 world, float pixelSize, inout half3 col)
            {
                float2 p = floor(world / pixelSize);
                float2 fromCentre = (p + 0.5) * pixelSize - _ArenaCenter.xy;
                float pastPx = (length(fromCentre) - _ArenaRadius) / pixelSize;
                float widthPx = _ArenaShape.x;
                float b = Bayer(p);

                if (pastPx < 0.0) return;
                if (pastPx >= widthPx) {
                    float fade = _ArenaOutside.y > 0.0 ? saturate((pastPx - widthPx) * pixelSize / _ArenaOutside.y) : 1.0;
                    if (b < _ArenaOutside.x * fade) col = _ArenaOutsideTint.rgb;
                    return;
                }

                // Whole number of stripes around the ring so there's no seam where atan2 wraps.
                float stripes = max(1.0, round(6.2831853 * _ArenaRadius / (pixelSize * max(_ArenaShape.y, 2.0))));
                float along = atan2(fromCentre.y, fromCentre.x) * (1.0 / 6.2831853) * stripes;
                bool border = pastPx < 1.0 || pastPx >= widthPx - 1.0;
                bool stripe = border || frac(along + pastPx / max(_ArenaShape.y, 2.0)) < 0.5;
                if (!stripe) { col = _ArenaOutsideTint.rgb; return; }

                float near = 0.0;
                int count = (int)_ArenaShipCount;
                for (int i = 0; i < 8; i++) {
                    if (i >= count) break;
                    float d = distance(_ArenaShips[i].xy, world);
                    near = max(near, saturate(1.0 - d / max(_ArenaShape.w, 0.01)));
                }
                float alpha = saturate(_ArenaShape.z + near * (1.0 - _ArenaShape.z));
                if (b >= alpha) { col = _ArenaOutsideTint.rgb; return; }
                col = near > 0.5 + (b - 0.5) * 0.3 ? _ArenaEdgeNear.rgb : _ArenaEdge.rgb;
                float pulse = 0.5 + 0.5 * sin(_Time.y * 6.2831853 * 1.25);
                col *= lerp(1.0, _ArenaOutside.z, near) * (1.0 + _ArenaOutside.w * pulse);   // HDR: blooms near ships, and pulses
            }

            // ---------- mid layer ----------

            // One layer of dust wisps between the far sky and gameplay: solid cores, dithered
            // see-through fringes, and a lit edge facing the top-left light. An amount of 0 skips it.
            void DustLayer(float2 world, float invFs, float parallax, float scale, float amount, float salt,
                           half3 dustCol, half3 edgeCol, inout half3 col)
            {
                if (amount <= 0.0) return;
                float2 p = LayerPixel(world, parallax);
                float2 q = p * scale * invFs;
                float2 warp = float2(Fbm3(q * 0.7 + 7.0, salt + 1.0), Fbm3(q * 0.7 + 3.0, salt + 2.0)) - 0.5;
                float2 wq = q + warp * 1.6;
                float n = Fbm(wq, salt + 3.0);
                float d = saturate((n - (1.0 - amount)) / amount);
                if (d <= 0.0) return;
                // Offset the dither per layer so stacked fringes don't line up into one pattern.
                float b = Bayer(p + salt);
                bool core = d > 0.5 + (b - 0.5) * 0.25;
                // Fringe: an ordered-dither coverage that thins out towards the edge.
                bool fringe = !core && d > 0.12 && b < (d - 0.12) / 0.38 * 0.75;
                if (!core && !fringe) return;
                if (core) {
                    float nLight = Fbm(wq + float2(-0.05, 0.05), salt + 3.0);
                    col = (n - nLight) * 40.0 > 0.6 + (b - 0.5) * 0.4 ? edgeCol : dustCol;
                } else {
                    col = dustCol;
                }
            }

            // Sparse pixel asteroids: lumpy silhouettes with 3-band lighting from the top-left,
            // a lit rim, and slow stepped spin of their surface detail.
            bool Asteroid(float2 world, inout half3 col)
            {
                float2 p = LayerPixel(world, _RockParallax);
                const float cellSize = 96.0;
                float2 cell = floor(p / cellSize);
                float4 h = Hash4(cell, 91.0);
                if (h.x > _RockDensity) return false;
                float rMax = max(_RockSize.y, _RockSize.x);
                float margin = ceil(rMax * 1.5) + 1.0;
                float radius = lerp(_RockSize.x, rMax, h.w * h.w);
                float2 centre = cell * cellSize + margin + floor(h.yz * (cellSize - 2.0 * margin));
                float2 d = p - centre + 0.5;
                float dist = length(d) / max(radius, 1.0);
                if (dist > 1.5) return false;

                float spin = floor(_Time.y * _RockSpinFps) * 0.12 * (h.y < 0.5 ? -1.0 : 1.0) + h.z * 6.28;
                float2 rd = Rotate(d, degrees(spin)) / max(radius, 1.0);
                float lump = ValueNoise(rd * 1.8 + h.xy * 37.0, 92.0);
                float edge = dist - (lump - 0.5) * 0.55;
                if (edge > 1.0) return false;

                float z = sqrt(saturate(1.0 - edge * edge));
                float3 nrm = normalize(float3(d / max(radius, 1.0), z));
                float lit = dot(nrm, normalize(float3(-0.6, 0.6, 0.55)));
                lit += (ValueNoise(rd * 4.5 + 13.0, 93.0) - 0.5) * 0.6; // craters / grit
                float b = Bayer(p);
                if (edge > 0.82 && lit > 0.25) col = _RockLight.rgb;          // rim
                else if (lit > 0.62 + (b - 0.5) * 0.2) col = _RockLight.rgb;
                else if (lit > 0.1 + (b - 0.5) * 0.25) col = _RockBase.rgb;
                else col = _RockShadow.rgb;
                return true;
            }

            // ---------- galaxy & band ----------


            half4 Frag(Varyings input) : SV_Target
            {
                float2 world = input.positionWS.xy;
                float drift = SteppedTime(_DriftFps) * _DriftSpeed;
                // Feature scale zooms the structures (clouds, band, galaxy) without touching the
                // art-pixel size, dither or stars, so large maps get big formations that stay crisp.
                float fs = max(_FeatureScale, 0.1);
                float invFs = 1.0 / fs;

                // ---- 1. base space: two darkest swatches, dithered haze ----
                float2 pBase = LayerPixel(world, _LaneParallax * 0.5);
                float haze = Fbm3(pBase * 0.004 * invFs, 3.0);
                half3 col = (haze * _SpaceHaze * 1.6 > Bayer(pBase) + 0.25) ? _Space1.rgb : _Space0.rgb;

                // ---- 2. galactic band + dust lane + spiral galaxy ----
                float2 pLane = LayerPixel(world, _LaneParallax);
                float laneMask = 0.0;   // how "inside the band" this pixel is, 0..1
                bool dust = false;
                if (_LaneEnabled > 0.5) {
                    float2 lp = Rotate(pLane, -_LaneAngle) * invFs;
                    float wobble = (Fbm3(float2(lp.x * 0.006, 0.0), 21.0) - 0.5) * _LaneWidth * 1.4;
                    float y = (lp.y - _LaneOffset - wobble) / max(_LaneWidth, 1.0);
                    float clump = Fbm(lp * float2(0.012, 0.03), 23.0);
                    laneMask = saturate(exp(-y * y * 2.2) * (0.55 + clump * 0.9));
                    float b = Bayer(pLane);
                    if (laneMask > 0.62 + (b - 0.5) * 0.18) col = _Lane1.rgb;
                    else if (laneMask > 0.32 + (b - 0.5) * 0.3) col = _Lane0.rgb;

                    // Dust ribbon slightly off-centre, torn by noise.
                    float dy = (y + 0.18 + (Fbm3(lp * 0.02, 29.0) - 0.5) * 0.5);
                    float dustN = Fbm(lp * float2(0.02, 0.05), 31.0);
                    float dustMask = exp(-dy * dy * 14.0) * (0.3 + dustN * 1.2) * _LaneDustAmount;
                    dust = dustMask > 0.42 + (b - 0.5) * 0.12;
                    if (dust) col = _LaneDust.rgb;
                }

                if (_GalaxyEnabled > 0.5) {
                    float2 g = Rotate(pLane - _GalaxyPos.xy, -_GalaxyAngle) * rsqrt(fs); // distant: grows gently
                    g.y /= _GalaxyTilt;
                    float r = length(g) / max(_GalaxySize, 1.0);
                    if (r < 1.6) {
                        float theta = atan2(g.y, g.x);
                        float arms = 0.5 + 0.5 * cos(2.0 * (theta - log(max(r, 0.02)) * _GalaxyWind));
                        float grit = ValueNoise(g * 0.35 * sqrt(fs), 37.0);
                        float body = exp(-r * 2.4) * (0.35 + 0.65 * arms) * (0.75 + 0.5 * grit);
                        float core = exp(-r * r * 60.0);
                        float v = body * 1.6 + core * 2.0;
                        float b = Bayer(pLane);
                        if (v > 1.25 + (b - 0.5) * 0.25) col = _GalaxyCore.rgb;
                        else if (v > 0.55 + (b - 0.5) * 0.25) col = _GalaxyMid.rgb;
                        else if (v > 0.2 + (b - 0.5) * 0.18) col = _GalaxyArm.rgb;
                        laneMask = max(laneMask, saturate(1.0 - r));
                    }
                }

                // Band micro-stars (dense, single pixel, hidden by dust).
                half3 starCol;
                if (!dust && laneMask > 0.2 &&
                    FarOrMidStar(pLane, 3.0, _LaneStars * laneMask * 0.5, 41.0, false, starCol))
                    col = starCol;

                // ---- 3. nebula: domain-warped fBm, banded, dithered, rim-lit ----
                float2 pNeb = LayerPixel(world, _NebulaParallax);
                float2 q = pNeb * _NebulaScale * invFs;
                float2 w1 = float2(Fbm3(q + float2(0.0, 0.0) + drift, 51.0),
                                   Fbm3(q + float2(5.2, 1.3) - drift * 0.7, 52.0));
                float2 w2 = float2(Fbm3(q + 2.5 * w1 + float2(1.7, 9.2) + drift * 0.4, 53.0),
                                   Fbm3(q + 2.5 * w1 + float2(8.3, 2.8), 54.0));
                float2 warped = q + _NebulaWarp * (w2 - 0.5);
                float n = Fbm(warped, 55.0);
                // Rim light from the top-left: compare against a sample nudged towards the light.
                float nLight = Fbm(warped + float2(-0.06, 0.06) * min(invFs * 2.0, 1.0), 55.0);
                float cluster = smoothstep(0.22, 0.6, Fbm3(q * 0.3 + 91.0, 56.0));
                float density = saturate((n - (1.0 - _NebulaCoverage)) / max(_NebulaCoverage, 0.01)) * cluster;
                float lit = (n - nLight) * _NebulaRim * 10.0;
                float level = density * 4.0 * (1.0 + lit * 0.35) + lit * density;
                level += (Bayer(pNeb) - 0.5) * _NebulaDither;
                int band = (int)clamp(floor(level), 0.0, 4.0);
                if (band > 0) {
                    float accent = Fbm3(q * 1.6 + w1 * 2.0 + 133.0, 57.0);
                    bool useAccent = accent > 1.0 - _AccentAmount * 0.6 + (Bayer(pNeb + 2.0) - 0.5) * 0.08;
                    half3 nebCol = band == 1 ? _Neb0.rgb : band == 2 ? _Neb1.rgb : band == 3 ? _Neb2.rgb : _Neb3.rgb;
                    if (useAccent && band == 2) nebCol = _NebAccent0.rgb;
                    if (useAccent && band >= 3) nebCol = _NebAccent1.rgb;
                    col = nebCol;
                }

                // ---- 4. star layers (front of everything; denser inside nebula) ----
                float inCloud = saturate(density * 1.5);
                float2 pFar = LayerPixel(world, _StarParallax.x);
                if (!dust && FarOrMidStar(pFar, 7.0, _StarDensityFar * (0.6 + inCloud * 0.8), 61.0, false, starCol))
                    col = (band >= 3) ? _StarMid.rgb : starCol;
                float2 pMid = LayerPixel(world, _StarParallax.y);
                if (FarOrMidStar(pMid, 13.0, _StarDensityMid * (0.8 + inCloud * 0.6), 62.0, true, starCol))
                    col = starCol;
                float2 pHero = LayerPixel(world, _StarParallax.z);
                if (HeroStar(pHero, 40.0, _StarDensityHero * (0.7 + inCloud), 63.0, starCol))
                    col = starCol;

                // ---- 5. mid layer: three dust layers far to near, then optional asteroids ----
                DustLayer(world, invFs, _DustParallax.x, _DustScale.x, _DustAmount.x, 80.0, _Dust0.rgb, _DustEdge0.rgb, col);
                DustLayer(world, invFs, _DustParallax.y, _DustScale.y, _DustAmount.y, 180.0, _Dust1.rgb, _DustEdge1.rgb, col);
                DustLayer(world, invFs, _DustParallax.z, _DustScale.z, _DustAmount.z, 280.0, _Dust2.rgb, _DustEdge2.rgb, col);
                if (_RockEnabled > 0.5) Asteroid(world, col);

                // ---- 6. arena edge (gameplay plane, over everything) ----
                if (_ArenaRadius > 0.0) {
                    float3 gameplay = GameplayPlane(input.positionWS);
                    ArenaEdge(gameplay.xy, _PixelSize * gameplay.z, col);
                }

                // Uniform darkening so the sky can sit further back behind gameplay.
                return half4(col * (1.0 - saturate(_Dimming)), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
