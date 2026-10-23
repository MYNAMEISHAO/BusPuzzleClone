using TW.Utility.DesignPattern;
using UnityEngine;
namespace BusPuzzle3D
{
    public partial class TileHuman : MonoBehaviour
    {
        public void OnInit(int gridX, int gridY, int colorIndex, TileHumanContainer humanOwner)
        {
            CancelBoarding(false);
            if (movement != null)
            {
                movement.Shutdown();
            }
            if (humanName != null)
            {
                humanName.SetRunning(false);
            }
            x = gridX;
            y = gridY;
            color = colorIndex;
            owner = humanOwner;
            isClear = color < 0;
            HasBoarded = false;
            IsBoarding = false;
            CurrentState = null;
            TargetCar = null;
            if (isClear)
            {
                gameObject.SetActive(false);
                return;
            }
            CacheReferences();
            foreach (Renderer renderer in cachedRenderers)
            {
                if (renderer == null) continue;
                renderer.sharedMaterial = GlobalColorConfig.Instance.Get(color).humanMaterial;
            }
            if (movement == null)
            {
                movement = GetComponent<HumanLocalMovement>();
            }
            if (movement == null)
            {
                movement = gameObject.AddComponent<HumanLocalMovement>();
            }
            enabled = true;
            movement.Initialize(this);
            ChangeState(IdleState);
            if (humanVisual == null) humanVisual = GetComponentInChildren<HumanVisual>(true);
            humanVisual?.InitializeMovement(movement);
            humanVisual?.ResetAnimations();
        }

        private void OnDisable()
        {
            HumanUpdateManager.Remove(this);
            CancelBoarding(false);
            if (movement != null)
            {
                movement.Shutdown();
            }
            if (TargetCar != null)
            {
                TargetCar.CancelReservation(this);
            }
            if (owner != null)
            {
                owner.OnHumanDisabled(this);
            }
            TargetCar = null;
            CurrentState = null;
            humanVisual?.WakeUpdates();
        }

#if UNITY_EDITOR
        public void SetEditorPreview(int gridX, int gridY, int colorIndex)
        {
            x = gridX;
            y = gridY;
            color = colorIndex;
            isClear = false;

            CacheReferences();

            foreach (Renderer renderer in cachedRenderers)
            {
                if (renderer == null) continue;

                renderer.SetPropertyBlock(null);
                renderer.sharedMaterial = GlobalColorConfig.Instance.Get(colorIndex).humanMaterial;
            }
        }

#endif
    }
}
