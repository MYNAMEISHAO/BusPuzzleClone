using UnityEngine;

public class UICanvas : MonoBehaviour
{
    [SerializeField] private bool isDestroyOnClose = false;
    [SerializeField] private RectTransform rect;
    [Tooltip("Assign for canvases with their own Canvas component.")]
    [SerializeField] private Canvas uiCanvas;

    private void Awake()
    {
        if (rect == null) return;
        float ratio = (float)Screen.width / Screen.height;
        if (ratio <= 2.1f) return;
        Vector2 leftBottom = rect.offsetMin;
        Vector2 rightTop = rect.offsetMax;
        leftBottom.y = 0f;
        rightTop.y = -100f;
        rect.offsetMin = leftBottom;
        rect.offsetMax = rightTop;
    }

    public virtual void Setup() { }

    public virtual void Open()
    {
        CancelInvoke(nameof(InstantClose));
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void SetSortingOrder(int order)
    {
        if (uiCanvas == null) return;
        uiCanvas.overrideSorting = true;
        uiCanvas.sortingOrder = order;
    }

    public virtual void Close(float time)
    {
        CancelInvoke(nameof(InstantClose));
        if (time <= 0f) InstantClose();
        else Invoke(nameof(InstantClose), time);
    }

    public virtual void InstantClose()
    {
        CancelInvoke(nameof(InstantClose));
        if (isDestroyOnClose) Destroy(gameObject);
        else gameObject.SetActive(false);
    }
}
