#if UNITY_EDITOR
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Tools
{
    [DefaultExecutionOrder(-9000)]
    public sealed partial class LevelToolSession : MonoBehaviour
    {
        public const string ScenePath = "Assets/Scenes/LevelTool.unity";
        public const string PendingActionKey = "BusPuzzle.LevelTool.PendingAction";
        [SerializeField] private LevelData levelData;
        [SerializeField] private LevelToolRecording recording;
        [SerializeField, Range(1f, 8f)] private float speed = 1f;
        private CancellationTokenSource loading;
        private Level activeLevel;
        private LevelData snapshot;
        private float startedAt, blockedSince = -1f;
        private int replayIndex;
        private UnityEngine.Random.State previousRandom;
        private bool ownsRandom;
        public LevelData LevelData
        {
            get => levelData;
            set
            {
                if (levelData == value) return;
                Stop();
                FlushRecordingJson();
                levelData = value;
                EnsureRecordingLoaded();
            }
        }
        public LevelToolRecording Recording { get => recording; set => recording = value; }
        public float Speed => speed;
        public bool IsRecording { get; private set; }
        public bool IsReplaying { get; private set; }
        public bool IsLoading => loading != null;
        public string Status { get; private set; } = "Sẵn sàng";
        public int ReplayIndex => replayIndex;

        private void Awake()
        {
            EnsureRecordingLoaded();
            if (levelData != null) GameManager.Instance.currentLevelData = levelData;
        }

        private void OnEnable() => Level.EditorCarSelected += OnCarSelected;

        private void Start()
        {
            GameSpeed.SetEditorMultiplier(speed);
            int action = SessionState.GetInt(PendingActionKey, 0);
            SessionState.EraseInt(PendingActionKey);
            if (action != 0) BeginAsync(action == 2).Forget();
        }

        public void SetSpeed(float value)
        {
            speed = Mathf.Clamp(value, 1f, 8f);
            if (Application.isPlaying) GameSpeed.SetEditorMultiplier(speed);
        }

        public void Record() => BeginAsync(false).Forget();
        public void Replay() => BeginAsync(true).Forget();

        private async UniTask BeginAsync(bool replay)
        {
            if (!Application.isPlaying || IsLoading) return;
            Stop();
            EnsureRecordingLoaded();
            if (recording == null || (!replay && levelData == null))
            { Status = "Gán Level Data và Recording trước."; return; }
            if (recordingDirty || LevelGuid(recording.sourceLevel) != LevelGuid(levelData))
            { Status = "Chưa lưu/nạp được bản ghi của level đang chọn. Kiểm tra file JSON."; return; }
            if (replay && (recording.steps.Count == 0 || string.IsNullOrEmpty(recording.levelSnapshot)))
            { Status = "Bản ghi chưa có thao tác."; return; }
            var owner = new CancellationTokenSource();
            loading = owner;
            Status = "Đang khởi động lại level…";
            try
            {
                await UniTask.NextFrame(cancellationToken: owner.Token);
                GameManager game = GameManager.Instance;
                float deadline = UnityEngine.Time.realtimeSinceStartup + 30f;
                while (game.IsLoading)
                {
                    if (UnityEngine.Time.realtimeSinceStartup > deadline) throw new InvalidOperationException("Hết thời gian chờ game tải.");
                    await UniTask.NextFrame(cancellationToken: owner.Token);
                }
                string json = replay ? recording.levelSnapshot : JsonUtility.ToJson(levelData);
                var nextSnapshot = ScriptableObject.CreateInstance<LevelData>();
                try
                {
                    JsonUtility.FromJsonOverwrite(json, nextSnapshot);
                    nextSnapshot.name = "Tool - Level Snapshot";
                    nextSnapshot.ValidateData();
                }
                catch { Destroy(nextSnapshot); throw; }
                if (snapshot != null) Destroy(snapshot);
                snapshot = nextSnapshot;
                if (!replay)
                {
                    Undo.RegisterCompleteObjectUndo(recording, "Record car selections");
                    recording.sourceLevel = levelData;
                    recording.levelSnapshot = json;
                    recording.randomSeed = unchecked((int)DateTime.UtcNow.Ticks);
                    recording.steps.Clear();
                }
                previousRandom = UnityEngine.Random.state;
                ownsRandom = true;
                UnityEngine.Random.InitState(recording.randomSeed);
                game.currentLevelData = snapshot;
                game.RestartGame();
                while (game.IsLoading)
                {
                    if (UnityEngine.Time.realtimeSinceStartup > deadline) throw new InvalidOperationException("Không tải được level để chạy thử.");
                    await UniTask.NextFrame(cancellationToken: owner.Token);
                }
                if (!game.IsLevelReady) throw new InvalidOperationException("Level chưa hợp lệ hoặc tải thất bại.");
                game.PlayGame();
                activeLevel = LevelManager.Instance.CurrentLevel;
                activeLevel.EditorBlockManualInput = replay;
                GameSpeed.SetEditorMultiplier(speed);
                startedAt = GameSpeed.Time;
                replayIndex = 0;
                blockedSince = -1f;
                IsRecording = !replay;
                IsReplaying = replay;
                Status = replay ? "Đang Replay" : "Đang Record — bấm xe trong Game View";
                if (!replay) SaveRecording();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Stop(); Status = ex.Message; }
            finally
            {
                if (ReferenceEquals(loading, owner)) loading = null;
                owner.Dispose();
            }
        }

        public void Stop()
        {
            loading?.Cancel();
            if (activeLevel != null) activeLevel.EditorBlockManualInput = false;
            if (IsRecording) SaveRecording();
            IsRecording = IsReplaying = false;
            if (ownsRandom) { UnityEngine.Random.state = previousRandom; ownsRandom = false; }
            if (!recordingDirty) Status = "Đã dừng";
        }

        private void OnDisable()
        {
            Level.EditorCarSelected -= OnCarSelected;
            Stop();
            FlushRecordingJson();
            GameSpeed.SetEditorMultiplier(0f);
        }

        private void OnDestroy()
        {
            if (snapshot != null) Destroy(snapshot);
        }
    }
}
#endif
