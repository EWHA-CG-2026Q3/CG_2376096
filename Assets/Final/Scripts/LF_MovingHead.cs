using UnityEngine;

// 무빙헤드 조명 (중간 프로젝트 ④ 변환)
// 계층: Truss > Yoke(좌우 회전, pan) > Body(위아래 회전, tilt) > 조명 캔, 렌즈, 빔, Spot Light
// 각 단계의 움직임은 우리 행렬 T × R 로 계산함
public class LF_MovingHead : MonoBehaviour
{
    public Transform body;               // Yoke의 자식
    public float panRange = 60f;         // 좌우로 흔드는 각도
    public float panSpeed = 0.5f;
    public float tiltRange = 35f;        // 위아래로 흔드는 각도
    public float tiltSpeed = 0.8f;
    public float tiltOffset = 10f;
    public bool beatSync = false;        // 켜면 음악 박자에 맞춰 움직임 (기본: 이전처럼 천천히)
    public float bpm = 120f;
    public float beatKick = 14f;         // 박자마다 위로 튀는 각도

    Vector3 yokePos, bodyPos;

    void Start()
    {
        yokePos = transform.localPosition;
        if (body != null) bodyPos = body.localPosition;
    }

    void Update()
    {
        float t = Time.time;
        float pan = panRange * Mathf.Sin(t * panSpeed);
        float tilt = tiltOffset + tiltRange * Mathf.Sin(t * tiltSpeed);
        if (beatSync)
        {
            // 8박에 한 번 좌우로 한 바퀴, 4박에 한 번 위아래로, 박자마다 킥(지수 감쇠)으로 튐
            float beat = t * bpm / 60f;
            pan = panRange * Mathf.Sin(beat * Mathf.PI * 2f / 8f);
            float kick = Mathf.Exp(-6f * Mathf.Repeat(beat, 1f));
            tilt = tiltOffset + tiltRange * Mathf.Sin(beat * Mathf.PI * 2f / 4f) + beatKick * kick;
        }

        // Yoke: 제자리(T)에서 y축으로 회전(R)
        LF_Matrix.Apply(transform, LF_Matrix.Translate(yokePos) * LF_Matrix.RotateY(pan));
        // Body: Yoke 아래 위치(T)에서 x축으로 회전(R) → 부모의 회전과 합쳐짐
        if (body != null)
            LF_Matrix.Apply(body, LF_Matrix.Translate(bodyPos) * LF_Matrix.RotateX(tilt));
    }
}
