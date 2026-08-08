Shader "Custom/AltiplanoWater_V3"
{
    Properties
    {
        _DeepColor("Color Profundo", Color) = (0.043, 0.180, 0.419, 1)
        _ShallowColor("Color Superficial", Color) = (0.118, 0.353, 0.659, 1)
        _SkyColorHorizonte("Color Cielo (tinte reflejado)", Color) = (0.75, 0.85, 0.92, 1)
        _SkyBlendStrength("Fuerza del Tinte de Cielo", Range(0,1)) = 0.35

        _WaveSpeed("Velocidad de Olas", Float) = 1.0
        _WaveScale("Escala de Olas", Float) = 8.0
        _WaveHeight("Altura de Olas", Float) = 0.10
        _ChopFrequency("Frecuencia de Chop", Float) = 30.0

        _RippleScale("Escala de Rizado Fino", Float) = 1.6
        _RippleHeight("Altura de Rizado Fino", Float) = 0.02
        _RippleSpeed("Velocidad de Rizado Fino", Float) = 2.5

        _FresnelPower("Fresnel Power", Float) = 3.0
        _SpecularPower("Specular Power", Float) = 128.0
        _SparklePower("Sparkle Power", Float) = 400.0
        _SparkleIntensity("Sparkle Intensity", Range(0,3)) = 1.2
        _SparkleDensity("Sparkle Density", Float) = 60.0

        _FoamColor("Color de Espuma", Color) = (1,1,1,1)
        _FoamThreshold("Umbral de Espuma (crestas)", Range(0,1)) = 0.55

        _AnchoEspumaOrilla("Ancho de Espuma de Contacto (orilla/rocas/casco)", Float) = 1.2
        _IntensidadEspumaOrilla("Intensidad de Espuma de Contacto", Range(0,2)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _SkyColorHorizonte;
                float _SkyBlendStrength;
                float _WaveSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _ChopFrequency;
                float _RippleScale;
                float _RippleHeight;
                float _RippleSpeed;
                float _FresnelPower;
                float _SpecularPower;
                float _SparklePower;
                float _SparkleIntensity;
                float _SparkleDensity;
                float4 _FoamColor;
                float _FoamThreshold;
                float _AnchoEspumaOrilla;
                float _IntensidadEspumaOrilla;
            CBUFFER_END

            float Wave(float2 pos, float time, float freq, float speed, float amp, float2 dir)
            {
                return sin(dot(pos, dir) * freq + time * speed) * amp;
            }

            // Oleaje principal (chop corto, sin swell largo) + una capa extra de rizado fino
            // (capilar) encima -- esto es lo que le agrega detalle de cerca que antes faltaba.
            float SumWaves(float2 p, float t)
            {
                float h = 0;
                h += Wave(p, t, _ChopFrequency * 1.0, _WaveSpeed * 1.3, _WaveHeight * 0.5, normalize(float2(1.0, 0.4)));
                h += Wave(p, t, _ChopFrequency * 1.7, _WaveSpeed * 1.9, _WaveHeight * 0.3, normalize(float2(-0.6, 1.0)));
                h += Wave(p, t, _ChopFrequency * 2.3, _WaveSpeed * 2.4, _WaveHeight * 0.2, normalize(float2(0.3, -0.9)));

                // Rizado fino: frecuencia mucho mas alta, amplitud chica -- textura capilar de cerca
                float2 pr = p * _RippleScale;
                h += Wave(pr, t, _ChopFrequency * 5.0, _RippleSpeed * 1.0, _RippleHeight * 0.6, normalize(float2(0.8, 0.6)));
                h += Wave(pr, t, _ChopFrequency * 7.3, _RippleSpeed * 1.4, _RippleHeight * 0.4, normalize(float2(-0.5, 0.85)));

                return h;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionOS = IN.positionOS.xyz;
                float3 positionWS = TransformObjectToWorld(positionOS);

                float t = _Time.y;
                float2 p = positionWS.xz / _WaveScale;

                float h = SumWaves(p, t);
                positionOS.y += h;
                positionWS.y += h;

                float eps = 0.1;
                float hX = SumWaves(p + float2(eps, 0), t);
                float hZ = SumWaves(p + float2(0, eps), t);

                float3 normalOS = normalize(float3(-(hX - h) / eps, 1.0, -(hZ - h) / eps));

                OUT.positionWS = positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(normalOS);
                OUT.positionHCS = TransformWorldToHClip(positionWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);

                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), _FresnelPower);

                float3 baseColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, fresnel);
                baseColor = lerp(baseColor, _SkyColorHorizonte.rgb, fresnel * _SkyBlendStrength);

                float3 halfVec = normalize(lightDir + viewDir);
                float spec = pow(saturate(dot(normalWS, halfVec)), _SpecularPower);
                float3 specColor = mainLight.color * spec;

                float2 sparkleUV = IN.positionWS.xz * _SparkleDensity + _Time.y * 2.0;
                float sparkleNoise = Hash(floor(sparkleUV));
                float sparkleSpec = pow(saturate(dot(normalWS, halfVec)), _SparklePower);
                float sparkle = sparkleSpec * step(0.985, sparkleNoise) * _SparkleIntensity;

                // Espuma de cresta (donde el oleaje esta mas inclinado/picado)
                float slope = 1.0 - normalWS.y;
                float foamCrestas = smoothstep(_FoamThreshold, 1.0, slope);

                // --- ESPUMA DE CONTACTO REAL: compara la profundidad de la escena vs la del agua ---
                // Esto hace que aparezca espuma donde el agua se encuentra con la orilla, las rocas
                // o el casco del barco -- ya no es un color uniforme, reacciona a lo que hay alrededor.
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float waterEyeDepth = IN.screenPos.w;
                float diferenciaProfundidad = max(sceneEyeDepth - waterEyeDepth, 0.0);
                float espumaContacto = 1.0 - saturate(diferenciaProfundidad / max(_AnchoEspumaOrilla, 0.0001));
                espumaContacto *= _IntensidadEspumaOrilla;

                float espumaTotal = saturate(foamCrestas + espumaContacto);

                float3 finalColor = baseColor + specColor + sparkle.xxx + espumaTotal * _FoamColor.rgb;

                return half4(finalColor, 0.92);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
