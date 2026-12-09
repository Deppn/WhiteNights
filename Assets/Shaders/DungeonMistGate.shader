Shader "Dungeon/MistGate"
{
    Properties
    {
        _BaseColor("Deep silver blue", Color) = (0.19,0.29,0.38,0.8)
        _HighlightColor("Mist silver", Color) = (0.65,0.79,0.88,1)
        _Speed("Upward drift", Float) = 0.18
        _Phase("Layer phase", Float) = 0
        _GroundMist("Ground mist", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Mist"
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
            half4 _BaseColor, _HighlightColor;
            float _Speed, _Phase, _GroundMist;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.uv = input.uv;
                output.fog = ComputeFogFactor(pos.positionCS.z);
                return output;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float mistNoise(float2 p)
            {
                return noise(p)*0.57 + noise(p*2.03+7.1)*0.28 + noise(p*4.07+13.7)*0.15;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float time = _Time.y * _Speed + _Phase;
                float2 flow = float2(uv.x*9, uv.y*2.3-time);
                flow.x += (mistNoise(float2(uv.x*3,uv.y*3-time*0.4))-0.5)*2.1;
                float billow = mistNoise(flow);
                float filaments = pow(saturate(mistNoise(flow*float2(2.8,0.8)+float2(0,time*0.3))), 2);
                // Soft arch, anchored at the threshold. No hard rectangular edge.
                float x = abs(uv.x*2-1);
                float archTop = 0.73 + 0.26*sqrt(saturate(1-x*x));
                float edge = (1-smoothstep(0.84,1,x)) *
                    (1-smoothstep(archTop-0.10,archTop,uv.y)) * smoothstep(0,0.055,uv.y);
                float alpha = edge * (0.43 + billow*0.49 + filaments*0.16);
                if (_GroundMist > 0.5)
                {
                    float2 p = (uv-0.5)*2;
                    float radial = 1-smoothstep(0.25,1,dot(p,p));
                    billow = mistNoise(uv*4 + float2(time*0.4,-time*0.25));
                    alpha = radial * smoothstep(0.25,0.75,billow);
                }
                half3 color = lerp(_BaseColor.rgb,_HighlightColor.rgb,saturate(billow*0.7+filaments*0.7));
                return half4(MixFog(color,input.fog), saturate(alpha*_BaseColor.a));
            }
            ENDHLSL
        }
    }
}
