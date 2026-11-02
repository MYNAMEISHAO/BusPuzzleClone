using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HideHuman : Obstacle
    {
        [SerializeField] private Material hiddenMaterial;
        [Header("Reveal jump")]
        [SerializeField, Min(0f)] private float revealJumpHeight = .4f;
        [SerializeField, Min(.1f)] private float revealJumpDuration = .65f;
        [SerializeField, Min(1)] private int revealTurns = 1;
        private readonly Dictionary<Vector2Int, Member> byCell = new Dictionary<Vector2Int, Member>();
        private readonly Dictionary<TileHuman, Member> byHuman = new Dictionary<TileHuman, Member>();
        private HideHumanData data;
        private int hiddenCount, jumpingCount;
        private Action<TileHuman> peakCallback, landedCallback;
        private struct RendererPose { internal Renderer Renderer; internal Material[] Materials; }
        private sealed class Member
        {
            internal TileHuman Human;
            internal bool Hidden = true, Jumping;
            internal readonly List<RendererPose> Originals = new List<RendererPose>(2);
            internal void Restore()
            {
                foreach (var original in Originals)
                    if (original.Renderer != null) original.Renderer.sharedMaterials = original.Materials;
                Originals.Clear();
            }
        }
        public HideHumanData Data => data;
        public override IEnumerable<Vector2Int> Cells => data.cells;
        public override bool IsRevealed => hiddenCount == 0 && jumpingCount == 0;
        public override bool HasPendingUnlock => jumpingCount > 0;

        public static HideHuman Spawn(HideHumanData entry, HumanGridLayout layout, Transform parent,
            bool usePool, IEnumerable<TileHuman> humans)
        {
            var instance = SpawnPrefab(GlobalPrefabConfig.Instance.HideHumanPrefab, parent, usePool);
            instance.InitializeLifetime(usePool);
            instance.data = entry.Copy();
            instance.hiddenCount = instance.jumpingCount = 0;
            instance.peakCallback ??= instance.OnRevealPeak;
            instance.landedCallback ??= instance.OnRevealLanded;
            instance.transform.SetPositionAndRotation(layout.CellWorld(entry.cells[0].x, entry.cells[0].y), layout.Root.rotation);
            instance.transform.localScale = Vector3.one;
            var cells = new HashSet<Vector2Int>(entry.cells);
            foreach (TileHuman human in humans)
            {
                if (human == null || !cells.Contains(new Vector2Int(human.x, human.y))) continue;
                var member = new Member { Human = human };
                instance.byCell.Add(new Vector2Int(human.x,human.y), member);
                instance.byHuman.Add(human, member);
                instance.hiddenCount++;
                var visual = human.GetComponentInChildren<HumanVisual>(true);
                if (visual == null) continue;
                instance.Hide(member, visual.SourceBodyRenderer);
                if (visual.BakedBodyRenderer != visual.SourceBodyRenderer) instance.Hide(member, visual.BakedBodyRenderer);
            }
            return instance;
        }

        private void Hide(Member member, Renderer renderer)
        {
            if (renderer == null) return;
            Material[] materials = renderer.sharedMaterials;
            member.Originals.Add(new RendererPose { Renderer = renderer, Materials = materials });
            var hidden = new Material[materials.Length];
            for (int i = 0; i < hidden.Length; i++) hidden[i] = hiddenMaterial;
            renderer.sharedMaterials = hidden;
        }

        internal bool TryRevealCell(Vector2Int cell)
        {
            if (Released || !byCell.TryGetValue(cell, out var member) || !member.Hidden) return false;
            TileHuman human = member.Human;
            if (Owner != null && human != null && human.isActiveAndEnabled)
            {
                member.Jumping = true;
                jumpingCount++;
                if (!human.BeginRevealJump(revealJumpHeight, revealJumpDuration, revealTurns, peakCallback, landedCallback))
                { member.Jumping = false; jumpingCount--; return false; }
            }
            else { member.Restore(); UnlockMember(human); }
            member.Hidden = false;
            hiddenCount--;
            return true;
        }

        private void OnRevealPeak(TileHuman human)
        {
            if (byHuman.TryGetValue(human, out var member)) member.Restore();
        }

        private void OnRevealLanded(TileHuman human)
        {
            if (!byHuman.TryGetValue(human, out var member) || !member.Jumping) return;
            member.Jumping = false;
            jumpingCount--;
            member.Restore();
            UnlockMember(human);
        }

        public override bool Tick(float dt) => IsRevealed;
        protected override void OnRelease()
        {
            foreach (var member in byCell.Values)
            {
                if (member.Jumping && member.Human != null && member.Human.IsRevealJump)
                    member.Human.ChangeState(member.Human.IdleState);
                member.Restore();
            }
            byCell.Clear(); byHuman.Clear();
            hiddenCount = jumpingCount = 0;
            data = null;
        }
    }
}
