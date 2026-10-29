using UnityEngine;
namespace BusPuzzle3D
{
    public sealed class KeyFlyState : KeyState
    {
        private enum Phase { Rise, Spin, Aim, Travel }
        private Phase phase;
        private float elapsed, speed;
        private Vector3 start, startTip;
        private Quaternion rotation;
        public override void Enter(Key key)
        {
            phase = Phase.Rise; elapsed = speed = 0f;
            start = key.transform.position;
            // Keep the tip pointing down during both the vertical rise and world-Y spin.
            rotation = key.Aim(-Vector3.up);
            key.transform.rotation = rotation;
        }
        public override void Tick(Key key, float dt)
        {
            if (key.Hole == null) { key.Cancel(); return; }
            elapsed += dt;
            switch (phase)
            {
                case Phase.Rise:
                    key.transform.position = AnimationManager.RiseVertical(start, key.riseHeight, elapsed / key.riseDuration);
                    if (elapsed >= key.riseDuration) Next(key, Phase.Spin);
                    break;
                case Phase.Spin:
                    key.transform.rotation = AnimationManager.RotateWorldY(rotation, key.spinDegrees * Mathf.SmoothStep(0, 1, elapsed / key.spinDuration));
                    if (elapsed >= key.spinDuration) Next(key, Phase.Aim);
                    break;
                case Phase.Aim:
                    key.transform.rotation = Quaternion.Slerp(rotation, key.Aim(key.ApproachPoint - key.TipPosition), Mathf.SmoothStep(0, 1, elapsed / key.aimDuration));
                    if (elapsed >= key.aimDuration) Next(key, Phase.Travel);
                    break;
                case Phase.Travel:               
                    Vector3 approach = key.ApproachPoint;
                    Vector3 direction = approach - key.TipPosition;

                    float step = speed * dt
                        + .5f * key.flightAcceleration * dt * dt;
                    speed += key.flightAcceleration * dt;

                    Vector3 tip = Vector3.MoveTowards(
                        key.TipPosition, approach, step);

                    float total = Mathf.Max(
                        .001f, Vector3.Distance(startTip, approach));

                    float progress = 1f - Mathf.Clamp01(
                        Vector3.Distance(tip, approach) / total);

                    Quaternion facing = key.Aim(direction);

                    // Xoay quanh trục thân chìa khóa khi bay.
                    Quaternion spinning = facing * Quaternion.AngleAxis(
                        elapsed * key.flightSpinSpeed,
                        key.tipAxis.normalized);

                    // 30% cuối đường bay: kết thúc xoay và căn đầu chìa
                    // thẳng với hướng cắm, trước khi đến điểm tiếp cận.
                    float align = Mathf.SmoothStep(
                        0f, 1f, Mathf.InverseLerp(.7f, 1f, progress));

                    Quaternion insertion = key.GetInsertionRotation();
                    Quaternion pose = Quaternion.Slerp(
                        spinning, insertion, align);

                    key.transform.localScale = Vector3.Lerp(
                        key.RestScale,
                        key.RestScale * key.unlockScale,
                        progress);

                    key.PlaceTip(tip, pose);

                    if ((tip - approach).sqrMagnitude < .000001f)
                        key.ChangeState(key.Unlock);

                    break;               
            }
        }
        private void Next(Key key, Phase next)
        {
            phase = next; elapsed = 0f; rotation = key.transform.rotation;
            startTip = key.TipPosition;
        }
    }
}
