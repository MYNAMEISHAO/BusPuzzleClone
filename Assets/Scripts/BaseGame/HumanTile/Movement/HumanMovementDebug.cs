using UnityEngine;

namespace BusPuzzle3D
{
    public static class HumanMovementDebug
    {
        public static bool IsEnabled(HumanMovementContext context)
        {
            if (context == null) return false;
            if (context.Config == null) return false;
            if (!context.Config.debugMovement) return false;

            string filter = context.Config.debugHumanName;

            if (string.IsNullOrEmpty(filter))
            {
                return true;
            }

            if (context.Human == null)
            {
                return false;
            }

            return context.Human.name.Contains(filter);
        }

        public static void Log(HumanMovementContext context, string message)
        {
            if (!IsEnabled(context)) return;
            if (!context.Config.debugLogs) return;

            Debug.Log(
                $"[MOVE][{context.Human?.name}] {message}",
                context.Human
            );
        }

        public static void Warning(HumanMovementContext context, string message)
        {
            if (!IsEnabled(context)) return;
            if (!context.Config.debugLogs) return;

            Debug.LogWarning(
                $"[MOVE][{context.Human?.name}] {message}",
                context.Human
            );
        }

        public static void DrawDesired(
            HumanMovementContext context,
            Vector3 direction)
        {
            if (!IsEnabled(context)) return;
            if (direction.sqrMagnitude <= .001f) return;

            Debug.DrawRay(
                context.Transform.position + Vector3.up * .2f,
                direction.normalized * context.Config.debugRayLength,
                Color.cyan
            );
        }

        public static void DrawSteering(
            HumanMovementContext context,
            Vector3 direction)
        {
            if (!IsEnabled(context)) return;
            if (direction.sqrMagnitude <= .001f) return;

            Debug.DrawRay(
                context.Transform.position + Vector3.up * .3f,
                direction.normalized * context.Config.debugRayLength,
                Color.yellow
            );
        }

        public static void DrawPrevious(
            HumanMovementContext context,
            Vector3 direction)
        {
            if (!IsEnabled(context)) return;
            if (direction.sqrMagnitude <= .001f) return;

            Debug.DrawRay(
                context.Transform.position + Vector3.up * .4f,
                direction.normalized * context.Config.debugRayLength,
                Color.white
            );
        }

        public static void DrawSeparation(
            HumanMovementContext context,
            Vector3 direction)
        {
            if (!IsEnabled(context)) return;
            if (direction.sqrMagnitude <= .001f) return;

            Debug.DrawRay(
                context.Transform.position + Vector3.up * .5f,
                direction.normalized * context.Config.debugRayLength,
                Color.magenta
            );
        }

        public static void DrawMovement(
            HumanMovementContext context,
            Vector3 direction)
        {
            if (!IsEnabled(context)) return;
            if (direction.sqrMagnitude <= .001f) return;

            Debug.DrawRay(
                context.Transform.position + Vector3.up * .6f,
                direction.normalized * context.Config.debugRayLength,
                Color.green
            );
        }

        public static void DrawBlocked(HumanMovementContext context)
        {
            if (!IsEnabled(context)) return;

            Debug.DrawRay(
                context.Transform.position,
                Vector3.up,
                Color.red
            );
        }
    }
}