using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class DoorVisual : MonoBehaviour
{
    [SerializeField] private Animator animator;
    private static readonly int OpenHash = Animator.StringToHash("Open");
    private static readonly int CloseHash = Animator.StringToHash("Close");
    private float baseSpeed = 1f;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        baseSpeed = animator.speed;
    }

    private void Update()
    {
        animator.speed = baseSpeed * GameSpeed.Multiplier;
    }

    public void Open() => Play(OpenHash, 0f);
    public void Close() => Play(CloseHash, 0f);

    public void ResetClosed()
    {
        Play(CloseHash, 1f);
        if (CanAnimate()) animator.Update(0f);
    }

    private bool CanAnimate() => animator != null && animator.isActiveAndEnabled
        && animator.runtimeAnimatorController != null;

    private void Play(int state, float time)
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (!CanAnimate()) return;
        animator.ResetTrigger(OpenHash);
        animator.ResetTrigger(CloseHash);
        animator.Play(state, 0, time);
    }
}
