#ifndef PIXEL_HEIGHT_LIGHTING_INCLUDED
#define PIXEL_HEIGHT_LIGHTING_INCLUDED

// The Sprite Custom Lit target does not include LightingUtility.hlsl, which normally declares these.
#if !defined(SHADERGRAPH_PREVIEW)
    #if USE_SHAPE_LIGHT_TYPE_0
    half2 _ShapeLightBlendFactors0;
    #endif
    #if USE_SHAPE_LIGHT_TYPE_1
    half2 _ShapeLightBlendFactors1;
    #endif
    #if USE_SHAPE_LIGHT_TYPE_2
    half2 _ShapeLightBlendFactors2;
    #endif
    #if USE_SHAPE_LIGHT_TYPE_3
    half2 _ShapeLightBlendFactors3;
    #endif
#endif

// The 2D SRP Batcher rejects _TexelSize material properties, so the size comes from the texture itself.
float2 TexelCount(UnityTexture2D source)
{
    uint width;
    uint height;
    source.tex.GetDimensions(width, height);
    return float2(width, height);
}

float PixelHeightAt(UnityTexture2D heightMap, float2 uv, float2 texelSize, float x, float y)
{
    return SAMPLE_TEXTURE2D(heightMap.tex, heightMap.samplerstate, uv + float2(x, y) * texelSize).r;
}

// Slope from a wide, weighted kernel (two texels out, three rows/columns, 1-2-1). The height map is 8-bit, so at the
// high strengths large sprites need a single-texel difference flips between quantization steps and the lighting
// speckles; averaging over the kernel keeps the slope smooth. Scaled to match a two-texel central difference.
float3 PixelHeightNormalTS(UnityTexture2D heightMap, float2 uv, float strength)
{
    float2 texelSize = 1 / TexelCount(heightMap);
    float slopeX = 0;
    float slopeY = 0;
    [unroll]
    for (int i = -1; i <= 1; i++)
    {
        float weight = i == 0 ? 2 : 1;
        slopeX += weight * (PixelHeightAt(heightMap, uv, texelSize, -2, i) - PixelHeightAt(heightMap, uv, texelSize, 2, i));
        slopeY += weight * (PixelHeightAt(heightMap, uv, texelSize, i, -2) - PixelHeightAt(heightMap, uv, texelSize, i, 2));
    }
    // Weights sum to 4 and the span is four texels, half of which matches the original two-texel difference.
    slopeX *= 0.125;
    slopeY *= 0.125;
    return normalize(float3(slopeX * strength, slopeY * strength, 1));
}

// Moves the screen position to the centre of the art texel, so one art pixel reads one light value.
float2 SnapScreenToTexelCentre(float2 uv, float2 snappedUV, float2 screenUV)
{
    float2 uvDx = ddx(uv);
    float2 uvDy = ddy(uv);
    float det = uvDx.x * uvDy.y - uvDy.x * uvDx.y;
    if (abs(det) < 1e-12)
        return screenUV;

    float2 deltaUV = snappedUV - uv;
    float stepsX = (deltaUV.x * uvDy.y - uvDy.x * deltaUV.y) / det;
    float stepsY = (uvDx.x * deltaUV.y - deltaUV.x * uvDx.y) / det;
    return screenUV + ddx(screenUV) * stepsX + ddy(screenUV) * stepsY;
}

