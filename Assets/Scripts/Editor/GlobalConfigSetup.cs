using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace BusPuzzle3D.Editor {
public static class GlobalConfigSetup {
 const string Folder="Assets/Resources/Configs";
 [MenuItem("Bus Puzzle 3D/Setup Global Configs")]
 public static void Setup(){
  if(EditorApplication.isPlayingOrWillChangePlaymode) return;
  Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/Materials/GameColors");AssetDatabase.Refresh();
  var palette=AssetDatabase.LoadAssetAtPath<GlobalColorConfig>(Folder+"/GlobalColorConfig.asset");
  if(palette==null){palette=ScriptableObject.CreateInstance<GlobalColorConfig>();AssetDatabase.CreateAsset(palette,Folder+"/GlobalColorConfig.asset");
   var colors=new[]{new Color32(247,100,115,255),new Color32(61,185,239,255),new Color32(250,197,74,255),new Color32(153,119,235,255)};
   var serialized=new SerializedObject(palette);var list=serialized.FindProperty("colors");list.arraySize=colors.Length;
   for(int i=0;i<colors.Length;i++){var e=list.GetArrayElementAtIndex(i);e.FindPropertyRelative("colorIndex").intValue=i;e.FindPropertyRelative("displayColor").colorValue=colors[i];e.FindPropertyRelative("carMaterial").objectReferenceValue=MakeMaterial(i,"Car",colors[i]);e.FindPropertyRelative("humanMaterial").objectReferenceValue=MakeMaterial(i,"Human",colors[i]);}serialized.ApplyModifiedPropertiesWithoutUndo();
  }
  var config=AssetDatabase.LoadAssetAtPath<GlobalPrefabConfig>(Folder+"/GlobalPrefabConfig.asset");
  if(config==null){var guids=AssetDatabase.FindAssets("t:GlobalPrefabConfig");if(guids.Length>1)throw new InvalidOperationException("Multiple GlobalPrefabConfig assets: choose the canonical asset and move it to "+Folder);
   if(guids.Length==1){string error=AssetDatabase.MoveAsset(AssetDatabase.GUIDToAssetPath(guids[0]),Folder+"/GlobalPrefabConfig.asset");if(!string.IsNullOrEmpty(error))throw new InvalidOperationException(error);config=AssetDatabase.LoadAssetAtPath<GlobalPrefabConfig>(Folder+"/GlobalPrefabConfig.asset");}
   else {config=ScriptableObject.CreateInstance<GlobalPrefabConfig>();AssetDatabase.CreateAsset(config,Folder+"/GlobalPrefabConfig.asset");}}
  var so=new SerializedObject(config);Fill<Level>(so,"levelPrefab","Assets/Resources/Prefabs/Data/Level.prefab");Fill<Car>(so,"carPrefab","Assets/Resources/Prefabs/Car.prefab");Fill<WaitSlot>(so,"waitSlotPrefab","Assets/Resources/Prefabs/Wait Slot.prefab");
  if(so.FindProperty("humanPrefab").objectReferenceValue==null){Directory.CreateDirectory("Assets/Resources/Prefabs/Generated");AssetDatabase.Refresh();var root=new GameObject("Human");try{root.AddComponent<TileHuman>();Part(root.transform,"Body",new Vector3(0,.35f,0),new Vector3(.48f,.65f,.42f),palette.Colors[0].humanMaterial);Part(root.transform,"Head",new Vector3(0,.85f,0),Vector3.one*.35f,palette.Colors[0].humanMaterial);var prefab=PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Prefabs/Generated/Human.prefab");so.FindProperty("humanPrefab").objectReferenceValue=prefab.GetComponent<TileHuman>();}finally{UnityEngine.Object.DestroyImmediate(root);}}
  if(so.FindProperty("carLinePrefab").objectReferenceValue==null){Directory.CreateDirectory("Assets/Resources/Prefabs/Generated");AssetDatabase.Refresh();var root=new GameObject("CarLine");try{root.AddComponent<CarLine>();so.FindProperty("carLinePrefab").objectReferenceValue=PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/Prefabs/Generated/CarLine.prefab").GetComponent<CarLine>();}finally{UnityEngine.Object.DestroyImmediate(root);}}
  so.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssets();GlobalConfigValidation.Run();Debug.Log("Global configs ready in Assets/Resources/Configs. Existing assignments preserved.");
 }
 static void Fill<T>(SerializedObject so,string field,string path)where T:Component{var prop=so.FindProperty(field);if(prop.objectReferenceValue!=null)return;var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(prefab!=null)prop.objectReferenceValue=prefab.GetComponent<T>();}
 static Material MakeMaterial(int i,string type,Color color){string path=$"Assets/Materials/GameColors/{type}_{i}.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat!=null)return mat;mat=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));mat.color=color;AssetDatabase.CreateAsset(mat,path);return mat;}
 static void Part(Transform root,string name,Vector3 pos,Vector3 scale,Material mat){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());}
}
}



