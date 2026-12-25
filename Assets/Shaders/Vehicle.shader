// Machines with painted textures. Mask: R metal, G ambient occlusion, B team bands, A smoothness.
Shader "Front/Vehicle"
{
    Properties
    {
        [MainTexture] _BaseMap ("Paint", 2D) = "white" {}
        [Normal] _NormalMap ("Relief", 2D) = "bump" {}
        _MaskMap ("Metal, occlusion, team, smoothness", 2D) = "black" {}
        _TeamColor ("Team", Color) = (1, 1, 1, 1)
        _Brightness ("Brightness of the paint", Range(0.5, 3)) = 1.7
        _TeamTint ("Team colour over the paint", Range(0, 1)) = 0.2
        _Soot ("Soot of a hit unit", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "FrontWorld.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _TeamColor;
            float _Brightness;
            float _TeamTint;
            float _Soot;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 tangentWS : TEXCOORD2; float2 uv : TEXCOORD3; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = input.uv;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(Varyings input) : SV_Target
            {
                float3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                float4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv);
                float3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));
                float3 across = cross(input.normalWS, input.tangentWS.xyz) * input.tangentWS.w;
                float3 normal = normalize(input.tangentWS.xyz * relief.x + across * relief.y + input.normalWS * relief.z);

                float burnt = saturate(_Soot * 1.5 - Noise(input.positionWS.xz * 1.7 + input.positionWS.y).g * 0.6) * step(0.001, _Soot);
                // A hint of the team colour tells the sides apart from above, where the bands are too small.
                float grey = dot(paint, float3(0.3, 0.59, 0.11));
                paint = min(lerp(paint, grey * _TeamColor.rgb / dot(_TeamColor.rgb, float3(0.3, 0.59, 0.11)), _TeamTint) * _Brightness, 0.9);
                paint = lerp(paint, _TeamColor.rgb, mask.b);
                paint = lerp(paint, float3(0.020, 0.018, 0.017), burnt);
                float metal = mask.r * (1.0 - burnt);
                float rough = max(1.0 - mask.a * (1.0 - burnt), 0.08);

                float3 color = Lit(paint * (1.0 - metal), normal, input.positionWS, input.positionCS, 0.0) * lerp(0.45, 1.0, mask.g);

                // Reflections of the sun (GGX) and of the sky.
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                float3 middle = normalize(view + sun.direction);
                float3 mirror = lerp(float3(0.04, 0.04, 0.04), paint, metal);
                float nh = saturate(dot(normal, middle)), lh = saturate(dot(sun.direction, middle)), nl = saturate(dot(normal, sun.direction));
                float a2 = rough * rough * rough * rough;
                float d = nh * nh * (a2 - 1.0) + 1.00001;
                float spark = a2 / (d * d * max(0.1, lh * lh) * (rough * rough * 4.0 + 2.0));
                color += mirror * min(spark, 40.0) * nl * sun.shadowAttenuation * CloudShadow(input.positionWS.xz) * sun.color;
                float rim = pow(1.0 - saturate(dot(normal, view)), 5.0);
                color += (mirror + (1.0 - rough) * rim * 0.5) * SampleSH(reflect(-view, normal)) * mask.g;

                color = HideByFogOfWar(color, input.positionWS.xz);
                return half4(Haze(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Empty
            Varyings ShadowVert(Attributes input)
            {
                Varyings output = Vert(input);
                output.positionCS = ShadowClip(output.positionWS, output.normalWS);
                return output;
            }
            half4 Empty(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
