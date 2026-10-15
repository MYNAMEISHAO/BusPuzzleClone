using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BusPuzzle3D
{
    public class CvMain : UICanvas
    {
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TMP_Dropdown levelDropdown;

        private readonly List<LevelData> selectableLevels = new List<LevelData>();

        public void ShowLevel(LevelData data)
        {
            if (levelText != null) levelText.text = "LEVEL " + (data != null ? data.level.ToString() : "-");
            RefreshLevelList(data);
        }

        private void RefreshLevelList(LevelData selected)
        {
            if (levelDropdown == null) return;

            levelDropdown.onValueChanged.RemoveListener(OnLevelSelected);
            levelDropdown.ClearOptions();
            selectableLevels.Clear();

            var options = new List<string>();
            var levels = GameManager.Instance.Levels;

            if (levels != null)
            {
                for (int i = 0; i < levels.Count; i++)
                {
                    LevelData data = levels[i];
                    if (data == null || selectableLevels.Contains(data)) continue;

                    selectableLevels.Add(data);
                    options.Add("LEVEL " + data.level);
                }
            }

            // Giữ hiển thị đúng nếu level hiện tại chưa nằm trong danh sách.
            if (selected != null && !selectableLevels.Contains(selected))
            {
                selectableLevels.Add(selected);
                options.Add("LEVEL " + selected.level);
            }

            levelDropdown.AddOptions(options);
            int selectedIndex = selectableLevels.IndexOf(selected);
            levelDropdown.SetValueWithoutNotify(Mathf.Max(0, selectedIndex));
            levelDropdown.RefreshShownValue();
            levelDropdown.interactable = selectableLevels.Count > 0;
            levelDropdown.onValueChanged.AddListener(OnLevelSelected);
        }

        private void OnLevelSelected(int index)
        {
            var manager = GameManager.Instance;

            if (manager.IsLoading || manager.CurrentState != GameState.Main)
            {
                RestoreSelection();
                return;
            }

            if (index < 0 || index >= selectableLevels.Count) return;

            LevelData selected = selectableLevels[index];
            if (selected == manager.currentLevelData && manager.IsLevelReady) return;

            AudioManager.Instance.PlayButtonClick();
            manager.LoadGame(selected);
        }

        private void RestoreSelection()
        {
            int index = selectableLevels.IndexOf(GameManager.Instance.currentLevelData);
            levelDropdown.SetValueWithoutNotify(Mathf.Max(0, index));
            levelDropdown.RefreshShownValue();
        }

        public void PlayButton()
        {
            AudioManager.Instance.PlayButtonClick();
            GameManager.Instance.PlayGame();
        }

        public void SettingButton()
        {
            AudioManager.Instance.PlayButtonClick();
            UIManager.Instance.OpenUI<CvSetting>().SetState(this);
        }
    }
}
