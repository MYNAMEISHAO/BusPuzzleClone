using UnityEngine;
namespace BusPuzzle3D {
    public class WaitSlot : MonoBehaviour 
    {
        private Animator animator;
        private bool blinking;
        private GameObject parkingPad;
        public WaitSlotContainer container;
        [SerializeField] private Transform completeEffectPoint;

        public bool isTaken => Car != null; 
        public Car Car {get;private set;}

        private void OnEnable()
        {
            blinking = false;
            Car = null;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.Rebind();
            animator.Update(0f);
        }

        public void SetBlinking(bool enabled, bool allowOccupied = false)
        {
            enabled = enabled && (!isTaken || allowOccupied);
            if (blinking == enabled) return;
            blinking = enabled;
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.ResetTrigger(GlobalStringConfig.ANIM_SLOT_BLINK_HASH);
            if (enabled) animator.Play(GlobalStringConfig.ANIM_SLOT_BLINK, 0, 0f);
            else animator.Play(GlobalStringConfig.ANIM_IDLE, 0, 0f);
        }

        public void OnInit(WaitSlotContainer container)
        {
            animator = GetComponent<Animator>();
            if (animator != null) animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            if (parkingPad == null)
                parkingPad = CubeVisual.Cube("Parking pad",transform,new Vector3(0,-.1f,0),new Vector3(1.9f,.16f,1.3f),-1);
            this.container = container;
        }
        public void Take(Car car)
        {
            Car=car;
            car.MoveToSlot(this);

            container?.RefreshWarnings();
        }
        public void PlayCompleteEffect()
        {
            EffectManager.Instance.PlaySlotComplete(completeEffectPoint);
        }

        public void Release()
        {
            if(Car!=null) Car.Slot=null;
            Car=null;
            container?.RefreshWarnings();
        }
    }
}

