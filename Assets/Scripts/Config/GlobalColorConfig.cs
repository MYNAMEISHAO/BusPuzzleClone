using System;
using System.Collections.Generic;
using UnityEngine;
namespace BusPuzzle3D {
 [Serializable] public class GameColorEntry {
  [Min(0)] public int colorIndex;
  public Color displayColor=Color.white;
  public Material carMaterial;
  public Material humanMaterial;
 }
 [CreateAssetMenu(fileName="GlobalColorConfig",menuName="Bus Puzzle/Global Color Config")]
 public class GlobalColorConfig:ScriptableObject {
  [SerializeField] private List<GameColorEntry> colors=new List<GameColorEntry>();
  public IReadOnlyList<GameColorEntry> Colors=>colors;
  [Header("Material templates (optional)")]
  [SerializeField] private Material carMaterialTemplate;
  [SerializeField] private Material humanMaterialTemplate;
  public Material CarMaterialTemplate => carMaterialTemplate;
  public Material HumanMaterialTemplate => humanMaterialTemplate;
  static GlobalColorConfig instance;
  public static GlobalColorConfig Instance=>instance!=null?instance:instance=Resources.Load<GlobalColorConfig>("Configs/GlobalColorConfig")??throw new InvalidOperationException("Create Assets/Resources/Configs/GlobalColorConfig.asset using Bus Puzzle 3D > Setup Global Configs.");
  public bool TryGet(int index,out GameColorEntry entry){entry=colors.Find(c=>c!=null&&c.colorIndex==index);return entry!=null;}
  public GameColorEntry Get(int index){if(TryGet(index,out var entry))return entry;throw new ArgumentException("Unknown colorIndex: "+index);}
        public void ValidateConfig()
        {
            if (colors == null || colors.Count == 0)
                throw new InvalidOperationException(
                    $"Config '{name}': bảng màu trống.");

            var firstPositionById = new Dictionary<int, int>();

            for (int i = 0; i < colors.Count; i++)
            {
                GameColorEntry entry = colors[i];

                if (entry == null)
                    throw new InvalidOperationException(
                        $"Config '{name}': Colors[{i}] bị null.");

                if (entry.colorIndex < 0)
                    throw new InvalidOperationException(
                        $"Config '{name}': Colors[{i}] có ID âm: " +
                        entry.colorIndex);

                if (firstPositionById.TryGetValue(
                        entry.colorIndex, out int firstPosition))
                {
                    throw new InvalidOperationException(
                        $"Config '{name}': ID {entry.colorIndex} bị trùng " +
                        $"tại Colors[{firstPosition}] và Colors[{i}].");
                }

                firstPositionById.Add(entry.colorIndex, i);
            }

            // Kiểm tra material sau khi kiểm tra toàn bộ ID.
            for (int i = 0; i < colors.Count; i++)
            {
                GameColorEntry entry = colors[i];

                if (entry.carMaterial == null || entry.humanMaterial == null)
                    throw new InvalidOperationException(
                        $"Config '{name}': Colors[{i}], ID {entry.colorIndex} " +
                        "chưa có đủ material xe/người.");
            }
        }
        public int FindNearest(Color source){if(colors.Count==0)throw new InvalidOperationException("Global palette is empty");var rgb=source.linear;float best=float.MaxValue;int index=-1;foreach(var c in colors){var p=c.displayColor.linear;float r=rgb.r-p.r,g=rgb.g-p.g,b=rgb.b-p.b;float d=r*r+g*g+b*b;if(d<best){best=d;index=c.colorIndex;}}return index;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetCache(){instance=null;}
 }
}

