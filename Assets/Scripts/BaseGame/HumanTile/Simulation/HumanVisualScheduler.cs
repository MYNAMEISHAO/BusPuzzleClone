namespace BusPuzzle3D
{
    // Quản lý wake/sleep của hình ảnh, không tham gia quyết định di chuyển.
    internal sealed class HumanVisualScheduler
    {
#if ENABLE_PROFILER
        private static readonly Unity.Profiling.ProfilerMarker Marker = new Unity.Profiling.ProfilerMarker("Human.Update.Visuals");
#endif
        // Danh sách đầy đủ dùng để đánh thức hình ảnh khi đổi tốc độ game.
        private readonly HumanUpdateRegistry<HumanVisual> visuals = new HumanUpdateRegistry<HumanVisual>();
        // Chỉ các hình ảnh đang thức mới được cập nhật mỗi frame.
        private readonly HumanUpdateRegistry<HumanVisual> awake = new HumanUpdateRegistry<HumanVisual>();
        private float lastSpeed = float.NaN;

        public void Wake(HumanVisual visual)
        {
            visuals.Add(visual);
            awake.Add(visual);
        }

        public void Sleep(HumanVisual visual)
        {
            awake.Remove(visual);
        }

        public void Remove(HumanVisual visual)
        {
            visuals.Remove(visual);
            awake.Remove(visual);
        }

        public void Tick()
        {
#if ENABLE_PROFILER
            using var scope = Marker.Auto();
#endif
            if (lastSpeed != GameSpeed.Multiplier)
            {
                lastSpeed = GameSpeed.Multiplier;
                foreach (var item in visuals.Capture())
                {
                    if (visuals.Valid(item)) item.Key.WakeUpdates();
                }
            }

            foreach (var item in awake.Capture())
            {
                if (awake.Valid(item)) item.Key.ManualUpdate();
            }
        }
    }
}
