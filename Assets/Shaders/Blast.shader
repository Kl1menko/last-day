// Fire of a gun shot. Every puff burns out by itself: white, yellow, orange, then brown smoke lit by the sun.
// Particle streams: position, colour (of the smoke), uv, age, random.
Shader "Front/Blast"
{
    Properties
    {
        _Glow ("Glow of the hottest part", Range(1, 12)) = 1.9
        _Burn ("How fast it burns out", Range(0.5, 5)) = 2.8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+51" }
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
                float _Glow, _Burn;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // A little closer to the eye, so that fire low over the ground does not sink into it.
                output.positionCS = TransformWorldToHClip(output.positionWS + normalize(GetCameraPositionWS() - output.positionWS) * 0.18);
                output.color = input.color;
                output.uv = float4(input.uv.xy * 2.0 - 1.0, input.uv.zw);
                return output;
            }

            // Round bulges with dark creases between them, as in a real fireball.
            float Puffs(float2 at) { return saturate(abs(Noise(at).r * 2.0 - 1.0) * 2.4); }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv.xy;
                float age = input.uv.z, away = length(uv);
                float2 at = uv * 0.16 + input.uv.w * float2(17.3, 31.7);
                at += (Noise(at * 1.3 + age * 0.1).rg - 0.5) * 0.10;
                float shape = Noise(at).g * 0.35 + Puffs(at * 1.4) * 0.30 + Puffs(at * 3.3 - age * 0.12) * 0.22 + Noise(at * 7.0).g * 0.13;
                float density = 1.0 - away + (shape - 0.42) * 1.1;
                float alpha = smoothstep(0.10, 0.40, density) * smoothstep(1.0, 0.82, away) * input.color.a;

                float eye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                alpha *= saturate((scene - eye) / 0.06);

                float heat = saturate(density * 0.9 + (shape - 0.42) * 1.5 + 0.42 - age * _Burn);
                float3 fire = lerp(float3(0.75, 0.10, 0.01), float3(1.0, 0.36, 0.04), smoothstep(0.12, 0.42, heat));
                fire = lerp(fire, float3(1.0, 0.68, 0.16), smoothstep(0.42, 0.75, heat));
                fire = lerp(fire, float3(1.0, 0.90, 0.58), smoothstep(0.78, 1.0, heat));
                fire *= lerp(0.55, _Glow, heat * heat);

                float3 up = UNITY_MATRIX_V[1].xyz, right = UNITY_MATRIX_V[0].xyz, toward = UNITY_MATRIX_V[2].xyz;
                float3 normal = normalize(uv.x * right * 0.5 + (shape - 0.35) * up + toward * 0.6);
                Light sun = GetMainLight();
                float3 smoke = input.color.rgb * (sun.color * saturate(dot(normal, sun.direction) * 0.5 + 0.5) * lerp(0.45, 1.0, shape) + SampleSH(normal));
                smoke = HideByFogOfWar(smoke, input.positionWS.xz);
                return half4(Haze(lerp(smoke, fire, smoothstep(0.03, 0.22, heat)), input.positionWS), alpha);
            }
            ENDHLSL
        }
    }
}
