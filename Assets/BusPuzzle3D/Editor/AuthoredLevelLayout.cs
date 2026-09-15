using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using Unity.AI.Navigation;
namespace BusPuzzle3D.Editor {
[InitializeOnLoad] public static class AuthoredLevelLayout {
 const string Folder="Assets/BusPuzzle3D";
 static AuthoredLevelLayout(){EditorApplication.delayCall+=TryUpgrade;EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredEditMode)EditorApplication.delayCall+=TryUpgrade;};}
 static void TryUpgrade(){if(EditorApplication.isPlayingOrWillChangePlaymode)return;if(!File.Exists(Folder+"/AuthoredLayout.txt")&&File.Exists(Folder+"/Level.prefab"))Upgrade();}
 static T Child<T>(Transform root,string name,Vector3 pos) where T:Component {
  var t=root.Find(name);if(t==null){var go=new GameObject(name);go.transform.SetParent(root,false);t=go.transform;t.localPosition=pos;}
  return t.GetComponent<T>()??t.gameObject.AddComponent<T>();
 }
 static void Cube(Transform root,string name,Vector3 pos,Vector3 scale,bool collider){
  if(root.Find(name)!=null)return;
  var go=CubeVisual.Cube(name,root,pos,scale,-1,collider);
  var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Floor.mat");
  if(mat==null){mat=new Material(go.GetComponent<Renderer>().sharedMaterial);AssetDatabase.CreateAsset(mat,Folder+"/Floor.mat");}
  go.GetComponent<Renderer>().sharedMaterial=mat;
 }
 [MenuItem("Bus Puzzle 3D/Upgrade Authored Level Layout")]
 public static void Upgrade(){
  if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("Stop Play Mode before upgrading the Level layout.");return;}
  string path=Folder+"/Level.prefab";var root=PrefabUtility.LoadPrefabContents(path);
  try{var level=root.GetComponent<Level>();
   var humans=Child<TileHumanContainer>(root.transform,"Human Map",Vector3.zero);
   var lines=Child<CarLineContainer>(root.transform,"Car Lines",new Vector3(0,0,-8.7f));
   var slots=Child<WaitSlotContainer>(root.transform,"Wait Slots",new Vector3(0,0,-6));
   var nav=Child<LevelNavigation>(root.transform,"Navigation",Vector3.zero);
   Cube(humans.transform,"Map base",new Vector3(0,-.16f,0),new Vector3(8.25f,.25f,8.25f),false);
   Cube(nav.transform,"Navigation floor",new Vector3(0,-.15f,-3),new Vector3(13,.2f,18),true);
   var surface=nav.GetComponent<NavMeshSurface>();surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.overrideVoxelSize=true;surface.voxelSize=.1f;
   for(int i=0;i<3;i++){var slot=Child<WaitSlot>(slots.transform,"Wait Slot "+i,new Vector3((i-1)*2.2f,0,0));Cube(slot.transform,"Parking pad",new Vector3(0,-.1f,0),new Vector3(1.9f,.16f,1.3f),false);}
   level.ConfigureLayout(humans,lines,slots,nav);PrefabUtility.SaveAsPrefabAsset(root,path);
  }finally{PrefabUtility.UnloadPrefabContents(root);}
  var scenePath=Folder+"/Demo3D.unity";var scene=SceneManager.GetSceneByPath(scenePath);bool opened=!scene.IsValid()||!scene.isLoaded;
  if(!opened&&scene.isDirty){Debug.LogWarning("Level prefab upgraded. Save the Demo3D scene and run Upgrade Authored Level Layout to add the persistent scene Level.");return;}
  if(opened)scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
  try{Level existing=null;LevelManager manager=null;foreach(var obj in scene.GetRootGameObjects()){if(existing==null)existing=obj.GetComponentInChildren<Level>(true);if(manager==null)manager=obj.GetComponentInChildren<LevelManager>(true);}
   if(existing==null){var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);existing=((GameObject)PrefabUtility.InstantiatePrefab(prefab,scene)).GetComponent<Level>();}
   if(manager==null)throw new System.InvalidOperationException("Demo scene has no LevelManager");manager.ConfigureScene(existing);EditorUtility.SetDirty(manager);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  }finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
  AssetDatabase.SaveAssets();File.WriteAllText(Folder+"/AuthoredLayout.txt","Persistent Level, floor, human/car containers and wait slots saved in prefab and Demo3D scene. "+System.DateTime.Now);
  Debug.Log("Authored Level layout upgraded. Floor and containers now exist before Play.");
 }
}
}

