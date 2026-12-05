Shader "ChristmasTree/TreePreviewWireframe"
{
    Properties
    {
        _WireColor ("Wire Color", Color) = (0.35, 0.95, 0.72, 1)
        _FillColor ("Fill Color", Color) = (0.04, 0.10, 0.12, 0.75)
        _WireThickness ("Wire Thickness", Range(0.5, 4.0)) = 1.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Wireframe"
            Cull Off
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct v2g
            {
                float4 positionCS : SV_POSITION;
            };

            struct g2f
            {
                float4 positionCS : SV_POSITION;
                float3 bary : TEXCOORD0;
            };

            float4 _WireColor;
            float4 _FillColor;
            float _WireThickness;

            v2g vert(Attributes input)
            {
                v2g output;
                float4 worldPos = mul(unity_ObjectToWorld, float4(input.positionOS.xyz, 1.0));
                output.positionCS = mul(UNITY_MATRIX_VP, worldPos);
                return output;
            }

            [maxvertexcount(3)]
            void geom(triangle v2g input[3], inout TriangleStream<g2f> stream)
            {
                g2f o0;
                o0.positionCS = input[0].positionCS;
                o0.bary = float3(1.0, 0.0, 0.0);
                stream.Append(o0);

                g2f o1;
                o1.positionCS = input[1].positionCS;
                o1.bary = float3(0.0, 1.0, 0.0);
                stream.Append(o1);

                g2f o2;
                o2.positionCS = input[2].positionCS;
                o2.bary = float3(0.0, 0.0, 1.0);
                stream.Append(o2);
            }

            half4 frag(g2f input) : SV_Target
            {
                float3 d = fwidth(input.bary);
                float3 a3 = smoothstep(float3(0.0, 0.0, 0.0), d * _WireThickness, input.bary);
                float edgeFactor = min(min(a3.x, a3.y), a3.z);
                return lerp(_WireColor, _FillColor, edgeFactor);
            }
            ENDHLSL
        }
    }
}
