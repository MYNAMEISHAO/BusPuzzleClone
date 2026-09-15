using UnityEngine;
namespace BusPuzzle3D {
public class GameManager : MonoBehaviour {
 [SerializeField] LevelManager levelManager; [SerializeField] LevelData levelData;
 public void Configure(LevelManager manager,LevelData data){levelManager=manager;levelData=data;}
 void Start(){LoadGame();}
 public void LoadGame(){levelManager.LoadLevel(levelData);}
 void OnGUI(){var level=levelManager.CurrentLevel;if(level==null)return;
  var old=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/960f,Screen.height/720f,1));
  GUI.Box(new Rect(12,12,936,70),"");var style=new GUIStyle(GUI.skin.label){fontSize=20,alignment=TextAnchor.MiddleLeft};
  GUI.Label(new Rect(28,20,750,28),"BUS PUZZLE 3D  |  Humans left: "+level.Humans.Remaining,style);
  style.fontSize=16;GUI.Label(new Rect(28,49,750,26),level.Message,style);
  if(GUI.Button(new Rect(820,27,110,40),"RESTART"))LoadGame();
  if(level.Won||level.Lost){GUI.Box(new Rect(220,290,520,120),"");style.alignment=TextAnchor.MiddleCenter;style.fontSize=22;GUI.Label(new Rect(230,310,500,70),level.Message,style);}
  GUI.matrix=old;
 }
}
}
