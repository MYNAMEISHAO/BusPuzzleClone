using UnityEngine;

namespace BusPuzzle3D
{
    public static class HumanMovementDebug
    {
        public static bool IsEnabled(HumanMovementContext context)
        {
            if (!context.Config.debugMovement || context.Human == null) return false;
            return string.IsNullOrEmpty(context.Config.debugHumanName) || context.Human.name.Contains(context.Config.debugHumanName);
        }

        public static void Warning(HumanMovementContext context, string message)
        {
            if (IsEnabled(context) && context.Config.debugLogs) Debug.LogWarning($"[MOVE][{context.Human.name}] {message}", context.Human);
        }
    }
}
