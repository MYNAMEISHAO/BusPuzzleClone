using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D {
    public class CarLineContainer : MonoBehaviour
    {
         [SerializeField, Min(.1f)] private float columnSpacing = 3.3f;
         public float ColumnSpacing => columnSpacing;
         public List<CarLine> Lines {get;} = new List<CarLine>();
         public void ClearLines()
         {
            foreach(var line in Lines)
            {
                if(line==null) continue;
                line.ClearCars();
                if (Application.isPlaying) SimplePool.DeSpawn(line.gameObject);
                else DestroyImmediate(line.gameObject);
            }
            Lines.Clear();
         }
         public void Add(CarLine line)
         {
            line.transform.SetParent(transform,false);
            line.transform.localPosition = Vector3.zero;
            line.transform.localRotation = Quaternion.identity;
            Lines.Add(line);
            Recenter();
         }
         public void RemoveEmpty()
         {
            for (int i = Lines.Count - 1; i >= 0; i--)
            {
                if (Lines[i].Cars.Count == 0)
                {
                    var line = Lines[i];
                    Lines.RemoveAt(i);
                    SimplePool.DeSpawn(line.gameObject);
                }

            }
            Recenter(true);
         }
         void Recenter(bool animate = false)
         {
            for(int i = 0; i < Lines.Count; i++)
            {
                Lines[i].SetCenterTarget(new Vector3((i - (Lines.Count - 1) * .5f) * columnSpacing, 0, 0), animate);
            }
        }
    }
}

