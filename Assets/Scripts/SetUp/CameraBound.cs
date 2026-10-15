using UnityEngine;

public class CameraBound : MonoBehaviour
{
    [Header("Cấu hình vùng giới hạn")]
    [SerializeField] private Vector3 boundsSize = new Vector3(10f, 5f, 10f);
    [SerializeField] private Vector3 boundsOffset = Vector3.zero;

    [Header("Hiển thị")]
    [SerializeField] private Color gizmoColor = Color.cyan;
    [SerializeField] private bool alwaysShowGizmo = true;

    // Hàm này cho phép các script khác (như script di chuyển Camera) gọi để lấy dữ liệu khung
    public Bounds GetBounds()
    {
        return new Bounds(transform.position + boundsOffset, boundsSize);
    }

    // Vẽ Gizmos luôn hiển thị trên Scene
    private void OnDrawGizmos()
    {
        if (!alwaysShowGizmo) return;
        DrawBoundGizmo();
    }

    // Chỉ vẽ Gizmos khi bạn click chọn GameObject này
    private void OnDrawGizmosSelected()
    {
        if (alwaysShowGizmo) return; // Tránh vẽ đè 2 lần
        DrawBoundGizmo();
    }

    private void DrawBoundGizmo()
    {
        Gizmos.color = gizmoColor;

        // Tâm của khung sẽ bằng vị trí của GameObject cộng thêm độ lệch (offset)
        Vector3 center = transform.position + boundsOffset;

        // Vẽ khung chữ nhật rỗng
        Gizmos.DrawWireCube(center, boundsSize);

        // (Tùy chọn) Phủ một lớp màu mờ bên trong để dễ nhìn hơn
        Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.1f);
        Gizmos.DrawCube(center, boundsSize);
    }
}
