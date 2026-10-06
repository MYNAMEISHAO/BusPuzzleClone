using UnityEngine;

namespace BusPuzzle3D.Editor
{
    public partial class HumanMapPainterWindow
    {
        private void EnsurePreviewRoot()
        {
            if (previewRoot != null)
                return;

            previewRoot = new GameObject("Human Map Painter Preview");
            previewRoot.hideFlags = HideFlags.DontSave;
            if (HasBaseMap) previewRoot.transform.SetParent(baseMap.Humans.transform, false);
        }

        private TileHuman CreatePreviewHuman(int x, int y)
        {
            TileHuman human;
            var prefab = humanPrefab != null ? humanPrefab : GlobalPrefabConfig.Instance.HumanPrefab;

            if (prefab != null)
            {
                human = Instantiate(
                    prefab, previewRoot.transform);

                // Preview không chạy các hành vi của prefab.
                foreach (var behaviour in
                         human.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    behaviour.enabled = false;
                }
            }
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(previewRoot.transform, false);

                human = go.AddComponent<TileHuman>();
                human.enabled = false;
            }

            human.gameObject.name = $"Human [{x}, {y}]";
            PreparePreview(human.gameObject);

            FitPreviewHumanToCell(human, x, y);

            foreach (var collider in
                     human.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            return human;
        }

        private void FitPreviewHumanToCell(TileHuman human, int x, int y)
        {
            if (HasBaseMap) baseMap.Humans.CreateLayout(size).PlaceHuman(human.transform, x, y);
        }
    }
}
