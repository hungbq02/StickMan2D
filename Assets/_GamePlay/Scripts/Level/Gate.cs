using UnityEngine;

// Cổng song sắt: Open() kéo cổng lên openHeight trong openTime, mở xong tắt collider chặn đường.
public class Gate : MonoBehaviour
{
    [SerializeField] private Transform bars;
    [SerializeField] private Collider2D blocker;
    [SerializeField] private float openHeight = 2.6f;
    [SerializeField] private float openTime = 0.8f;
    [SerializeField] private float openShake = 0.2f;

    private Vector3 closedPos;
    private float t = -1f;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (bars != null) closedPos = bars.localPosition;
    }

    public void Open()
    {
        if (IsOpen || t >= 0f) return;
        t = 0f;
        CameraShake.Add(openShake);
        Sfx.Play(SfxId.GateOpen, transform.position);
    }

    private void Update()
    {
        if (t < 0f || IsOpen) return;
        t += Time.deltaTime / openTime;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        if (bars != null) bars.localPosition = closedPos + Vector3.up * (openHeight * k);
        if (t >= 1f)
        {
            IsOpen = true;
            if (blocker != null) blocker.enabled = false;
        }
    }
}
