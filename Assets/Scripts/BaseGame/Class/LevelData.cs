using System;
using UnityEngine;
namespace BusPuzzle3D {

    public class LevelData : ScriptableObject {
        public int level;
        public int size=8;
        [Tooltip("Row-major: index = y * size + x; -1 means empty.")] public int[] colors;
        public int maxSlot=5;
        public CarLineData[] lines;
        public MapKeyData[] keys = Array.Empty<MapKeyData>();
        public GlassHouseData[] glassHouses = Array.Empty<GlassHouseData>();
        public HideHumanData[] hideHumans = Array.Empty<HideHumanData>();
        public void ValidateData() {
            if (!LevelKeyRules.Validate(size, colors, keys, lines, out string keyError)) throw new ArgumentException(keyError);
            if (!CarLinkRules.Validate(lines, maxSlot, out string linkError)) throw new ArgumentException(linkError);
            if (!GlassHouseRules.Validate(size, colors, keys, glassHouses, out string glassError)) throw new ArgumentException(glassError);
            if (!HideHumanRules.Validate(size, colors, hideHumans, keys, glassHouses, out string hideError)) throw new ArgumentException(hideError);
            if(size<1 || colors==null || colors.Length!=size*size || maxSlot<1 || lines==null || lines.Length==0) throw new ArgumentException("Invalid board, slots or car lines");
            var palette=GlobalColorConfig.Instance;palette.ValidateConfig();
            var humans=new System.Collections.Generic.Dictionary<int,int>();var seats=new System.Collections.Generic.Dictionary<int,int>();
            foreach(var entry in palette.Colors){humans[entry.colorIndex]=0;seats[entry.colorIndex]=0;}
            foreach(int c in colors){if(c == -1)continue;if(!humans.ContainsKey(c))throw new ArgumentException("Unknown human colorIndex: "+c);humans[c]++;}
            foreach(var line in lines){if(line==null||line.cars==null)throw new ArgumentException("Missing car line");foreach(var car in line.cars){if(car==null||!seats.ContainsKey(car.color)||car.quantity<1)throw new ArgumentException("Invalid car colorIndex or quantity");seats[car.color]+=car.quantity;}}
            foreach(var c in humans.Keys)if(humans[c]!=seats[c])throw new ArgumentException("Human count and seats differ for color "+c);
        }
    }
}
