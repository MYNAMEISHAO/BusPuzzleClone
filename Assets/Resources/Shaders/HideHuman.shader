Shader "BusPuzzle/HideHuman"
{
    Properties
    {
        _BaseColor ("Hidden body", Color) = (1,1,1,1)
        _QuestionColor ("Question marks", Color) = (0.32,0.4,0.5,1)
        _PatternScale ("Repeats per world unit", Float) = 1.5
        _Scroll ("World X / Z scroll", Vector) = (0.08,0.035,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _QuestionColor;
                float _PatternScale;
                float4 _Scroll;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            float SegmentDistance(float2 uv, float2 a, float2 b)
            {
                float2 edge = b - a;
                return length(uv - a - edge * saturate(dot(uv-a,edge) / dot(edge,edge)));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = frac(input.positionWS.xz * max(0.01,_PatternScale) - _Time.y * _Scroll.xy) - 0.5;
                float2 ring = uv - float2(0,0.16);
                float hook = abs(length(ring)-0.18);
                if (ring.y < 0 && ring.x < 0.08) hook = 1;
                float stem = min(SegmentDistance(uv,float2(0.17,0.10),float2(0,-0.08)),
                    SegmentDistance(uv,float2(0,-0.08),float2(0,-0.17)));
                float glyph = min(min(hook,stem),length(uv-float2(0,-0.29)));
                float antialias = max(0.006, fwidth(glyph));
                float mask = (1-smoothstep(0.027-antialias,0.027+antialias,glyph))
                    * smoothstep(0.1,0.65,normalize(input.normalWS).y);
                half lighting = 0.82 + 0.18*saturate(normalize(input.normalWS).y);
                return half4(lerp(_BaseColor.rgb,_QuestionColor.rgb,mask)*lighting,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
