Shader "Custom/FakeShadow_NoOverlap"
{
    Properties
    {
        _MainTex ("Shadow Texture (Trắng/Đen)", 2D) = "white" {}
        _Color ("Shadow Color (Chỉnh độ mờ ở đây)", Color) = (0, 0, 0, 0.5)
    }
    SubShader
    {
        // Khai báo vật thể trong suốt
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        // BỘ NÃO CỦA SHADER: STENCIL BUFFER
        Stencil
        {
            Ref 1           // Giá trị con dấu là 1
            Comp NotEqual   // Chỉ vẽ ra màn hình nếu khu vực này CHƯA có số 1
            Pass Replace    // Vẽ xong thì cộp ngay số 1 xuống đất
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _Color;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Lấy hình dáng bóng từ Texture và nhân với màu bóng
                fixed4 texColor = tex2D(_MainTex, i.uv);
                return fixed4(_Color.rgb, texColor.a * _Color.a);
            }
            ENDCG
        }
    }
}