using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button), typeof(Animator))]
public sealed class ButtonPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private static readonly int ZoomIn = Animator.StringToHash("ZoomIn");
    private static readonly int ZoomOut = Animator.StringToHash("ZoomOut");
    private Button button;
    private Animator animator;
    private int? pressedPointer;

    private void Awake()
    {
        button = GetComponent<Button>();
        animator = GetComponent<Animator>();
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
    }

    private void OnEnable()
    {
        pressedPointer = null;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.Rebind();
        animator.Play("Idle", 0, 0f);
        animator.Update(0f);
    }

    private void Update()
    {
        if (pressedPointer.HasValue && (!button.IsActive() || !button.IsInteractable())) Release();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || pressedPointer.HasValue || !button.IsActive() || !button.IsInteractable()) return;
        pressedPointer = eventData.pointerId;
        Play(ZoomIn, ZoomOut);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (pressedPointer == eventData.pointerId) Release();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (pressedPointer == eventData.pointerId) Release();
    }

    private void Release()
    {
        pressedPointer = null;
        Play(ZoomOut, ZoomIn);
    }

    private void Play(int trigger, int opposite)
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
        animator.ResetTrigger(opposite);
        animator.SetTrigger(trigger);
    }

    private void OnDisable()
    {
        pressedPointer = null;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && pressedPointer.HasValue) Release();
    }
}
