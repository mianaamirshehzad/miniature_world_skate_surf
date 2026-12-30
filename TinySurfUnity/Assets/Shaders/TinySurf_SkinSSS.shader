Shader "TinySurf/URP/SkinSSS"
{
    Properties
    {
        _BaseMap ("Skin Albedo", 2D) = "white" {}
        _BaseColor ("Skin Tint", Color) = (0.85, 0.65, 0.52, 1)
        _BumpMap ("Skin Normal", 2D) = "bump" {}
        _SubsurfaceColor ("Subsurface Scatter Color", Color) = (0.85, 0.28, 0.2, 1)
        _ScatterWrap ("Subsurface Wrap", Range(0, 1)) = 0.45
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 worldPos    : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 worldTangent: TEXCOORD3;
                float3 worldBitangent : TEXCOORD4;
                float fogCoord     : TEXCOORD5;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SubsurfaceColor;
                half _ScatterWrap;
                half _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.worldPos = posInputs.positionWS;
                OUT.worldNormal = normInputs.normalWS;
                OUT.worldTangent = normInputs.tangentWS;
                OUT.worldBitangent = normInputs.bitangentWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                half3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv));
                half3x3 tbn = half3x3(normalize(IN.worldTangent), normalize(IN.worldBitangent), normalize(IN.worldNormal));
                half3 N = normalize(mul(nTS, tbn));
                half3 V = normalize(GetWorldSpaceViewDir(IN.worldPos));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.worldPos));
                half rawNdotL = dot(N, mainLight.direction);
                half NdotL = saturate(rawNdotL);

                // Soft wrapped subsurface scattering term for realistic skin warmth
                half wrap = saturate((rawNdotL + _ScatterWrap) / (1.0h + _ScatterWrap));
                half3 sss = _SubsurfaceColor.rgb * saturate(wrap - NdotL) * 0.65h;

                half3 H = normalize(mainLight.direction + V);
                half spec = pow(saturate(dot(N, H)), exp2(8.0h * _Smoothness + 1.0h)) * 0.18h;

                half3 ambient = SampleSH(N) * albedo;
                half3 lit = ambient + (albedo * NdotL + sss + spec) * mainLight.color * mainLight.shadowAttenuation;
                lit = MixFog(lit, IN.fogCoord);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
}
