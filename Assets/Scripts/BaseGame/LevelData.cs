using System;
using UnityEngine;
namespace BusPuzzle3D {
[Serializable] public class CarData { public int quantity=8; public int color; }
[Serializable] public class CarLineData { public CarData[] cars; }
[CreateAssetMenu(menuName="Bus Puzzle/Level Data")]
public class LevelData : ScriptableObject {
 public int size=8;
 [Tooltip("Row-major: index = y * size + x; -1 means empty.")] public int[] colors;
 public int maxSlot=3;
 public CarLineData[] lines;
 public void ValidateData() {
  if(size<1 || colors==null || colors.Length!=size*size || maxSlot<1 || lines==null || lines.Length==0) throw new ArgumentException("Invalid board, slots or car lines");
  var humans=new int[4]; var seats=new int[4];
  foreach(int c in colors) { if(c < -1 || c>3) throw new ArgumentException("Color must be -1 or 0..3"); if(c>=0) humans[c]++; }
  foreach(var line in lines) { if(line==null || line.cars==null) throw new ArgumentException("Missing car line"); foreach(var car in line.cars) { if(car==null || car.color<0 || car.color>3 || car.quantity<1) throw new ArgumentException("Invalid car"); seats[car.color]+=car.quantity; } }
  for(int c=0;c<4;c++) if(humans[c]!=seats[c]) throw new ArgumentException("Human count and seats differ for color "+c);
 }
}
}
