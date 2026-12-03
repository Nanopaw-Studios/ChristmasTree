Shader "Hidden/ChristmasTree/SnowTrailStamp"
{
    Properties
    {
        _MainTex ("Previous Trail", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SnowTrailStamp"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            int _StampCount;
            float4 _StampPositions[16]; // xy = UV, z = UV radius, w = strength
            float _RefillAmount;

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

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float prev = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r;
                float val = saturate(prev - _RefillAmount);

                int count = min(_StampCount, 16);
                for (int i = 0; i < count; i++)
                {
                    float4 stamp = _StampPositions[i];
                    float dist = distance(input.uv, stamp.xy);
                    float mask = 1.0 - smoothstep(stamp.z * 0.45, max(stamp.z, 0.0001), dist);
                    val = max(val, mask * stamp.w);
                }

                return half4(val, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
