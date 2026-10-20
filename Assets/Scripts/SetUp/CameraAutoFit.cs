using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraAutoFit : MonoBehaviour
{
    [SerializeField] private CameraBound cameraBound;
    [SerializeField, Min(1f)] private float padding = 1.1f;
    [SerializeField, Min(0.01f)] private float depthPadding = 0.5f;

    [Tooltip("Reference portrait framing. Width / height, independent of device pixel count.")]
    [SerializeField] private Vector2 referenceResolution = new Vector2(1080f, 1920f);

    public float ReferenceHalfHeight { get; private set; }

    private Camera targetCamera;
    private Rect lastPixelRect;
    private float lastAspect;
    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
    }

    private void Start()
    {
        FitCamera();
    }

    private void LateUpdate()
    {
        if (targetCamera.pixelRect != lastPixelRect || !Mathf.Approximately(targetCamera.aspect, lastAspect)) FitCamera();
    }

    [ContextMenu("Fit Camera")]
    public void FitCamera()
    {
        if (cameraBound == null) return;
        if (targetCamera == null) targetCamera = GetComponent<Camera>();

        float aspect = targetCamera.aspect;
        if (aspect <= 0f) return;

        Bounds bounds = cameraBound.GetBounds();
        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;
        Quaternion inverseRotation = Quaternion.Inverse(transform.rotation);

        float halfWidth = 0f;
        float halfHeight = 0f;
        float minimumDepth = float.PositiveInfinity;
        float maximumDepth = float.NegativeInfinity;
        float requiredDistance = 0f;

        float verticalTangent = Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float referenceAspect = Mathf.Max(1f, referenceResolution.x) / Mathf.Max(1f, referenceResolution.y);
        float horizontalTangent = verticalTangent * Mathf.Min(aspect, referenceAspect);

        for (int i = 0; i < 8; i++)
        {
            float x = (i & 1) == 0 ? -extents.x : extents.x;
            float y = (i & 2) == 0 ? -extents.y : extents.y;
            float z = (i & 4) == 0 ? -extents.z : extents.z;

            Vector3 cornerOffset = inverseRotation * new Vector3(x, y, z);

            halfWidth = Mathf.Max(halfWidth, Mathf.Abs(cornerOffset.x));
            halfHeight = Mathf.Max(halfHeight, Mathf.Abs(cornerOffset.y));
            minimumDepth = Mathf.Min(minimumDepth, cornerOffset.z);
            maximumDepth = Mathf.Max(maximumDepth, cornerOffset.z);

            if (targetCamera.orthographic) continue;

            float widthDistance = Mathf.Abs(cornerOffset.x) * padding / horizontalTangent - cornerOffset.z;
            float heightDistance = Mathf.Abs(cornerOffset.y) * padding / verticalTangent - cornerOffset.z;

            requiredDistance = Mathf.Max(requiredDistance, widthDistance, heightDistance);
        }

        if (targetCamera.orthographic)
        {
            float referenceSize = Mathf.Max(halfHeight, halfWidth / referenceAspect) * padding;
            ReferenceHalfHeight = referenceSize;
            // Preserve the authored horizontal world span; anchors handle the extra vertical space.
            targetCamera.orthographicSize = Mathf.Max(.01f, referenceSize * referenceAspect / aspect);
            requiredDistance = Mathf.Max(0f, Vector3.Dot(center - transform.position, transform.forward));
        }

        float nearDistance = targetCamera.nearClipPlane + depthPadding - minimumDepth;
        requiredDistance = Mathf.Max(requiredDistance, nearDistance);

        transform.position = center - transform.forward * requiredDistance;
        targetCamera.farClipPlane = Mathf.Max(targetCamera.farClipPlane, requiredDistance + maximumDepth + depthPadding);

        lastPixelRect = targetCamera.pixelRect;
        lastAspect = aspect;
    }
}
