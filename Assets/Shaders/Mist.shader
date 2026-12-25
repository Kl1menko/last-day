// Mist with real volume. A ray walks from the camera through a box over the whole land and gathers what it meets.
Shader "Front/Mist"
{
    Properties
    {
        _HiddenDensity ("Density over hidden cells", Range(0, 4)) = 0.62
        _OpenDensity ("Density over visible land", Range(0, 1)) = 0.05
        _FarDensity ("Density far away", Range(0, 1)) = 0.16
        _HiddenTop ("Height of the billows over hidden cells", Range(0, 4)) = 2.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            // The box is turned inside out: its far sides are drawn, so the camera may be inside it.
            ZTest Always
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "FrontWorld.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #define MAX_STEPS 36
            #define FLOOR -0.4
            #define CEILING 4.4
            #define LONGEST 120.0

            CBUFFER_START(UnityPerMaterial)
                float _HiddenDensity;
                float _OpenDensity;
                float _FarDensity;
                float _HiddenTop;
            CBUFFER_END

            TEXTURE2D(_FrontHeight);
            float4 _FrontLand; // xy: corner, zw: size

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float4 NoiseAt(float2 at) { return SAMPLE_TEXTURE2D_LOD(_FrontNoise, sampler_LinearRepeat, at, 0); }

            // Two flat noises sliding over each other with height stand in for a solid one.
            float Billows(float3 p)
            {
                float2 drift = _Time.y * float2(0.0065, 0.003);
                float broad = NoiseAt(p.xz * 0.045 + p.y * float2(0.021, -0.017) - drift).r;
                float puffs = NoiseAt(p.xz * 0.15 + p.y * float2(-0.06, 0.075) - drift * 2.4).g;
                return broad * 0.55 + puffs * 0.45;
            }

            struct Place { float hidden, top, amount; };

            // What does not change with height: how thick the mist is here and how high it may rise.
            Place Look(float2 at)
            {
                Place place;
                float outside = OutsideDistance(at);
                float ground = SAMPLE_TEXTURE2D_LOD(_FrontHeight, sampler_LinearClamp, (at - _FrontLand.xy) / _FrontLand.zw, 0).r;
                place.hidden = HiddenAmount(at) * step(outside, 3.0);
                float far = smoothstep(2.0, 16.0, outside);
                // Mist climbs over hills, but the peaks stay above it.
                float base = clamp(ground, -0.2, 1.7) * (1.0 - far);
                place.top = base + lerp(lerp(0.7, 1.9, far), _HiddenTop, place.hidden);
                place.amount = max(lerp(_OpenDensity, _FarDensity, far), _HiddenDensity * place.hidden);
                return place;
            }

            float Density(Place place, float3 p)
            {
                float billows = Billows(p);
                // The noise decides how high the surface is at this point, which makes heaps and hollows.
                float surface = place.top * lerp(0.05, 1.35, smoothstep(0.22, 0.78, billows)) + 0.15;
                float wisps = NoiseAt(p.xz * 0.42 + p.y * float2(0.31, 0.23) - _Time.y * 0.011).b;
                float inside = surface - p.y - (wisps - 0.35) * 0.5;
                return place.amount * smoothstep(0.0, 1.0, inside);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 eye = GetCameraPositionWS();
                float3 ray = normalize(input.positionWS - eye);

                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                float last = min(depth / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.01), length(input.positionWS - eye));

                // Only the slab where mist can be.
                float slope = abs(ray.y) < 0.0001 ? 0.0001 : ray.y;
                float a = (FLOOR - eye.y) / slope, b = (CEILING - eye.y) / slope;
                float first = max(min(a, b), 0.3);
                last = min(min(last, max(a, b)), first + LONGEST);
                float way = last - first;
                if (way <= 0.0) return 0;

                Light sun = GetMainLight();
                float facing = dot(ray, sun.direction);
                // Mist glows when the sun is behind it.
                float glow = 0.75 + 1.5 * pow(saturate(facing), 6.0) + 0.35 * facing * facing;
                float3 sky = SampleSH(float3(0, 1, 0)), below = SampleSH(float3(0, -1, 0));

                int steps = clamp((int)(way / 0.17), 10, MAX_STEPS);
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                float3 light = 0;
                float through = 1.0, met = 0.0, weight = 0.0, before = 0.0;
                for (int i = 0; i < steps; i++)
                {
                    // Steps grow with distance on long flat rays.
                    float share = (i + 1.0) / steps;
                    float next = way * lerp(share, share * share, saturate(way / 30.0));
                    float size = next - before;
                    float t = first + before + size * jitter;
                    before = next;
                    float3 p = eye + ray * t;

                    Place place = Look(p.xz);
                    if (p.y > place.top * 1.35 + 0.45) continue;
                    float density = Density(place, p);
                    if (density < 0.002) continue;

                    // One look towards the sun tells the bright side of a billow from the dark one.
                    float3 q = p + sun.direction * 0.55;
                    float shade = exp(-Density(place, q) / max(place.amount, 0.001) * 1.7);
                    shade *= lerp(0.25, 1.0, MainLightRealtimeShadow(TransformWorldToShadowCoord(p)));
                    float high = saturate((p.y + 0.2) / max(place.top, 0.3));
                    float3 color = lerp(below, sky, 0.35 + 0.65 * high) * 0.95 + sun.color * shade * glow * 0.24;

                    // Fade right in front of the camera.
                    float taken = 1.0 - exp(-density * size * saturate((t - 0.5) / 3.0));
                    light += through * taken * color;
                    met += through * taken * t;
                    weight += through * taken;
                    through *= 1.0 - taken;
                    if (through < 0.02) break;
                }
                if (weight < 0.001) return 0;
                float3 mean = Haze(light / weight, eye + ray * (met / weight));
                // The land under the mist has to stay readable, as orders are given there too.
                weight *= 0.86;
                return half4(mean * weight, weight);
            }
            ENDHLSL
        }
    }
}
