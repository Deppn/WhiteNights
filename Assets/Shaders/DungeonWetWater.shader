Shader "Dungeon/WetWater"
{
    Properties
    {
        _BaseColor("Water Tint", Color) = (0.025,0.105,0.13,0.78)
        _RippleColor("Ripple Tint", Color) = (0.16,0.32,0.37,1)
        _Speed("Ripple Speed", Range(0,2)) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _RippleColor;
            float _Speed;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.fog = ComputeFogFactor(pos.positionCS.z);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float time = _Time.y * _Speed;
                float flow = sin(p.x * 2.3 + sin(p.y * 1.7 + time) * 0.8 + time);
                float crossFlow = sin(p.y * 3.1 - p.x * 0.7 - time * 0.7);
                float lines = smoothstep(0.86, 1.0, flow * crossFlow);
                float shimmer = 0.025 * sin(p.x * 0.7 + p.y * 1.1 + time);
                half3 color = lerp(_BaseColor.rgb + shimmer, _RippleColor.rgb, lines * 0.38);
                return half4(MixFog(color, input.fog), _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
