// The river. Vertex colour red is the depth of the water in units.
Shader "Front/Water"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "FrontWorld.hlsl"

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float depth : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.depth = input.color.r;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 at = input.positionWS.xz;
                float2 flow = _Time.y * float2(0.035, 0.012);
                float4 a = Noise(at * 0.35 - flow);
                // The layers are turned against each other and calm patches lie between gusts, so the tile does not show.
                float2 turned = float2(at.x * 0.79 - at.y * 0.61, at.x * 0.61 + at.y * 0.79);
                float4 b = Noise(turned * 0.83 - flow * 2.3 + 0.37);
                float gust = Noise(turned * 0.043 + flow * 0.2).r;
                float away = distance(input.positionWS, GetCameraPositionWS());
                float2 ripple = (a.rg + b.ba - 1.0) * 0.34 * lerp(0.35, 1.1, gust) / (1.0 + away * 0.035);
                float3 normal = normalize(float3(ripple.x, 1.0, ripple.y));
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float shade = sun.shadowAttenuation * CloudShadow(at);
                float deep = smoothstep(0.05, 0.42, input.depth);
                float3 color = lerp(float3(0.10, 0.125, 0.085), float3(0.022, 0.055, 0.07), deep);
                color *= sun.color * (0.35 + 0.65 * shade) + SampleSH(normal);
                float fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(normal, view)), 4.0);
                color = lerp(color, SkyMirror(reflect(-view, normalize(float3(ripple.x * 0.35, 1.0, ripple.y * 0.35)))) * 0.85, saturate(fresnel * 0.9 + 0.05));
                float glint = pow(saturate(dot(normal, normalize(view + sun.direction))), 140.0);
                color += sun.color * glint * shade * 0.7;
                float foam = smoothstep(0.10, 0.02, input.depth + (b.r - 0.5) * 0.12);
                color = lerp(color, float3(0.55, 0.57, 0.53), foam * 0.35);

                color = MarkArea(HideByFogOfWar(color, at), at);
                return half4(Haze(color, input.positionWS), smoothstep(0.0, 0.07, input.depth) * 0.94);
            }
            ENDHLSL
        }
    }
}
