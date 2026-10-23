using UnityEngine;

namespace BusPuzzle3D
{
    // Điểm vào Unity và API tương thích cho các component hiện có.
    [DefaultExecutionOrder(100)]
    public sealed class HumanUpdateManager : MonoBehaviour
    {
        private static HumanUpdateManager instance;
        private readonly HumanSimulation simulation = new HumanSimulation();
        private readonly HumanVisualScheduler visuals = new HumanVisualScheduler();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        private static HumanUpdateManager Get()
        {
            if (instance == null)
                instance = new GameObject("Human Update Manager").AddComponent<HumanUpdateManager>();
            return instance;
        }

        internal static void QueueMotion(HumanMovementMotor motor, int version, HumanMotionMath.Input input)
            => Get().simulation.QueueMotion(motor, version, input);

        internal static void Refresh(TileHuman human)
        {
            if (human.isActiveAndEnabled && human.CurrentState != null && human.CurrentState.RequiresSimulation)
                Get().simulation.Add(human);
            else if (instance != null) instance.simulation.Remove(human);
        }

        internal static bool CanRefreshRoute(int humanId)
            => instance == null || instance.simulation.CanRefreshRoute(humanId);

        internal static void Remove(TileHuman human)
        {
            if (instance != null) instance.simulation.Remove(human);
        }

        internal static void Wake(HumanVisual visual)
        {
            if (visual.isActiveAndEnabled) Get().visuals.Wake(visual);
        }

        internal static void Sleep(HumanVisual visual)
        {
            if (instance != null) instance.visuals.Sleep(visual);
        }

        internal static void Remove(HumanVisual visual)
        {
            if (instance != null) instance.visuals.Remove(visual);
        }

        private void FixedUpdate() => simulation.Tick();
        private void Update() => visuals.Tick();
        private void OnDisable() => simulation.Dispose();

        private void OnDestroy()
        {
            simulation.Dispose();
            if (instance == this) instance = null;
        }
    }
}
