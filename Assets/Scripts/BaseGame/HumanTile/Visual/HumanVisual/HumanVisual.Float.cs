using UnityEngine;
namespace BusPuzzle3D
{
    public sealed partial class HumanVisual : MonoBehaviour
    {
        private void TickIdleFloat(float dt)
        {
            if (idleFloatPivot == null || dt <= 0f)
                return;

            if (idleDelayRemaining > 0f)
            {
                float consumed = Mathf.Min(idleDelayRemaining, dt);
                idleDelayRemaining -= consumed;
                dt -= consumed;

                if (dt <= 0f)
                    return;
            }

            float period = Mathf.Max(0.1f, idleFloatPeriod);

            floatPhase = Mathf.Repeat(
                floatPhase + dt / period,
                1f);

            // 0 → độ cao tối đa → 0.
            // Bắt đầu ở vị trí gốc với vận tốc bằng 0.
            floatOffset = idleFloatHeight * 0.5f *
                (1f - Mathf.Cos(floatPhase * Mathf.PI * 2f));

            ApplyFloatPosition();
        }

        private void ReturnFloatToBase(float dt)
        {
            if (idleFloatPivot == null || floatOffset == 0f)
                return;

            float blend = 1f - Mathf.Exp(
                -dt / Mathf.Max(0.01f, floatReturnSmooth));

            floatOffset = Mathf.Lerp(floatOffset, 0f, blend);

            if (Mathf.Abs(floatOffset) < 0.0001f)
                floatOffset = 0f;

            ApplyFloatPosition();
        }

        private void ApplyFloatPosition()
        {
            idleFloatPivot.localPosition =
                pivotBaseLocalPosition + Vector3.up * floatOffset;
        }

        private void ResetFloat()
        {
            floatOffset = 0f;
            ResetBoardingSquash();

            if (idleFloatPivot != null)
                idleFloatPivot.localPosition = pivotBaseLocalPosition;
        }

        private void TickBoardingSquash()
        {
            if (idleFloatPivot == null) return;
            if (!human.IsBoarding) { ResetBoardingSquash(); return; }
            float pulse = human.BoardingAnticipationWeight;
            if (pulse <= 0f) { ResetBoardingSquash(); return; }
            float amount = pulse * (human.PlayBoardingJump ? finalBoardingSquash : boardingSquash);
            idleFloatPivot.localScale = Vector3.Scale(pivotBaseLocalScale, new Vector3(1f + amount * .3f, 1f - amount, 1f + amount * .3f));
            boardingSquashApplied = true;
        }

        internal void ResetBoardingSquash()
        {
            if (!boardingSquashApplied) return;
            if (idleFloatPivot != null) idleFloatPivot.localScale = pivotBaseLocalScale;
            boardingSquashApplied = false;
        }

    }
}
