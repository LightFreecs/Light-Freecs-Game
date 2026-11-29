// LightMMORPG/ToonLit — cel-shaded URP 17 shader.
// 3 bands from the main light (lit / shade / deep shade) with shadows, additional lights folded into the bands,
// SH ambient, rim light, emission, inverted-hull outline (clip-space extrusion = stable pixel width; optional ink taper
// and distance falloff), and for fighters line art: anatomy strokes from a baked line map + inner contour lines from the
// camera depth / normals (renderer feature VFX/FighterLineInputs).
// SRP-batcher compatible: every pass shares the same UnityPerMaterial CBUFFER.
Shader "LightMMORPG/ToonLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)
        _ShadeColor ("Shade Color (multiplies base)", Color) = (0.62,0.55,0.75,1)
        _RampThreshold ("Ramp Threshold", Range(-1,1)) = 0.05
        _RampSmooth ("Ramp Smoothness", Range(0.001,0.5)) = 0.02
        _Band2Threshold ("2nd Band Threshold", Range(-1,1)) = -0.45
        _Band2Color ("2nd Band Color (multiplies shade)", Color) = (0.78,0.74,0.88,1)
        _AmbientStrength ("Ambient (SH) Strength", Range(0,2)) = 0.6
        [HDR] _RimColor ("Rim Color", Color) = (1,1,1,1)
        _RimPower ("Rim Power", Range(0.5,16)) = 5
        _RimStrength ("Rim Strength", Range(0,2)) = 0.6
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _OutlineColor ("Outline Color", Color) = (0.08,0.06,0.1,1)
        _OutlineWidth ("Outline Width (1/1000 screen height)", Range(0,10)) = 2.2
        _OutlineTaper ("Outline Taper (thin on the lit side, thick in shade)", Range(0,1)) = 0
        _OutlineDistance ("Outline Distance Falloff (0 = constant pixel width)", Range(0,1)) = 0
        _OutlineRefDistance ("Outline Reference Distance (m)", Float) = 6
        [NoScaleOffset] _LineMap ("Line Art Map (SDF: R front, G back, B side)", 2D) = "white" {}
        _LineMapRect ("Line Map Rect (1/width, 1/height, side z offset, SDF range)", Vector) = (1,1,0,0.01)
        _LineColor ("Line Art Color", Color) = (0.2,0.09,0.08,1)
        _LineStrength ("Line Art Strength", Range(0,1)) = 0
        _LineWidthBias ("Line Art Extra Width (m)", Range(-0.002,0.003)) = 0
        _LineMinPixels ("Line Art Minimum Width (px)", Range(0,3)) = 1.2
        _InnerLineStrength ("Inner Contour Lines", Range(0,1)) = 0
        _InnerLineWidth ("Inner Line Width (px at 1080p)", Range(0.5,4)) = 1.3
        _InnerLineFar ("Inner Lines Fade Distance (m)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "UniversalMaterialType"="Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadeColor;
            half _RampThreshold;
            half _RampSmooth;
            half _Band2Threshold;
            half4 _Band2Color;
            half _AmbientStrength;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half4 _EmissionColor;
            half4 _OutlineColor;
            float _OutlineWidth;
            // battle damage (InjuryVisuals, per renderer through a MaterialPropertyBlock): _Bruises xyz = spot in the body's
            // bind pose (mesh UV2), w = strength 0..1 (grows as hits stack); _BruiseN xyz = the skin's outward direction there
            // (bind pose), w = a random seed; params x = count, y = smudge radius, z = strength boost (low health),
            // w = height scale; _BruiseScatter x = scattered scratches all over (low health) 0..1, y = this battle's seed
            float4 _Bruises[16];
            float4 _BruiseN[16];
            float4 _BruiseParams;
            float4 _BruiseScatter;
            half _OutlineTaper;
            half _OutlineDistance;
            float _OutlineRefDistance;
            float4 _LineMapRect;
            half4 _LineColor;
            half _LineStrength;
            float _LineWidthBias;
            float _LineMinPixels;
            half _InnerLineStrength;
            float _InnerLineWidth;
            float _InnerLineFar;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_LineMap);
        SAMPLER(sampler_LineMap);
        float _FighterLineInputs;   // global: 1 while the FighterLineInputs renderer feature provides depth + normals
        ENDHLSL

        // ---------------------------------------------------------------- Forward
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float3 bindPos    : TEXCOORD2;   // fighters: the vertex in the bind pose (bruises stick to the skin)
                float3 bindNrm    : TEXCOORD3;   // fighters: its normal in the bind pose
                float4 linePos    : TEXCOORD4;   // fighter body: xyz = the base mesh as modelled (line art), w = arm weight; w < 0 elsewhere
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                float3 bindPos    : TEXCOORD4;
                float3 bindNrm    : TEXCOORD5;
                float4 linePos    : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                o.bindPos = input.bindPos;
                o.bindNrm = input.bindNrm;
                o.linePos = input.linePos;
                return o;
            }

            // One line-art channel: ink coverage from its signed distance (metres in the projection plane, < 0 = inside a
            // stroke), anti-aliased over one pixel; a stroke thinner than a pixel fades instead of breaking up.
            // Far away a stroke grows to stay about _LineMinPixels wide (the map's distances reach _LineMapRect.w), then
            // lightens, so the body keeps its lines at the game camera's distance without turning dark.
            half LineInk(half code, float2 planePos)
            {
                float px = max(length(fwidth(planePos)), 1e-6);
                float grow = max(0.0, _LineMinPixels * 0.5 * px - 0.0012);
                float sd = (code - 0.5) * 2.0 * _LineMapRect.w - _LineWidthBias - grow;
                return saturate(0.5 - sd / px) * lerp(1.0, 0.55, smoothstep(0.004, 0.016, px));
            }

            // Anatomy line art (collarbones, pecs, abs, knees, spine...): drawn in Blender on the base mesh, baked to
            // signed distances in three projections of it (front, back, side; the body is symmetric, so |x|). Each
            // projection counts where the skin faces it; the side one is torso only (the arms would pick up rib lines).
            half AnatomyLines(float4 lp, float3 bindNrm)
            {
                float3 bn = normalize(bindNrm + float3(0, 0, 1e-5));
                float2 front = float2(abs(lp.x), lp.y), side = float2(lp.z + _LineMapRect.z, lp.y);
                half3 f = SAMPLE_TEXTURE2D(_LineMap, sampler_LineMap, front * _LineMapRect.xy).rgb;
                half s = SAMPLE_TEXTURE2D(_LineMap, sampler_LineMap, side * _LineMapRect.xy).b;
                half wf = smoothstep(0.1, 0.45, bn.z), wb = smoothstep(0.1, 0.45, -bn.z);
                half ws = smoothstep(0.35, 0.75, abs(bn.x)) * saturate(1.0 - lp.w);
                half ink = max(LineInk(f.r, front) * wf, LineInk(f.g, front) * wb);
                return max(ink, LineInk(s, side) * ws);
            }

            // Inner contour lines from the camera depth + normals (FighterLineInputs): where a neighbouring pixel's surface
            // turns sharply away at about the same depth (a crease, a fold, an arm pressed to the side, overlapping hair)
            // or lies a little in front (a contact the inverted hull misses). Silhouettes against the background are the
            // outline's job (the depth gap is too big here).
            half InnerLines(float2 suv)
            {
                float2 offs = _InnerLineWidth * (_ScreenParams.y / 1080.0) / _ScreenParams.xy;
                float d0 = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float3 n0 = SampleSceneNormals(suv);
                static const float2 dirs[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };
                half e = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float2 uv = suv + dirs[i] * offs;
                    float di = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float3 ni = SampleSceneNormals(uv);
                    float gap = d0 - di;   // > 0: the neighbour is in front
                    half turn = smoothstep(0.2, 0.45, 1.0 - dot(n0, ni));
                    half near = (1.0 - smoothstep(0.08, 0.14, abs(gap))) * step(-0.004, gap);
                    e = max(e, turn * near);
                }
                return e * (1.0 - smoothstep(_InnerLineFar * 0.6, _InnerLineFar, d0));
            }

            float HatchHash(float n) { return frac(sin(n * 12.9898 + 4.1414) * 43758.5453); }
            float HatchHash3(float3 c) { return HatchHash(dot(c, float3(1.0, 57.0, 113.0))); }

            // anime damage marks: a little cluster of short parallel strokes (n of them, odd), slanted by ang, in some 2D
            // space q (relative to the cluster's centre); spacing / length / width / aa (one pixel) in the same units
            float Hatch(float2 q, float ang, float n, float spacing, float len, float width, float seed, float aa)
            {
                float c = cos(ang), s = sin(ang);
                q = float2(c * q.x + s * q.y, -s * q.x + c * q.y);
                float h = (n - 1.0) * 0.5;
                float i = clamp(round(q.y / spacing), -h, h);
                float r1 = HatchHash(i + seed * 17.0), r2 = HatchHash(i * 3.7 + seed * 5.0);
                float halfLen = len * (0.32 + 0.22 * r1) * (1.0 - 0.35 * abs(i) / max(h, 1.0));
                float x = q.x - (r2 - 0.5) * len * 0.35;                   // strokes start a little staggered
                float y = q.y - i * spacing - (r1 - 0.5) * spacing * 0.25;
                float u = x / max(halfLen, 1e-5);
                float w = width * (0.45 + 0.55 * sqrt(saturate(1.0 - u * u)));   // tapered at both ends
                return smoothstep(w + aa, w - aa, abs(y)) * step(abs(x), halfLen);
            }

            // battle damage at this skin point (bind pose position / normal): x = soft brownish-purple smudge, y = red
            // scratch strokes (anime hatching). Hit marks get more strokes and more satellite clusters as hits stack on
            // them; at low health scattered scratches come up all over.
            half2 Damage(float3 bp, float3 bn)
            {
                float sc = max(_BruiseParams.w, 0.2), r = max(_BruiseParams.y, 1e-4), boost = _BruiseParams.z;
                bn = normalize(bn + float3(0, 0, 1e-4));
                float3 up = abs(bn.y) < 0.85 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 t = normalize(cross(up, bn)), bt = cross(bn, t);   // the skin's tangent plane here
                float aa = max(length(fwidth(bp)) / sc, 1e-5);
                half smudge = 0.0, strokes = 0.0;
                float reach = (r * 2.6) * (r * 2.6);
                [loop] for (int i = 0; i < 16; i++)
                {
                    if ((float)i + 0.5 > _BruiseParams.x) break;
                    float3 d = bp - _Bruises[i].xyz;
                    if (dot(d, d) > reach) continue;
                    float facing = smoothstep(0.0, 0.35, dot(bn, _BruiseN[i].xyz));   // this side of the limb only
                    float w = saturate(_Bruises[i].w * boost) * facing;
                    float dist = length(d) / r;
                    smudge = max(smudge, w * 0.8 * saturate(1.0 - dist * dist));
                    float2 q = float2(dot(d, t), dot(d, bt)) / sc;
                    float seed = _BruiseN[i].w;
                    float ang = -0.75 + (HatchHash(seed * 9.1) - 0.5) * 0.7;
                    float n = w < 0.4 ? 3.0 : (w < 0.75 ? 5.0 : 7.0);
                    strokes = max(strokes, saturate(w * 1.6) * Hatch(q, ang, n, 0.018, 0.11, 0.0048, seed, aa));
                    // satellite clusters round it: one at first, up to three on a well-beaten spot
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float need = 0.15 + 0.3 * k;
                        float2 off = float2(HatchHash(seed * 3.3 + k * 7.0) - 0.5, HatchHash(seed * 5.9 + k * 3.0) - 0.5) * 0.13;
                        off += normalize(off + 1e-4) * 0.035;
                        strokes = max(strokes, saturate((w - need) * 2.5) * Hatch(q - off, ang + (HatchHash(seed + k) - 0.5) * 0.6, 3.0,
                                                                                    0.016, 0.08, 0.0042, seed + 2.0 + k, aa));
                    }
                }
                // low health: scratches scattered all over the skin (cells in the bind pose, a different set each battle)
                if (_BruiseScatter.x > 0.001)
                {
                    float cell = 0.17 * sc;
                    float3 c = floor(bp / cell);
                    float hsh = HatchHash3(c + _BruiseScatter.y);
                    if (hsh < _BruiseScatter.x * 0.55)
                    {
                        float3 centre = (c + 0.5 + (float3(HatchHash3(c + 1.7), HatchHash3(c + 2.9), HatchHash3(c + 4.1)) - 0.5) * 0.35) * cell;
                        float3 d = bp - centre;
                        float2 q = float2(dot(d, t), dot(d, bt)) / sc;
                        float sd = hsh * 31.0 + _BruiseScatter.y;
                        float ang = -0.75 + (HatchHash(sd) - 0.5) * 0.8;
                        strokes = max(strokes, saturate(_BruiseScatter.x * 1.5) * Hatch(q, ang, HatchHash(sd * 1.3) < 0.5 ? 3.0 : 5.0, 0.016, 0.085, 0.0042, sd, aa));
                        float dd = length(d) / (cell * 0.45);
                        smudge = max(smudge, _BruiseScatter.x * 0.5 * saturate(1.0 - dd * dd));
                    }
                }
                return half2(saturate(smudge), saturate(strokes));
            }

            // Lit (1) / shade (0) factor for a given N.L, hard edge softened by _RampSmooth.
            half Band(half ndl, half threshold)
            {
                return smoothstep(threshold - _RampSmooth, threshold + _RampSmooth, ndl);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                if (_BruiseParams.x > 0.5 || _BruiseScatter.x > 0.001)
                {
                    // anime battle damage: a faint brownish-purple smudge with red scratch strokes over it
                    half2 dmg = Damage(input.bindPos, input.bindNrm);
                    albedo.rgb = lerp(albedo.rgb, albedo.rgb * half3(0.74, 0.55, 0.6), dmg.x);
                    albedo.rgb = lerp(albedo.rgb, half3(0.55, 0.09, 0.08), dmg.y * 0.95);
                }
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = v;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.shadowMask = half4(1,1,1,1);

                // --- main light: 3 bands
                Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
                half ndl = dot(n, mainLight.direction);
                half shadow = smoothstep(0.35h, 0.65h, mainLight.shadowAttenuation);
                half lit = Band(ndl, _RampThreshold) * shadow;
                half deep = 1.0h - Band(ndl, _Band2Threshold);
                half3 shade = albedo.rgb * _ShadeColor.rgb * lerp(half3(1,1,1), _Band2Color.rgb, deep);
                half3 color = lerp(shade, albedo.rgb, lit) * mainLight.color;

                // --- additional lights: same banding, additive
                #if defined(_ADDITIONAL_LIGHTS)
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, inputData.positionWS, inputData.shadowMask);
                    half a = Band(dot(n, l.direction), _RampThreshold) * l.distanceAttenuation * l.shadowAttenuation;
                    color += albedo.rgb * l.color * a;
                }
                #endif
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, inputData.positionWS, inputData.shadowMask);
                    half a = Band(dot(n, l.direction), _RampThreshold) * saturate(l.distanceAttenuation) * l.shadowAttenuation;
                    color += albedo.rgb * l.color * a;
                LIGHT_LOOP_END
                #endif

                // --- ambient (SH)
                color += albedo.rgb * SampleSH(n) * _AmbientStrength;

                // --- rim (stronger on the lit side so it reads as a backlight edge)
                half fres = pow(1.0h - saturate(dot(n, v)), _RimPower);
                half rim = smoothstep(0.45h, 0.55h, fres) * _RimStrength * lerp(0.35h, 1.0h, lit);
                color += _RimColor.rgb * rim * mainLight.color;

                color += _EmissionColor.rgb;

                // --- line art: anatomy strokes on the body, then inner contours (both in ink, unlit like the outline)
                if (_LineStrength > 0.001)
                {
                    half ink = AnatomyLines(input.linePos, input.bindNrm) * step(0.0, input.linePos.w);   // body only
                    color = lerp(color, _LineColor.rgb, ink * _LineStrength);
                }
                if (_InnerLineStrength * _FighterLineInputs > 0.001)
                    color = lerp(color, _OutlineColor.rgb, InnerLines(inputData.normalizedScreenSpaceUV) * _InnerLineStrength);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- Outline (inverted hull)
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;   // fighters: w > 1.5 → xyz = normal welded across split vertices, w - 2 = width factor
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half   fogFactor  : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 posCS = TransformObjectToHClip(input.positionOS.xyz);
                float3 nOS = input.normalOS;
                float width = _OutlineWidth;
                if (input.tangentOS.w > 1.5)
                {
                    // the welded normal pushes both sides of a hard edge the same way, so the hull does not crack there;
                    // fingers / hands / toes carry a thinner line
                    nOS = input.tangentOS.xyz;
                    width *= input.tangentOS.w - 2.0;
                }
                float3 nWS = normalize(TransformObjectToWorldNormal(nOS));
                // ink taper: thin where the main light hits, heavier in shade
                half lit = saturate(dot(nWS, _MainLightPosition.xyz) * 0.5 + 0.5);
                width *= lerp(1.0, lerp(1.3, 0.6, lit), _OutlineTaper);
                // thinner far away, a little heavier in close-ups (posCS.w = distance along the view)
                width *= lerp(1.0, clamp(sqrt(_OutlineRefDistance / max(posCS.w, 0.05)), 0.45, 1.3), _OutlineDistance);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float len = length(nCS);
                nCS = len > 1e-5 ? nCS / len : float2(0, 0);
                // width in 1/1000 of screen height; x corrected for aspect; * w = constant pixel width at any distance
                float aspect = _ScreenParams.y / _ScreenParams.x;
                float2 offset = nCS * (width * 0.002);
                offset.x *= aspect;
                posCS.xy += offset * posCS.w;
                o.positionCS = posCS;
                o.fogFactor = ComputeFogFactor(posCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- ShadowCaster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                o.positionCS = ApplyShadowClamping(posCS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- DepthOnly
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half Frag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- DepthNormals (SSAO / depth-normal prepass)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
