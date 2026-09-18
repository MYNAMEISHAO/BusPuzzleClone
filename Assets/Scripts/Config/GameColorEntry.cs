using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
 [Serializable] public class GameColorEntry {
  [Min(0)] public int colorIndex;
  public Color displayColor=Color.white;
  public Material carMaterial;
  public Material humanMaterial;
 }
}
