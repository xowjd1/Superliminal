using UnityEngine;
using UnityEngine.UI;

public class PickResize : MonoBehaviour
{
    public GameObject player;
    public Button[] buttons;
    public GameManager gameManager;

    public LayerMask targetMask;
    public LayerMask collisionMask;
    public int enabledLayer;
    [Range(50, 1000)]
    public float maxScaleDistance;
    [Range(8, 256)]
    public int sample;
    public bool enableLerp;
    [Range(0, 5)]
    public float lerpTime;

    [HideInInspector] public Transform target;
    float originalDistance;
    Vector3 originalSize;
    Vector3 originalBoundSize;
    float originalYRotation;
    private PlayerController pcs;
    private float initialSens;
    private Vector3 startDirectionOffset;
    private float lerpStart;
    private bool isLerping;
    private int originalLayer;
    private Quaternion rotOffset;
    const float pi = 3.141592653589793238f;

    public bool isPick;
    public bool isOverlapDoor;

    public AudioClip pickupSoundClip;
    public AudioClip dropSoundClip;
    private AudioSource audioSource;
    private Collider[] tempColliders = new Collider[100];

    void Start()
    {
        pcs = player.GetComponent<PlayerController>();
        initialSens = pcs.mouseSensitivity;
        audioSource = GetComponent<AudioSource>();
    }

    void Update()
    {
        if (!isOverlapDoor) HandleInput();
    }

    void LateUpdate()
    {
        ResizeTarget();
    }

    public void HandleInput()
    {
        if (Input.GetMouseButtonDown(0) && gameManager.isPlaying)
        {
            if (target == null)
            {
                int groundLayer = LayerMask.NameToLayer("Ground");
                int groundLayerMask = 1 << groundLayer;
                RaycastHit groundHit;
                bool hitGround = Physics.Raycast(transform.position, transform.forward, out groundHit, maxScaleDistance, groundLayerMask);

                RaycastHit targetHit;
                bool hitTarget = Physics.Raycast(transform.position, transform.forward, out targetHit, maxScaleDistance, targetMask);
                if (!hitTarget) return;
                if (hitGround && groundHit.distance < targetHit.distance) return;

                if (audioSource != null && pickupSoundClip != null) audioSource.PlayOneShot(pickupSoundClip);

                lerpStart = Time.time;
                target = targetHit.transform;

                Physics.IgnoreCollision(target.GetComponent<Collider>(), player.GetComponent<Collider>(), true);
                foreach (Button btn in buttons)
                {
                    Collider btnCol = btn.GetComponent<Collider>();
                    if (btnCol != null) Physics.IgnoreCollision(target.GetComponent<Collider>(), btnCol, true);
                }

                startDirectionOffset = (target.position - transform.position).normalized - transform.forward;
                target.GetComponent<Rigidbody>().isKinematic = true;
                originalDistance = Vector3.Distance(transform.position, target.position);
                originalSize = target.localScale;

                var bound = target.GetComponent<Collider>().bounds.size;
                originalBoundSize = bound;

                originalDistance = Mathf.Max(originalDistance, 0.25f * originalBoundSize.magnitude);
                
                originalYRotation = target.localEulerAngles.y - transform.localEulerAngles.y;
                originalLayer = target.gameObject.layer;
                target.gameObject.layer = enabledLayer;
                isLerping = enableLerp;
                isPick = true;
            }
            else
            {
                if (audioSource != null && dropSoundClip != null) audioSource.PlayOneShot(dropSoundClip);

                target.GetComponent<Rigidbody>().isKinematic = false;
                Physics.IgnoreCollision(target.GetComponent<Collider>(), player.GetComponent<Collider>(), false);
                foreach (Button btn in buttons)
                {
                    Collider btnCol = btn.GetComponent<Collider>();
                    if (btnCol != null) Physics.IgnoreCollision(target.GetComponent<Collider>(), btnCol, false);
                }

                pcs.mouseSensitivity = initialSens;
                target.gameObject.layer = originalLayer;
                target = null;
                isPick = false;
            }
        }

        if (Input.GetMouseButton(1) && target != null && gameManager.isPlaying)
        {
            RotateObj();
        }
        else if (target != null)
        {
            pcs.mouseSensitivity = initialSens;
        }

        if (Input.GetMouseButtonUp(1) && target != null)
        {
            originalYRotation = target.localEulerAngles.y - transform.localEulerAngles.y;
        }
    }

