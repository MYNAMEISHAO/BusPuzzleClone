using UnityEngine;
using UnityEngine.UI;
using BusPuzzle3D; // Gọi namespace này để có thể tìm thấy GameManager

public class CvGameplay : UICanvas
{
    [Header("Gameplay Elements")]
    [SerializeField] private Text txtHumansLeft;
    [SerializeField] private Text txtMessage;
    [SerializeField] private Button btnRestart;

    [Header("End Game Panel")]
    [SerializeField] private GameObject endGamePanel;
    [SerializeField] private Text txtEndGameMessage;
    [SerializeField] private Button btnRestartEndGame;

    public override void Setup()
    {
        base.Setup();

        // Gắn sự kiện cho các nút Restart
        btnRestart.onClick.RemoveAllListeners();
        btnRestart.onClick.AddListener(OnRestartButtonClicked);

        btnRestartEndGame.onClick.RemoveAllListeners();
        btnRestartEndGame.onClick.AddListener(OnRestartButtonClicked);
    }

    public override void Open()
    {
        base.Open();

        // Đảm bảo panel kết thúc game bị ẩn khi bắt đầu màn chơi
        endGamePanel.SetActive(false);
    }

    // Các hàm này sẽ được GameManager gọi trong hàm Update()
    public void UpdateHumansLeft(int count)
    {
        if (txtHumansLeft != null)
        {
            txtHumansLeft.text = "Humans left: " + count.ToString();
        }
    }

    public void UpdateMessage(string msg)
    {
        if (txtMessage != null)
        {
            txtMessage.text = msg;
        }
    }

    // Gọi hàm này khi Win hoặc Lose
    public void ShowEndGamePanel(string msg)
    {
        if (!endGamePanel.activeSelf)
        {
            endGamePanel.SetActive(true);
            if (txtEndGameMessage != null)
            {
                txtEndGameMessage.text = msg;
            }
        }
    }

    private void OnRestartButtonClicked()
    {
        if (GameManager.Instance != null)
        {
            // Ẩn panel End game đi để chuẩn bị cho màn mới
            endGamePanel.SetActive(false);

            // Báo cho GameManager load lại màn chơi
            GameManager.Instance.RestartGame();
        }
        else
        {
            Debug.LogError("Không tìm thấy GameManager trong Scene!");
        }
    }
}