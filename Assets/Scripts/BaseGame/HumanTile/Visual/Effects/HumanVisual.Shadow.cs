using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanVisual : MonoBehaviour
    {
        internal void BeginBoardingShadow()
        {
            if (shadowRenderer == null || human == null) return;
            ResetBoardingShadow();
            Transform shadow = shadowRenderer.transform;
            shadowRestPosition = shadow.localPosition;
            shadowRestScale = shadow.localScale;
            shadowGroundY = shadow.position.y;
            shadowStartY = human.transform.position.y;
            shadowWorldOffset = shadow.position - human.transform.position;
            shadowWorldSize = new Vector3(shadow.TransformVector(Vector3.right).magnitude, shadow.TransformVector(Vector3.up).magnitude, shadow.TransformVector(Vector3.forward).magnitude);
            shadowProperties ??= new MaterialPropertyBlock();
            originalShadowProperties ??= new MaterialPropertyBlock();
            shadowRenderer.GetPropertyBlock(originalShadowProperties);
            shadowRenderer.GetPropertyBlock(shadowProperties);
            Material material = shadowRenderer.sharedMaterial;
            shadowBaseColor = shadowProperties.HasColor(ShadowColor) ? shadowProperties.GetColor(ShadowColor)
                : material != null && material.HasProperty(ShadowColor) ? material.GetColor(ShadowColor) : Color.black;
            boardingShadowActive = true;
        }

        internal void UpdateBoardingShadow()
        {
#if ENABLE_PROFILER
            using var profileScope = ShadowMarker.Auto();
#endif
            if (!boardingShadowActive || shadowRenderer == null || human == null) return;
            Transform shadow = shadowRenderer.transform;
            Vector3 position = human.transform.position + shadowWorldOffset;
            position.y = shadowGroundY;
            shadow.position = position;
            float height = Mathf.Max(0f, human.transform.position.y - shadowStartY);
            float blend = Mathf.Clamp01(height / Mathf.Max(.01f, shadowHeightRange));
            float scale = Mathf.Lerp(1f, shadowMaxScale, blend);
            Transform parent = shadow.parent;
            Quaternion rotation = shadow.localRotation;
            Vector3 x = rotation * Vector3.right, y = rotation * Vector3.up, z = rotation * Vector3.forward;
            if (parent != null) { x = parent.TransformVector(x); y = parent.TransformVector(y); z = parent.TransformVector(z); }
            shadow.localScale = new Vector3(shadowWorldSize.x * scale / Mathf.Max(.0001f, x.magnitude), shadowWorldSize.y * scale / Mathf.Max(.0001f, y.magnitude), shadowWorldSize.z / Mathf.Max(.0001f, z.magnitude));
            Color color = shadowBaseColor;
            color.a *= Mathf.Lerp(1f, shadowMinOpacity, blend);
            shadowProperties.SetColor(ShadowColor, color);
            shadowRenderer.SetPropertyBlock(shadowProperties);
        }

        internal void ResetBoardingShadow()
        {
            if (!boardingShadowActive) return;
            boardingShadowActive = false;
            if (shadowRenderer == null) return;
            shadowRenderer.transform.localPosition = shadowRestPosition;
            shadowRenderer.transform.localScale = shadowRestScale;
            shadowRenderer.SetPropertyBlock(originalShadowProperties);
        }

    }
}
