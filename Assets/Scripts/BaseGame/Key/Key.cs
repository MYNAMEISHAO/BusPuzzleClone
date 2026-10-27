using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class Key : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float spawnHeight = .4f;
        [SerializeField, Min(0f)] internal float floatHeight = .3f;
        [SerializeField, Min(.1f)] internal float floatPeriod = 6.283185f;
        internal readonly KeyIdleState Idle = new KeyIdleState();
        internal readonly KeyFlyState Fly = new KeyFlyState();
        internal readonly KeyUnlockState Unlock = new KeyUnlockState();
        public KeyState CurrentState { get; private set; }
        public MapKeyData Data { get; private set; }
        internal Car Target { get; private set; }
        internal Vector3 RestPosition, RestScale;
        internal Quaternion RestRotation;
        internal float FlightDuration, UnlockDuration;
        internal bool Complete { get; private set; }
        private bool pooled, released;
        private Renderer[] renderers;

        public static Key Spawn(MapKeyData data, HumanGridLayout layout, Transform parent, bool pooled)
        {
            GameObject prefab = GlobalPrefabConfig.Instance.KeyPrefab;
            if (prefab == null || !prefab.TryGetComponent<Key>(out var template))
                throw new System.InvalidOperationException("Key Prefab must have a Key component.");
            Vector3 a = layout.CellWorld(data.x, data.y);
            Vector3 b = layout.CellWorld(data.x + data.width - 1, data.y + data.height - 1);
            Vector3 position = (a + b) * .5f + layout.Root.up * template.spawnHeight;
            Key key = pooled ? SimplePool.Spawn(template, position, parent)
                : Instantiate(template, position, template.transform.rotation, parent);
            key.pooled = pooled;
            key.released = false;
            key.Data = data.Copy();
            key.Target = null;
            key.Complete = false;
            key.RestPosition = position;
            key.RestRotation = key.transform.rotation;
            float size = Mathf.Min(layout.WorldCellSize.x * data.width, layout.WorldCellSize.y * data.height) * .85f;
            Vector3 scale = parent.lossyScale;
            key.RestScale = Vector3.Scale(template.transform.localScale, new Vector3(
                size / Mathf.Max(.0001f, Mathf.Abs(scale.x)), size / Mathf.Max(.0001f, Mathf.Abs(scale.y)),
                size / Mathf.Max(.0001f, Mathf.Abs(scale.z))));
            key.renderers ??= key.GetComponentsInChildren<Renderer>(true);
            key.ChangeState(key.Idle);
            return key;
        }

        internal void BeginFly(Car car, float flight, float unlock)
        {
            Target = car;
            FlightDuration = Mathf.Max(.01f, flight);
            UnlockDuration = Mathf.Max(.01f, unlock);
            ChangeState(Fly);
        }

        internal void Tick(float dt)
        {
            if (CurrentState != Idle && !Complete && (Target == null || !Target.isActiveAndEnabled || !Target.IsLocked || !Target.IsParked))
            {
                Cancel();
                return;
            }
            CurrentState?.Tick(this, Mathf.Max(0f, dt));
        }

        internal void ChangeState(KeyState state)
        {
            CurrentState?.Exit(this);
            CurrentState = state;
            state?.Enter(this);
        }

        internal void Show(bool visible)
        {
            foreach (var renderer in renderers) if (renderer != null) renderer.enabled = visible;
        }

        internal void Finish() { Target.CompleteUnlock(); Complete = true; }
        internal void Cancel()
        {
            if (Target != null) Target.CancelUnlock();
            Target = null;
            ChangeState(Idle);
        }

        public void Release()
        {
            if (released) return;
            released = true;
            if (!Complete && Target != null) Target.CancelUnlock();
            ChangeState(null);
            Target = null;
            if (pooled) SimplePool.DeSpawn(gameObject);
            else if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
