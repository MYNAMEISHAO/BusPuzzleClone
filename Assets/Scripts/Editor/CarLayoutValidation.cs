using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
public static class CarLayoutValidation {
 public static bool Validate(int[] colors,CarLineData[] lines,out string error){var humans=new Dictionary<int,int>();var seats=new Dictionary<int,long>();if(colors!=null)foreach(int c in colors){if(c<0)continue;humans.TryGetValue(c,out int n);humans[c]=n+1;}if(humans.Count==0){error="Map chưa có người.";return false;}
 int total=0;if(lines!=null)foreach(var line in lines){if(line?.cars==null)continue;foreach(var car in line.cars){if(car==null||car.quantity<1){error="Số ghế mỗi xe phải lớn hơn 0.";return false;}if(!humans.ContainsKey(car.color)){error="Xe màu "+car.color+" không có người tương ứng.";return false;}seats.TryGetValue(car.color,out long n);seats[car.color]=n+car.quantity;total++;}}
 if(total==0){error="Chưa đặt xe. Thêm cột rồi đặt xe.";return false;}foreach(var pair in humans){seats.TryGetValue(pair.Key,out long n);if(n!=pair.Value){error=$"ID {pair.Key}: {pair.Value} người, {n} ghế. Cần bằng nhau theo từng màu.";return false;}}error=null;return true;
 }
}
}
