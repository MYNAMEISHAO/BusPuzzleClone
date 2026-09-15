using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace BusPuzzle3D.Editor {
[InitializeOnLoad] public static class DemoBuilder {
 const string Folder="Assets/BusPuzzle3D";
 static DemoBuilder(){EditorApplication.delayCall+=AutoBuild;}
 static void AutoBuild(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)return;if(!File.Exists(Folder+"/Demo3D.unity"))Build();}
 [MenuItem("Bus Puzzle 3D/Create Demo Assets")]
 public static void Build(){
  var data=AssetDatabase.LoadAssetAtPath<LevelData>(Folder+"/DemoLevel.asset");
  if(data==null){data=ScriptableObject.CreateInstance<LevelData>();data.size=8;data.maxSlot=3;data.colors=new int[64];var lists=new List<CarData>[3];for(int i=0;i<3;i++)lists[i]=new List<CarData>();
   for(int y=0;y<8;y++){for(int x=0;x<8;x++)data.colors[y*8+x]=y%4;lists[y%3].Add(new CarData{quantity=8,color=y%4});}
   data.lines=new CarLineData[3];for(int i=0;i<3;i++)data.lines[i]=new CarLineData{cars=lists[i].ToArray()};AssetDatabase.CreateAsset(data,Folder+"/DemoLevel.asset");}
  var prefab=AssetDatabase.LoadAssetAtPath<Level>(Folder+"/Level.prefab");
  if(prefab==null){var root=new GameObject("Level");root.AddComponent<Level>();prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Level.prefab").GetComponent<Level>();UnityEngine.Object.DestroyImmediate(root);}
  if(!File.Exists(Folder+"/Demo3D.unity")){
   var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
   var manager=new GameObject("GameManager").AddComponent<GameManager>();var levels=new GameObject("LevelManager").AddComponent<LevelManager>();levels.Configure(prefab);manager.Configure(levels,data);
   var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.transform.position=new Vector3(0,24,-21);camera.transform.LookAt(new Vector3(0,0,-4));camera.orthographic=true;camera.orthographicSize=12;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.045f,.065f,.11f);camera.gameObject.AddComponent<AudioListener>();
   var light=new GameObject("Sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.4f;light.transform.rotation=Quaternion.Euler(50,-30,0);RenderSettings.ambientLight=new Color(.65f,.65f,.7f);
   EditorSceneManager.SaveScene(scene,Folder+"/Demo3D.unity");if(previous.IsValid())SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);
  }
  AuthoredLevelLayout.Upgrade();AssetDatabase.SaveAssets();Validate();Debug.Log("Bus Puzzle 3D ready: Bus Puzzle 3D > Play Demo");
 }
 [MenuItem("Bus Puzzle 3D/Play Demo")]public static void Play(){Build();EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Folder+"/Demo3D.unity");EditorApplication.isPlaying=true;}
 [MenuItem("Bus Puzzle 3D/Validate Rules")]public static void Validate(){
  var blocked=new bool[5,5];Check(!GridExitPath.TryFind(blocked,2,2,out _),"Blocked center");Check(GridExitPath.TryFind(blocked,0,2,out _),"Left boundary");Check(GridExitPath.TryFind(blocked,4,2,out _),"Right boundary");Check(GridExitPath.TryFind(blocked,2,0,out _),"Bottom boundary");Check(GridExitPath.TryFind(blocked,2,4,out _),"Top boundary");
  blocked[2,1]=true;blocked[2,0]=true;Check(GridExitPath.TryFind(blocked,2,2,out var path)&&path.Count==4,"Open corridor");blocked[2,1]=false;Check(!GridExitPath.TryFind(blocked,2,2,out _),"Occupied corridor");
  var diagonal=new bool[3,3];diagonal[0,0]=true;Check(!GridExitPath.TryFind(diagonal,1,1,out _),"No diagonal escape");
  AssetDatabase.LoadAssetAtPath<LevelData>(Folder+"/DemoLevel.asset").ValidateData();
  File.WriteAllText(Folder+"/Validation.txt","PASS: 4 boundaries, enclosed human, empty corridor, occupied corridor, diagonal blocked, level seat/color conservation. "+DateTime.Now);
 }
 static void Check(bool valid,string name){if(!valid)throw new Exception("BusPuzzle test failed: "+name);}
}
}

