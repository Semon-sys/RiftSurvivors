// Stylized URP terrain + foliage shader for RiftSurvivors.
// - Triplanar base-map sampling (no UV stretching on cliffs)
// - Vertex-colour multiply (the mottled moss / facet shading from TerrainBuilder)
// - Optional wind sway for instanced foliage
// - Main light with soft shadows, SH ambient, linear fog, emission
// Flat shading comes from the mesh normals; this shader never smooths them.
Shader "Rift/Stylized Terrain"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _TextureScale ("World Texture Scale", Float) = 0.15
        _TriplanarSharpness ("Triplanar Sharpness", Float) = 6
        _Smoothness ("Smoothness", Range(0,1)) = 0.1
        _VertexColorStrength ("Vertex Color Strength", Range(0,1)) = 1
        _WindStrength ("Wind Strength", Float) = 0
        _WindSpeed ("Wind Speed", Float) = 1
        _AmbientBoost ("Ambient Boost", Float) = 1
        _HeightFogColor ("Height Fog Color", Color) = (0.14, 0.22, 0.22, 1)
        _HeightFogDensity ("Height Fog Density", Range(0,1)) = 0
        _HeightFogBase ("Height Fog Base Y", Float) = 1.5
        _HeightFogFalloff ("Height Fog Falloff", Float) = 0.12
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _EmissionStrength ("Emission Strength", Float) = 0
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
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _TextureScale;
            float _TriplanarSharpness;
            float _Smoothness;
            float _VertexColorStrength;
            float _WindStrength;
            float _WindSpeed;
            float _AmbientBoost;
            float4 _HeightFogColor;
            float _HeightFogDensity;
            float _HeightFogBase;
            float _HeightFogFalloff;
            float4 _EmissionColor;
            float _EmissionStrength;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Shared wind displacement in world space: bigger sway toward the top of the
        // mesh (object-space Y). Used by every pass so shadows match the moved mesh.
        float3 ApplyWind(float3 positionOS, float3 positionWS)
        {
            if (_WindStrength <= 0.0001) return positionWS;
            float heightMask = saturate(positionOS.y * 0.5 + 0.5);
            float phase = _Time.y * _WindSpeed + positionWS.x * 0.18 + positionWS.z * 0.13;
            float sway = sin(phase) + 0.35 * sin(phase * 2.7 + 1.3);
            positionWS.x += sway * _WindStrength * heightMask;
            positionWS.z += cos(phase * 0.7) * _WindStrength * 0.5 * heightMask;
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex ForwardVertex
            #pragma fragment ForwardFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 color : COLOR;
                float4 shadowCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ForwardVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(input.positionOS.xyz, positionWS);

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                output.shadowCoord = TransformWorldToShadowCoord(positionWS);
                return output;
            }

            half4 ForwardFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normalWS = normalize(input.normalWS);

                // Triplanar blend: one texture sample per axis, weighted by the
                // world-space normal so vertical cliff faces never stretch.
                float3 blend = pow(abs(normalWS), _TriplanarSharpness);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);
                float3 p = input.positionWS * _TextureScale;
                half4 sampleX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy);
                half4 sampleY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz);
                half4 sampleZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy);
                half3 albedo = (sampleX * blend.x + sampleY * blend.y + sampleZ * blend.z).rgb * _BaseColor.rgb;

                half3 vertexColor = lerp(half3(1, 1, 1), input.color.rgb, _VertexColorStrength);
                albedo *= vertexColor;

                // DEBUG bisect: unlit flatten
                return half4(albedo, 1.0);

                Light mainLight = GetMainLight(input.shadowCoord);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half3 lighting = mainLight.color * (ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation);

                half3 ambient = SampleSH(normalWS) * _AmbientBoost;
                half3 color = albedo * (lighting + ambient);

                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 halfDir = normalize(mainLight.direction + viewDir);
                half specular = pow(saturate(dot(normalWS, halfDir)), 32.0) * _Smoothness;
                color += mainLight.color * specular * ndl * mainLight.shadowAttenuation;

                color += _EmissionColor.rgb * _EmissionStrength;
                color = MixFog(color, input.positionWS);

                // Height fog: mist pools in the valleys and fades on the hilltops.
                float altitude = max(0.0, input.positionWS.y - _HeightFogBase);
                float heightFog = saturate(_HeightFogDensity * exp(-altitude * _HeightFogFalloff));
                color = lerp(color, _HeightFogColor.rgb, heightFog);
                return half4(color, 1.0);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVertex(ShadowAttributes input)
            {
                ShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(input.positionOS.xyz, positionWS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFragment(ShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVertex(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(input.positionOS.xyz, positionWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 DepthFragment(DepthVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
