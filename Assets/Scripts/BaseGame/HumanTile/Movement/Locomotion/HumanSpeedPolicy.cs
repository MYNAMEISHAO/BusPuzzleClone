using UnityEngine;

namespace BusPuzzle3D
{
    // Quy tắc tốc độ mong muốn, không phụ thuộc Transform, Car hay ORCA.
    // Motor thu thập dữ liệu; ORCA vẫn có quyền giảm vận tốc thực tế để tránh va chạm.
    internal static class HumanSpeedPolicy
    {
        public static float SizeMultiplier(Vector3 worldScale, float referenceScale)
        {
            float horizontalScale = Mathf.Max(Mathf.Abs(worldScale.x), Mathf.Abs(worldScale.z));
            return Mathf.Sqrt(Mathf.Clamp(
                horizontalScale / Mathf.Max(.01f, referenceScale), .0001f, 1f));
        }

        public static float TurnTarget(float maxSpeed, float angle, float smallTurnAngle, float slowAmount)
        {
            float slowFactor = Mathf.InverseLerp(smallTurnAngle, 90f, angle);
            return maxSpeed * (1f - slowAmount * slowFactor);
        }

        public static float Step(float currentSpeed, float targetSpeed, float acceleration,
            float deltaTime, bool inBoardingZone, float approachSpeed, float boardingDeceleration)
        {
            float changeRate = acceleration;
            if (inBoardingZone)
            {
                // Đây là mục tiêu tiếp cận, không phải điều kiện cho phép nhảy.
                targetSpeed = Mathf.Min(targetSpeed, approachSpeed);
                if (currentSpeed > targetSpeed)
                {
                    changeRate = boardingDeceleration;
                }
            }

            return Mathf.MoveTowards(currentSpeed, targetSpeed, changeRate * deltaTime);
        }

        // Giữ khoảng cách ngang nhất quán với phép kiểm tra boarding.
        public static bool IsInsideApproachZone(Vector3 position, Vector3 target, float range)
        {
            Vector3 delta = target - position;
            delta.y = 0f;
            return delta.sqrMagnitude <= range * range;
        }

        // Không đặt tốc độ tối thiểu lên kết quả ORCA hoặc lên bước dịch chuyển.
        // Điều đó có thể buộc Human đi vào vật cản dù solver đã yêu cầu dừng.
        // Việc áp dụng vận tốc cuối vẫn thuộc HumanMovementMotor và HumanMotionJobs.
    }
}
