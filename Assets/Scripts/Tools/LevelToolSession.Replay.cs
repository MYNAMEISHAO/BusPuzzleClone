#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace BusPuzzle3D.Tools
{
    public sealed partial class LevelToolSession
    {
        private void OnCarSelected(Level level, Car car, bool moved)
        {
            if (!IsRecording || level != activeLevel) return;
            recording.steps.Add(new LevelToolRecording.Step
            {
                carId = car.Id, gameTime = GameSpeed.Time - startedAt, movedToSlot = moved
            });
            EditorUtility.SetDirty(recording);
            MarkRecordingDirty();
        }

        private void LateUpdate()
        {
            if (recordingDirty && UnityEngine.Time.realtimeSinceStartup >= nextJsonSave)
                FlushRecordingJson();
            if (!IsRecording && !IsReplaying) return;
            if (GameManager.Instance.CurrentState != GameState.Play)
            {
                Stop();
                Status = "Kết thúc lượt chơi";
                return;
            }
            if (!IsReplaying) return;
            if (replayIndex >= recording.steps.Count)
            {
                Stop();
                Status = "Đã phát hết thao tác; game tiếp tục chạy.";
                return;
            }
            var step = recording.steps[replayIndex];
            if (GameSpeed.Time - startedAt < step.gameTime) return;
            if (!activeLevel.Cars.TryGetCar(step.carId, out var car) || car.Line == null)
            {
                // The game's own final-car autopark may already have selected this car.
                if (step.movedToSlot) { replayIndex++; blockedSince = -1f; return; }
                Stop(); Status = $"Replay lệch tại bước {replayIndex + 1}: xe {step.carId} đã rời hàng.";
                return;
            }
            bool ready = car.Visual == null || car.Visual.CanAcceptClick();
            if (!step.movedToSlot && car.isFirstRow)
            {
                Stop(); Status = $"Replay lệch tại bước {replayIndex + 1}: xe {step.carId} đã lên đầu hàng.";
                return;
            }
            if (step.movedToSlot)
            {
                ready &= car.isFirstRow && activeLevel.WaitSlots.GetFreeForCar(car) != null;
                if (car.LinkedCar != null)
                    ready &= car.Connection.CanSelect
                        && activeLevel.WaitSlots.GetFreeForCar(car.LinkedCar,
                            activeLevel.WaitSlots.GetFreeForCar(car)) != null;
            }
            if (ready && activeLevel.TrySelectCar(car))
            { replayIndex++; blockedSince = -1f; return; }
            if (blockedSince < 0f) blockedSince = GameSpeed.Time;
            if (GameSpeed.Time - blockedSince > 20f)
            {
                Stop(); Status = $"Replay dừng ở bước {replayIndex + 1}: xe {step.carId} chưa thể chọn. Thử tốc độ thấp hơn.";
            }
        }

    }
}
#endif
