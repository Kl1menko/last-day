// Trees, grass, rocks, buildings and units. Colour comes from vertices.
// Its alpha is the gloss of metal and glass, used only by materials with _Gloss.
// uv.x says how far the wind moves a vertex, uv.y is random for every face.
Shader "Front/Prop"
{
    Properties
    {
        _Wind ("Wind", Range(0, 0.2)) = 0.035
        _Soot ("Soot of a hit unit", Range(0, 1)) = 0
        _Gloss ("Gloss", Range(0, 8)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "FrontWorld.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Wind;
            float _Soot;
            float _Gloss;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : COLOR; float patch : TEXCOORD2; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 position = TransformObjectToWorld(input.positionOS.xyz);
            float gust = SAMPLE_TEXTURE2D_LOD(_FrontNoise, sampler_LinearRepeat, position.xz * 0.03 - _Time.y * 0.035, 0).r;
            float sway = sin(_Time.y * 2.1 + position.x * 1.7 + position.z * 1.3) * 0.35 + (gust - 0.35) * 3.0;
            position.xz += float2(0.9, 0.45) * sway * input.uv.x * _Wind;
            output.positionWS = position;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(position);
            output.color = input.color;
            output.patch = input.uv.y;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            half4 Frag(Varyings input) : SV_Target
            {
                float3 color = input.color.rgb * lerp(0.75, 1.25, Noise(input.positionWS.xz * 1.3 + input.positionWS.y * 0.9).g);
                color = lerp(color, float3(0.022, 0.020, 0.019), saturate(_Soot * 1.5 - input.patch * 0.5) * step(0.001, _Soot));
                color = Lit(color, normalize(input.normalWS), input.positionWS, input.positionCS, 0.3);
                if (_Gloss > 0.0) color += Glint(normalize(input.normalWS), input.positionWS, 90.0) * input.color.a * _Gloss * (1.0 - _Soot);
                color = HideByFogOfWar(color, input.positionWS.xz);
                return half4(Haze(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off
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
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
