using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BusPuzzle3D
{
    // One pooled visual per locked region. The gameplay count comes from completed boardings.
    public sealed partial class GlassHouse : Obstacle
    {
        private static readonly int CrackLevelId = Shader.PropertyToID("_CrackLevel");
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        [Header("Visual")]
        [SerializeField, Min(.1f)] private float heightAboveHuman = .12f;
        [SerializeField] private Color skyBlue = new Color(.22f, .72f, 1f, .91f);
        [SerializeField] private ParticleSystem sparklePrefab;
        [SerializeField] private ParticleSystem shatterPrefab;

        private GlassHouseData data;
        [SerializeField] private MeshRenderer[] panels;
        [SerializeField] private TextMeshPro counter;
        private EffectManager effects;
        private ParticleSystem spawnedSparkles;
        private MaterialPropertyBlock properties;
        private bool unlocked;
        private bool shattered;
        private int displayedCount = -1;
        private float breakTimer;
        private float baseHeight;
        private float width, depth;

        public override bool IsRevealed => shattered;
        public override bool HasPendingUnlock => unlocked && !shattered;
        public override IEnumerable<Vector2Int> Cells
        {
            get
            {
                for (int y = data.y; y < data.y + data.height; y++)
                for (int x = data.x; x < data.x + data.width; x++) yield return new Vector2Int(x, y);
            }
        }
        public override void OnHumanBoarded(int count) => UpdateProgress(count);
        private void StartUnlock()
        {
            if (Released || unlocked) return;
            unlocked = true;
            breakTimer = .14f;
        }
        protected override void OnRegionOpened()
        {
            if (Owner != null && Owner.Humans != null) Owner.Humans.NavigationGrid?.SetGlassRegionBlocked(data, false);
        }

        public static GlassHouse Spawn(GlassHouseData entry, HumanGridLayout layout, Transform parent,
            bool usePool, IEnumerable<TileHuman> previewHumans = null)
        {
            GlassHouse prefab = GlobalPrefabConfig.Instance.GlassHousePrefab;
            GlassHouse house = SpawnPrefab(prefab, parent, usePool);
            house.Initialize(entry, layout, usePool, previewHumans);
            return house;
        }

        private void Initialize(GlassHouseData entry, HumanGridLayout layout, bool usePool, IEnumerable<TileHuman> previewHumans)
        {
            data = entry.Copy();
            InitializeLifetime(usePool);
            unlocked = false;
            shattered = false;
            breakTimer = 0f;
            displayedCount = -1;
            Vector3 first = layout.CellWorld(data.x, data.y);
            Vector3 last = layout.CellWorld(data.x + data.width - 1, data.y + data.height - 1);
            transform.SetPositionAndRotation((first + last) * .5f, layout.Root.rotation);
            transform.localScale = Vector3.one;
            width = layout.WorldCellSize.x * data.width / Mathf.Max(.001f, transform.TransformVector(Vector3.right).magnitude);
            depth = layout.WorldCellSize.y * data.height / Mathf.Max(.001f, transform.TransformVector(Vector3.forward).magnitude);
            baseHeight = FindHumanHeight(previewHumans);
            properties ??= new MaterialPropertyBlock();
            ResizeVisuals();
            SetVisualState(0);
            if (counter != null) counter.gameObject.SetActive(true);
            if (Application.isPlaying)
            {
                effects = EffectManager.Instance;
                spawnedSparkles = effects.SpawnEffect(sparklePrefab, transform, true, true, true);
                if (spawnedSparkles != null)
                {
                    spawnedSparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    spawnedSparkles.transform.localPosition = new Vector3(0f, Mathf.Max(.2f, baseHeight) + .12f, 0f);
                    var shape = spawnedSparkles.shape;
                    shape.scale = new Vector3(width * .75f, .02f, depth * .75f);
                    spawnedSparkles.Play(true);
                }
            }
        }

        private void UpdateProgress(int boardedCount)
        {
            if (Released || unlocked) return;
            int count = Mathf.Clamp(boardedCount, 0, data.requiredBoarded);
            if (displayedCount == count) return;
            displayedCount = count;
            if (counter != null) counter.text = $"{count}/{data.requiredBoarded}";
            float progress = count / (float)data.requiredBoarded;
            SetVisualState(progress >= .7f ? 2 : progress >= .4f ? 1 : 0);
            if (count >= data.requiredBoarded) StartUnlock();
        }

        private void SetVisualState(int stage)
        {
            if (panels == null) return;
            properties ??= new MaterialPropertyBlock();
            properties.SetFloat(CrackLevelId, stage);
            properties.SetColor(TintId, skyBlue);
            foreach (MeshRenderer panel in panels)
                if (panel != null) panel.SetPropertyBlock(properties);
        }

        public override bool Tick(float dt)
        {
            if (!unlocked || shattered) return false;
            breakTimer -= dt;
            if (breakTimer > 0f) return false;
            breakTimer = 0f;
            shattered = true;
            foreach (MeshRenderer panel in panels) if (panel != null) panel.enabled = false;
            if (counter != null) counter.gameObject.SetActive(false);
            if (spawnedSparkles != null)
            {
                effects?.StopEffect(spawnedSparkles, true);
                spawnedSparkles = null;
            }
            if (Application.isPlaying)
            {
                ParticleSystem burst = effects.SpawnEffect(shatterPrefab, transform, false);
                if (burst != null)
                {
                    burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    burst.transform.position = transform.TransformPoint(new Vector3(0f, baseHeight, 0f));
                    var shape = burst.shape;
                    shape.radius = Mathf.Max(.15f, Mathf.Min(
                        transform.TransformVector(Vector3.right * width).magnitude,
                        transform.TransformVector(Vector3.forward * depth).magnitude) * .18f);
                    burst.Play(true);
                }
            }
            return true;
        }

        protected override void OnRelease()
        {
            if (spawnedSparkles != null && Application.isPlaying)
                effects?.StopEffect(spawnedSparkles, true);
            spawnedSparkles = null;
            effects = null;
            data = null;
        }
    }
}
