// Ironclad's world shader (URP). Everything built from code and every free kit model is drawn with it.
//   COLOR.rgb   albedo, authored in sRGB          COLOR.a   1 = solid, 0 = a lamp that lights up after dusk
//   TEXCOORD1   x smoothness, y metallic (ignored on kit models, which have no such channel: _Unfinished = 1)
// The prairie gets broad light and dark patches on flat green ground, and the shadows of clouds drift over it.
Shader "Ironclad/Frontier"
{
    Properties
    {
        _Unfinished ("Kit model (no finish channel)", Float) = 0
        _Wash ("Paint wash", Color) = (1, 1, 1, 1)
        _HueShift ("Hue turn", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Wash;
            float _HueShift;
            float _Unfinished;
        CBUFFER_END
        // Set by the game for every material at once.
        float _NightGlow;     // 0 by day .. 1 at night
        float4 _GlowColor;
        float _CloudShade;    // how dark a cloud shadow falls
        float _CloudScroll;   // metres the country has rolled by, so shadows ride with the ground
        ENDHLSL

        Pass
        {
            Name "Frontier"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex FrontierVertex
            #pragma fragment FrontierFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define _SPECULARHIGHLIGHTS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct VertexIn
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 colour : COLOR;
                float2 finish : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VertexOut
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 finish : TEXCOORD2;
                float fog : TEXCOORD3;
                float4 colour : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            VertexOut FrontierVertex(VertexIn v)
            {
                VertexOut o = (VertexOut)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs at = GetVertexPositionInputs(v.position.xyz);
                o.clip = at.positionCS;
                o.world = at.positionWS;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.finish = _Unfinished > 0.5 ? float2(0.12, 0) : v.finish;
                o.colour = v.colour;
                o.fog = ComputeFogFactor(at.positionCS.z);
                return o;
            }

            // Smooth lattice noise on an integer hash (no sine), 0..1.
            float Grain(float2 cell)
            {
                uint2 q = (uint2)(int2)cell + uint2(0x9E37u, 0x79B9u);
                uint h = q.x * 0x27d4eb2du ^ q.y * 0x165667b1u;
                h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
                return (h & 0xFFFFu) / 65535.0;
            }

            float Patches(float2 p)
            {
                float2 cell = floor(p), t = frac(p);
                t = t * t * t * (t * (t * 6 - 15) + 10);
                float bottom = lerp(Grain(cell), Grain(cell + float2(1, 0)), t.x);
                float top = lerp(Grain(cell + float2(0, 1)), Grain(cell + float2(1, 1)), t.x);
                return lerp(bottom, top, t.y);
            }

            float CloudOver(float2 ground)
            {
                float2 p = (ground + float2(_CloudScroll, 0)) / 36.0 + _Time.y * float2(0.03, 0.012);
                float n = 0.62 * Patches(p) + 0.38 * Patches(p * 2.17 + 4.3);
                return smoothstep(0.46, 0.64, n);
            }

            // Turns a colour round the grey axis (Rodrigues), so a red wagon can go green and greys stay grey.
            float3 TurnHue(float3 c, float turns)
            {
                const float3 grey = float3(0.57735, 0.57735, 0.57735);
                float s, k;
                sincos(turns * 6.2831853, s, k);
                return saturate(c * k + cross(grey, c) * s + grey * dot(grey, c) * (1 - k));
            }

            half4 FrontierFragment(VertexOut i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 albedo = i.colour.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    albedo = SRGBToLinear(albedo);
                #endif
                albedo = saturate(albedo * _Wash.rgb);
                if (_HueShift != 0) albedo = TurnHue(albedo, _HueShift);

                float3 n = normalize(i.normal);
                float lamp = 1 - i.colour.a;

                // Prairie: flat ground that reads green breaks into broad, soft light and dark patches.
                float greenness = albedo.g / max(1e-3, max(albedo.r, albedo.b));
                float prairie = step(0.9, n.y) * smoothstep(1.1, 1.35, greenness) * step(_Unfinished, 0.5);
                if (prairie > 0)
                {
                    float p = 0.6 * Patches(i.world.xz / 22.0) + 0.4 * Patches(i.world.xz / 6.25 + 3.7);
                    p = saturate((p - 0.5) * 2.4 + 0.5);
                    albedo = lerp(albedo, albedo * lerp(float3(0.78, 0.9, 0.8), float3(1.16, 1.1, 0.82), p), prairie);
                }

                InputData light = (InputData)0;
                light.positionWS = i.world;
                light.normalWS = n;
                light.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                light.shadowCoord = TransformWorldToShadowCoord(i.world);
                light.fogCoord = i.fog;
                light.bakedGI = SampleSH(n);
                light.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                light.shadowMask = 1;

                // A lamp is dark glass by day; after dusk its own colour comes up as light.
                float dusk = saturate(_NightGlow);
                SurfaceData surface = (SurfaceData)0;
                float3 glassByDay = albedo * 0.22 + float3(0.09, 0.15, 0.2);
                surface.albedo = lerp(albedo, lerp(glassByDay, albedo * 0.4, dusk), lamp);
                surface.metallic = i.finish.y;
                surface.smoothness = lerp(i.finish.x, lerp(0.85, i.finish.x, dusk), lamp);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = lamp * dusk * _GlowColor.rgb * (albedo + 0.6);

                half4 colour = UniversalFragmentPBR(light, surface);
                colour.rgb *= 1 - _CloudShade * CloudOver(i.world.xz) * (1 - lamp * dusk);
                colour.rgb = MixFog(colour.rgb, i.fog);
                return colour;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowIn { float4 position : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 ShadowVertex(ShadowIn v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = TransformObjectToWorld(v.position.xyz);
                float3 normal = TransformObjectToWorldNormal(v.normal);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 toLight = normalize(_LightPosition - world);
                #else
                    float3 toLight = _LightDirection;
                #endif
                float4 clip = TransformWorldToHClip(ApplyShadowBias(world, normal, toLight));
                #if UNITY_REVERSED_Z
                    clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }

            half4 ShadowFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            struct DepthIn { float4 position : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 DepthVertex(DepthIn v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.position.xyz); }
            half DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            struct NormalsIn { float4 position : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct NormalsOut { float4 clip : SV_POSITION; float3 normal : TEXCOORD0; };
            NormalsOut NormalsVertex(NormalsIn v)
            {
                NormalsOut o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.clip = TransformObjectToHClip(v.position.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }
            half4 NormalsFragment(NormalsOut i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normal), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
