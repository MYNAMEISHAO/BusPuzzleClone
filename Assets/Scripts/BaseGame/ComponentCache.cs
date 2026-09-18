using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
    public static class ComponentCache 
    {
        public static T[] Collect<T>(Transform root) where T:Component 
        {
            var list=new List<T>(); 
            Collect(root,list);
            return list.ToArray();
        }
        static void Collect<T>(Transform root,List<T> list) where T:Component 
        {
            list.AddRange(root.GetComponents<T>());
            for(int i=0;i<root.childCount;i++) 
                Collect(root.GetChild(i),list);
        }
    }
}
