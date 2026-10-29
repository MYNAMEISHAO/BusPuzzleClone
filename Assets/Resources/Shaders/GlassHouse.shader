Shader "BusPuzzle/GlassHouse"
{
    Properties
    {
        _Tint ("Sky blue glass", Color) = (0.22, 0.72, 1, 0.91)
        _CrackLevel ("Crack stage", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _CrackLevel;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float2 Hash(float2 p)
            {
                return frac(sin(float2(dot(p, float2(127.1, 311.7)),
                    dot(p, float2(269.5, 183.3)))) * 43758.5453);
            }

            float CrackMask(float2 uv, float density)
            {
                float2 scaledUV = uv * density;
                float2 cell = floor(scaledUV);
                float2 local = frac(scaledUV);
                float nearest = 10.0;
                float second = 10.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 offset = float2(x, y);
                    float2 feature = offset + .2 + Hash(cell + offset) * .6;
                    float distance = length(feature - local);
                    if (distance < nearest) { second = nearest; nearest = distance; }
                    else if (distance < second) second = distance;
                }
                return 1.0 - smoothstep(.025, .065, second - nearest);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(normal, view)), 2.0);
                float sweep = frac((input.positionWS.x + input.positionWS.z) * .18 - _Time.y * .18);
                float gleam = 1.0 - smoothstep(.035, .11, abs(sweep - .5));
                float crack = 0.0;
                if (_CrackLevel > .5)
                    crack = CrackMask(input.uv, _CrackLevel > 1.5 ? 8.0 : 4.0);
                half3 color = lerp(_Tint.rgb, half3(1, 1, 1),
                    saturate(fresnel * .25 + gleam * .32 + crack * .8));
                return half4(color, saturate(_Tint.a + fresnel * .08 + crack * .08));
            }
            ENDHLSL
        }
    }
}
