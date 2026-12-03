using UnityEngine;
using UnityEngine.InputSystem;

// [기말] ⑥ 카메라 경로: 투어 카메라
// controlPoints를 지나는 Catmull-Rom 곡선을 따라 카메라가 천천히 한 바퀴 돌며 라이브하우스를 보여 준다.
//   P(f) = 0.5 * ( 2*P1 + (-P0 + P2) f + (2*P0 - 5*P1 + 4*P2 - P3) f^2 + (-P0 + 3*P1 - 3*P2 + P3) f^3 )
// C 키: 투어 카메라 <-> 플레이어 카메라 전환 / 걷기 키를 누르거나 투어가 끝나면 플레이어 카메라로 돌아옴
public class LF_SplineCamera : MonoBehaviour
{
    public Transform[] controlPoints;
    public Transform lookTarget;
    public Camera tourCamera;
    public Camera playerCamera;
    public float duration = 40f;      // 한 바퀴에 걸리는 시간(초)
    public bool loop = true;
    public bool startWithTour = true;

    float time;
    bool touring;

    void Start() { SetTouring(startWithTour); }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.cKey.wasPressedThisFrame) SetTouring(!touring);
            // 걷기 키(WASD, 방향키)를 누르면 투어를 끝내고 바로 걸을 수 있게 플레이어 카메라로 돌아감
            if (touring && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed ||
                            kb.upArrowKey.isPressed || kb.downArrowKey.isPressed || kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed))
                SetTouring(false);
        }
        if (!touring || tourCamera == null || controlPoints == null || controlPoints.Length < 2) return;

        time += Time.deltaTime;
        float s = time / duration;
        if (!loop && s >= 1f) { SetTouring(false); return; }   // 투어가 끝나면 플레이어 카메라로 돌아옴
        s = loop ? Mathf.Repeat(s, 1f) : Mathf.Clamp01(s);

        Transform cam = tourCamera.transform;
        cam.position = Evaluate(s);
        if (lookTarget != null)
        {
            Quaternion want = Quaternion.LookRotation(lookTarget.position - cam.position, Vector3.up);
            cam.rotation = Quaternion.Slerp(cam.rotation, want, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }
    }

    void SetTouring(bool on)
    {
        touring = on;
        if (tourCamera != null) tourCamera.enabled = on;
        if (playerCamera != null) playerCamera.enabled = !on;
    }

    // s: 0..1 (loop이면 마지막 점에서 첫 점으로 이어짐)
    public Vector3 Evaluate(float s)
    {
        int n = controlPoints.Length;
        int segments = loop ? n : n - 1;
        float f = s * segments;
        int i = Mathf.Min(Mathf.FloorToInt(f), segments - 1);
        f -= i;
        Vector3 p0 = Point(i - 1), p1 = Point(i), p2 = Point(i + 1), p3 = Point(i + 2);
        float f2 = f * f, f3 = f2 * f;
        return 0.5f * (2f * p1 + (-p0 + p2) * f
                       + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2
                       + (-p0 + 3f * p1 - 3f * p2 + p3) * f3);
    }

    Vector3 Point(int i)
    {
        int n = controlPoints.Length;
        i = loop ? ((i % n) + n) % n : Mathf.Clamp(i, 0, n - 1);
        return controlPoints[i].position;
    }

    void OnDrawGizmos()
    {
        if (controlPoints == null || controlPoints.Length < 2) return;
        Gizmos.color = Color.yellow;
        Vector3 prev = Evaluate(0f);
        for (int k = 1; k <= 80; k++)
        {
            Vector3 cur = Evaluate(k / 80f * 0.9999f);
            Gizmos.DrawLine(prev, cur);
            prev = cur;
        }
        foreach (var t in controlPoints) if (t != null) Gizmos.DrawWireSphere(t.position, 0.12f);
    }
}