    private float OutSine(float x)
    {
        return (x > 1f) ? 1f : Mathf.Sin(0.5f * pi * x);
    }
    
    bool ResolvePenetrations(ref Vector3 pos, Quaternion rot, LayerMask mask, float epsilon = 0.001f, int maxIters = 8)
    {
        bool changed = false;
        for (int it = 0; it < maxIters; it++)
        {
            int n = Physics.OverlapBoxNonAlloc(
                pos,
                GetHalfExtentsAtDistance(Vector3.Distance(transform.position, pos)) - Vector3.one * epsilon,
                tempColliders,
                rot,
                mask,
                QueryTriggerInteraction.Ignore);

            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var other = tempColliders[i];
                if (other == null) continue;

                if (Physics.ComputePenetration(
                        target.GetComponent<Collider>(), pos, rot,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 dir, out float dist))
                {
                    pos += dir * (dist + epsilon);
                    any = true;
                    changed = true;
                }
            }
            if (!any) break;
        }
        return changed;
    }

    private void ResizeTarget()
    {
        if (target == null || !isPick) return;

        Vector3 targetPos = BoxCastPosition(transform.forward);

        if (isLerping)
        {
            float lerpPercentage = (Time.time - lerpStart) / lerpTime;
            if (lerpPercentage > 1)
            {
                lerpPercentage = 1;
                isLerping = false;
            }
            Vector3 startPos = BoxCastPosition(transform.forward + startDirectionOffset);
            float progress = OutSine(lerpPercentage);
            target.position = Vector3.Lerp(startPos, targetPos, progress);
        }
        else
        {
            target.position = targetPos;
        }

        if (isPick)
        {
            target.localScale = CalcScale(target.position, originalSize);
        }
    }

    private Vector3 CalcScale(Vector3 tarPos, Vector3 originalSize)
    {
        float minScale = 0.2f;
        float maxScale = 6.0f;
        float currentDistance = Vector3.Distance(transform.position, tarPos);
        float scale = currentDistance / originalDistance;
        scale = Mathf.Clamp(scale, minScale, maxScale);
        return scale * originalSize;
    }

    private void RotateObj()
    {
        pcs.mouseSensitivity = 0;
        float mouseX = Input.GetAxisRaw("Mouse X") * Time.fixedDeltaTime * initialSens * 10f;
        target.localEulerAngles = new Vector3(target.localEulerAngles.x,
                                               target.localEulerAngles.y - mouseX,
                                               target.localEulerAngles.z);
    }

    Vector3 GetHalfExtentsAtDistance(float d)
    {
        float s = Mathf.Clamp(d / originalDistance, 0.2f, 6.0f);
        return (originalBoundSize * s) * 0.5f;
    }

    float ProjectedRadius(Vector3 he, Quaternion rot, Vector3 dir)
    {
        dir = dir.normalized;
        Vector3 r = rot * Vector3.right;
        Vector3 u = rot * Vector3.up;
        Vector3 f = rot * Vector3.forward;
        return Mathf.Abs(Vector3.Dot(dir, r)) * he.x
             + Mathf.Abs(Vector3.Dot(dir, u)) * he.y
             + Mathf.Abs(Vector3.Dot(dir, f)) * he.z;
    }

    private Vector3 BoxCastPosition(Vector3 direction)
    {
        Vector3 origin = transform.position;
        Quaternion rotation = target.rotation;
        Vector3 dirN = direction.normalized;

        float safe = 0.001f;
        float minCenterDist = 0.05f;

        float upper = maxScaleDistance;
        if (Physics.Raycast(origin, dirN, out var hit, maxScaleDistance, collisionMask, QueryTriggerInteraction.Ignore))
            upper = Mathf.Max(hit.distance - safe, minCenterDist);

        float low = minCenterDist;
        float high = upper;
        
        if (high == maxScaleDistance) high = Mathf.Min(high, originalDistance * 4f);

        for (int it = 0; it < 18; it++)
        {
            float mid = 0.5f * (low + high);
            Vector3 he  = GetHalfExtentsAtDistance(mid);
            Vector3 pos = origin + dirN * mid;

            int count = Physics.OverlapBoxNonAlloc(
                pos,
                he - Vector3.one * safe,
                tempColliders,
                rotation,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            if (count == 0)
                low = mid;
            else
                high = mid;
        }

        Vector3 candidate = origin + dirN * low;

        ResolvePenetrations(ref candidate, rotation, collisionMask, safe, 6);

        return candidate;
    }

}
