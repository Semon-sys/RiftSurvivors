// RiftSurvivors - fresnel shell for shields, hurt flashes and charge auras.
// Rim + scan band + erosion, URP unlit transparent. Tint per instance through MaterialPropertyBlock
// (_Rim, _Color, _Opacity, _Erosion).
Shader "Rift/FxShell"
{
    Properties
    {
        [HDR]_Color ("Body", Color) = (0.2, 0.8, 1, 0.25)
        [HDR]_Rim ("Rim", Color) = (0.55, 0.95, 1, 1)
        _RimPow ("Rim power", Range(0.5, 6)) = 2.2
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _Scan ("Scan band position", Range(0, 1)) = 0
        _ScanWidth ("Scan width", Range(0.005, 0.2)) = 0.035
        _Erosion ("Erosion", Range(0, 1)) = 0
        _NoiseTex ("Noise", 2D) = "gray" {}
        _NoiseAmt ("Noise breakup", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _Color, _Rim;
                float _RimPow, _Opacity, _Scan, _ScanWidth, _Erosion, _NoiseAmt, _Cull, _SrcBlend, _DstBlend;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float3 wnrm : TEXCOORD1; float2 uv : TEXCOORD2; float2 uv0 : TEXCOORD3; };
            V vert(A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.pos = p.positionCS;
                o.wpos = p.positionWS;
                o.wnrm = TransformObjectToWorldNormal(i.nrm);
                o.uv = TRANSFORM_TEX(i.uv, _NoiseTex);
                o.uv0 = i.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.wpos);
                float fres = 1 - saturate(dot(normalize(i.wnrm), view));
                float rim = pow(fres, _RimPow);
                float band = 1 - smoothstep(0, _ScanWidth, abs(i.uv0.y - _Scan));
                float n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uv * 2 + _Time.y * 0.05).r;
                float e = saturate(_Erosion + (n - 0.5) * _NoiseAmt * _Erosion);
                float a = saturate((rim * 0.9 + band * 0.55 + 0.05) * _Opacity) * (1 - e);
                half3 c = lerp(_Color.rgb, _Rim.rgb, saturate(rim + band * 0.6));
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
