using UnityEngine;
using System.Collections.Generic;

namespace BusPuzzle3D
{
    public class Car : MonoBehaviour
    {
        public int quantity { get; private set; }
        public int color { get; private set; }
        public int ColorIndex => color;
        public bool isFirstRow { get; internal set; }
        public int Boarded { get; private set; }

        [Tooltip("Kéo thả MeshRenderer của bộ phận xe cần đổi màu vào đây")]
        [SerializeField] private MeshRenderer colorChanged;

        [SerializeField, Min(.1f)] private float parkingSpeed = 8f;
        public bool IsParked { get; private set; }

        public void MoveToSlot(WaitSlot slot)
        {
            Slot = slot;
            IsParked = false;
            transform.SetParent(slot.transform, true);
        }

        private void Update()
        {
            if (Slot == null || IsParked) return;

            transform.position = Vector3.MoveTowards(transform.position, Slot.transform.position, parkingSpeed * Time.deltaTime);

            if ((transform.position - Slot.transform.position).sqrMagnitude < .0001f)
            {
                transform.localPosition = Vector3.zero;
                IsParked = true;

                // --- THÊM DÒNG NÀY ĐỂ KÍCH HOẠT GỌI NGƯỜI KHI XE ĐỖ XONG ---
                if (Level.Instance != null)
                {
                    Level.Instance.TriggerDispatchCheck();
                }
            }
        }

        public int Remaining => quantity - Boarded;
        readonly HashSet<TileHuman> reservations = new HashSet<TileHuman>();
        public int Reserved => reservations.Count;
        public int AvailableSeats => Remaining - Reserved;

        public bool TryReserveSeat(TileHuman human)
        {
            return human != null && Slot != null && IsParked && human.color == color && AvailableSeats > 0 && reservations.Add(human);
        }

        public CarLine Line { get; internal set; }
        public WaitSlot Slot { get; internal set; }
        public CarNumber number;
        private Collider[] hitColliders;
        public bool OwnsCollider(Collider candidate) => hitColliders != null && System.Array.IndexOf(hitColliders, candidate) >= 0;

        public void OnInit(CarData data, CarLine line)
        {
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
            Boarded = 0;
            reservations.Clear();
            Slot = null;
            IsParked = false;
            quantity = data.quantity;
            color = data.color;
            Line = line;
            ApplyColor();
            if (number != null) number.UpdateNumber(Remaining);
            else Debug.LogError("Car thiếu CarNumber để hiển thị số ghế.", this);
        }

        private void ApplyColor()
        {
            if (colorChanged == null)
            {
                Debug.LogError("Car chưa được gán colorChanged.", this);
                return;
            }
            Material[] materials = colorChanged.sharedMaterials;
            if (materials.Length == 0)
            {
                Debug.LogError("colorChanged không có material slot 0.", this);
                return;
            }
            int index = 0;
            foreach (var material in materials)
            {
                materials[index] = GlobalColorConfig.Instance.Get(color).carMaterial;
                colorChanged.sharedMaterials = materials;
                index++;
            }
        }
        public void Board(TileHuman human)
        {
            if (!reservations.Remove(human)) return;
            Boarded++;
            if (number != null)
            {
                number.UpdateNumber(Remaining);
            }
            if (Remaining == 0)
            {
                Slot.Release();
                if (Level.Instance != null)
                {
                    Level.Instance.TriggerDispatchCheck();
                }
                Destroy(gameObject);
            }
        }
    }
}