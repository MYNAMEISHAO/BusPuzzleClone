Shader "BusPuzzle/GlassHouseSparkle"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 coords = abs(input.uv * 2.0 - 1.0);
                float shape = sqrt(coords.x) + sqrt(coords.y);
                float softness = max(fwidth(shape), 0.02);
                half mask = 1.0 - smoothstep(1.0 - softness, 1.0 + softness, shape);
                return half4(input.color.rgb * 4.0, input.color.a * mask);
            }
            ENDHLSL
        }
    }
}
