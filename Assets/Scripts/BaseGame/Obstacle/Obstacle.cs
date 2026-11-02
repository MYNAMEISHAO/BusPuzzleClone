using System.Collections.Generic;
using TW.Utility.DesignPattern;
using UnityEngine;

namespace BusPuzzle3D
{
    // A board obstacle owns a region, its dispatch lock, and its pooled lifetime.
    public abstract class Obstacle : MonoBehaviour
    {
        private readonly HashSet<TileHuman> members = new HashSet<TileHuman>();
        private bool pooled;
        protected bool Released { get; private set; }
        protected Level Owner { get; private set; }
        public abstract IEnumerable<Vector2Int> Cells { get; }
        public abstract bool IsRevealed { get; }
        public virtual bool HasPendingUnlock => false;
        public abstract bool Tick(float dt);
        public virtual void OnHumanBoarded(int count) { }

        protected void InitializeLifetime(bool usePool)
        {
            pooled = usePool;
            Released = false;
            Owner = null;
            members.Clear();
        }

        internal void Bind(Level owner)
        {
            Owner = owner;
            foreach (Vector2Int cell in Cells)
            {
                TileHuman human = owner.Humans.Grid[cell.x, cell.y];
                if (human == null) continue;
                human.SetObstacleLocked(true);
                members.Add(human);
            }
        }

        private void OpenRegion()
        {
            foreach (TileHuman human in members)
                if (human != null) human.SetObstacleLocked(false);
            OnRegionOpened();
        }

        protected virtual void OnRegionOpened() { }
        protected void UnlockMember(TileHuman human)
        {
            if (human != null && members.Remove(human)) human.SetObstacleLocked(false);
        }
        protected abstract void OnRelease();

        public void Release()
        {
            if (Released) return;
            Released = true;
            OpenRegion();
            OnRelease();
            members.Clear();
            Owner = null;
            if (pooled) SimplePool.DeSpawn(gameObject);
            else if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        protected static T SpawnPrefab<T>(T prefab, Transform parent, bool usePool) where T : Obstacle
        {
            if (prefab == null) throw new System.InvalidOperationException($"Assign {typeof(T).Name} prefab in GlobalPrefabConfig.");
            return usePool ? SimplePool.Spawn(prefab, parent) : Instantiate(prefab, parent);
        }
    }
}
