#if UNITY_EDITOR
using UnityEngine;

namespace BusPuzzle3D
{
    public static partial class HumanCrowdValidation
    {
        private static void ValidateSimulationModules()
        {
            ValidateUpdateRegistry();
            ValidateBoardingMotion();
            ValidateSpeedPolicy();
        }

        private static void ValidateUpdateRegistry()
        {
            var registry = new HumanUpdateRegistry<GameObject>();
            var item = NewObject("Registry member");
            registry.Add(item);
            registry.Add(item);
            var snapshot = registry.Capture();
            Check(snapshot.Count == 1, "Duplicate registration must not create duplicate ticks.");
            var oldEntry = snapshot[0];
            registry.Remove(item);
            Check(!registry.Valid(oldEntry), "Removed members must not tick from an old snapshot.");
            registry.Add(item);
            Check(!registry.Valid(oldEntry), "A pooled/re-registered member needs a new generation.");
            Check(registry.Valid(registry.Capture()[0]), "New generation must be accepted next tick.");
        }

        private static void ValidateBoardingMotion()
        {
            var motion = new HumanBoardingMotion();
            Vector3 start = new Vector3(1f, 0f, 2f);
            Vector3 destination = start + new Vector3(2f, 1f, 0f);
            Vector3 scale = Vector3.one * .6f;
            motion.Begin(start, scale, destination, 4f, 4f, .2f, 1f, .15f, .8f);
            motion.Advance(.1f);
            motion.Evaluate(destination, .3f, out var position, out var sampledScale);
            Check(position == start && sampledScale == scale, "Anticipation must not move or shrink the root.");
            Check(motion.FlightProgress == 0f, "Flight clock must wait for anticipation.");
            motion.Advance(.35f);
            motion.Evaluate(destination, .3f, out position, out sampledScale);
            Check(Mathf.Abs(motion.FlightProgress - .5f) < .0001f, "Flight must have its own clock.");
            Check(position.y > destination.y, "Mid-flight should follow the jump arc.");
            motion.Advance(10f);
            motion.Evaluate(destination, .3f, out position, out sampledScale);
            Check(motion.Complete && position == destination, "A long tick must end exactly at the destination.");
            Check((sampledScale - scale * .3f).sqrMagnitude < .000001f, "Completed boarding scale must match its setting.");

            var fast = new HumanBoardingMotion();
            var slow = new HumanBoardingMotion();
            fast.Begin(start, scale, destination, 8f, 8f, 0f, 1f, .15f, .8f);
            slow.Begin(start, scale, destination, 2f, 2f, 0f, 1f, .15f, .8f);
            fast.Advance(.3f);
            slow.Advance(.3f);
            Check(fast.Complete && !slow.Complete, "Faster entry must finish a fixed-distance jump sooner.");
            motion.Begin(start, scale, destination, 0f, 4f, .2f, .5f, .15f, .8f);
            Check(motion.Progress == 0f, "Reusing a motion must reset its clock.");
        }

        private static void ValidateSpeedPolicy()
        {
            float braking = HumanSpeedPolicy.Step(5f, 8f, 8f, .1f, true, 2f, 3f);
            Check(Mathf.Abs(braking - 4.7f) < .0001f, "Approach braking must use its dedicated deceleration.");
            float launch = HumanSpeedPolicy.Step(0f, 8f, 8f, .1f, true, 2f, 3f);
            Check(Mathf.Abs(launch - .8f) < .0001f, "A slow agent must accelerate rather than snap to approach speed.");
            Check(HumanSpeedPolicy.Step(4f, 8f, 8f, 0f, false, 2f, 3f) == 4f, "A paused tick must preserve speed.");
            Check(HumanSpeedPolicy.SizeMultiplier(Vector3.one * 2f, 1f) == 1f, "Large size must not raise the configured maximum.");
            Check(HumanSpeedPolicy.SizeMultiplier(Vector3.one * .25f, 1f) == .5f, "Size scaling must preserve the square-root rule.");
        }
    }
}
#endif
