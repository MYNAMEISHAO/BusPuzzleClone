using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    // One Level tick and shared grid events drive all region obstacles.
    public sealed partial class ObstacleContainer : MonoBehaviour
    {
        private readonly List<Obstacle> obstacles = new List<Obstacle>();
        private Level level;
        private bool clearing;
        public bool HasPendingUnlock
        {
            get
            {
                foreach (Obstacle obstacle in obstacles)
                    if (obstacle != null && obstacle.HasPendingUnlock) return true;
                return pendingExposure.Count > 0;
            }
        }
        public void OnInit(Level owner, LevelData data)
        {
            Clear();
            level = owner;
            HumanGridLayout layout = owner.Humans.CreateLayout(data.size);
            if (data.glassHouses != null)
                foreach (GlassHouseData entry in data.glassHouses)
                    Add(GlassHouse.Spawn(entry, layout, transform, Application.isPlaying));
            if (data.hideHumans != null)
                foreach (HideHumanData entry in data.hideHumans)
                {
                    var members = new List<TileHuman>(entry.cells.Length);
                    foreach (Vector2Int cell in entry.cells) members.Add(owner.Humans.Grid[cell.x, cell.y]);
                    var hidden = HideHuman.Spawn(entry, layout, transform, Application.isPlaying, members);
                    Add(hidden);
                    Watch(hidden);
                }
            owner.Humans.HumanBoarded += OnHumanBoarded;
            owner.Humans.NavigationGrid.HumanCellOpened += OnCellOpened;
            CheckExposedRegions();
        }
        private void Add(Obstacle obstacle)
        {
            obstacles.Add(obstacle);
            obstacle.Bind(level);
            obstacle.OnHumanBoarded(level.Humans.BoardedCount);
        }
        private void OnHumanBoarded(int count)
        {
            foreach (Obstacle obstacle in obstacles) obstacle.OnHumanBoarded(count);
        }
        public void Tick(float dt)
        {
            CheckExposedRegions();
            for (int i = obstacles.Count - 1; i >= 0; i--)
            {
                Obstacle obstacle = obstacles[i];
                if (obstacle == null || !obstacle.Tick(dt)) continue;
                if (obstacle is HideHuman hidden) Unwatch(hidden);
                obstacle.Release();
                obstacles.RemoveAt(i);
                level.TriggerDispatchCheck();
            }
        }
        public void Clear()
        {
            clearing = true;
            if (level != null && level.Humans != null)
            {
                level.Humans.HumanBoarded -= OnHumanBoarded;
                if (level.Humans.NavigationGrid != null)
                    level.Humans.NavigationGrid.HumanCellOpened -= OnCellOpened;
            }
            foreach (Obstacle obstacle in obstacles) if (obstacle != null) obstacle.Release();
            obstacles.Clear();
            hiddenCells.Clear(); pendingExposure.Clear(); exposureBatch.Clear();
            level = null;
            clearing = false;
        }
        private void OnDestroy() => Clear();
    }
}
