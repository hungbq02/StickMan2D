using UnityEngine;

// Mảnh vỡ (thùng, hũ, sàn sụp): văng theo vận tốc, xoay, rơi theo trọng lực, mờ dần rồi về pool. Không va chạm.
[RequireComponent(typeof(SpriteRenderer))]
public class DebrisPiece : MonoBehaviour
{
    [SerializeField] private float lifetime = 0.9f;
    [SerializeField] private float gravity = 18f;

    private SpriteRenderer sr;
    private Vector2 velocity;
    private float spin;
    private float age;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    public void Launch(Sprite sprite, Vector2 launchVelocity)
    {
        sr.sprite = sprite;
        sr.color = Color.white;
        velocity = launchVelocity;
        spin = Random.Range(-540f, 540f);
        age = 0f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        velocity += Vector2.down * gravity * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        float k = 1f - age / lifetime;
        sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 2f));
        if (age >= lifetime) ObjectPool.Recycle(gameObject);
    }
}
