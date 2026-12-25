// Trees and bushes built by Woods.cs. Leaves are cut out of a sheet with pictures of branches.
// uv: place on the sheet, shade inside the crown, sway in the wind (0 for wood). Vertex colour tints the leaves.
Shader "Front/Tree"
{
    Properties
    {
        _BaseMap ("Foliage", 2D) = "white" {}
        _Cutoff ("Cut-out", Range(0, 1)) = 0.4
        _Wind ("Wind", Range(0, 0.2)) = 0.03
        _Meadow ("Takes the colour of the meadow, by alpha of the vertex", Range(0, 1)) = 0
        _Reach ("Seen from this distance, 0 is always", Float) = 0
        _Glow ("Sun through the leaves", Range(0, 2)) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "FrontWorld.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float _Cutoff, _Wind, _Glow, _Meadow, _Reach;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float4 uv : TEXCOORD2; half4 color : COLOR; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 position = TransformObjectToWorld(input.positionOS.xyz);
            float gust = SAMPLE_TEXTURE2D_LOD(_FrontNoise, sampler_LinearRepeat, position.xz * 0.03 - _Time.y * 0.035, 0).r;
            float sway = sin(_Time.y * 2.1 + position.x * 1.7 + position.z * 1.3) * 0.35 + (gust - 0.35) * 3.0;
            // Every branch also trembles by itself.
            sway += sin(_Time.y * 5.3 + position.x * 31.0 + position.y * 23.0 + position.z * 27.0) * 0.18;
            position.xz += float2(0.9, 0.45) * sway * input.uv.w * _Wind;
            output.positionWS = position;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(position);
            output.uv = input.uv;
            output.color = input.color;
            // Grass sinks into the ground far from the camera and costs nothing there.
            if (_Reach > 0.0)
            {
                float shown = saturate((_Reach - distance(position, _WorldSpaceCameraPos)) / (_Reach * 0.35));
                output.positionWS.y -= (1.0 - shown) * 0.5;
                output.positionCS = TransformWorldToHClip(output.positionWS);
            }
            return output;
        }

        half4 Cut(Varyings input)
        {
            half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy);
            clip(leaf.a - _Cutoff);
            return leaf;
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
                float3 color = Cut(input).rgb;
                color = lerp(color, dot(color, float3(0.2126, 0.7152, 0.0722)) / 0.16 * MeadowColor(Dryness(input.positionWS.xz)), _Meadow * input.color.a);
                color *= input.color.rgb * input.uv.z;
                float3 normal = normalize(input.normalWS);
                float3 lit = Lit(color, normal, input.positionWS, input.positionCS, 0.45);
                // Looking towards the sun, leaves glow yellow-green.
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float through = pow(saturate(dot(-view, _MainLightPosition.xyz)), 3.0) * step(0.01, input.uv.w);
                lit += color * float3(1.2, 1.1, 0.4) * _MainLightColor.rgb * through * _Glow;
                lit = HideByFogOfWar(lit, input.positionWS.xz);
                return half4(Haze(lit, input.positionWS), 1);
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
            half4 Empty(Varyings input) : SV_Target { Cut(input); return 0; }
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
            half Depth(Varyings input) : SV_Target { Cut(input); return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(Varyings input) : SV_Target { Cut(input); return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
