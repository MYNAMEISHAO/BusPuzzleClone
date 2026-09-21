using UnityEngine;
using UnityEngine.UI;
using BusPuzzle3D; // Gọi namespace này để có thể tìm thấy GameManager

public class CvGameplay : UICanvas
{
    [SerializeField] private GameManager gameManager;
    [Header("Gameplay Elements")]
    [SerializeField] private Text txtHumansLeft;
    [SerializeField] private Text txtMessage;
    [SerializeField] private Button btnRestart;

    [Header("End Game Panel")]
    [SerializeField] private GameObject endGamePanel;
    [SerializeField] private Text txtEndGameMessage;
    [SerializeField] private Button btnRestartEndGame;

    public override void Open()
    {
        base.Open();

        // Đảm bảo panel kết thúc game bị ẩn khi bắt đầu màn chơi
        if (endGamePanel != null) endGamePanel.SetActive(false);
    }

    // Optional HUD updates.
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
        if (endGamePanel != null && !endGamePanel.activeSelf)
        {
            endGamePanel.SetActive(true);
            if (txtEndGameMessage != null)
            {
                txtEndGameMessage.text = msg;
            }
        }
    }

    public void OnRestartButtonClicked()
    {
        if (gameManager != null)
        {
            // Ẩn panel End game đi để chuẩn bị cho màn mới
            if (endGamePanel != null) endGamePanel.SetActive(false);

            // Báo cho GameManager load lại màn chơi
            gameManager.RestartGame();
        }
        else
        {
            Debug.LogError("Hãy kéo GameManager vào Inspector của CvGameplay!");
        }
    }
}

