using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
// Four-connected path through empty cells; an occupied target may step out, but cannot cross another human.
public static class GridExitPath {
 public static bool TryFind(bool[,] clear,int x,int y,out List<Vector2Int> path) {
  path=new List<Vector2Int>();int w=clear.GetLength(0),h=clear.GetLength(1);
  if(x<0||y<0||x>=w||y>=h)return false;
  var start=new Vector2Int(x,y);var queue=new Queue<Vector2Int>();var seen=new HashSet<Vector2Int>();var parents=new Dictionary<Vector2Int,Vector2Int>();
  queue.Enqueue(start);seen.Add(start);Vector2Int[] dirs={Vector2Int.down,Vector2Int.left,Vector2Int.right,Vector2Int.up};
  while(queue.Count>0){var p=queue.Dequeue();foreach(var d in dirs){var n=p+d;
   if(n.x<0||n.y<0||n.x>=w||n.y>=h){path.Add(n);path.Add(p);while(p!=start){p=parents[p];path.Add(p);}path.Reverse();return true;}
   if(!clear[n.x,n.y]||!seen.Add(n))continue;parents[n]=p;queue.Enqueue(n);
  }}return false;
 }
}
// One flood fill per frame: traverse only clear cells connected to the outside.
public static class GridEligibility {
 public static void Fill(bool[,] clear,bool[,] eligible){int w=clear.GetLength(0),h=clear.GetLength(1);System.Array.Clear(eligible,0,eligible.Length);
  var seen=new bool[w,h];var queue=new Queue<Vector2Int>();
  void Visit(int x,int y){if(x<0||y<0||x>=w||y>=h||seen[x,y])return;seen[x,y]=true;if(clear[x,y])queue.Enqueue(new Vector2Int(x,y));else eligible[x,y]=true;}
  for(int x=0;x<w;x++){Visit(x,0);Visit(x,h-1);}for(int y=0;y<h;y++){Visit(0,y);Visit(w-1,y);}
  while(queue.Count>0){var p=queue.Dequeue();Visit(p.x-1,p.y);Visit(p.x+1,p.y);Visit(p.x,p.y-1);Visit(p.x,p.y+1);}
 }
}
public class TileHumanContainer : MonoBehaviour {
 public TileHuman[,] Grid {get;private set;} public int Remaining {get;private set;} public int RunningCount {get;private set;}
 bool[,] clear,eligible;
 public void OnInit(LevelData data){Grid=new TileHuman[data.size,data.size];clear=new bool[data.size,data.size];eligible=new bool[data.size,data.size];Remaining=0;

  for(int y=0;y<data.size;y++)for(int x=0;x<data.size;x++){var go=new GameObject("Human "+x+","+y);go.transform.SetParent(transform,false);go.transform.localPosition=CellPosition(x,y);var tile=go.AddComponent<TileHuman>();tile.OnInit(x,y,data.colors[y*data.size+x],this);Grid[x,y]=tile;if(!tile.isClear)Remaining++;}
 }
 public void ClearHumans(){if(Grid!=null)foreach(var tile in Grid){if(tile==null)continue;tile.gameObject.SetActive(false);Destroy(tile.gameObject);}Grid=null;Remaining=0;RunningCount=0;}
 public Vector3 CellPosition(int x,int y){float half=(Grid.GetLength(0)-1)*.5f;return new Vector3(x-half,0,y-half);}
 // Capture all eligibility BEFORE any state changes. Vacated cells affect the next frame only.
 public void CollectEligible(List<TileHuman> candidates){candidates.Clear();int size=Grid.GetLength(0);
  for(int y=0;y<size;y++)for(int x=0;x<size;x++)clear[x,y]=Grid[x,y].isClear;
  GridEligibility.Fill(clear,eligible);
  for(int y=0;y<size;y++)for(int x=0;x<size;x++)if(eligible[x,y]&&Grid[x,y].CanDispatch)candidates.Add(Grid[x,y]);
 }
 public void OnDispatched(){RunningCount++;}
 public void OnBoarded(){RunningCount--;Remaining--;}
}
}

