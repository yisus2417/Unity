Shader "Custom/AltiplanoWater_V2"
{
    Properties
    {
        _DeepColor("Color Profundo", Color) = (0.043, 0.180, 0.419, 1)
        _ShallowColor("Color Superficial", Color) = (0.118, 0.353, 0.659, 1)
        _SkyColorHorizonte("Color Cielo (Horizonte, tinte reflejado)", Color) = (0.75, 0.85, 0.92, 1)
        _SkyBlendStrength("Fuerza del Tinte de Cielo", Range(0,1)) = 0.35

        _WaveSpeed("Velocidad de Olas", Float) = 1.0
        _WaveScale("Escala de Olas", Float) = 8.0
        _WaveHeight("Altura de Olas", Float) = 0.10
        _ChopFrequency("Frecuencia de Chop", Float) = 30.0

        _FresnelPower("Fresnel Power", Float) = 3.0

        _SpecularPower("Specular Power (brillo principal)", Float) = 128.0
        _SparklePower("Sparkle Power (destellos finos)", Float) = 400.0
        _SparkleIntensity("Sparkle Intensity", Range(0,3)) = 1.2
        _SparkleDensity("Sparkle Density", Float) = 60.0

        _FoamColor("Color de Espuma", Color) = (1,1,1,1)
        _FoamThreshold("Umbral de Espuma", Range(0,1)) = 0.55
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
                float _FresnelPower;
                float _SpecularPower;
                float _SparklePower;
                float _SparkleIntensity;
                float _SparkleDensity;
                float4 _FoamColor;
                float _FoamThreshold;
            CBUFFER_END

            float Wave(float2 pos, float time, float freq, float speed, float amp, float2 dir)
            {
                return sin(dot(pos, dir) * freq + time * speed) * amp;
            }

            float SumWaves(float2 p, float t)
            {
                float h = 0;
                h += Wave(p, t, _ChopFrequency * 1.0, _WaveSpeed * 1.3, _WaveHeight * 0.5, normalize(float2(1.0, 0.4)));
                h += Wave(p, t, _ChopFrequency * 1.7, _WaveSpeed * 1.9, _WaveHeight * 0.3, normalize(float2(-0.6, 1.0)));
                h += Wave(p, t, _ChopFrequency * 2.3, _WaveSpeed * 2.4, _WaveHeight * 0.2, normalize(float2(0.3, -0.9)));
                return h;
            }

            // Ruido simple para dispersar los destellos de sol (glitter) de forma no repetitiva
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

                // Color base: profundo -> superficial -> tinte de cielo en angulos rasantes (simula reflejo sin Reflection Probe)
                float3 baseColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, fresnel);
                baseColor = lerp(baseColor, _SkyColorHorizonte.rgb, fresnel * _SkyBlendStrength);

                // Brillo principal del sol (un solo lobulo suave)
                float3 halfVec = normalize(lightDir + viewDir);
                float spec = pow(saturate(dot(normalWS, halfVec)), _SpecularPower);
                float3 specColor = mainLight.color * spec;

                // Destellos finos tipo "glitter" -- muchos puntos de brillo pequenos sobre el chop
                float2 sparkleUV = IN.positionWS.xz * _SparkleDensity + _Time.y * 2.0;
                float sparkleNoise = Hash(floor(sparkleUV));
                float sparkleSpec = pow(saturate(dot(normalWS, halfVec)), _SparklePower);
                float sparkle = sparkleSpec * step(0.985, sparkleNoise) * _SparkleIntensity;

                float slope = 1.0 - normalWS.y;
                float foamMask = smoothstep(_FoamThreshold, 1.0, slope);

                float3 finalColor = baseColor + specColor + sparkle.xxx + foamMask * _FoamColor.rgb;

                return half4(finalColor, 0.92);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
