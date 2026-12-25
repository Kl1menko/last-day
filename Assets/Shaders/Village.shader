// Houses, bridges and other things of Village.cs. Thirty-two materials lie in one array, alpha is their height.
// uv: place on the material, its number, nothing. Vertex colour is a tint, halved to fit into 0..1.
Shader "Front/Village"
{
    Properties
    {
        _Looks ("Materials", 2DArray) = "" {}
        _Bump ("Depth of the materials", Range(0, 0.05)) = 0.006
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "FrontWorld.hlsl"

        TEXTURE2D_ARRAY(_Looks); SAMPLER(sampler_Looks);
        CBUFFER_START(UnityPerMaterial)
            float _Bump;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float3 uv : TEXCOORD2; half3 color : COLOR; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = input.uv.xyz;
            output.color = input.color.rgb * 2.0;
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

            // Tilts the normal by the slope of the height on screen, so meshes need no tangents.
            float3 Bumped(float3 normal, float3 position, float height)
            {
                float3 dx = ddx(position), dy = ddy(position);
                float3 a = cross(dy, normal), b = cross(normal, dx);
                float area = dot(dx, a);
                float3 slope = sign(area) * (ddx(height) * a + ddy(height) * b);
                return normalize(abs(area) * normal - slope);
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float layer = floor(input.uv.z);
                float4 look = SAMPLE_TEXTURE2D_ARRAY(_Looks, sampler_Looks, input.uv.xy, layer);
                float3 normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                float3 color = look.rgb * input.color * lerp(0.82, 1.12, Noise(input.positionWS.xz * 0.6).g);
                normal = Bumped(normal, input.positionWS, look.a * _Bump);
                color = Lit(color, normal, input.positionWS, input.positionCS, 0.1);
                // Glass of houses and cars; the frame is higher than the glass.
                if (layer == 9.0 || layer == 29.0) color += Glint(normal, input.positionWS, 120.0) * step(look.a, 0.5) * 2.0;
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
