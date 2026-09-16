using UnityEngine;
namespace BusPuzzle3D {
    public static class CubeVisual {
        public static Color[] Palette
        {
            get
            {
                // Gọi config từ Resources
                var colors = GlobalColorConfig.Instance.Colors;

                // 1. Tìm colorIndex lớn nhất để cấp phát độ dài mảng
                // (Phòng trường hợp bạn thiết lập ID nhảy cóc, ví dụ: 0, 1, 3, 5)
                int maxIndex = -1;
                for (int i = 0; i < colors.Count; i++)
                {
                    if (colors[i] != null && colors[i].colorIndex > maxIndex)
                    {
                        maxIndex = colors[i].colorIndex;
                    }
                }

                // Nếu config trống, trả về mảng rỗng để không bị lỗi
                if (maxIndex < 0) return new Color[0];

                // 2. Khởi tạo mảng màu. Kích thước bằng maxIndex + 1
                Color[] paletteArray = new Color[maxIndex + 1];

                // Gán màu xám làm mặc định cho các ô trống (ID chưa được định nghĩa)
                for (int i = 0; i < paletteArray.Length; i++)
                {
                    paletteArray[i] = Color.gray;
                }

                // 3. Đổ màu hiển thị (displayColor) từ config vào đúng vị trí Index
                for (int i = 0; i < colors.Count; i++)
                {
                    if (colors[i] != null)
                    {
                        paletteArray[colors[i].colorIndex] = colors[i].displayColor;
                    }
                }

                return paletteArray;
            }
        }

        static Material neutral;
         public static Material Material(int color) {
            if(color>=0) return GlobalColorConfig.Instance.Get(color).humanMaterial;
            if(neutral==null)
            {
                var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
                neutral=new Material(shader);
                neutral.color=new Color(.16f,.21f,.3f);
            }
            return neutral;
         } 
         public static GameObject Cube(string name,Transform parent,Vector3 position,Vector3 scale,int color,bool collider=false) 
         {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition=position;
            go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=Material(color);
            if(!collider) go.GetComponent<Collider>().enabled=false;
            return go;
         }
         public static TextMesh Text(Transform parent,string text,Vector3 position,float size=.2f) 
         {
            var go=new GameObject("Label");
            go.transform.SetParent(parent,false);
            go.transform.localPosition=position;
            go.transform.localRotation=Quaternion.Euler(65,0,0);
            var t=go.AddComponent<TextMesh>();
            t.text=text;
            t.fontSize=64;
            t.characterSize=size;
            t.anchor=TextAnchor.MiddleCenter;
            t.alignment=TextAlignment.Center;
            t.color=Color.white;
            return t;
         }
    }
}

