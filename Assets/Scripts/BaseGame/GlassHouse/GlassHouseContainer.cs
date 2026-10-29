using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class GlassHouseContainer : MonoBehaviour
    {
        private readonly List<GlassHouse> houses = new List<GlassHouse>();
        private Level level;
        public bool HasPendingUnlock
        {
            get
            {
                foreach (GlassHouse house in houses)
                    if (house != null && house.Unlocked && !house.Shattered) return true;
                return false;
            }
        }

        public void OnInit(Level owner, LevelData data)
        {
            Clear();
            level = owner;
            if (data.glassHouses == null || data.glassHouses.Length == 0) return;
            HumanGridLayout layout = owner.Humans.CreateLayout(data.size);
            foreach (GlassHouseData entry in data.glassHouses)
            {
                GlassHouse house = GlassHouse.Spawn(entry, layout, transform, Application.isPlaying);
                houses.Add(house);
                for (int y = entry.y; y < entry.y + entry.height; y++)
                for (int x = entry.x; x < entry.x + entry.width; x++)
                {
                    TileHuman human = owner.Humans.Grid[x, y];
                    if (human != null) human.SetGlassLocked(true);
                }
                house.SetProgress(owner.Humans.BoardedCount);
            }
            owner.Humans.HumanBoarded += OnHumanBoarded;
        }

        private void OnHumanBoarded(int count)
        {
            for (int i = 0; i < houses.Count; i++)
            {
                GlassHouse house = houses[i];
                if (house != null && !house.Unlocked) house.SetProgress(count);
            }
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < houses.Count; i++)
            {
                GlassHouse house = houses[i];
                if (house == null || !house.Tick(dt)) continue;
                GlassHouseData data = house.Data;
                for (int y = data.y; y < data.y + data.height; y++)
                for (int x = data.x; x < data.x + data.width; x++)
                {
                    TileHuman human = level.Humans.Grid[x, y];
                    if (human != null) human.SetGlassLocked(false);
                }
                level.Humans.NavigationGrid?.SetGlassRegionBlocked(data, false);
                house.Release();
                houses.RemoveAt(i--);
                level.TriggerDispatchCheck();
            }
        }

        public void Clear()
        {
            if (level != null && level.Humans != null) level.Humans.HumanBoarded -= OnHumanBoarded;
            foreach (GlassHouse house in houses)
            {
                if (house == null) continue;
                if (level != null && level.Humans != null)
                    level.Humans.NavigationGrid?.SetGlassRegionBlocked(house.Data, false);
                house.Release();
            }
            houses.Clear();
            level = null;
        }

        private void OnDestroy() => Clear();
    }
}
