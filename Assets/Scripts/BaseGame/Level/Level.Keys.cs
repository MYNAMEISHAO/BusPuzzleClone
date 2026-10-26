using UnityEngine;

namespace BusPuzzle3D
{
    public partial class Level
    {
        [Header("Keys and locks")]
        [SerializeField, Min(.01f)] private float keyFlightDuration = .65f;
        [SerializeField, Min(.01f)] private float lockOpenDuration = .55f;
        private readonly LevelKeyController keyController = new LevelKeyController();

        internal void OnCarParked(Car car)
        {
            keyController.OnCarParked(car);
            TriggerDispatchCheck();
        }

        private void OnDestroy() => keyController.Clear();
    }
}
