using Cysharp.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;
using System;
using TW.Utility.DesignPattern;

namespace BusPuzzle3D
{
    [RequireComponent(typeof(CarLocalMovement))]
    public partial class Car : MonoBehaviour
    {
        private CarContainer carContainer;
        public int Id { get; private set; }

        private bool returnedToPool;

        public CarVisual Visual { get; private set; }

        private DoorVisual doorVisual;

        public BoxCollider QueueBody { get; private set; }

        public int quantity { get; private set; }

        public int color { get; private set; }

        public bool isFirstRow = false;

        public int Boarded { get; private set; }

        public CarMagnet magnet;

        public Vector3 ApproachPosition => magnet.transform.position;

        [SerializeField] private MeshRenderer[] colorChanged;

        public bool IsParked { get; private set; }

        [SerializeField] private CarLocalMovement movement;

        private bool departureRequested;

        private int departureVersion;

        private AudioSource driveSource;

        private AudioManager driveAudioManager;

        private EffectManager lightEffectManager;

        [Header("Effect Spawn Points")]
        [SerializeField] private Transform smokePoint;

        [SerializeField] private Transform hitPoint;

        [SerializeField] private Transform lightPoint;

        public Transform SmokePoint => smokePoint;

        public Transform HitPoint => hitPoint;

        public int Remaining => quantity - Boarded;

        readonly HashSet<TileHuman> reservations = new HashSet<TileHuman>();

        public int Reserved => reservations.Count;

        public int AvailableSeats => Remaining - Reserved;

        public CarLine Line { get; internal set; }

        public WaitSlot Slot { get; internal set; }

        public CarNumber number;

        private Collider[] hitColliders;

        public bool OwnsCollider(Collider candidate) => hitColliders != null && Array.IndexOf(hitColliders, candidate) >= 0;

        public void OnInit(CarData data, CarLine line, CarContainer owner = null, int id = 0)
        {
            ClearCarLink();
            LinkId = data.linkId;
            departureVersion++;
            UnregisterFromContainer();
            Id = id;
            returnedToPool = false;
            if (Visual == null) Visual = GetComponentInChildren<CarVisual>(true);
            Visual?.ResetAnimations();
            if (doorVisual == null) doorVisual = GetComponentInChildren<DoorVisual>(true);
            doorVisual?.ResetClosed();
            departureRequested = false;
            if (hitColliders == null) hitColliders = ComponentCache.Collect<Collider>(transform);
            if (hitColliders.Length == 0)
            {
                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                bool found = false;
                foreach (var renderer in ComponentCache.Collect<MeshRenderer>(transform))
                {
                    var local = renderer.localBounds;
                    var matrix = transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                    {
                        var point = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                var collider = gameObject.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = found ? Vector3.Max(bounds.size, Vector3.one * .05f) : new Vector3(1.5f, 1f, 2f);
                hitColliders = new Collider[] { collider };
            }

            if (number == null)
            {
                var labels = ComponentCache.Collect<CarNumber>(transform);
                if (labels.Length > 0) number = labels[0];
            }
            isFirstRow = false;
            Boarded = 0;
            reservations.Clear();
            Slot = null;
            IsParked = false;
            quantity = data.quantity;
            color = data.color;
            Line = line;
            ResetHiddenColor();
            ApplyColor();
            InitializeLock(data.SpecialType);
            InitializeHiddenColor(IsLocked || data.SpecialType == CarSpecialType.Hidden);
            if (number != null) number.UpdateNumber(Remaining);
            movement.Initialize(this);
            QueueBody = GetComponent<BoxCollider>();
            EnsureLinkAnchor();
            ShowLock();
            carContainer = owner;
            carContainer?.Register(this);
        }

        private void ApplyColor()
        {
            if (colorChanged == null) return;
            Material carMaterial = GlobalColorConfig.Instance.Get(color).carMaterial;
            if (carMaterial == null) return;
            foreach (var mesh in colorChanged)
            {
                if (mesh == null) continue;
                Material[] materials = mesh.sharedMaterials;
                if (materials.Length == 0) continue;
                // Slot 0 is the painted surface; preserve glass, trim and other material slots.
                materials[0] = carMaterial;
                mesh.sharedMaterials = materials;
            }
        }

    }
}
