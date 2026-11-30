// Fachada procedural para a maquete da FACENS (substitui as texturas originais perdidas).
// - Faces voltadas para cima  -> cor de telhado
// - Paredes                    -> cor de parede + faixas horizontais de vidro por andar + montantes verticais
// As alturas são em espaço de objeto (acompanham a maquete quando ela é escalada).
// _BaseY/_TopY são definidos por objeto pelo componente FacadeSetup (MaterialPropertyBlock).
Shader "Facens/Fachada"
{
    Properties
    {
        _BaseColor ("Parede", Color) = (0.92, 0.92, 0.90, 1)
        _RoofColor ("Telhado", Color) = (0.78, 0.79, 0.80, 1)
        _GlassColor ("Vidro", Color) = (0.24, 0.31, 0.36, 1)
        _FloorHeight ("Altura do andar (unid. objeto)", Float) = 0.055
        _SillOffset ("Peitoril (fração do andar)", Range(0, 1)) = 0.3
        _WindowRatio ("Altura da janela (fração do andar)", Range(0, 1)) = 0.45
        _MullionSpacing ("Espaçamento dos montantes", Float) = 0.03
        _MullionWidth ("Largura do montante (fração)", Range(0, 0.5)) = 0.12
        _TopMargin ("Margem sem janela no topo", Float) = 0.015
        _RoofThreshold ("Limiar de telhado (normal.y)", Range(0, 1)) = 0.6
        _Smoothness ("Suavidade da parede", Range(0, 1)) = 0.15
        _GlassSmoothness ("Suavidade do vidro", Range(0, 1)) = 0.85
        _BaseY ("Base do objeto (auto)", Float) = -0.1
        _TopY ("Topo do objeto (auto)", Float) = 0.1
        [Header(Texturas de detalhe)]
        _WallTex ("Textura da parede (concreto)", 2D) = "white" {}
        _RoofTex ("Textura do telhado (chapa)", 2D) = "white" {}
        _DetailTiles ("Repetições por unidade", Float) = 30
        _DetailStrength ("Força do detalhe", Range(0, 1)) = 0.5
        _GlassReflection ("Reflexo do céu no vidro", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _RoofColor;
            half4 _GlassColor;
            float _FloorHeight;
            float _SillOffset;
            float _WindowRatio;
            float _MullionSpacing;
            float _MullionWidth;
            float _TopMargin;
            float _RoofThreshold;
            float _Smoothness;
            float _GlassSmoothness;
            float _BaseY;
            float _TopY;
            float _DetailTiles;
            float _DetailStrength;
            float _GlassReflection;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Globais definidos pelo DayNightController (0 = dia, 1 = noite)
            float _FacensNight;
            half4 _FacensWindowColor;

            TEXTURE2D(_WallTex); SAMPLER(sampler_WallTex);
            TEXTURE2D(_RoofTex); SAMPLER(sampler_RoofTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS   : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 nOS = normalize(i.normalOS);
                half3 albedo = _BaseColor.rgb;
                half smooth = _Smoothness;
                half windowLight = 0;
                half glassMask = 0;

                if (nOS.y > _RoofThreshold)
                {
                    // telhado: chapa ondulada projetada de cima
                    half roofLum = dot(SAMPLE_TEXTURE2D(_RoofTex, sampler_RoofTex, i.positionOS.xz * _DetailTiles).rgb, half3(0.333, 0.333, 0.333));
                    albedo = _RoofColor.rgb * lerp(1.0, roofLum * 1.8, _DetailStrength);
                }
                else
                {
                    // paredes: concreto projetado pela lateral dominante
                    float2 wuv = (abs(nOS.x) > abs(nOS.z) ? i.positionOS.zy : i.positionOS.xy) * _DetailTiles;
                    half wallLum = dot(SAMPLE_TEXTURE2D(_WallTex, sampler_WallTex, wuv).rgb, half3(0.333, 0.333, 0.333));
                    albedo *= lerp(1.0, wallLum * 1.6, _DetailStrength);
                }

                if (abs(nOS.y) < 0.3)
                {
                    float h = i.positionOS.y - _BaseY;
                    if (h > 0 && i.positionOS.y < _TopY - _TopMargin)
                    {
                        float f = frac(h / max(_FloorHeight, 1e-4));
                        float glass = step(_SillOffset, f) * step(f, _SillOffset + _WindowRatio);

                        float3 t = normalize(cross(float3(0, 1, 0), nOS) + 1e-5);
                        float u = frac(dot(i.positionOS, t) / max(_MullionSpacing, 1e-4));
                        glass *= 1 - step(u, _MullionWidth);

                        albedo = lerp(albedo, _GlassColor.rgb, glass);
                        smooth = lerp(smooth, _GlassSmoothness, glass);
                        glassMask = glass;

                        // À noite, parte das janelas acende (sorteio estável por andar/coluna/prédio)
                        float floorIdx = floor(h / max(_FloorHeight, 1e-4));
                        float colIdx = floor(dot(i.positionOS, t) / max(_MullionSpacing, 1e-4));
                        float rnd = frac(sin(dot(float3(floorIdx, colIdx, _BaseY * 137.0), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                        windowLight = glass * step(0.45, rnd) * _FacensNight;
                    }
                }

                float3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(n, mainLight.direction));
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 color = albedo * (SampleSH(n) + mainLight.color * ndl * atten);

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(n, halfDir)), exp2(10 * smooth + 1)) * smooth;
                color += mainLight.color * spec * atten * 0.5;

                // reflexo do céu no vidro (Fresnel): mais forte em ângulos rasantes
                half fresnel = 0.15 + 0.85 * pow(1.0 - saturate(dot(n, viewDir)), 3.0);
                half3 sky = SampleSH(reflect(-viewDir, n)) * 1.5;
                color = lerp(color, sky, glassMask * fresnel * _GlassReflection * (1.0 - _FacensNight * 0.7));

                color += _FacensWindowColor.rgb * windowLight; // janelas acesas (emissivo)

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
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

            float4 shadowVert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 shadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex depthVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings depthVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 depthFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
