// The sky: haze at the horizon, blue above, the sun and two kinds of clouds. SunCycle.cs sets the colours.
Shader "Front/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "FrontWorld.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 way : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.way = input.positionOS.xyz;
                return output;
            }

            // A heap cloud is flat below and round above. 'high' goes from 0 at its floor to 1 at its top.
            float Density(float2 at, float high)
            {
                float2 wind = _Time.y * float2(0.0022, 0.0011);
                float heap = Noise0(at * 0.045 + wind).r * 0.70 + Noise0(at * 0.13 + wind * 1.6).g * 0.30;
                float curl = Noise0(at * 0.47 + wind * 2.5 + high * 0.21).b * 0.55 + Noise0(at * 1.35 + wind * 4.0 - high * 0.37).a * 0.45;
                float cover = heap - 0.455 - 0.25 * high * high - 0.12 * smoothstep(0.10, 0.0, high);
                return saturate(cover * 6.0 - curl * lerp(0.55, 1.25, high));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 way = normalize(input.way);
                Light sun = GetMainLight();
                float3 color = SkyGradient(way);
                float toSun = saturate(dot(way, sun.direction));
                color += sun.color * (pow(toSun, 8.0) * 0.07 + pow(toSun, 90.0) * 0.22 + smoothstep(0.99980, 0.99992, toSun) * 9.0);
                // The bend of the earth brings far clouds down to the horizon.
                float rise = way.y + 0.035;
                [branch] if (rise > 0.045)
                {
                    float2 far = way.xz / rise;
                    float feather = Noise0(far * float2(0.050, 0.016) + _Time.y * 0.0009).g * 0.6 + Noise0(far * float2(0.23, 0.06)).r * 0.4;
                    color = lerp(color, _FrontSkyHaze.rgb * 1.05 + sun.color * 0.05, smoothstep(0.52, 0.85, feather) * 0.45 * smoothstep(0.05, 0.3, rise));

                    const int steps = 16;
                    const float low = 1.0, thick = 0.6;
                    float dither = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                    float through = 1.0;
                    float3 light = 0.0;
                    // Towards the sun a thin edge glows.
                    float glow = 1.0 + 0.8 * pow(toSun, 6.0);
                    [loop] for (int i = 0; i < steps && through > 0.03; i++)
                    {
                        float high = (i + dither) / steps;
                        float2 at = far * (low + high * thick);
                        float dense = Density(at, high);
                        if (dense <= 0.004) continue;
                        float shade = Density(at + sun.direction.xz * 0.35, saturate(high + 0.35 * sun.direction.y));
                        float3 lit = sun.color * (0.07 + 0.30 * exp(-shade * 2.6) * (0.5 + 0.5 * high)) * glow + _FrontSkyHaze.rgb * lerp(0.54, 0.74, high);
                        float taken = 1.0 - exp(-dense * 0.55);
                        light += through * taken * lit;
                        through *= 1.0 - taken;
                    }
                    // Far clouds drown in the haze.
                    float clear = smoothstep(0.045, 0.17, rise);
                    color = lerp(color, color * through + light, clear);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
