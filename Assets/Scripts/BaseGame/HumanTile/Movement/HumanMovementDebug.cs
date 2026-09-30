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

    }
}
