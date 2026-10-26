using System;
using UnityEngine;

namespace BusPuzzle3D
{
    [Serializable]
    public class CarData
    {
        public int quantity = 8;
        public int color;
        public bool hiddenColor; // Compatibility with existing assets.
        public int linkId;
        public CarSpecialType specialType;
        public CarSpecialType SpecialType => specialType == CarSpecialType.Normal && hiddenColor
            ? CarSpecialType.Hidden : specialType;

        public void SetSpecialType(CarSpecialType type)
        {
            specialType = type;
            hiddenColor = type == CarSpecialType.Hidden;
        }

        public CarData Copy()
        {
            var copy = new CarData { quantity = quantity, color = color, linkId = linkId };
            copy.SetSpecialType(SpecialType);
            return copy;
        }
    }
}
