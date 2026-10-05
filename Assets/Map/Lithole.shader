Shader "Custom/URP/Cone Hole Point Light"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.5

        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0, 2)) = 1

        _OcclusionMap("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0, 1)) = 1

        _EmissionMap("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)

        [HideInInspector] _ConeStart("Cone Start", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ConeEnd("Cone End", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ConeStartRadius("Cone Start Radius", Float) = 0
        [HideInInspector] _ConeEndRadius("Cone End Radius", Float) = 0
        [HideInInspector] _ConeSoftness("Cone Softness", Float) = 0

        [HideInInspector] _EndSphereCenter("End Sphere Center", Vector) = (0, 0, 0, 0)
        [HideInInspector] _EndSphereRadius("End Sphere Radius", Float) = 0
        [HideInInspector] _EndSphereScale("End Sphere Scale", Vector) = (1, 1, 1, 0)
        [HideInInspector] _EndSphereSoftness("End Sphere Softness", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        Pass
        {
            Name "ForwardLit"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            Cull Back
            ZWrite On
            ZTest LEqual
            AlphaToMask On

            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS

            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            TEXTURE2D(_OcclusionMap);
            SAMPLER(sampler_OcclusionMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;

                half _Metallic;
                half _Smoothness;

                half _BumpScale;

                half _OcclusionStrength;
                half4 _EmissionColor;

                float4 _ConeStart;
                float4 _ConeEnd;
                float _ConeStartRadius;
                float _ConeEndRadius;
                float _ConeSoftness;

                float4 _EndSphereCenter;
                float _EndSphereRadius;
                float4 _EndSphereScale;
                float _EndSphereSoftness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;

                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;

                float2 uv : TEXCOORD3;

                half3 viewDirWS : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;

                half fogFactor : TEXCOORD6;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = positionInput.positionCS;
                output.positionWS = positionInput.positionWS;

                output.normalWS = normalInput.normalWS;

                output.tangentWS = half4(
                    normalInput.tangentWS.xyz,
                    input.tangentOS.w * GetOddNegativeScale()
                );

                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                output.viewDirWS = GetWorldSpaceViewDir(positionInput.positionWS);
                output.shadowCoord = TransformWorldToShadowCoord(positionInput.positionWS);

                output.fogFactor = ComputeFogFactor(output.positionCS.z);

                return output;
            }

            half GetConeAlpha(float3 positionWS)
            {
                if (_ConeStartRadius <= 0.0001 && _ConeEndRadius <= 0.0001)
                {
                    return 1.0h;
                }

                float3 startPos = _ConeStart.xyz;
                float3 endPos = _ConeEnd.xyz;

                float3 axis = endPos - startPos;
                float axisLengthSqr = dot(axis, axis);

                if (axisLengthSqr <= 0.0001)
                {
                    return 1.0h;
                }

                float t = dot(positionWS - startPos, axis) / axisLengthSqr;
                t = saturate(t);

                float3 closestPoint = startPos + axis * t;

                float coneRadius = lerp(_ConeStartRadius, _ConeEndRadius, t);
                float distanceToAxis = distance(positionWS, closestPoint);

                float softness = max(_ConeSoftness, 0.0001);
                float innerRadius = max(coneRadius - softness, 0.0);

                half alpha = smoothstep(innerRadius, coneRadius, distanceToAxis);

                return alpha;
            }

            half GetEndSphereAlpha(float3 positionWS)
            {
                if (_EndSphereRadius <= 0.0001)
                {
                    return 1.0h;
                }

                float3 center = _EndSphereCenter.xyz;

                float3 scaleValue = abs(_EndSphereScale.xyz);
                scaleValue = max(scaleValue, float3(0.0001, 0.0001, 0.0001));

                float3 localPos = (positionWS - center) / scaleValue;
                float distanceToSphere = length(localPos);

                float softness = max(_EndSphereSoftness, 0.0001);
                float innerRadius = max(_EndSphereRadius - softness, 0.0);

                half alpha = smoothstep(innerRadius, _EndSphereRadius, distanceToSphere);

                return alpha;
            }

            // Ujung rata: bagian di belakang bidang yang melewati karakter
            // (tegak lurus arah kamera ke karakter) tidak ikut dilubangi.
            // _ConeStart.w = 1 menyalakan ujung rata.
            // _ConeEnd.w = geser bidang ke arah kamera, dalam meter.
            half GetFlatEndMask(float3 positionWS)
            {
                if (_ConeStart.w < 0.5)
                {
                    return 0.0h;
                }

                float3 axis = _ConeEnd.xyz - _ConeStart.xyz;
                float axisLength = length(axis);

                if (axisLength <= 0.0001)
                {
                    return 0.0h;
                }

                float distancePastEnd =
                    dot(positionWS - _ConeEnd.xyz, axis / axisLength) + _ConeEnd.w;

                return smoothstep(-0.05, 0.0, distancePastEnd);
            }

            half GetFinalHoleAlpha(float3 positionWS)
            {
                half coneAlpha = GetConeAlpha(positionWS);
                half endSphereAlpha = GetEndSphereAlpha(positionWS);

                return max(min(coneAlpha, endSphereAlpha), GetFlatEndMask(positionWS));
            }

            float DitherNoise(float2 screenPosition)
            {
                return frac(52.9829189 * frac(0.06711056 * screenPosition.x + 0.00583715 * screenPosition.y));
            }

            half3 GetNormalWS(Varyings input)
            {
                half4 normalSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv);
                half3 normalTS = UnpackNormalScale(normalSample, _BumpScale);

                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);

                half3 tangentWS = normalize(input.tangentWS.xyz);
                half tangentSign = input.tangentWS.w;

                half3 bitangentWS = normalize(cross(normalWS, tangentWS) * tangentSign);

                half3x3 tangentToWorld = half3x3(
                    tangentWS,
                    bitangentWS,
                    normalWS
                );

                return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
            }

            half3 CalculateOneLight(
                Light lightData,
                half3 albedo,
                half3 normalWS,
                half3 viewDirWS,
                half metallic,
                half smoothness
            )
            {
                half3 lightDirection = normalize(lightData.direction);

                half NdotL = saturate(dot(normalWS, lightDirection));

                half attenuation = lightData.distanceAttenuation * lightData.shadowAttenuation;

                half3 radiance = lightData.color * attenuation * NdotL;

                half3 diffuseColor = albedo * (1.0h - metallic);

                half3 halfDir = SafeNormalize(lightDirection + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfDir));

                half specPower = exp2(4.0h + smoothness * 8.0h);
                half specAmount = pow(NdotH, specPower) * smoothness;

                half3 specColor = lerp(
                    half3(0.04h, 0.04h, 0.04h),
                    albedo,
                    metallic
                );

                half3 diffuse = diffuseColor * radiance;
                half3 specular = specColor * specAmount * lightData.color * attenuation * NdotL;

                return diffuse + specular;
            }

            half3 CalculateAllLights(
                InputData inputData,
                half3 albedo,
                half3 normalWS,
                half3 viewDirWS,
                half metallic,
                half smoothness,
                half occlusion
            )
            {
                half3 finalColor = 0;

                half3 bakedGI = SampleSH(normalWS);
                finalColor += bakedGI * albedo * occlusion;

                Light mainLight = GetMainLight(inputData.shadowCoord);

                finalColor += CalculateOneLight(
                    mainLight,
                    albedo,
                    normalWS,
                    viewDirWS,
                    metallic,
                    smoothness
                );

                #if defined(_ADDITIONAL_LIGHTS)

                    #if USE_CLUSTER_LIGHT_LOOP
                        UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                        {
                            Light additionalLight = GetAdditionalLight(
                                lightIndex,
                                inputData.positionWS,
                                half4(1, 1, 1, 1)
                            );

                            finalColor += CalculateOneLight(
                                additionalLight,
                                albedo,
                                normalWS,
                                viewDirWS,
                                metallic,
                                smoothness
                            );
                        }
                    #endif

                    uint pixelLightCount = GetAdditionalLightsCount();

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light additionalLight = GetAdditionalLight(
                            lightIndex,
                            inputData.positionWS,
                            half4(1, 1, 1, 1)
                        );

                        finalColor += CalculateOneLight(
                            additionalLight,
                            albedo,
                            normalWS,
                            viewDirWS,
                            metallic,
                            smoothness
                        );
                    LIGHT_LOOP_END

                #endif

                return finalColor;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseMap = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 baseColor = baseMap * _BaseColor;

                half finalHoleAlpha = GetFinalHoleAlpha(input.positionWS);

                float noise = DitherNoise(input.positionCS.xy);
                clip(finalHoleAlpha - noise);

                half3 normalWS = GetNormalWS(input);
                half3 viewDirWS = SafeNormalize(input.viewDirWS);

                half occlusionSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).g;
                half occlusion = lerp(1.0h, occlusionSample, _OcclusionStrength);

                half3 emissionMap = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                half3 emission = emissionMap * _EmissionColor.rgb;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = input.shadowCoord;
                inputData.fogCoord = input.fogFactor;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half3 finalColor = CalculateAllLights(
                    inputData,
                    baseColor.rgb,
                    normalWS,
                    viewDirWS,
                    _Metallic,
                    _Smoothness,
                    occlusion
                );

                finalColor += emission;
                finalColor = MixFog(finalColor, input.fogFactor);

                return half4(finalColor, 1);
            }

            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}