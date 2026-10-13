Shader "Custom/FakeShadow_NoOverlap"
{
    Properties
    {
        _MainTex ("Shadow Texture (Trắng/Đen)", 2D) = "white" {}
        _Color ("Shadow Color (Chỉnh độ mờ ở đây)", Color) = (0, 0, 0, 0.5)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Stencil
        {
            Ref 1
            Comp NotEqual
            Pass Replace
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            // 1. Chỉ thị kích hoạt GPU Instancing cho Shader này
            #pragma multi_compile_instancing
            
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                
                // 2. Khai báo Macro để nhận ID của từng bản sao (Instance)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                
                // 3. Khai báo Macro để truyền ID từ Vertex sang Fragment
                UNITY_VERTEX_INPUT_INSTANCE_ID 
            };

            sampler2D _MainTex;
            
            // 4. Đưa biến _Color vào Instancing Buffer để hỗ trợ đổi màu riêng cho từng bóng (nếu cần)
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            v2f vert (appdata v)
            {
                v2f o;
                
                // 5. Cài đặt ID cho Vertex
                UNITY_SETUP_INSTANCE_ID(v);
                // 6. Chuyển tiếp ID sang Fragment
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 7. Cài đặt ID cho Fragment để truy xuất đúng dữ liệu
                UNITY_SETUP_INSTANCE_ID(i);

                fixed4 texColor = tex2D(_MainTex, i.uv);
                
                // 8. Lấy màu _Color tương ứng với ID của Instance hiện tại
                float4 color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);

                // Đã sửa dấu nhân (*) bị thiếu trong code gốc
                return fixed4(color.rgb, texColor.a * color.a);
            }
            ENDCG
        }
    }
}