// Self-shadowing. HeightShadowLights2D uploads each camera's nearest point lights in world space; the shader projects
// them with the current camera's matrices, so split-screen views need no per-camera CPU maths.
#define HEIGHT_SHADOW_MAX_LIGHTS 16
#define HEIGHT_SHADOW_MAX_CAMERAS 4
#define HEIGHT_SHADOW_MAX_STEPS 32
// A plain array rather than a StructuredBuffer: unset it reads as zero, so the material still draws without the component.
// Per Point light: (world position, brightness), (outer radius, normal map distance, cos half outer angle,
// cos half inner angle), (spot direction xy, 0, 0). Full 360° lights store cone values below -1 so the cone never cuts.
float4 _HeightShadowLightBuffer[HEIGHT_SHADOW_MAX_CAMERAS * HEIGHT_SHADOW_MAX_LIGHTS * 3];
float4 _HeightShadowCamera;                        // x: first buffer entry for this camera, y: light count
float4 _HeightShadowParams;                        // z: penumbra (texels), w: strength
float4 _HeightShadowAmbient;                       // rgb: global light colour * intensity, never shadowed
float4 _KeyColour;                                 // per renderer (MaterialPropertyBlock): replaces pure magenta albedo when a > 0
float4 _HeightShadowCavity;                        // x: strength, y: radius (texels), z: depth for full darkening (texels)
float _HeightLitMinLight;                          // per renderer (MaterialPropertyBlock): light floor 0-1, unset reads 0

float HeightTexelZ(UnityTexture2D heightMap, float2 uv, float strength)
{
    // The normal uses a two-texel central difference scaled by strength, so the implied surface rises 2 * strength texels.
    return SAMPLE_TEXTURE2D_LOD(heightMap.tex, heightMap.samplerstate, uv, 0).r * 2 * strength;
}

// How far this texel sits below its neighbours' average. Planes and even slopes score zero, so only true hollows
// (grooves, craters) darken, whichever side the light comes from.
float HeightCavity(UnityTexture2D heightMap, float2 snappedUV, float2 texelCount, float strength)
{
    if (_HeightShadowCavity.x <= 0)
        return 1;

    float radius = max(_HeightShadowCavity.y, 1);
    float2 step = radius / texelCount;
    float sum = 0;
    sum += HeightTexelZ(heightMap, snappedUV + float2( step.x, 0), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2(-step.x, 0), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2(0,  step.y), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2(0, -step.y), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2( step.x,  step.y), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2(-step.x,  step.y), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2( step.x, -step.y), strength);
    sum += HeightTexelZ(heightMap, snappedUV + float2(-step.x, -step.y), strength);
    float depth = sum / 8 - HeightTexelZ(heightMap, snappedUV, strength);
    return 1 - saturate(depth / max(_HeightShadowCavity.z, 1e-3)) * _HeightShadowCavity.x;
}

// Walks the height map from this texel towards the light; terrain rising above the ray blocks it.
float MarchHeightShadow(UnityTexture2D heightMap, float2 snappedUV, float2 texelCount, float3 toLight, float surfaceZ, float strength)
{
    float horizontal = length(toLight.xy);
    if (horizontal < 1e-4)
        return 1;

    float2 dir = toLight.xy / horizontal;
    float slope = toLight.z / horizontal;
    float peak = 2 * strength;
    float occlusion = 0;
    [loop]
    for (int s = 1; s <= HEIGHT_SHADOW_MAX_STEPS; s++)
    {
        float2 sampleUV = snappedUV + dir * s / texelCount;
        if (any(sampleUV < 0) || any(sampleUV > 1))
            break;
        float ray = surfaceZ + slope * s;
        if (ray > peak)
            break;
        float2 sampleTexel = (floor(sampleUV * texelCount) + 0.5) / texelCount;
        occlusion = max(occlusion, HeightTexelZ(heightMap, sampleTexel, strength) - ray);
    }
    return 1 - saturate(occlusion / max(_HeightShadowParams.z, 1e-3));
}

