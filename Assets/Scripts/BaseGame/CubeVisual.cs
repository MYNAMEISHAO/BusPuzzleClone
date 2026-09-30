using UnityEngine;
namespace BusPuzzle3D {
    public static class CubeVisual {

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
    }
}

