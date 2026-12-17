// Adapted from ColinLeung-NiloCat/UnityURP-MobileDrawMeshInstancedIndirectExample (MIT License,
// Copyright (c) 2020 ColinLeung-NiloCat). See THIRD_PARTY.md. Changes for Ötüken on Unity 6 URP 17:
// buffers moved out of the material constant buffer, current shadow keywords, no grass-bending render
// texture (its render pass predates Render Graph), main light only.
Shader "Hidden/Otuken/DenseGrass"
{
    Properties
    {
        [MainColor] _BaseColor("BaseColor", Color) = (1,1,1,1)
        _GroundColor("_GroundColor", Color) = (0.5,0.5,0.5)
        _GrassWidth("_GrassWidth", Float) = 1
        _GrassHeight("_GrassHeight", Float) = 1
        _WindAIntensity("_WindAIntensity", Float) = 1.77
        _WindAFrequency("_WindAFrequency", Float) = 4
        _WindATiling("_WindATiling", Vector) = (0.1,0.1,0)
        _WindAWrap("_WindAWrap", Vector) = (0.5,0.5,0)
        _WindBIntensity("_WindBIntensity", Float) = 0.25
        _WindBFrequency("_WindBFrequency", Float) = 7.7
        _WindBTiling("_WindBTiling", Vector) = (.37,3,0)
        _WindBWrap("_WindBWrap", Vector) = (0.5,0.5,0)
        _WindCIntensity("_WindCIntensity", Float) = 0.125
        _WindCFrequency("_WindCFrequency", Float) = 11.7
        _WindCTiling("_WindCTiling", Vector) = (0.77,3,0)
        _WindCWrap("_WindCWrap", Vector) = (0.5,0.5,0)
        _RandomNormal("_RandomNormal", Float) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Cull Back
            ZTest LEqual
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                float _GrassWidth;
                float _GrassHeight;
                float _WindAIntensity;
                float _WindAFrequency;
                float2 _WindATiling;
                float2 _WindAWrap;
                float _WindBIntensity;
                float _WindBFrequency;
                float2 _WindBTiling;
                float2 _WindBWrap;
                float _WindCIntensity;
                float _WindCFrequency;
                float2 _WindCTiling;
                float2 _WindCWrap;
                half3 _BaseColor;
                half3 _GroundColor;
                half _RandomNormal;
            CBUFFER_END

            StructuredBuffer<float3> _AllInstancesTransformBuffer;
            StructuredBuffer<uint> _VisibleInstanceOnlyTransformIDBuffer;

            half3 ApplySingleDirectLight(Light light, half3 N, half3 V, half3 albedo, half positionOSY)
            {
                half3 H = normalize(light.direction + V);
                half directDiffuse = dot(N, light.direction) * 0.5 + 0.5; // half lambert fakes grass translucency
                float directSpecular = saturate(dot(N, H));
                directSpecular *= directSpecular;
                directSpecular *= directSpecular;
                directSpecular *= directSpecular;
                directSpecular *= 0.1 * positionOSY; // only the tips shine
                half3 lighting = light.color * (light.shadowAttenuation * light.distanceAttenuation);
                return (albedo * directDiffuse + directSpecular) * lighting;
            }

            Varyings vert(Attributes IN, uint instanceID : SV_InstanceID)
            {
                Varyings OUT;
                float3 pivot = _AllInstancesTransformBuffer[_VisibleInstanceOnlyTransformIDBuffer[instanceID]];
                float perGrassHeight = lerp(2, 5, (sin(pivot.x * 23.4643 + pivot.z) * 0.45 + 0.55)) * _GrassHeight;

                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp = UNITY_MATRIX_V[1].xyz;
                float3 camForward = -UNITY_MATRIX_V[2].xyz;

                float3 positionOS = IN.positionOS.x * camRight * _GrassWidth * (sin(pivot.x * 95.4643 + pivot.z) * 0.45 + 0.55);
                positionOS += IN.positionOS.y * camUp;
                positionOS.y *= perGrassHeight;

                float3 viewWS = _WorldSpaceCameraPos - pivot;
                float viewLen = length(viewWS);
                positionOS += camRight * IN.positionOS.x * max(0, viewLen * 0.0225); // hide sub-pixel flicker far away

                float3 positionWS = positionOS + pivot;
                float wind = 0;
                wind += (sin(_Time.y * _WindAFrequency + pivot.x * _WindATiling.x + pivot.z * _WindATiling.y) * _WindAWrap.x + _WindAWrap.y) * _WindAIntensity;
                wind += (sin(_Time.y * _WindBFrequency + pivot.x * _WindBTiling.x + pivot.z * _WindBTiling.y) * _WindBWrap.x + _WindBWrap.y) * _WindBIntensity;
                wind += (sin(_Time.y * _WindCFrequency + pivot.x * _WindCTiling.x + pivot.z * _WindCTiling.y) * _WindCWrap.x + _WindCWrap.y) * _WindCIntensity;
                wind *= IN.positionOS.y;
                positionWS += camRight * wind;
                OUT.positionCS = TransformWorldToHClip(positionWS);

                Light mainLight;
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
#else
                mainLight = GetMainLight();
#endif
                half3 randomAddToN = (_RandomNormal * sin(pivot.x * 82.32523 + pivot.z) + wind * -0.25) * camRight;
                half3 N = normalize(half3(0, 1, 0) + randomAddToN - camForward * 0.5);
                half3 V = viewWS / max(viewLen, 1e-4);
                half3 albedo = lerp(_GroundColor, _BaseColor, IN.positionOS.y);
                half3 lightingResult = SampleSH(half3(0, 1, 0)) * albedo;
                lightingResult += ApplySingleDirectLight(mainLight, N, V, albedo, IN.positionOS.y);
                OUT.color = MixFog(lightingResult, ComputeFogFactor(OUT.positionCS.z));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target { return half4(IN.color, 1); }
            ENDHLSL
        }
    }
}
