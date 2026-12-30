Shader "TinySurf/URP/WetWood"
{
    Properties
    {
        _BaseMap ("Wood Albedo", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _BumpMap ("Wood Normal", 2D) = "bump" {}
        _EdgeWearColor ("Worn Edge Tint", Color) = (0.78, 0.65, 0.48, 1)
        _EdgeWearStrength ("Worn Edge Strength", Range(0, 1)) = 0.25
        _Roughness ("Dry Roughness", Range(0.05, 1)) = 0.68
        _Wetness ("Wetness", Range(0, 1)) = 0.0
        _WetDarken ("Wet Darken Factor", Range(0.2, 1)) = 0.48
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
                half4 _EdgeWearColor;
                half _EdgeWearStrength;
                half _Roughness;
                half _Wetness;
                half _WetDarken;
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

                // Subtle worn-edge brightening along UV borders
                float edgeMask = smoothstep(0.32, 0.49, max(abs(IN.uv.x - 0.5), abs(IN.uv.y - 0.5)));
                albedo = lerp(albedo, _EdgeWearColor.rgb, edgeMask * _EdgeWearStrength);

                // Wetness darkens wood porosity and makes surface glossy
                albedo *= lerp(1.0h, _WetDarken, _Wetness);
                half roughness = lerp(_Roughness, 0.08h, _Wetness);
                half smoothness = 1.0h - roughness;

                half3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv));
                half3x3 tbn = half3x3(normalize(IN.worldTangent), normalize(IN.worldBitangent), normalize(IN.worldNormal));
                half3 N = normalize(mul(nTS, tbn));
                half3 V = normalize(GetWorldSpaceViewDir(IN.worldPos));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.worldPos));
                half NdotL = saturate(dot(N, mainLight.direction));
                half3 H = normalize(mainLight.direction + V);
                half specPower = exp2(10.0h * smoothness + 1.0h);
                half spec = pow(saturate(dot(N, H)), specPower) * lerp(0.15h, 0.9h, _Wetness);

                half3 ambient = SampleSH(N) * albedo;
                half3 lit = ambient + (albedo * NdotL + spec) * mainLight.color * mainLight.shadowAttenuation;
                lit = MixFog(lit, IN.fogCoord);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
}
