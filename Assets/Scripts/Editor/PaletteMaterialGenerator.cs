using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public static class PaletteMaterialGenerator
    {
        public static int GenerateMissing(GlobalColorConfig config)
        {
            string assetPath = AssetDatabase.GetAssetPath(config);
            if (string.IsNullOrEmpty(assetPath))
                throw new InvalidOperationException("Lưu config thành asset trước khi tạo material.");

            var ids = new HashSet<int>();
            bool needsCar = false, needsHuman = false;
            foreach (var entry in config.Colors)
            {
                if (entry == null || entry.colorIndex < 0 || !ids.Add(entry.colorIndex))
                    throw new InvalidOperationException("colorIndex phải không âm và không trùng nhau.");
                needsCar |= entry.carMaterial == null;
                needsHuman |= entry.humanMaterial == null;
            }
            if (!needsCar && !needsHuman) return 0;

            Material carTemplate = config.CarMaterialTemplate;
            Material humanTemplate = config.HumanMaterialTemplate;
            foreach (var entry in config.Colors)
            {
                if (carTemplate == null && entry.carMaterial != null) carTemplate = entry.carMaterial;
                if (humanTemplate == null && entry.humanMaterial != null) humanTemplate = entry.humanMaterial;
            }

            Shader fallback = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (needsCar) ValidateTemplate(carTemplate, fallback);
            if (needsHuman) ValidateTemplate(humanTemplate, fallback);

            EnsureFolder("Assets/Materials");
            EnsureFolder("Assets/Materials/GameColors");
            string folder = "Assets/Materials/GameColors/" + AssetDatabase.AssetPathToGUID(assetPath);
            EnsureFolder(folder);

            Undo.RecordObject(config, "Generate palette materials");
            int count = 0;
            foreach (var entry in config.Colors)
            {
                if (entry.carMaterial == null)
                {
                    entry.carMaterial = Create(folder, "Car_" + entry.colorIndex, entry.displayColor, carTemplate, fallback);
                    count++;
                }
                if (entry.humanMaterial == null)
                {
                    entry.humanMaterial = Create(folder, "Human_" + entry.colorIndex, entry.displayColor, humanTemplate, fallback);
                    count++;
                }
            }
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return count;
        }

        private static void ValidateTemplate(Material template, Shader fallback)
        {
            if (template != null)
            {
                if (!template.HasProperty("_BaseColor") && !template.HasProperty("_Color"))
                    throw new InvalidOperationException("Material mẫu " + template.name + " không có thuộc tính _BaseColor hoặc _Color.");
            }
            else if (fallback == null)
                throw new InvalidOperationException("Không tìm thấy shader mặc định. Hãy gán material mẫu.");
        }

        private static Material Create(string folder, string name, Color color, Material template, Shader fallback)
        {
            var material = template != null ? new Material(template) : new Material(fallback);
            material.name = name;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            // Never overwrite an existing asset, including a material left behind after Undo.
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".mat");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
