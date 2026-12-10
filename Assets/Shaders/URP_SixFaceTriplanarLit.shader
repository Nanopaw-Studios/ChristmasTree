Shader "Universal Render Pipeline/Custom/SixFaceTriplanarLit"
{
    Properties
    {
        // General
        _TriplanarSharpness ("Face Blend Sharpness", Range(1, 32)) = 12.0
        [Toggle] _ObjectSpace ("Use Object Space", Float) = 0.0
        [Toggle] _ClipSnowExclusions ("Clip Inside Snow Exclusions", Float) = 0.0

        // Default (Fallback) Surface
        _BaseMap ("Default Albedo", 2D) = "white" {}
        _BaseColor ("Default Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Default Normal Map", 2D) = "bump" {}
        _BumpScale ("Default Normal Strength", Float) = 1.0
        _EmissionMap ("Default Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Default Emission Color", Color) = (0, 0, 0, 1)
        _BaseScale ("Default Tile Scale", Float) = 0.5
        _BaseSmoothness ("Default Smoothness", Range(0, 1)) = 0.25
        _BaseMetallic ("Default Metallic", Range(0, 1)) = 0.0

        // Top (+Y)
        [Toggle] _UseTopFace ("Override Top (+Y)", Float) = 0.0
        _TopMap ("Top (+Y) Albedo", 2D) = "white" {}
        _TopColor ("Top (+Y) Color", Color) = (1, 1, 1, 1)
        [Normal] _TopBumpMap ("Top (+Y) Normal Map", 2D) = "bump" {}
        _TopBumpScale ("Top (+Y) Normal Strength", Float) = 1.0
        _TopEmissionMap ("Top (+Y) Emission Map", 2D) = "white" {}
        [HDR] _TopEmissionColor ("Top (+Y) Emission Color", Color) = (0, 0, 0, 1)
        _TopScale ("Top (+Y) Tile Scale", Float) = 0.5
        _TopSmoothness ("Top (+Y) Smoothness", Range(0, 1)) = 0.25
        _TopMetallic ("Top (+Y) Metallic", Range(0, 1)) = 0.0

        // Bottom (-Y)
        [Toggle] _UseBottomFace ("Override Bottom (-Y)", Float) = 0.0
        _BottomMap ("Bottom (-Y) Albedo", 2D) = "white" {}
        _BottomColor ("Bottom (-Y) Color", Color) = (1, 1, 1, 1)
        [Normal] _BottomBumpMap ("Bottom (-Y) Normal Map", 2D) = "bump" {}
        _BottomBumpScale ("Bottom (-Y) Normal Strength", Float) = 1.0
        _BottomEmissionMap ("Bottom (-Y) Emission Map", 2D) = "white" {}
        [HDR] _BottomEmissionColor ("Bottom (-Y) Emission Color", Color) = (0, 0, 0, 1)
        _BottomScale ("Bottom (-Y) Tile Scale", Float) = 0.5
        _BottomSmoothness ("Bottom (-Y) Smoothness", Range(0, 1)) = 0.25
        _BottomMetallic ("Bottom (-Y) Metallic", Range(0, 1)) = 0.0

        // Right (+X)
        [Toggle] _UsePosXFace ("Override Right (+X)", Float) = 0.0
        _PosXMap ("Right (+X) Albedo", 2D) = "white" {}
        _PosXColor ("Right (+X) Color", Color) = (1, 1, 1, 1)
        [Normal] _PosXBumpMap ("Right (+X) Normal Map", 2D) = "bump" {}
        _PosXBumpScale ("Right (+X) Normal Strength", Float) = 1.0
        _PosXEmissionMap ("Right (+X) Emission Map", 2D) = "white" {}
        [HDR] _PosXEmissionColor ("Right (+X) Emission Color", Color) = (0, 0, 0, 1)
        _PosXScale ("Right (+X) Tile Scale", Float) = 0.5
        _PosXSmoothness ("Right (+X) Smoothness", Range(0, 1)) = 0.25
        _PosXMetallic ("Right (+X) Metallic", Range(0, 1)) = 0.0

        // Left (-X)
        [Toggle] _UseNegXFace ("Override Left (-X)", Float) = 0.0
        _NegXMap ("Left (-X) Albedo", 2D) = "white" {}
        _NegXColor ("Left (-X) Color", Color) = (1, 1, 1, 1)
        [Normal] _NegXBumpMap ("Left (-X) Normal Map", 2D) = "bump" {}
        _NegXBumpScale ("Left (-X) Normal Strength", Float) = 1.0
        _NegXEmissionMap ("Left (-X) Emission Map", 2D) = "white" {}
        [HDR] _NegXEmissionColor ("Left (-X) Emission Color", Color) = (0, 0, 0, 1)
        _NegXScale ("Left (-X) Tile Scale", Float) = 0.5
        _NegXSmoothness ("Left (-X) Smoothness", Range(0, 1)) = 0.25
        _NegXMetallic ("Left (-X) Metallic", Range(0, 1)) = 0.0

        // Front (+Z)
        [Toggle] _UsePosZFace ("Override Front (+Z)", Float) = 0.0
        _PosZMap ("Front (+Z) Albedo", 2D) = "white" {}
        _PosZColor ("Front (+Z) Color", Color) = (1, 1, 1, 1)
        [Normal] _PosZBumpMap ("Front (+Z) Normal Map", 2D) = "bump" {}
        _PosZBumpScale ("Front (+Z) Normal Strength", Float) = 1.0
        _PosZEmissionMap ("Front (+Z) Emission Map", 2D) = "white" {}
        [HDR] _PosZEmissionColor ("Front (+Z) Emission Color", Color) = (0, 0, 0, 1)
        _PosZScale ("Front (+Z) Tile Scale", Float) = 0.5
        _PosZSmoothness ("Front (+Z) Smoothness", Range(0, 1)) = 0.25
        _PosZMetallic ("Front (+Z) Metallic", Range(0, 1)) = 0.0

        // Back (-Z)
        [Toggle] _UseNegZFace ("Override Back (-Z)", Float) = 0.0
        _NegZMap ("Back (-Z) Albedo", 2D) = "white" {}
        _NegZColor ("Back (-Z) Color", Color) = (1, 1, 1, 1)
        [Normal] _NegZBumpMap ("Back (-Z) Normal Map", 2D) = "bump" {}
        _NegZBumpScale ("Back (-Z) Normal Strength", Float) = 1.0
        _NegZEmissionMap ("Back (-Z) Emission Map", 2D) = "white" {}
        [HDR] _NegZEmissionColor ("Back (-Z) Emission Color", Color) = (0, 0, 0, 1)
        _NegZScale ("Back (-Z) Tile Scale", Float) = 0.5
        _NegZSmoothness ("Back (-Z) Smoothness", Range(0, 1)) = 0.25
        _NegZMetallic ("Back (-Z) Metallic", Range(0, 1)) = 0.0

        [Header(Parallax Occlusion Mapping)]
        _HeightMap ("Default Height Map", 2D) = "white" {}
        _ParallaxHeight ("Default Parallax Height", Range(0, 0.15)) = 0.0
        _TopHeightMap ("Top (+Y) Height Map", 2D) = "white" {}
        _TopParallaxHeight ("Top (+Y) Parallax Height", Range(0, 0.15)) = 0.0
        _ParallaxSteps ("Parallax Steps", Range(4, 32)) = 16
        _ParallaxAO ("Parallax Cavity AO", Range(0, 1)) = 0.5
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
            TEXTURE2D(_EmissionMap);

            TEXTURE2D(_TopMap);
            TEXTURE2D(_TopBumpMap);
            TEXTURE2D(_TopEmissionMap);
            TEXTURE2D(_BottomMap);
            TEXTURE2D(_BottomBumpMap);
            TEXTURE2D(_BottomEmissionMap);
            TEXTURE2D(_PosXMap);
            TEXTURE2D(_PosXBumpMap);
            TEXTURE2D(_PosXEmissionMap);
            TEXTURE2D(_NegXMap);
            TEXTURE2D(_NegXBumpMap);
            TEXTURE2D(_NegXEmissionMap);
            TEXTURE2D(_PosZMap);
            TEXTURE2D(_PosZBumpMap);
            TEXTURE2D(_PosZEmissionMap);
            TEXTURE2D(_NegZMap);
            TEXTURE2D(_NegZBumpMap);
            TEXTURE2D(_NegZEmissionMap);
            TEXTURE2D(_HeightMap);
            TEXTURE2D(_TopHeightMap);

            CBUFFER_START(UnityPerMaterial)
                float _TriplanarSharpness;
                float _ObjectSpace;
                half4 _EmissionColor;

                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                float _BaseScale;
                half _BaseSmoothness;
                half _BaseMetallic;

                float _UseTopFace;
                half4 _TopColor;
                half _TopBumpScale;
                half4 _TopEmissionColor;
                float _TopScale;
                half _TopSmoothness;
                half _TopMetallic;

                float _UseBottomFace;
                half4 _BottomColor;
                half _BottomBumpScale;
                half4 _BottomEmissionColor;
                float _BottomScale;
                half _BottomSmoothness;
                half _BottomMetallic;

                float _UsePosXFace;
                half4 _PosXColor;
                half _PosXBumpScale;
                half4 _PosXEmissionColor;
                float _PosXScale;
                half _PosXSmoothness;
                half _PosXMetallic;

                float _UseNegXFace;
                half4 _NegXColor;
                half _NegXBumpScale;
                half4 _NegXEmissionColor;
                float _NegXScale;
                half _NegXSmoothness;
                half _NegXMetallic;

                float _UsePosZFace;
                half4 _PosZColor;
                half _PosZBumpScale;
                half4 _PosZEmissionColor;
                float _PosZScale;
                half _PosZSmoothness;
                half _PosZMetallic;

                float _UseNegZFace;
                half4 _NegZColor;
                half _NegZBumpScale;
                half4 _NegZEmissionColor;
                float _NegZScale;
                half _NegZSmoothness;
                half _NegZMetallic;

                float _ParallaxHeight;
                float _TopParallaxHeight;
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
                float fogFactor : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct FaceSample
            {
                half3 albedo;
                float3 tangentNormal;
                half3 emission;
                half smoothness;
                half metallic;
                half ao;
            };

            FaceSample SampleFace(
                TEXTURE2D_PARAM(albedoTex, albedoSamp),
                TEXTURE2D_PARAM(bumpTex, bumpSamp),
                TEXTURE2D_PARAM(emitTex, emitSamp),
                TEXTURE2D_PARAM(heightTex, heightSamp),
                half4 tint,
                half bumpScale,
                half4 emitTint,
                float tileScale,
                half smooth,
                half metal,
                float2 uv,
                float3 viewDirPlane,
                float parallaxHeight)
            {
                FaceSample o;
                float2 scaledUV = uv * tileScale * _BaseMap_ST.xy + _BaseMap_ST.zw;
                float2 uvDx = ddx(scaledUV);
                float2 uvDy = ddy(scaledUV);
                float finalHeight = 1.0;
                if (parallaxHeight > 0.0001)
                {
                    scaledUV = ComputeParallaxOcclusionUV(
                        TEXTURE2D_ARGS(heightTex, heightSamp),
                        scaledUV,
                        uvDx,
                        uvDy,
                        viewDirPlane,
                        parallaxHeight,
                        (int)_ParallaxSteps,
                        finalHeight);
                }
                o.albedo = SAMPLE_TEXTURE2D_GRAD(albedoTex, albedoSamp, scaledUV, uvDx, uvDy).rgb * tint.rgb;
                o.tangentNormal = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(bumpTex, bumpSamp, scaledUV, uvDx, uvDy), bumpScale);
                o.emission = SAMPLE_TEXTURE2D_GRAD(emitTex, emitSamp, scaledUV, uvDx, uvDy).rgb * emitTint.rgb;
                o.smoothness = smooth;
                o.metallic = metal;
                o.ao = parallaxHeight > 0.0001 ? lerp(1.0h, saturate(0.45h + 0.55h * (half)finalHeight), _ParallaxAO) : 1.0h;
                return o;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normalize(normInputs.normalWS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = normalize(input.normalOS);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH(output.normalWS, output.vertexSH);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (IsInsideSnowExclusion(input.positionWS))
                    clip(-1);

                float3 samplePos = _ObjectSpace > 0.5 ? input.positionOS : input.positionWS;
                float3 sampleNorm = normalize(_ObjectSpace > 0.5 ? input.normalOS : input.normalWS);

                half3 w = pow(abs(sampleNorm), _TriplanarSharpness);
                w /= max(w.x + w.y + w.z, 1e-4);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 viewDirSample = normalize(_ObjectSpace > 0.5 ? TransformWorldToObjectDir(viewDirWS) : viewDirWS);

                float3 viewX = float3(viewDirSample.z * (sampleNorm.x >= 0.0 ? 1.0 : -1.0), viewDirSample.y, abs(viewDirSample.x));
                float3 viewY = float3(viewDirSample.x, viewDirSample.z * (sampleNorm.y >= 0.0 ? 1.0 : -1.0), abs(viewDirSample.y));
                float3 viewZ = float3(viewDirSample.x * (sampleNorm.z >= 0.0 ? 1.0 : -1.0), viewDirSample.y, abs(viewDirSample.z));

                // X Axis (+X / -X)
                FaceSample fx;
                if (sampleNorm.x >= 0.0 && _UsePosXFace > 0.5)
                    fx = SampleFace(TEXTURE2D_ARGS(_PosXMap, sampler_BaseMap), TEXTURE2D_ARGS(_PosXBumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_PosXEmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _PosXColor, _PosXBumpScale, _PosXEmissionColor, _PosXScale, _PosXSmoothness, _PosXMetallic, samplePos.zy, viewX, 0.0);
                else if (sampleNorm.x < 0.0 && _UseNegXFace > 0.5)
                    fx = SampleFace(TEXTURE2D_ARGS(_NegXMap, sampler_BaseMap), TEXTURE2D_ARGS(_NegXBumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_NegXEmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _NegXColor, _NegXBumpScale, _NegXEmissionColor, _NegXScale, _NegXSmoothness, _NegXMetallic, samplePos.zy, viewX, 0.0);
                else
                    fx = SampleFace(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_BumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_EmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _BaseColor, _BumpScale, _EmissionColor, _BaseScale, _BaseSmoothness, _BaseMetallic, samplePos.zy, viewX, _ParallaxHeight);

                // Y Axis (+Y / -Y)
                FaceSample fy;
                if (sampleNorm.y >= 0.0 && _UseTopFace > 0.5)
                    fy = SampleFace(TEXTURE2D_ARGS(_TopMap, sampler_BaseMap), TEXTURE2D_ARGS(_TopBumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_TopEmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_TopHeightMap, sampler_BaseMap), _TopColor, _TopBumpScale, _TopEmissionColor, _TopScale, _TopSmoothness, _TopMetallic, samplePos.xz, viewY, _TopParallaxHeight);
                else if (sampleNorm.y < 0.0 && _UseBottomFace > 0.5)
                    fy = SampleFace(TEXTURE2D_ARGS(_BottomMap, sampler_BaseMap), TEXTURE2D_ARGS(_BottomBumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_BottomEmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _BottomColor, _BottomBumpScale, _BottomEmissionColor, _BottomScale, _BottomSmoothness, _BottomMetallic, samplePos.xz, viewY, 0.0);
                else
                    fy = SampleFace(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_BumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_EmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _BaseColor, _BumpScale, _EmissionColor, _BaseScale, _BaseSmoothness, _BaseMetallic, samplePos.xz, viewY, _ParallaxHeight);

                // Z Axis (+Z / -Z)
                FaceSample fz;
                if (sampleNorm.z >= 0.0 && _UsePosZFace > 0.5)
                    fz = SampleFace(TEXTURE2D_ARGS(_PosZMap, sampler_BaseMap), TEXTURE2D_ARGS(_PosZBumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_PosZEmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _PosZColor, _PosZBumpScale, _PosZEmissionColor, _PosZScale, _PosZSmoothness, _PosZMetallic, samplePos.xy, viewZ, 0.0);
                else if (sampleNorm.z < 0.0 && _UseNegZFace > 0.5)
                    fz = SampleFace(TEXTURE2D_ARGS(_NegZMap, sampler_BaseMap), TEXTURE2D_ARGS(_NegZBumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_NegZEmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _NegZColor, _NegZBumpScale, _NegZEmissionColor, _NegZScale, _NegZSmoothness, _NegZMetallic, samplePos.xy, viewZ, 0.0);
                else
                    fz = SampleFace(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_BumpMap, sampler_BaseMap), TEXTURE2D_ARGS(_EmissionMap, sampler_BaseMap), TEXTURE2D_ARGS(_HeightMap, sampler_BaseMap), _BaseColor, _BumpScale, _EmissionColor, _BaseScale, _BaseSmoothness, _BaseMetallic, samplePos.xy, viewZ, _ParallaxHeight);

                half3 albedo = fx.albedo * w.x + fy.albedo * w.y + fz.albedo * w.z;
                half3 emission = fx.emission * w.x + fy.emission * w.y + fz.emission * w.z;
                half smoothness = fx.smoothness * w.x + fy.smoothness * w.y + fz.smoothness * w.z;
                half metallic = fx.metallic * w.x + fy.metallic * w.y + fz.metallic * w.z;
                half occlusion = fx.ao * w.x + fy.ao * w.y + fz.ao * w.z;

                // Whiteout normal swizzle per triplanar axis (sign-corrected for negative faces)
                float3 tX = fx.tangentNormal;
                float3 tY = fy.tangentNormal;
                float3 tZ = fz.tangentNormal;

                float3 s = float3(
                    sampleNorm.x >= 0.0 ? 1.0 : -1.0,
                    sampleNorm.y >= 0.0 ? 1.0 : -1.0,
                    sampleNorm.z >= 0.0 ? 1.0 : -1.0);

                float3 nX = float3(tX.z * s.x + sampleNorm.x, tX.y + sampleNorm.y, tX.x * -s.x + sampleNorm.z);
                float3 nY = float3(tY.x + sampleNorm.x, tY.z * s.y + sampleNorm.y, tY.y + sampleNorm.z);
                float3 nZ = float3(tZ.x * s.z + sampleNorm.x, tZ.y + sampleNorm.y, tZ.z * s.z + sampleNorm.z);

                float3 blendedNorm = normalize(nX * w.x + nY * w.y + nZ * w.z);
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
                surfaceData.metallic = metallic;
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = occlusion;
                surfaceData.emission = emission;
                surfaceData.alpha = 1.0h;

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
            TEXTURE2D(_EmissionMap);
            TEXTURE2D(_TopMap);
            TEXTURE2D(_TopEmissionMap);
            TEXTURE2D(_BottomMap);
            TEXTURE2D(_BottomEmissionMap);
            TEXTURE2D(_PosXMap);
            TEXTURE2D(_PosXEmissionMap);
            TEXTURE2D(_NegXMap);
            TEXTURE2D(_NegXEmissionMap);
            TEXTURE2D(_PosZMap);
            TEXTURE2D(_PosZEmissionMap);
            TEXTURE2D(_NegZMap);
            TEXTURE2D(_NegZEmissionMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                half _BumpScale;
                float _BaseScale;
                half _BaseSmoothness;
                half _BaseMetallic;
                float _UseTop;
                half4 _TopColor;
                half4 _TopEmissionColor;
                half _TopBumpScale;
                float _TopScale;
                half _TopSmoothness;
                half _TopMetallic;
                float _UseBottom;
                half4 _BottomColor;
                half4 _BottomEmissionColor;
                half _BottomBumpScale;
                float _BottomScale;
                half _BottomSmoothness;
                half _BottomMetallic;
                float _UsePosX;
                half4 _PosXColor;
                half4 _PosXEmissionColor;
                half _PosXBumpScale;
                float _PosXScale;
                half _PosXSmoothness;
                half _PosXMetallic;
                float _UseNegX;
                half4 _NegXColor;
                half4 _NegXEmissionColor;
                half _NegXBumpScale;
                float _NegXScale;
                half _NegXSmoothness;
                half _NegXMetallic;
                float _UsePosZ;
                half4 _PosZColor;
                half4 _PosZEmissionColor;
                half _PosZBumpScale;
                float _PosZScale;
                half _PosZSmoothness;
                half _PosZMetallic;
                float _UseNegZ;
                half4 _NegZColor;
                half4 _NegZEmissionColor;
                half _NegZBumpScale;
                float _NegZScale;
                half _NegZSmoothness;
                half _NegZMetallic;
                float _BlendSharpness;
                float _FaceThreshold;
                float _ObjectSpace;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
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
                output.normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                output.positionOS = input.positionOS.xyz;
                output.normalOS = normalize(input.normalOS);
                return output;
            }

            half4 MetaFrag(Varyings input) : SV_Target
            {
                float3 samplePos = _ObjectSpace > 0.5 ? input.positionOS : input.positionWS;
                float3 sampleNorm = _ObjectSpace > 0.5 ? normalize(input.normalOS) : normalize(input.normalWS);

                float3 w = pow(abs(sampleNorm), _BlendSharpness);
                w /= max(w.x + w.y + w.z, 1e-4);

                half3 ax, ay, az, ex, ey, ez;
                if (sampleNorm.x >= _FaceThreshold && _UsePosX > 0.5)
                {
                    ax = SAMPLE_TEXTURE2D(_PosXMap, sampler_BaseMap, samplePos.zy * _PosXScale).rgb * _PosXColor.rgb;
                    ex = SAMPLE_TEXTURE2D(_PosXEmissionMap, sampler_BaseMap, samplePos.zy * _PosXScale).rgb * _PosXEmissionColor.rgb;
                }
                else if (sampleNorm.x <= -_FaceThreshold && _UseNegX > 0.5)
                {
                    ax = SAMPLE_TEXTURE2D(_NegXMap, sampler_BaseMap, samplePos.zy * _NegXScale).rgb * _NegXColor.rgb;
                    ex = SAMPLE_TEXTURE2D(_NegXEmissionMap, sampler_BaseMap, samplePos.zy * _NegXScale).rgb * _NegXEmissionColor.rgb;
                }
                else
                {
                    ax = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, samplePos.zy * _BaseScale).rgb * _BaseColor.rgb;
                    ex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, samplePos.zy * _BaseScale).rgb * _EmissionColor.rgb;
                }

                if (sampleNorm.y >= _FaceThreshold && _UseTop > 0.5)
                {
                    ay = SAMPLE_TEXTURE2D(_TopMap, sampler_BaseMap, samplePos.xz * _TopScale).rgb * _TopColor.rgb;
                    ey = SAMPLE_TEXTURE2D(_TopEmissionMap, sampler_BaseMap, samplePos.xz * _TopScale).rgb * _TopEmissionColor.rgb;
                }
                else if (sampleNorm.y <= -_FaceThreshold && _UseBottom > 0.5)
                {
                    ay = SAMPLE_TEXTURE2D(_BottomMap, sampler_BaseMap, samplePos.xz * _BottomScale).rgb * _BottomColor.rgb;
                    ey = SAMPLE_TEXTURE2D(_BottomEmissionMap, sampler_BaseMap, samplePos.xz * _BottomScale).rgb * _BottomEmissionColor.rgb;
                }
                else
                {
                    ay = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, samplePos.xz * _BaseScale).rgb * _BaseColor.rgb;
                    ey = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, samplePos.xz * _BaseScale).rgb * _EmissionColor.rgb;
                }

                if (sampleNorm.z >= _FaceThreshold && _UsePosZ > 0.5)
                {
                    az = SAMPLE_TEXTURE2D(_PosZMap, sampler_BaseMap, samplePos.xy * _PosZScale).rgb * _PosZColor.rgb;
                    ez = SAMPLE_TEXTURE2D(_PosZEmissionMap, sampler_BaseMap, samplePos.xy * _PosZScale).rgb * _PosZEmissionColor.rgb;
                }
                else if (sampleNorm.z <= -_FaceThreshold && _UseNegZ > 0.5)
                {
                    az = SAMPLE_TEXTURE2D(_NegZMap, sampler_BaseMap, samplePos.xy * _NegZScale).rgb * _NegZColor.rgb;
                    ez = SAMPLE_TEXTURE2D(_NegZEmissionMap, sampler_BaseMap, samplePos.xy * _NegZScale).rgb * _NegZEmissionColor.rgb;
                }
                else
                {
                    az = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, samplePos.xy * _BaseScale).rgb * _BaseColor.rgb;
                    ez = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, samplePos.xy * _BaseScale).rgb * _EmissionColor.rgb;
                }

                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = ax * w.x + ay * w.y + az * w.z;
                metaInput.Emission = ex * w.x + ey * w.y + ez * w.z;
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }

    CustomEditor "ChristmasTree.Editor.SixFaceTriplanarShaderGUI"
}
