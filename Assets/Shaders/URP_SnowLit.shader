Shader "Universal Render Pipeline/Custom/SnowLit"
{
    Properties
    {
        [Header(Under Snow Surface)]
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.36, 0.34, 0.33, 1)
        [Normal] _BumpMap ("Base Normal Map", 2D) = "bump" {}
        _BumpScale ("Base Normal Strength", Float) = 1.0
        _BaseSmoothness ("Base Smoothness", Range(0, 1)) = 0.18
        _BaseMetallic ("Base Metallic", Range(0, 1)) = 0.0

        [Header(Snow Coat)]
        _SnowMap ("Snow Texture", 2D) = "white" {}
        _SnowColor ("Snow Color", Color) = (0.95, 0.97, 1.0, 1)
        _SnowShadowTint ("Snow Shadow Tint", Color) = (0.68, 0.78, 0.94, 1)
        [Normal] _SnowBumpMap ("Snow Normal Map", 2D) = "bump" {}
        _SnowBumpScale ("Snow Normal Strength", Float) = 0.65
        _SnowSmoothness ("Snow Smoothness", Range(0, 1)) = 0.38
        _SparkleStrength ("Snow Sparkle Strength", Range(0, 1)) = 0.35
        _SparkleScale ("Snow Sparkle Scale", Float) = 45.0

        [Header(3D Mesh Deformation)]
        _SnowThickness ("3D Snow Thickness", Float) = 0.42
        _SnowDriftHeight ("3D Snowdrift Wave Height", Float) = 0.10
        _SnowDriftScale ("3D Snowdrift Scale", Float) = 0.08
        _SnowBermHeight ("Displaced Trail Rim Height", Float) = 0.14
        _SnowSinkDepth ("Cleared Sink Depth", Float) = 0.05

        [Header(Coverage and Occlusion)]
        _SnowCoverage ("Snow Coverage", Range(0, 1)) = 1.0
        _SlopeThreshold ("Slope Threshold", Range(-1, 1)) = 0.45
        _SlopeSoftness ("Slope Softness", Range(0.01, 1.0)) = 0.25
        _OcclusionBias ("Occlusion Height Bias", Float) = 0.12
        _OcclusionSoftness ("Occlusion Edge Softness", Float) = 0.0025
        _EdgeNoiseStrength ("Edge Noise Strength", Range(0, 1)) = 0.25
        _EdgeNoiseScale ("Edge Noise Scale", Float) = 0.35
        _TriplanarScale ("Triplanar Scale", Float) = 0.15
        _TriplanarSharpness ("Triplanar Sharpness", Range(1, 16)) = 4.0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    TEXTURE2D(_SnowOcclusionTex);
    SAMPLER(sampler_SnowOcclusionTex);
    TEXTURE2D(_SnowTrailTex);
    SAMPLER(sampler_SnowTrailTex);
    float4 _SnowBoundsMinMax;
    float _SnowOutsideBounds;
    float _SnowOcclusionReady;
    int _SnowDynamicClearerCount;
    float4 _SnowDynamicClearers[32];
    int _SnowExcludeBoxCount;
    float4 _SnowExcludeMin[8];
    float4 _SnowExcludeMax[8];

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        float4 _BumpMap_ST;
        half _BumpScale;
        half _BaseSmoothness;
        half _BaseMetallic;
        float4 _SnowMap_ST;
        half4 _SnowColor;
        half4 _SnowShadowTint;
        float4 _SnowBumpMap_ST;
        half _SnowBumpScale;
        half _SnowSmoothness;
        half _SparkleStrength;
        float _SparkleScale;
        float _SnowThickness;
        float _SnowDriftHeight;
        float _SnowDriftScale;
        float _SnowBermHeight;
        float _SnowSinkDepth;
        half _SnowCoverage;
        half _SlopeThreshold;
        half _SlopeSoftness;
        float _OcclusionBias;
        float _OcclusionSoftness;
        half _EdgeNoiseStrength;
        float _EdgeNoiseScale;
        float _TriplanarScale;
        float _TriplanarSharpness;
    CBUFFER_END

    float Hash31(float3 p)
    {
        p = frac(p * 0.1031);
        p += dot(p, p.yzx + 33.33);
        return frac((p.x + p.y) * p.z);
    }

    float Noise3D(float3 x)
    {
        float3 i = floor(x);
        float3 f = frac(x);
        f = f * f * (3.0 - 2.0 * f);

        return lerp(
            lerp(
                lerp(Hash31(i + float3(0, 0, 0)), Hash31(i + float3(1, 0, 0)), f.x),
                lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), f.x), f.y),
            lerp(
                lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), f.x),
                lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), f.x), f.y),
            f.z);
    }

    float EvaluateOpenSkyFactorLod(float3 posWS, float2 occUV)
    {
        if (_SnowOcclusionReady < 0.5)
            return 1.0;

        float2 o = float2(_OcclusionSoftness, _OcclusionSoftness);
        float openSum = 0.0;

        [unroll]
        for (int y = -1; y <= 1; y++)
        {
            [unroll]
            for (int x = -1; x <= 1; x++)
            {
                float2 sampleUV = saturate(occUV + float2(x, y) * o);
                float occHeight = SAMPLE_TEXTURE2D_LOD(_SnowOcclusionTex, sampler_SnowOcclusionTex, sampleUV, 0).r;
                openSum += step(occHeight, posWS.y + _OcclusionBias);
            }
        }

        return openSum / 9.0;
    }

    bool IsInsideExclusionBox(float3 posWS)
    {
        int boxCount = min(_SnowExcludeBoxCount, 8);
        for (int b = 0; b < boxCount; b++)
        {
            float3 bMin = _SnowExcludeMin[b].xyz;
            float3 bMax = _SnowExcludeMax[b].xyz;
            if (posWS.x >= bMin.x && posWS.x <= bMax.x &&
                posWS.y >= bMin.y - 1.0 && posWS.y <= bMax.y + 1.0 &&
                posWS.z >= bMin.z && posWS.z <= bMax.z)
            {
                return true;
            }
        }
        return false;
    }

    float EvaluateSnowDisplacement(float3 posWS, out float snowMask, out float clearFactor)
    {
        float2 occUV = (posWS.xz - _SnowBoundsMinMax.xy) * _SnowBoundsMinMax.zw;
        bool insideBounds = occUV.x >= 0.0 && occUV.x <= 1.0 && occUV.y >= 0.0 && occUV.y <= 1.0;

        float openSky = 1.0;
        float trailVal = 0.0;

        if (!insideBounds)
        {
            openSky = _SnowOutsideBounds;
        }
        else
        {
            openSky = EvaluateOpenSkyFactorLod(posWS, occUV);
            trailVal = SAMPLE_TEXTURE2D_LOD(_SnowTrailTex, sampler_SnowTrailTex, occUV, 0).r;
        }

        float dynClear = 0.0;
        int dynCount = min(_SnowDynamicClearerCount, 32);
        for (int i = 0; i < dynCount; i++)
        {
            float4 c = _SnowDynamicClearers[i];
            float dy = abs(posWS.y - c.y);
            if (dy < 2.6)
            {
                float d = length(posWS.xz - c.xz);
                float clear = 1.0 - smoothstep(c.w * 0.40, max(c.w, 0.01), d);
                dynClear = max(dynClear, clear);
            }
        }

        int boxCount = min(_SnowExcludeBoxCount, 8);
        for (int b = 0; b < boxCount; b++)
        {
            float3 bMin = _SnowExcludeMin[b].xyz;
            float3 bMax = _SnowExcludeMax[b].xyz;
            if (posWS.x >= bMin.x && posWS.x <= bMax.x &&
                posWS.y >= bMin.y - 1.0 && posWS.y <= bMax.y + 1.0 &&
                posWS.z >= bMin.z && posWS.z <= bMax.z)
            {
                openSky = 0.0;
            }
        }

        clearFactor = saturate(max(trailVal, dynClear));
        float effectiveSnow = saturate(openSky * _SnowCoverage * (1.0 - clearFactor));
        snowMask = effectiveSnow;

        if ((!insideBounds && _SnowOutsideBounds < 0.5) || openSky < 0.001)
            return -_SnowSinkDepth;

        float drift = (Noise3D(float3(posWS.x * _SnowDriftScale, 0.0, posWS.z * _SnowDriftScale)) - 0.5) * 2.0 * _SnowDriftHeight;
        float berm = sin(clearFactor * 3.14159265) * _SnowBermHeight * openSky;
        return lerp(-_SnowSinkDepth, _SnowThickness + drift, effectiveSnow) + berm;
    }
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_SnowMap);
            SAMPLER(sampler_SnowMap);
            TEXTURE2D(_SnowBumpMap);
            SAMPLER(sampler_SnowBumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
                float snowMask : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            half3 TriplanarWeights(float3 normalWS, float sharpness)
            {
                half3 w = pow(abs(normalWS), sharpness);
                return w / max(w.x + w.y + w.z, 1e-4);
            }

            half4 SampleTriplanarColor(TEXTURE2D_PARAM(tex, samp), float3 pos, half3 w, float scale)
            {
                float2 uvX = pos.zy * scale;
                float2 uvY = pos.xz * scale;
                float2 uvZ = pos.xy * scale;

                half4 cx = SAMPLE_TEXTURE2D(tex, samp, uvX);
                half4 cy = SAMPLE_TEXTURE2D(tex, samp, uvY);
                half4 cz = SAMPLE_TEXTURE2D(tex, samp, uvZ);
                return cx * w.x + cy * w.y + cz * w.z;
            }

            float3 SampleTriplanarNormal(TEXTURE2D_PARAM(bumpTex, samp), float3 pos, float3 normalWS, half3 w, float scale, half bumpScale)
            {
                float2 uvX = pos.zy * scale;
                float2 uvY = pos.xz * scale;
                float2 uvZ = pos.xy * scale;

                float3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(bumpTex, samp, uvX), bumpScale);
                float3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(bumpTex, samp, uvY), bumpScale);
                float3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(bumpTex, samp, uvZ), bumpScale);

                float3 nX = float3(normalWS.z + tX.z, normalWS.y + tX.y, normalWS.x + tX.x);
                float3 nY = float3(normalWS.x + tY.x, normalWS.z + tY.z, normalWS.y + tY.y);
                float3 nZ = float3(normalWS.x + tZ.x, normalWS.y + tZ.y, normalWS.z + tZ.z);

                nX = float3(nX.z * sign(normalWS.x), nX.y, nX.x);
                nY = float3(nY.x, nY.z * sign(normalWS.y), nY.y);
                nZ = float3(nZ.x, nZ.y, nZ.z * sign(normalWS.z));

                return normalize(nX * w.x + nY * w.y + nZ * w.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 basePosWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 baseNormWS = normalize(TransformObjectToWorldNormal(input.normalOS));

                float snowMask = 1.0;
                float clearFactor = 0.0;
                float h0 = EvaluateSnowDisplacement(basePosWS, snowMask, clearFactor);

                const float eps = 0.45;
                float mX, cX, mZ, cZ;
                float hX = EvaluateSnowDisplacement(basePosWS + float3(eps, 0.0, 0.0), mX, cX);
                float hZ = EvaluateSnowDisplacement(basePosWS + float3(0.0, 0.0, eps), mZ, cZ);

                float3 displacedWS = basePosWS + float3(0.0, h0, 0.0);
                float3 tangentX = normalize(float3(eps, hX - h0, 0.0));
                float3 tangentZ = normalize(float3(0.0, hZ - h0, eps));
                float3 deformedNormWS = normalize(cross(tangentZ, tangentX));
                float3 finalNormWS = normalize(lerp(baseNormWS, deformedNormWS, saturate(snowMask + clearFactor)));

                output.positionWS = displacedWS;
                output.normalWS = finalNormWS;
                output.positionCS = TransformWorldToHClip(displacedWS);
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                output.snowMask = snowMask;
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 posWS = input.positionWS;
                if (IsInsideExclusionBox(posWS))
                    clip(-1);
                float3 normalWS = normalize(input.normalWS);
                half3 w = TriplanarWeights(normalWS, _TriplanarSharpness);

                half3 baseAlbedo = SampleTriplanarColor(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), posWS, w, _TriplanarScale).rgb * _BaseColor.rgb;
                half3 snowAlbedo = SampleTriplanarColor(TEXTURE2D_ARGS(_SnowMap, sampler_SnowMap), posWS, w, _TriplanarScale).rgb * _SnowColor.rgb;

                float3 baseNormal = SampleTriplanarNormal(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), posWS, normalWS, w, _TriplanarScale, _BumpScale);
                float3 snowNormal = SampleTriplanarNormal(TEXTURE2D_ARGS(_SnowBumpMap, sampler_SnowBumpMap), posWS, normalWS, w, _TriplanarScale, _SnowBumpScale);

                float edgeNoise = (Noise3D(posWS * _EdgeNoiseScale) - 0.5) * _EdgeNoiseStrength;
                float slopeMask = smoothstep(_SlopeThreshold, _SlopeThreshold + _SlopeSoftness, normalWS.y + edgeNoise * 0.2);
                float snowMask = saturate(input.snowMask * slopeMask);

                half3 albedo = lerp(baseAlbedo, snowAlbedo, snowMask);
                float3 finalNormalWS = normalize(lerp(baseNormal, snowNormal, snowMask));
                half smoothness = lerp(_BaseSmoothness, _SnowSmoothness, snowMask);
                half metallic = lerp(_BaseMetallic, 0.0h, snowMask);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float sparkleCell = Hash31(floor(posWS * _SparkleScale));
                float sparkle = step(0.985, sparkleCell) * _SparkleStrength * snowMask * saturate(dot(finalNormalWS, viewDirWS));

                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = finalNormalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = input.fogCoord;
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, finalNormalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = 1.0h;
                surfaceData.emission = sparkle * _SnowColor.rgb;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = lerp(color.rgb * lerp(half3(1, 1, 1), _SnowShadowTint.rgb, 0.15h * snowMask), color.rgb, 1.0h);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float m, c;
                positionWS.y += EvaluateSnowDisplacement(positionWS, m, c);
                output.positionWS = positionWS;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                if (IsInsideExclusionBox(input.positionWS))
                    clip(-1);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float m, c;
                positionWS.y += EvaluateSnowDisplacement(positionWS, m, c);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                if (IsInsideExclusionBox(input.positionWS))
                    clip(-1);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float m, c;
                positionWS.y += EvaluateSnowDisplacement(positionWS, m, c);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                if (IsInsideExclusionBox(input.positionWS))
                    clip(-1);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            TEXTURE2D(_SnowMap);
            SAMPLER(sampler_SnowMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings MetaVert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            half4 MetaFrag(Varyings input) : SV_Target
            {
                float3 w = pow(abs(normalize(input.normalWS)), _TriplanarSharpness);
                w /= max(w.x + w.y + w.z, 1e-4);

                half3 cx = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, input.positionWS.zy * _TriplanarScale).rgb;
                half3 cy = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, input.positionWS.xz * _TriplanarScale).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, input.positionWS.xy * _TriplanarScale).rgb;

                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = (cx * w.x + cy * w.y + cz * w.z) * _SnowColor.rgb;
                metaInput.Emission = 0;
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }
}