// Visibility of this texel to the point lights, weighted by how much each light contributes here.
float HeightSelfShadow(UnityTexture2D heightMap, float2 uv, float2 snappedUV, float2 texelCount, float2 screenUV, float2 texelScreenUV, float3 normalTS, float strength)
{
    int count = min((int)_HeightShadowCamera.y, HEIGHT_SHADOW_MAX_LIGHTS);
    if (count <= 0 || _HeightShadowParams.w <= 0)
        return 1;
    int first = (int)_HeightShadowCamera.x;
    float aspect = abs(UNITY_MATRIX_P[1][1] / UNITY_MATRIX_P[0][0]);

    // Jacobian from screen to UV, built from the same derivatives the texel snapping uses.
    float2 uvDx = ddx(uv);
    float2 uvDy = ddy(uv);
    float2 sDx = ddx(screenUV);
    float2 sDy = ddy(screenUV);
    float det = sDx.x * sDy.y - sDy.x * sDx.y;
    if (abs(det) < 1e-12)
        return 1;
    float2x2 screenToUV = mul(float2x2(uvDx.x, uvDy.x, uvDx.y, uvDy.y), float2x2(sDy.y, -sDy.x, -sDx.y, sDx.x) / det);
    float texelsPerScreenHeight = length(texelCount * mul(screenToUV, float2(0, 1)));
    float surfaceZ = HeightTexelZ(heightMap, snappedUV, strength);

    float weighted = 0;
    float total = 0;
    for (int i = 0; i < HEIGHT_SHADOW_MAX_LIGHTS; i++)
    {
        if (i >= count)
            break;
        float4 light = _HeightShadowLightBuffer[first + i * 3];
        float4 range = _HeightShadowLightBuffer[first + i * 3 + 1];
        float2 spotDirection = _HeightShadowLightBuffer[first + i * 3 + 2].xy;

        // Project into this camera's normalized screen space, matching the Screen Position node (and ComputeScreenPos).
        float4 clip = mul(UNITY_MATRIX_VP, float4(light.xyz, 1));
        float2 lightScreen = float2(clip.x, clip.y * _ProjectionParams.x) / clip.w * 0.5 + 0.5;
        float worldToScreenHeight = abs(UNITY_MATRIX_P[1][1]) * 0.5 / clip.w;

        float2 screenDelta = lightScreen - texelScreenUV;
        float3 toLight = float3(texelCount * mul(screenToUV, screenDelta), range.y * worldToScreenHeight * texelsPerScreenHeight);
        float distance = length(float2(screenDelta.x * aspect, screenDelta.y));
        float attenuation = saturate(1 - distance / max(range.x * worldToScreenHeight, 1e-4));
        float weight = light.w * attenuation * saturate(dot(normalTS, normalize(toLight)));

        // Spot cone, compared in aspect-corrected screen space so it holds for any camera.
        if (range.z >= -1)
        {
            float2 fromLight = -float2(screenDelta.x * aspect, screenDelta.y);
            float2 clipDirection = mul((float3x3)UNITY_MATRIX_VP, float3(spotDirection, 0)).xy;
            float2 screenDirection = float2(clipDirection.x * aspect, clipDirection.y * _ProjectionParams.x);
            float cosAngle = dot(normalize(fromLight), normalize(screenDirection));
            weight *= smoothstep(range.z, max(range.w, range.z + 1e-4), cosAngle);
        }
        if (weight <= 0)
            continue;
        weighted += weight * MarchHeightShadow(heightMap, snappedUV, texelCount, toLight, surfaceZ, strength);
        total += weight;
    }
    float visibility = total > 1e-5 ? weighted / total : 1;
    return lerp(1, visibility, _HeightShadowParams.w);
}

void AccumulateShapeLight(UnityTexture2D lightTexture, float2 blendFactors, float2 lightUV, inout float3 modulate, inout float3 additive)
{
    float3 light = SAMPLE_TEXTURE2D(lightTexture.tex, lightTexture.samplerstate, lightUV).rgb;
    modulate += light * blendFactors.x;
    additive += light * blendFactors.y;
}

