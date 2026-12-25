// Round soft particles with torn edges. Smoke is lit by the sun, fire glows by itself.
Shader "Front/Smoke"
{
    Properties
    {
        _Glow ("Glow, zero for smoke", Range(0, 12)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "FrontWorld.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float away = length(input.uv);
                float2 at = input.positionWS.xz * 0.55 + input.positionWS.y * float2(0.45, -0.4) - _Time.y * float2(0.02, 0.05);
                float torn = Noise(at).r * 0.6 + Noise(at * 2.7).g * 0.4;
                float alpha = smoothstep(1.0, 0.25, away + (torn - 0.5) * 1.1) * step(away, 1.0) * smoothstep(1.0, 0.85, away) * input.color.a;

                float eye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                alpha *= saturate((scene - eye) / 0.18);

                float3 color = input.color.rgb;
                if (_Glow > 0.0)
                {
                    // Hot in the middle, red and dark at the torn edge.
                    color = lerp(color * float3(0.6, 0.18, 0.06), color, smoothstep(0.75, 0.1, away + (torn - 0.5))) * _Glow;
                }
                else
                {
                    // The camera turns every particle to itself, so the noise has to stand in for its shape.
                    float3 up = UNITY_MATRIX_V[1].xyz, toward = UNITY_MATRIX_V[2].xyz;
                    float3 normal = normalize((torn - 0.5) * up + toward * 0.6 + up * 0.5);
                    Light sun = GetMainLight();
                    float light = saturate(dot(normal, sun.direction) * 0.5 + 0.5);
                    color *= sun.color * light * lerp(0.55, 1.0, torn) * 0.75 + SampleSH(normal);
                    color = HideByFogOfWar(color, input.positionWS.xz);
                }
                return half4(Haze(color, input.positionWS), alpha);
            }
            ENDHLSL
        }
    }
}
