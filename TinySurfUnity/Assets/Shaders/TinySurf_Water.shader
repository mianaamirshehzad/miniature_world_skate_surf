Shader "TinySurf/URP/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.18, 0.48, 0.40, 0.78)
        _DeepColor ("Deep Color", Color) = (0.04, 0.16, 0.14, 0.96)
        _DepthMaxDistance ("Depth Max Distance", Float) = 2.5
        _FoamColor ("Foam Color", Color) = (0.92, 0.97, 0.98, 1)
        _FoamDistance ("Foam Distance", Float) = 0.45
        _NormalMap ("Ripple Normal Map", 2D) = "bump" {}
        _NormalStrength ("Ripple Strength", Range(0, 1)) = 0.45
        _RippleSpeed ("Ripple Scroll Speed", Float) = 0.12
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 3.5
        _SpecPower ("Sun Specular Power", Float) = 96
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 200
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos    : TEXCOORD0;
                float2 uv          : TEXCOORD1;
                float4 screenPos   : TEXCOORD2;
                float fogCoord     : TEXCOORD3;
            };

            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

            // Global uniforms pushed by WaterSurfaceSampler.cs
            float _WaveTime;
            float _WaveAmplitude;
            float _WaveFrequency;

            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                float _DepthMaxDistance;
                half4 _FoamColor;
                float _FoamDistance;
                half _NormalStrength;
                float _RippleSpeed;
                half _FresnelPower;
                half _SpecPower;
            CBUFFER_END

            float EvalWave(float3 wp)
            {
                float w1 = sin(wp.x * _WaveFrequency * 1.3 + wp.z * _WaveFrequency * 0.8 + _WaveTime);
                float w2 = sin(wp.z * _WaveFrequency * 2.1 - _WaveTime * 1.4) * 0.6;
                float w3 = cos(wp.x * _WaveFrequency * 3.1 + wp.z * _WaveFrequency * 2.4 + _WaveTime * 1.8) * 0.3;
                return (w1 + w2 + w3) * (_WaveAmplitude * 0.55);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 wp = TransformObjectToWorld(IN.positionOS.xyz);
                wp.y += EvalWave(wp);
                OUT.worldPos = wp;
                OUT.positionHCS = TransformWorldToHClip(wp);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _NormalMap);
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Depth-based color & shoreline foam
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float waterEyeDepth = IN.screenPos.w;
                float depthDiff = saturate((sceneEyeDepth - waterEyeDepth) / max(0.01, _DepthMaxDistance));

                half4 waterCol = lerp(_ShallowColor, _DeepColor, depthDiff);
                float foamMask = 1.0 - saturate((sceneEyeDepth - waterEyeDepth) / max(0.01, _FoamDistance));

                // Dual-scrolling ripple normals
                float2 uv1 = IN.uv + float2(0.0, -_Time.y * _RippleSpeed);
                float2 uv2 = IN.uv * 1.4 + float2(_Time.y * _RippleSpeed * 0.35, -_Time.y * _RippleSpeed * 0.7);
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2));
                half3 nTS = normalize(half3((n1.xy + n2.xy) * _NormalStrength, 1.0h));
                half3 N = normalize(half3(nTS.x, 1.0h, nTS.y));

                half3 V = normalize(GetWorldSpaceViewDir(IN.worldPos));
                half fresnel = pow(1.0h - saturate(dot(N, V)), _FresnelPower);

                Light mainLight = GetMainLight();
                half3 R = reflect(-mainLight.direction, N);
                half spec = pow(saturate(dot(R, V)), _SpecPower) * 0.85h;

                half3 skyRefl = SampleSH(reflect(-V, N));
                half3 col = lerp(waterCol.rgb, skyRefl, fresnel * 0.75h) + spec * mainLight.color;
                col = lerp(col, _FoamColor.rgb, foamMask * 0.65h);
                col = MixFog(col, IN.fogCoord);

                half alpha = saturate(waterCol.a + foamMask * 0.35h + fresnel * 0.2h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