void PixelHeightLighting_float(
    float4 Albedo, UnityTexture2D HeightMap, float2 UV, float HeightStrength, float LightBands, float4 ScreenPosition,
    UnityTexture2D LightTexture0, UnityTexture2D LightTexture1, UnityTexture2D LightTexture2, UnityTexture2D LightTexture3,
    out float4 LitColor, out float3 Light, out float3 NormalTS)
{
    // Key colour: pure magenta art pixels (e.g. a gate's top) take the renderer's team colour, then get lit as usual.
    if (_KeyColour.a > 0 && Albedo.r > 0.98 && Albedo.g < 0.02 && Albedo.b > 0.98)
        Albedo.rgb = _KeyColour.rgb;

    float2 texelCount = TexelCount(HeightMap);
    float2 snappedUV = (floor(UV * texelCount) + 0.5) / texelCount;
    NormalTS = PixelHeightNormalTS(HeightMap, snappedUV, HeightStrength);

    float3 modulate = 0;
    float3 additive = 0;
    float2 lightUV = SnapScreenToTexelCentre(UV, snappedUV, ScreenPosition.xy);

#if !defined(SHADERGRAPH_PREVIEW) && (USE_SHAPE_LIGHT_TYPE_0 || USE_SHAPE_LIGHT_TYPE_1 || USE_SHAPE_LIGHT_TYPE_2 || USE_SHAPE_LIGHT_TYPE_3)
    #if USE_SHAPE_LIGHT_TYPE_0
    AccumulateShapeLight(LightTexture0, _ShapeLightBlendFactors0, lightUV, modulate, additive);
    #endif
    #if USE_SHAPE_LIGHT_TYPE_1
    AccumulateShapeLight(LightTexture1, _ShapeLightBlendFactors1, lightUV, modulate, additive);
    #endif
    #if USE_SHAPE_LIGHT_TYPE_2
    AccumulateShapeLight(LightTexture2, _ShapeLightBlendFactors2, lightUV, modulate, additive);
    #endif
    #if USE_SHAPE_LIGHT_TYPE_3
    AccumulateShapeLight(LightTexture3, _ShapeLightBlendFactors3, lightUV, modulate, additive);
    #endif
    modulate *= _HDREmulationScale;
    additive *= _HDREmulationScale;

    // Shadows only remove the point lights' share; the global light is directionless ambient and always gets through.
    float visibility = HeightSelfShadow(HeightMap, UV, snappedUV, texelCount, ScreenPosition.xy, lightUV, NormalTS, HeightStrength);
    float3 ambient = min(modulate, _HeightShadowAmbient.rgb);
    modulate = ambient + (modulate - ambient) * visibility;
    additive *= visibility;

    // Hollows also lose light the walls block from every other direction, ambient included.
    float cavity = HeightCavity(HeightMap, snappedUV, texelCount, HeightStrength);
    modulate *= cavity;
    additive *= cavity;

    // Light floor: lifts dark texels towards the floor and fades out by full light, so lit sides and HDR highlights
    // keep their shading while the shadowed side never sinks into the background.
    modulate += _HeightLitMinLight * saturate(1 - modulate);
#else
    modulate = 1;
#endif

    // Banding scales brightness only, so mixed light hues stay intact.
    float brightness = max(max(modulate.r + additive.r, modulate.g + additive.g), modulate.b + additive.b);
    float bands = max(LightBands, 1);
    float banded = max(floor(brightness * bands + 0.5) / bands, min(brightness, 1 / bands));
    float bandScale = brightness > 0.0001 ? banded / brightness : 0;

    Light = (modulate + additive) * bandScale;
    LitColor = float4(max(0, (Albedo.rgb * modulate + additive) * bandScale), Albedo.a);
}

void PixelHeightLighting_half(
    half4 Albedo, UnityTexture2D HeightMap, half2 UV, half HeightStrength, half LightBands, half4 ScreenPosition,
    UnityTexture2D LightTexture0, UnityTexture2D LightTexture1, UnityTexture2D LightTexture2, UnityTexture2D LightTexture3,
    out half4 LitColor, out half3 Light, out half3 NormalTS)
{
    float4 litColor;
    float3 light;
    float3 normalTS;
    PixelHeightLighting_float(Albedo, HeightMap, UV, HeightStrength, LightBands, ScreenPosition,
        LightTexture0, LightTexture1, LightTexture2, LightTexture3, litColor, light, normalTS);
    LitColor = litColor;
    Light = light;
    NormalTS = normalTS;
}

#endif
