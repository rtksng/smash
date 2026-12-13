// Toy-like lit shader for every gameplay prop: vertex colour x tint x subtle detail texture, wrapped diffuse,
// normalized Blinn-Phong specular, sky-tinted rim, main-light shadows and distance fog. Opaque and transparent
// surfaces share the shader (blend state comes from material properties) so the SRP Batcher can batch them.
Shader "DominoSmash/Prop"
{
    Properties
    {
        [MainTexture] _BaseMap ("Detail (RGB)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.3
        _Smoothness ("Smoothness", Range(0, 1)) = 0.4
        _Specular ("Specular", Range(0, 1.5)) = 0.35
        _Rim ("Rim", Range(0, 1)) = 0.25
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.35
        _Emission ("Emission", Range(0, 4)) = 0
        [HideInInspector] _Surface ("Surface (0 opaque, 1 transparent)", Float) = 0
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _DetailStrength;
            half _Smoothness;
            half _Specular;
            half _Rim;
            half _Wrap;
            half _Emission;
            half _Surface;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        half3 DSVertexColor(half3 c)
        {
        #if defined(UNITY_COLORSPACE_GAMMA)
            return c;
        #else
            return SRGBToLinear(c);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = half4(DSVertexColor(input.color.rgb), input.color.a);
                return output;
            }

            half4 Frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 albedo = input.color.rgb * _BaseColor.rgb * lerp(half3(1, 1, 1), detail, _DetailStrength);
                half alpha = input.color.a * _BaseColor.a;
                bool transparent = _Surface > 0.5;

                half3 normalWS = normalize(input.normalWS);
                normalWS = isFrontFace ? normalWS : -normalWS;
                float3 positionWS = input.positionWS;
                half3 viewWS = GetWorldSpaceNormalizeViewDir(positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(positionWS, transparent);
                Light light = GetMainLight(shadowCoord, true, transparent);
                half attenuation = light.shadowAttenuation * light.distanceAttenuation;
                half ndotl = dot(normalWS, light.direction);
                half wrapped = saturate((ndotl + _Wrap) / (1.0h + _Wrap));
                half3 ambientProbe = max(half3(0, 0, 0), EvaluateAmbientProbeSRGB(normalWS));

                half3 halfDir = SafeNormalize(light.direction + viewWS);
                half exponent = exp2(_Smoothness * 10.0h + 1.0h);
                half spec = pow(saturate(dot(normalWS, halfDir)), exponent) * (exponent + 8.0h) * 0.0398h * _Specular;
                spec *= saturate(ndotl * 4.0h);
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewWS)), 4.0h);

                half3 color = albedo * light.color * (wrapped * attenuation);
                color += albedo * ambientProbe;
                color += light.color * (spec * attenuation);
                color += ambientProbe * (fresnel * _Rim * 1.6h);
                color += albedo * _Emission;
                if (transparent) alpha = saturate(alpha + fresnel * _Rim + spec * 0.35h);

                color = BlendDistanceFog(color, input.positionCS);
                return half4(color, alpha);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
