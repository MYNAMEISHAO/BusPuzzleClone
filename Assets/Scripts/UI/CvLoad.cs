using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CvLoad : UICanvas
{
    [SerializeField] private TextMeshProUGUI loadingText;
    [SerializeField] private Image filler;
    [SerializeField, Min(0f)] private float timeToFill = 4f;
    [SerializeField] private bool showPercentage = false;
    [SerializeField] private int sortingOrder = 100;
    private float progress;
    private bool waitForGameManager;

    public bool IsComplete => progress >= 1f;

    private void OnEnable()
    {
        waitForGameManager = false;
        SetSortingOrder(sortingOrder);
        ResetLoading();
    }

    public override void InstantClose()
    {
        waitForGameManager = false;
        base.InstantClose();
    }

    public override void Open()
    {
        waitForGameManager = false;
        base.Open();
        SetSortingOrder(sortingOrder);
        ResetLoading();
    }

    public void BeginLoading()
    {
        Open();
        waitForGameManager = true;
    }

    private void ResetLoading()
    {
        progress = 0f;
        if (filler != null)
        {
            filler.type = Image.Type.Filled;
            filler.fillMethod = Image.FillMethod.Horizontal;
            filler.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
        RefreshVisual();
    }

    private void Update()
    {
        if (IsComplete)
        {
            if (!waitForGameManager) InstantClose();
            return;
        }
        progress = timeToFill <= 0f ? 1f :
            Mathf.Clamp01(progress + Time.unscaledDeltaTime / timeToFill);
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (filler != null) filler.fillAmount = progress;
        if (loadingText != null)
            loadingText.text = showPercentage
                ? "Loading " + Mathf.RoundToInt(progress * 100f) + "%"
                : "Loading";
    }
}

