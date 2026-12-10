Shader "Universal Render Pipeline/Custom/TriplanarLit"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1.0
        _TopMap ("Top Texture (Snow/Cap)", 2D) = "white" {}
        _TopColor ("Top Color", Color) = (1, 1, 1, 1)
        [Normal] _TopBumpMap ("Top Normal Map", 2D) = "bump" {}
        _TopBumpScale ("Top Normal Strength", Float) = 1.0
        _TopBlend ("Top Blend Strength", Range(0, 1)) = 0.0
        _TopThreshold ("Top Slope Threshold", Range(-1, 1)) = 0.25
        _TopSoftness ("Top Blend Softness", Range(0.01, 1.0)) = 0.65
        _TopSmoothFactor ("Flat-Shade Smooth Blend", Range(0, 1)) = 0.85
        _TopNoiseStrength ("Top Edge Noise", Range(0, 1)) = 0.45
        _TopNoiseScale ("Top Edge Noise Scale", Float) = 1.5
        _TriplanarScale ("Triplanar Scale", Float) = 0.5
        _TriplanarSharpness ("Blend Sharpness", Range(1, 16)) = 4.0
        [Toggle] _ObjectSpace ("Use Object Space (Moving Objects)", Float) = 0.0
        [Toggle] _ClipSnowExclusions ("Clip Inside Snow Exclusions", Float) = 0.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _ZoneHighlightStrength ("Zone Highlight Strength", Range(0, 1)) = 0.0
        [HDR] _ZoneHighlightColor ("Zone Highlight Color", Color) = (0.35, 0.95, 0.65, 1)
        _ZoneBandMinMax ("Zone World Y Band (min, max, feather, useBand)", Vector) = (0, 100, 2.0, 0)
        _ZoneAimPoint ("Zone Aim Point (xyz, radius)", Vector) = (0, 0, 0, 0)

        [Header(Parallax Occlusion Mapping)]
        _HeightMap ("Height Map", 2D) = "white" {}
        _ParallaxHeight ("Parallax Height", Range(0, 0.15)) = 0.0
        _ParallaxSteps ("Parallax Steps", Range(4, 32)) = 16
        _ParallaxAO ("Parallax Cavity AO", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        int _SnowExcludeBoxCount;
        float4 _SnowExcludeMin[8];
        float4 _SnowExcludeMax[8];
        float _ClipSnowExclusions;

        bool IsInsideSnowExclusion(float3 posWS)
        {
            if (_ClipSnowExclusions < 0.5)
                return false;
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
        ENDHLSL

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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ParallaxOcclusion.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_TopMap);
            SAMPLER(sampler_TopMap);
            TEXTURE2D(_TopBumpMap);
            SAMPLER(sampler_TopBumpMap);
            TEXTURE2D(_HeightMap);
            SAMPLER(sampler_HeightMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float4 _BumpMap_ST;
                half _BumpScale;
                float4 _TopMap_ST;
                half4 _TopColor;
                float4 _TopBumpMap_ST;
                half _TopBumpScale;
                half _TopBlend;
                half _TopThreshold;
                half _TopSoftness;
                half _TopSmoothFactor;
                half _TopNoiseStrength;
                float _TopNoiseScale;
                float _TriplanarScale;
                float _TriplanarSharpness;
                float _ObjectSpace;
                half _Smoothness;
                half _Metallic;
                half4 _EmissionColor;
                half _ZoneHighlightStrength;
                half4 _ZoneHighlightColor;
                float4 _ZoneBandMinMax;
                float4 _ZoneAimPoint;
                float _ParallaxHeight;
                float _ParallaxSteps;
                half _ParallaxAO;
            CBUFFER_END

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
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            half3 SampleTriplanar(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 weights)
            {
                float2 uvX = pos.zy * _TriplanarScale;
                float2 uvY = pos.xz * _TriplanarScale;
                float2 uvZ = pos.xy * _TriplanarScale;

                half3 cX = SAMPLE_TEXTURE2D(tex, samp, uvX).rgb;
                half3 cY = SAMPLE_TEXTURE2D(tex, samp, uvY).rgb;
                half3 cZ = SAMPLE_TEXTURE2D(tex, samp, uvZ).rgb;

                return cX * weights.x + cY * weights.y + cZ * weights.z;
            }

            float3 SampleTriplanarNormal(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 sampleNorm, float3 weights, half scale)
            {
                float2 uvX = pos.zy * _TriplanarScale;
                float2 uvY = pos.xz * _TriplanarScale;
                float2 uvZ = pos.xy * _TriplanarScale;

                half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, uvX), scale);
                half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, uvY), scale);
                half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, uvZ), scale);

                float3 nX = float3(tX.xy + sampleNorm.zy, abs(tX.z) * sampleNorm.x);
                float3 nY = float3(tY.xy + sampleNorm.xz, abs(tY.z) * sampleNorm.y);
                float3 nZ = float3(tZ.xy + sampleNorm.xy, abs(tZ.z) * sampleNorm.z);

                return normalize(nX.zyx * weights.x + nY.xzy * weights.y + nZ.xyz * weights.z);
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float Fbm3D(float3 p)
            {
                float v = ValueNoise3D(p) * 0.65;
                v += ValueNoise3D(p * 2.17) * 0.35;
                return v;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (IsInsideSnowExclusion(input.positionWS))
                    clip(-1);

                float3 normalWS = normalize(input.normalWS);
                float3 samplePos = _ObjectSpace > 0.5 ? input.positionOS : input.positionWS;
                float3 sampleNorm = normalize(_ObjectSpace > 0.5 ? input.normalOS : normalWS);

                float3 weights = pow(abs(sampleNorm), _TriplanarSharpness);
                weights /= max(weights.x + weights.y + weights.z, 0.0001);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 baseTex;
                float3 blendedNorm;
                half pomAO = 1.0h;
                if (_ParallaxHeight > 0.0001)
                {
                    float3 viewDirSample = normalize(_ObjectSpace > 0.5 ? TransformWorldToObjectDir(viewDirWS) : viewDirWS);
                    float3 viewX = float3(viewDirSample.z * (sampleNorm.x >= 0.0 ? 1.0 : -1.0), viewDirSample.y, abs(viewDirSample.x));
                    float3 viewY = float3(viewDirSample.x, viewDirSample.z * (sampleNorm.y >= 0.0 ? 1.0 : -1.0), abs(viewDirSample.y));
                    float3 viewZ = float3(viewDirSample.x * (sampleNorm.z >= 0.0 ? 1.0 : -1.0), viewDirSample.y, abs(viewDirSample.z));

                    float2 rawX = samplePos.zy * _TriplanarScale;
                    float2 rawY = samplePos.xz * _TriplanarScale;
                    float2 rawZ = samplePos.xy * _TriplanarScale;
                    float2 dxX = ddx(rawX), dyX = ddy(rawX);
                    float2 dxY = ddx(rawY), dyY = ddy(rawY);
                    float2 dxZ = ddx(rawZ), dyZ = ddy(rawZ);

                    float hX = 1.0, hY = 1.0, hZ = 1.0;
                    float2 uvX = ComputeParallaxOcclusionUV(TEXTURE2D_ARGS(_HeightMap, sampler_HeightMap), rawX, dxX, dyX, viewX, _ParallaxHeight, (int)_ParallaxSteps, hX);
                    float2 uvY = ComputeParallaxOcclusionUV(TEXTURE2D_ARGS(_HeightMap, sampler_HeightMap), rawY, dxY, dyY, viewY, _ParallaxHeight, (int)_ParallaxSteps, hY);
                    float2 uvZ = ComputeParallaxOcclusionUV(TEXTURE2D_ARGS(_HeightMap, sampler_HeightMap), rawZ, dxZ, dyZ, viewZ, _ParallaxHeight, (int)_ParallaxSteps, hZ);

                    half3 cX = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvX, dxX, dyX).rgb;
                    half3 cY = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvY, dxY, dyY).rgb;
                    half3 cZ = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvZ, dxZ, dyZ).rgb;
                    baseTex = cX * weights.x + cY * weights.y + cZ * weights.z;

                    half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvX, dxX, dyX), _BumpScale);
                    half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvY, dxY, dyY), _BumpScale);
                    half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvZ, dxZ, dyZ), _BumpScale);
                    float3 nX = float3(tX.xy + sampleNorm.zy, abs(tX.z) * sampleNorm.x);
                    float3 nY = float3(tY.xy + sampleNorm.xz, abs(tY.z) * sampleNorm.y);
                    float3 nZ = float3(tZ.xy + sampleNorm.xy, abs(tZ.z) * sampleNorm.z);
                    blendedNorm = normalize(nX.zyx * weights.x + nY.xzy * weights.y + nZ.xyz * weights.z);

                    float blendedH = hX * weights.x + hY * weights.y + hZ * weights.z;
                    pomAO = lerp(1.0h, saturate(0.45h + 0.55h * (half)blendedH), _ParallaxAO);
                }
                else
                {
                    baseTex = SampleTriplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), samplePos, weights);
                    blendedNorm = SampleTriplanarNormal(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), samplePos, sampleNorm, weights, _BumpScale);
                }

                half3 albedo = baseTex * _BaseColor.rgb;
                float3 baseNormalWS = _ObjectSpace > 0.5 ? normalize(TransformObjectToWorldNormal(blendedNorm)) : blendedNorm;

                if (_TopBlend > 0.001h)
                {
                    half3 topTex = SampleTriplanar(TEXTURE2D_ARGS(_TopMap, sampler_TopMap), samplePos, weights);
                    float3 topNorm = SampleTriplanarNormal(TEXTURE2D_ARGS(_TopBumpMap, sampler_TopBumpMap), samplePos, sampleNorm, weights, _TopBumpScale);
                    float3 smoothWorldDir = normalize(TransformObjectToWorldDir(normalize(input.positionOS + 0.0001)));
                    half topDot = lerp((half)baseNormalWS.y, (half)smoothWorldDir.y, _TopSmoothFactor);
                    half noise = (half)((Fbm3D(samplePos * _TopNoiseScale) - 0.5) * _TopNoiseStrength);
                    half upMask = smoothstep(_TopThreshold - _TopSoftness, _TopThreshold + _TopSoftness, topDot + noise) * _TopBlend;
                    albedo = lerp(albedo, topTex * _TopColor.rgb, upMask);
                    blendedNorm = normalize(lerp(blendedNorm, topNorm, upMask));
                }

                float3 finalNormalWS = _ObjectSpace > 0.5 ? normalize(TransformObjectToWorldNormal(blendedNorm)) : blendedNorm;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = finalNormalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, finalNormalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = _Metallic;
                surfaceData.smoothness = _Smoothness;
                surfaceData.occlusion = pomAO;
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.alpha = 1.0h;

                if (_ZoneHighlightStrength > 0.001h)
                {
                    float bandMask = 1.0;
                    if (_ZoneBandMinMax.w > 0.5)
                    {
                        float feather = max(0.05, _ZoneBandMinMax.z);
                        bandMask = smoothstep(_ZoneBandMinMax.x - feather, _ZoneBandMinMax.x + feather, input.positionWS.y)
                                 * (1.0 - smoothstep(_ZoneBandMinMax.y - feather, _ZoneBandMinMax.y + feather, input.positionWS.y));
                    }

                    float fresnel = pow(1.0 - saturate(dot(finalNormalWS, inputData.viewDirectionWS)), 2.0);
                    float pulse = 0.88 + 0.12 * sin(_Time.y * 2.6 + input.positionWS.y * 0.4);
                    float fill = lerp(0.24, 1.0, fresnel) * pulse;

                    float aimGlow = 0.0;
                    if (_ZoneAimPoint.w > 0.01)
                    {
                        float3 d = input.positionWS - _ZoneAimPoint.xyz;
                        float r = _ZoneAimPoint.w;
                        aimGlow = exp(-dot(d, d) / (r * r)) * 1.15;
                    }

                    half mask = (half)(bandMask * _ZoneHighlightStrength);
                    surfaceData.albedo = lerp(surfaceData.albedo, _ZoneHighlightColor.rgb, (half)0.14h * mask);
                    surfaceData.emission += _ZoneHighlightColor.rgb * (half)(fill * 0.42 + aimGlow * 0.75) * mask;
                }

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
                output.positionWS = positionWS;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                if (IsInsideSnowExclusion(input.positionWS))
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                if (IsInsideSnowExclusion(input.positionWS))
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                if (IsInsideSnowExclusion(input.positionWS))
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TopMap);
            SAMPLER(sampler_TopMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float4 _BumpMap_ST;
                half _BumpScale;
                float4 _TopMap_ST;
                half4 _TopColor;
                float4 _TopBumpMap_ST;
                half _TopBumpScale;
                half _TopBlend;
                half _TopThreshold;
                half _TopSoftness;
                half _TopSmoothFactor;
                half _TopNoiseStrength;
                float _TopNoiseScale;
                float _TriplanarScale;
                float _TriplanarSharpness;
                float _ObjectSpace;
                half _Smoothness;
                half _Metallic;
                half4 _EmissionColor;
                half _ZoneHighlightStrength;
                half4 _ZoneHighlightColor;
                float4 _ZoneBandMinMax;
                float4 _ZoneAimPoint;
                float _ParallaxHeight;
                float _ParallaxSteps;
                half _ParallaxAO;
            CBUFFER_END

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
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
            };

            Varyings MetaVert(Attributes input)
            {
                Varyings output;
                output.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                return output;
            }

            half4 MetaFrag(Varyings input) : SV_Target
            {
                float3 samplePos = _ObjectSpace > 0.5 ? input.positionOS : input.positionWS;
                float3 sampleNorm = _ObjectSpace > 0.5 ? normalize(input.normalOS) : normalize(input.normalWS);

                float3 weights = pow(abs(sampleNorm), _TriplanarSharpness);
                weights /= max(weights.x + weights.y + weights.z, 1e-5);

                half3 cX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, samplePos.zy * _TriplanarScale).rgb;
                half3 cY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, samplePos.xz * _TriplanarScale).rgb;
                half3 cZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, samplePos.xy * _TriplanarScale).rgb;
                half3 albedo = (cX * weights.x + cY * weights.y + cZ * weights.z) * _BaseColor.rgb;

                if (_TopBlend > 0.001h)
                {
                    half3 tX = SAMPLE_TEXTURE2D(_TopMap, sampler_TopMap, samplePos.zy * _TriplanarScale).rgb;
                    half3 tY = SAMPLE_TEXTURE2D(_TopMap, sampler_TopMap, samplePos.xz * _TriplanarScale).rgb;
                    half3 tZ = SAMPLE_TEXTURE2D(_TopMap, sampler_TopMap, samplePos.xy * _TriplanarScale).rgb;
                    half3 topTex = (tX * weights.x + tY * weights.y + tZ * weights.z) * _TopColor.rgb;
                    half upMask = smoothstep(_TopThreshold - _TopSoftness, _TopThreshold + _TopSoftness, (half)normalize(input.normalWS).y) * _TopBlend;
                    albedo = lerp(albedo, topTex, upMask);
                }

                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = albedo;
                metaInput.Emission = _EmissionColor.rgb;
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }
}
