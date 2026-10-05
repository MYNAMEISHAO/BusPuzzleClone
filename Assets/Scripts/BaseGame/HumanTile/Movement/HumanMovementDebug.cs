using UnityEngine;

namespace BusPuzzle3D
{
    public static class HumanMovementDebug
    {
        public static bool IsEnabled(HumanMovementContext context)
        {
            if (!context.Movement.debugMovement || context.Human == null) return false;
            return string.IsNullOrEmpty(context.Movement.debugHumanName) || context.Human.name.Contains(context.Movement.debugHumanName);
        }

    }
}
