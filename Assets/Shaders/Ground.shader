Shader "Front/Ground"
{
    Properties
    {
        // Ten scanned materials made by Tools/make_ground.py; their order is in Frag.
        _Colors ("Colours", 2DArray) = "" {}
        _Surfaces ("Normals and occlusion", 2DArray) = "" {}
        _Relief ("Relief of the materials", Range(0, 3)) = 1.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "FrontWorld.hlsl"

        TEXTURE2D(_FrontCover);  // forest floor, field, road, town
        TEXTURE2D(_FrontDetail); // river bank, scorch, field kind, field direction
        TEXTURE2D(_FrontMade);   // asphalt, swamp, quarry, concrete
        float4 _FrontLand;       // xy: corner of the landscape, zw: size
        TEXTURE2D_ARRAY(_Colors);   SAMPLER(sampler_Colors);
        TEXTURE2D_ARRAY(_Surfaces); SAMPLER(sampler_Surfaces);
        CBUFFER_START(UnityPerMaterial)
            float _Relief;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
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

            float Cover(float amount, float noise) { return smoothstep(0.35, 0.65, amount + (noise - 0.5) * 0.55); }

            static const int Grass = 0, Furrows = 1, Forest = 2, Dirt = 3, Gravel = 4, Rock = 5, Turf = 6, Hay = 7, Alpine = 8, Strata = 9;
            // Average brightness of every material, printed by Tools/make_ground.py.
            static const float Brightness[10] = { 0.249, 0.080, 0.103, 0.304, 0.239, 0.161, 0.050, 0.328, 0.126, 0.112 };

            struct Layer { float3 color; float3 bend; float shade; };

            float Bright(float3 color) { return dot(color, float3(0.2126, 0.7152, 0.0722)); }

            // One material lying on the plane of two world directions. The slopes come from outside, because layers are read inside branches.
            Layer Read(int index, float3 position, float3 right, float3 up, float size, float3 dx, float3 dy)
            {
                float2 uv = float2(dot(position, right), dot(position, up)) / size;
                float2 ddxUv = float2(dot(dx, right), dot(dx, up)) / size, ddyUv = float2(dot(dy, right), dot(dy, up)) / size;
                Layer layer;
                layer.color = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Colors, sampler_Colors, uv, index, ddxUv, ddyUv).rgb;
                float3 surface = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Surfaces, sampler_Surfaces, uv, index, ddxUv, ddyUv).rgb;
                layer.bend = (surface.r * 2.0 - 1.0) * right + (surface.g * 2.0 - 1.0) * up;
                layer.shade = surface.b;
                return layer;
            }

            Layer Blend(Layer a, Layer b, float amount)
            {
                a.color = lerp(a.color, b.color, amount);
                a.bend = lerp(a.bend, b.bend, amount);
                a.shade = lerp(a.shade, b.shade, amount);
                return a;
            }

            // Keeps the details of the scan and moves its average colour towards the wanted one.
            float3 Tint(float3 color, int index, float3 wanted, float amount) { return lerp(color, Bright(color) / Brightness[index] * wanted, amount); }

            // The same material twice, turned and in another size, mixed by noise: the eye finds no tiles.
            Layer ReadUneven(int index, float3 position, float size, float3 dx, float3 dy, float noise)
            {
                Layer one = Read(index, position, float3(1, 0, 0), float3(0, 0, 1), size, dx, dy);
                Layer two = Read(index, position, float3(0.79, 0, 0.613), float3(-0.613, 0, 0.79), size * 1.37, dx, dy);
                return Blend(one, two, smoothstep(0.42, 0.58, noise));
            }

            Layer Field(float3 position, float kind, float direction, float3 dx, float3 dy, float4 middle, float4 fine)
            {
                float angle = direction * 3.14159;
                float3 across = float3(cos(angle), 0, sin(angle)), along = float3(-across.z, 0, across.x);
                Layer field = Read(Furrows, position, along * 1.65, across, 0.8, dx, dy);
                float ridge = saturate(Bright(field.color) / Brightness[Furrows] * 0.5);
                field.color = Tint(field.color, Furrows, float3(0.092, 0.074, 0.050), 0.75);
                if (kind < 0.16)
                {
                    Layer straw = Read(Grass, position, along, across, 0.5, dx, dy);
                    field.color = lerp(float3(0.20, 0.135, 0.055), float3(0.50, 0.37, 0.155), saturate(Bright(straw.color) / Brightness[Grass] * 0.45 + ridge * 0.35)) * lerp(0.85, 1.12, middle.r);
                    field.bend = straw.bend + field.bend * 0.4;
                }
                else if (kind < 0.9)
                {
                    // Young crop stands on the ridges, thinner where the soil is poor.
                    float plants = smoothstep(0.25, 0.7, ridge + (fine.g - 0.5) * 0.7 + (middle.b - 0.4) * 0.8);
                    float3 leaves = lerp(float3(0.040, 0.066, 0.020), float3(0.125, 0.160, 0.052), saturate(ridge * 0.7 + fine.r * 0.4));
                    field.color = lerp(field.color * 1.1, leaves, plants * 0.88);
                }
                else field.color = field.color * lerp(1.1, 1.5, middle.r);
                return field;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 at = input.positionWS.xz;
                float2 uv = (at - _FrontLand.xy) / _FrontLand.zw;
                float4 cover = SAMPLE_TEXTURE2D(_FrontCover, sampler_LinearClamp, uv);
                float4 detail = SAMPLE_TEXTURE2D(_FrontDetail, sampler_LinearClamp, uv);
                float4 made = SAMPLE_TEXTURE2D(_FrontMade, sampler_LinearClamp, uv);
                float4 broad = Noise(at * 0.031);
                float4 middle = Noise(at * 0.17);
                float4 fine = Noise(at * 0.73);

                float3 position = input.positionWS, flat = normalize(input.normalWS);
                float3 dx = ddx(position), dy = ddy(position);
                float height = position.y, slope = 1.0 - flat.y;

                float field = Cover(cover.g, middle.g), forest = Cover(cover.r, middle.r) * 0.9, bank = Cover(detail.r, middle.a);
                float yard = Cover(cover.a, middle.b), road = smoothstep(0.22, 0.42, cover.b + (fine.b - 0.5) * 0.22);
                // Mountains: poor grass with stones higher up, scree below the cliffs, bare rock where it is steep.
                float uneven = (middle.r - 0.5) * 0.16 + (fine.a - 0.5) * 0.10;
                float cliff = smoothstep(0.17, 0.27, slope + uneven) * smoothstep(0.35, 0.8, height);
                float alpine = smoothstep(0.6, 1.5, height + (middle.g - 0.5) * 0.8);
                float scree = smoothstep(0.09, 0.15, slope + (middle.b - 0.5) * 0.16) * smoothstep(0.7, 1.3, height + (broad.r - 0.5));

                float dry = Dryness(at);
                float3 meadow = MeadowColor(dry);
                Layer land = ReadUneven(Turf, position, 1.25, dx, dy, middle.g);
                land.color = Tint(land.color, Turf, meadow, 0.88);
                [branch] if (dry > 0.01)
                {
                    Layer straw = Read(Hay, position, float3(0.94, 0, 0.342), float3(-0.342, 0, 0.94), 1.1, dx, dy);
                    straw.color = Tint(straw.color, Hay, meadow, 0.85);
                    land = Blend(land, straw, smoothstep(0.15, 0.85, dry + (fine.g - 0.5) * 0.5) * 0.8);
                }
                land.color *= lerp(0.80, 1.20, fine.r);
                [branch] if (alpine > 0.01)
                {
                    Layer poor = Read(Alpine, position, float3(1, 0, 0), float3(0, 0, 1), 3.6, dx, dy);
                    poor.color = Tint(poor.color, Alpine, float3(0.112, 0.108, 0.064), 0.7);
                    land = Blend(land, poor, alpine);
                }
                [branch] if (scree > 0.01)
                {
                    Layer rubble = ReadUneven(Gravel, position, 1.5, dx, dy, middle.a);
                    rubble.color = Tint(rubble.color, Gravel, float3(0.155, 0.148, 0.132), 0.75);
                    land = Blend(land, rubble, scree * 0.85);
                }

                [branch] if (field > 0.01) land = Blend(land, Field(position + float3(middle.r - 0.5, 0, middle.g - 0.5) * 0.10, detail.b, detail.a, dx, dy, middle, fine), field);
                [branch] if (forest > 0.01)
                {
                    Layer under = Read(Forest, position, float3(1, 0, 0), float3(0, 0, 1), 1.3, dx, dy);
                    under.color = Tint(under.color, Forest, float3(0.070, 0.062, 0.032), 0.6);
                    land = Blend(land, under, forest);
                }
                [branch] if (bank > 0.01)
                {
                    Layer stones = Read(Gravel, position, float3(1, 0, 0), float3(0, 0, 1), 1.2, dx, dy);
                    stones.color = Tint(stones.color, Gravel, float3(0.23, 0.205, 0.165), 0.5) * lerp(0.75, 1.15, middle.g);
                    land = Blend(land, stones, bank);
                }
                float bog = Cover(made.g, middle.r), pit = Cover(made.b, middle.b), paved = Cover(made.a, middle.a);
                float asphalt = smoothstep(0.24, 0.30, made.r + (fine.b - 0.5) * 0.05);
                [branch] if (bog > 0.01)
                {
                    // Peat between the pools, green where it is dry enough.
                    float moss = smoothstep(-0.22, -0.08, height + (fine.r - 0.5) * 0.12);
                    float3 peat = lerp(float3(0.040, 0.034, 0.020), float3(0.082, 0.088, 0.032), moss);
                    land.color = lerp(land.color, Tint(land.color, Turf, peat, 0.9), bog);
                }
                [branch] if (pit > 0.01)
                {
                    Layer sand = ReadUneven(Gravel, position, 1.6, dx, dy, middle.g);
                    sand.color = Tint(sand.color, Gravel, lerp(float3(0.30, 0.25, 0.175), float3(0.21, 0.19, 0.16), broad.g), 0.75) * lerp(0.8, 1.15, fine.r);
                    land = Blend(land, sand, pit);
                }
                [branch] if (max(yard, road) > 0.01)
                {
                    Layer trodden = ReadUneven(Dirt, position, 1.7, dx, dy, middle.a);
                    trodden.color = Tint(trodden.color, Dirt, float3(0.255, 0.215, 0.160), 0.85) * lerp(0.72, 1.2, fine.r * 0.5 + middle.g * 0.5);
                    land = Blend(land, trodden, max(yard * 0.9, road));
                    // Yards and road sides are darker than the driven middle.
                    land.color *= lerp(1.0, 0.80, yard * (1.0 - road));
                    // The cover tells the distance to the middle of the road: two ruts, and some grass between them.
                    float ruts = 1.0 - smoothstep(0.05, 0.16, abs(cover.b - 0.70 + (middle.r - 0.5) * 0.06));
                    land.color *= lerp(1.0, 0.70, ruts * road * smoothstep(0.25, 0.6, middle.g + 0.15));
                    land.color = lerp(land.color, meadow * 1.1, smoothstep(0.86, 0.98, cover.b) * smoothstep(0.35, 0.65, fine.g * 0.5 + broad.b * 0.5) * 0.8);
                }
                [branch] if (max(asphalt, paved) > 0.01)
                {
                    Layer hard = ReadUneven(Gravel, position, 0.7, dx, dy, fine.g);
                    float worn = lerp(0.85, 1.15, middle.g * 0.6 + fine.a * 0.4);
                    hard.color = lerp(Tint(hard.color, Gravel, float3(0.175, 0.172, 0.162), 0.9), Tint(hard.color, Gravel, float3(0.066, 0.067, 0.070), 0.92), asphalt) * worn;
                    hard.bend *= 0.35;
                    // Dashes in the middle and a line at each side.
                    float dash = smoothstep(0.955, 0.975, made.r) * step(0.5, frac((at.x + at.y) * 1.6)), side = 1.0 - smoothstep(0.012, 0.022, abs(made.r - 0.40));
                    hard.color = lerp(hard.color, float3(0.42, 0.41, 0.38), max(dash, side) * asphalt * smoothstep(0.25, 0.5, fine.r));
                    land = Blend(land, hard, max(asphalt, paved * 0.92));
                }
                [branch] if (cliff > 0.01)
                {
                    // Rock is laid on the sides, or it would run down in stripes.
                    float side = smoothstep(0.35, 0.65, abs(flat.x) / (abs(flat.x) + abs(flat.z) + 0.001));
                    Layer rock = Blend(Read(Rock, position, float3(1, 0, 0), float3(0, 1, 0), 2.4, dx, dy), Read(Rock, position, float3(0, 0, 1), float3(0, 1, 0), 2.4, dx, dy), side);
                    rock.color = Tint(rock.color, Rock, float3(0.150, 0.143, 0.130), 0.8);
                    // Beds of sandstone, seen best from far.
                    Layer beds = Blend(Read(Strata, position, float3(1, 0, 0), float3(0, 1, 0), 3.4, dx, dy), Read(Strata, position, float3(0, 0, 1), float3(0, 1, 0), 3.4, dx, dy), side);
                    beds.color = Tint(beds.color, Strata, float3(0.150, 0.140, 0.122), 0.82);
                    rock = Blend(rock, beds, smoothstep(0.35, 0.65, broad.b * 0.6 + middle.b * 0.4));
                    land = Blend(land, rock, cliff);
                }

                float3 normal = normalize(flat + land.bend * _Relief + float3(middle.b - 0.5, 0, middle.a - 0.5) * 0.25);
                float3 color = land.color * lerp(0.45, 1.0, land.shade);
                color = lerp(color, float3(0.035, 0.032, 0.03), detail.g * smoothstep(0.2, 0.6, fine.g + 0.25) * 0.8);

                color = Lit(color, normal, input.positionWS, input.positionCS, 0.0);
                color = HideByFogOfWar(color, at);
                color = MarkArea(color, at);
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
