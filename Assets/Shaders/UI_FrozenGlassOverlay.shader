Shader "ChristmasTree/UI/FrozenGlassOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask Texture (R=Frost, G=Condensation)", 2D) = "white" {}
        _FrostTex ("Optional Frost Detail Texture", 2D) = "white" {}
        _UseCustomFrostTex ("Use Custom Frost Texture (0 or 1)", Range(0, 1)) = 0
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _FrostColor ("Frost Highlight Color", Color) = (0.84, 0.93, 1.0, 1.0)
        _DeepFrostColor ("Deep Frost Color", Color) = (0.42, 0.58, 0.74, 1.0)
        _FrostOpacity ("Frost Opacity", Range(0, 1)) = 0.50
        _EdgeRoughness ("Edge Roughness", Range(0, 1)) = 0.34
        _CondensationStrength ("Condensation Strength", Range(0, 1)) = 0.45
        _CursorUV ("Cursor UV (xy=UV, z=Wiping, w=Aspect)", Vector) = (-1, -1, 0, 1.777)
        _CursorGlowColor ("Cursor Glow Color", Color) = (1.0, 0.84, 0.62, 1.0)
        _CursorGlowIntensity ("Cursor Glow Intensity", Range(0, 2)) = 0.42
        _CursorGlowRadius ("Cursor Glow Radius", Range(0.01, 0.3)) = 0.085
        _CrackParams ("Crack Params (xy=UV, z=Progress, w=Aspect)", Vector) = (-1, -1, 0, 1.777)

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_FrostTex);
            SAMPLER(sampler_FrostTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _FrostTex_ST;
                float _UseCustomFrostTex;
                half4 _Color;
                half4 _FrostColor;
                half4 _DeepFrostColor;
                float _FrostOpacity;
                float _EdgeRoughness;
                float _CondensationStrength;
                float4 _CursorUV;
                half4 _CursorGlowColor;
                float _CursorGlowIntensity;
                float _CursorGlowRadius;
                float4 _CrackParams;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float3 a = frac(p.xyx * float3(123.34, 234.34, 345.65));
                a += dot(a, a + 34.45);
                return frac(float2(a.x * a.y, a.y * a.z));
            }

            float ValueNoise(float2 uv)
            {
                float2 i = floor(uv);
                float2 f = frac(uv);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 uv)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * ValueNoise(uv);
                    uv = uv * 2.07 + float2(13.1, 7.7);
                    amp *= 0.5;
                }
                return v;
            }

            float VoronoiCrystal(float2 uv)
            {
                float2 g = floor(uv);
                float2 f = frac(uv);
                float minDist = 8.0;
                float secondDist = 8.0;

                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 lattice = float2(x, y);
                        float2 offset = Hash22(g + lattice);
                        float d = length(lattice + offset - f);
                        if (d < minDist)
                        {
                            secondDist = minDist;
                            minDist = d;
                        }
                        else if (d < secondDist)
                        {
                            secondDist = d;
                        }
                    }
                }
                return saturate(secondDist - minDist);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float aspect = max(_CursorUV.w, 0.5);
                float2 aspectUV = float2(uv.x * aspect, uv.y);

                half4 maskSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float frostMask = maskSample.r;
                float condensationMask = maskSample.g;

                // Procedural multi-scale crystalline frost pattern (delicate crystals over frosted haze)
                float coarseNoise = Fbm(aspectUV * 4.5);
                float fineNoise = Fbm(aspectUV * 22.0 + float2(coarseNoise * 1.4, -coarseNoise * 1.1));
                float crystalEdge = 1.0 - smoothstep(0.01, 0.14, VoronoiCrystal(aspectUV * 16.0 + fineNoise * 0.5));
                float microCrystal = 1.0 - smoothstep(0.01, 0.10, VoronoiCrystal(aspectUV * 38.0 + coarseNoise * 0.6));

                if (_UseCustomFrostTex > 0.5)
                {
                    half texDetail = SAMPLE_TEXTURE2D(_FrostTex, sampler_FrostTex, uv * _FrostTex_ST.xy + _FrostTex_ST.zw).r;
                    fineNoise = lerp(fineNoise, texDetail, 0.6);
                }

                // Natural thicker edge accumulation on outer screen borders, clearer in center
                float2 edgeDist = min(uv, 1.0 - uv);
                float borderFrost = 1.0 - smoothstep(0.02, 0.34, min(edgeDist.x, edgeDist.y));

                // Irregular crystalline clearing boundary (strictly zero where frostMask == 0)
                float perturbedFrost = frostMask + (fineNoise - 0.5) * _EdgeRoughness * step(0.01, frostMask) + (crystalEdge * 0.08 * frostMask);
                float effectiveFrost = smoothstep(0.18, 0.72, perturbedFrost) * smoothstep(0.0, 0.06, frostMask);

                // Subtle frost thinning near warm fingertip cursor
                float cursorGlow = 0.0;
                if (_CursorUV.x >= 0.0 && _CursorUV.x <= 1.0 && _CursorUV.y >= 0.0 && _CursorUV.y <= 1.0)
                {
                    float2 delta = float2((uv.x - _CursorUV.x) * aspect, uv.y - _CursorUV.y);
                    float dist = length(delta);
                    float radius = max(_CursorGlowRadius, 0.01);
                    cursorGlow = exp(-(dist * dist) / (radius * radius * 0.45)) * _CursorGlowIntensity;
                    float wipeBoost = lerp(0.65, 1.25, saturate(_CursorUV.z));
                    cursorGlow *= wipeBoost;
                    effectiveFrost = saturate(effectiveFrost - cursorGlow * 0.22 * effectiveFrost);
                }

                // Condensation haze + subtle downward droplets in recently cleared regions
                float2 dropUV = float2(aspectUV.x * 28.0, aspectUV.y * 28.0 + _Time.y * 0.35);
                float droplets = smoothstep(0.84, 0.96, ValueNoise(dropUV));
                float condensationAlpha = condensationMask * _CondensationStrength * (0.30 + droplets * 0.55) * (1.0 - effectiveFrost);

                // Frost color & restrained crystalline highlights
                float crystalShade = saturate(0.55 * fineNoise + 0.22 * crystalEdge + 0.13 * microCrystal + borderFrost * 0.28);
                half3 frostRgb = lerp(_DeepFrostColor.rgb, _FrostColor.rgb, crystalShade);
                frostRgb += half3(0.08, 0.11, 0.14) * (crystalEdge * 0.5 + microCrystal * 0.35);

                // Rim frost highlight along clearing boundary
                float rim = smoothstep(0.15, 0.42, effectiveFrost) * (1.0 - smoothstep(0.42, 0.80, effectiveFrost));
                frostRgb += _FrostColor.rgb * (rim * 0.24);

                // Ice-crack burst around clicked button
                float crackAlpha = 0.0;
                half3 crackRgb = half3(0.88, 0.96, 1.0);
                if (_CrackParams.z > 0.001)
                {
                    float2 cDelta = float2((uv.x - _CrackParams.x) * max(_CrackParams.w, 0.5), uv.y - _CrackParams.y);
                    float cDist = length(cDelta);
                    float angle = atan2(cDelta.y, cDelta.x);
                    float rays = abs(sin(angle * 7.0 + ValueNoise(aspectUV * 20.0) * 2.4));
                    float hairline = smoothstep(0.92, 0.995, rays);
                    float maxR = lerp(0.02, 0.24, _CrackParams.z);
                    float fadeOut = (1.0 - smoothstep(0.55, 1.0, _CrackParams.z)) * (1.0 - smoothstep(maxR * 0.5, maxR, cDist));
                    crackAlpha = hairline * fadeOut * 0.9;
                }

                float densityProfile = 0.85 + 0.15 * crystalShade;
                float frostAlpha = saturate(effectiveFrost * _FrostOpacity * densityProfile);
                float totalAlpha = saturate(frostAlpha + condensationAlpha + crackAlpha);

                half3 finalRgb = frostRgb;
                finalRgb = lerp(finalRgb, half3(0.76, 0.88, 0.96), saturate(condensationAlpha * 1.4) * (1.0 - frostAlpha));
                finalRgb += _CursorGlowColor.rgb * (cursorGlow * 0.45);
                finalRgb = lerp(finalRgb, crackRgb, saturate(crackAlpha));

                return half4(finalRgb, totalAlpha) * input.color;
            }
            ENDHLSL
        }
    }
}
