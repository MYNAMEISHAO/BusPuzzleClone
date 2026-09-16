using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor {
 public static class GlobalConfigValidation {
  [MenuItem("Bus Puzzle 3D/Validate Global Configs And Image Import")]
  public static void Run(){
   var global=GlobalColorConfig.Instance;global.ValidateConfig();var prefabs=GlobalPrefabConfig.Instance;
   Check(prefabs.HumanPrefab!=null&&prefabs.CarPrefab!=null&&prefabs.CarLinePrefab!=null&&prefabs.LevelPrefab!=null&&prefabs.WaitSlotPrefab!=null,"All global prefabs assigned");
   var palette=ScriptableObject.CreateInstance<GlobalColorConfig>();Texture2D texture=null;
   try{var so=new SerializedObject(palette);var entries=so.FindProperty("colors");entries.arraySize=2;
    for(int i=0;i<2;i++){var e=entries.GetArrayElementAtIndex(i);e.FindPropertyRelative("colorIndex").intValue=i==0?7:42;e.FindPropertyRelative("displayColor").colorValue=i==0?Color.black:Color.white;e.FindPropertyRelative("carMaterial").objectReferenceValue=global.Colors[0].carMaterial;e.FindPropertyRelative("humanMaterial").objectReferenceValue=global.Colors[0].humanMaterial;}so.ApplyModifiedPropertiesWithoutUndo();palette.ValidateConfig();
    Check(palette.Get(42).colorIndex==42&&!palette.TryGet(1,out _),"Sparse stable IDs");Check(palette.FindNearest(Color.white)==42&&palette.FindNearest(Color.black)==7,"Nearest palette color");
    var result=ImagePaletteConverter.Quantize(new[]{Color.black,Color.white,new Color(1,1,1,0),Color.white},2,2,2,.1f,palette);
    Check(result[0]==7&&result[1]==42&&result[2]==-1&&result[3]==42,"Alpha and bottom-up orientation");
    var fit=ImagePaletteConverter.Quantize(new[]{Color.white,Color.black},2,1,4,.1f,palette);Check(fit[5]==42&&fit[6]==7&&fit[0]==-1,"Centered padding");
    texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.SetPixels(new[]{Color.black,Color.white,Color.black,Color.white});texture.Apply(false,true);
    var gpu=ImagePaletteConverter.Convert(texture,2,false,.1f,palette);Check(gpu[0]==7&&gpu[1]==42&&gpu[2]==7&&gpu[3]==42,"Non-readable texture GPU conversion");
    entries.GetArrayElementAtIndex(1).FindPropertyRelative("colorIndex").intValue=7;so.ApplyModifiedPropertiesWithoutUndo();bool rejected=false;try{palette.ValidateConfig();}catch(InvalidOperationException){rejected=true;}Check(rejected,"Duplicate ID rejected");
    File.WriteAllText("Assets/Resources/Configs/Validation.txt","PASS: prefab references; sparse IDs; nearest colors; alpha; orientation; aspect padding; non-readable GPU readback; duplicate ID validation. "+DateTime.Now);Debug.Log("Global config and image converter checks passed.");
   }finally{UnityEngine.Object.DestroyImmediate(palette);if(texture!=null)UnityEngine.Object.DestroyImmediate(texture);}
  }
  static void Check(bool condition,string message){if(!condition)throw new Exception("Global config validation: "+message);}
 }
}
