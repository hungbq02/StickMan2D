using Kore.Utils.Core;
using System.Collections;
using UnityEngine;

public class GhostSpriteSpawner : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;

    [SerializeField] private float spawnInterval = 0.1f;
    private float fadeDuration ; // time to fade out the ghost sprite

    private float spawnTimer = 0f;

    private bool isSpawning = false;
    private float stopAt = -1f; // SpawnFor: tự dừng lúc này (<0 = chạy tới khi StopSpawn)
    private PlayerController player;

    // Màu bóng mờ (skin bậc cao tô màu riêng — SkinFx)
    public Color Tint { get; set; } = Color.white;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        player = GetComponentInParent<PlayerController>();
    }

    void Update()
    {
        if (!isSpawning) return;
        if (stopAt >= 0f && Time.time >= stopAt)
        {
            StopSpawn();
            return;
        }

        spawnTimer += Time.deltaTime;
        if (spawnTimer >= spawnInterval)
        {
            SpawnGhost();
            spawnTimer = 0f;
        }
    }

    public void BeginSpawn(float fadeDurationState)
    {
        isSpawning = true;
        spawnTimer = 0f;
        stopAt = -1f;
        fadeDuration = fadeDurationState;
    }

    // Phun bóng mờ trong `duration` giây (có 1 bóng ngay lập tức) rồi tự dừng — nối combo nhanh, đòn lướt / đập
    public void SpawnFor(float duration, float fade)
    {
        if (isSpawning && stopAt < 0f) return; // đang phun kiểu BeginSpawn (dash / slide) thì để nó tự quản
        fadeDuration = fade;
        if (!isSpawning) SpawnGhost();
        isSpawning = true;
        spawnTimer = 0f;
        stopAt = Mathf.Max(stopAt, Time.time + duration);
    }

    public void StopSpawn()
    {
        isSpawning = false;
        stopAt = -1f;
    }

    private void SpawnGhost()
    {
        GameObject ghost = ObjectPool.Spawn(Service.Get<PrefabRegistrySO>().ghostSprite,
                                        transform.position, Quaternion.identity);
        SpriteRenderer ghostRenderer = ghost.GetComponent<SpriteRenderer>();
        ghostRenderer.sprite = spriteRenderer.sprite;

        // Flip sprite based on player's facing direction
        if (player.FacingDirection == -1)
            ghostRenderer.flipX = true;
        else
            ghostRenderer.flipX = false;
        ghostRenderer.color = Tint;
        StartCoroutine(FadeAndReturnGhost(ghost));
    }

    private IEnumerator FadeAndReturnGhost(GameObject ghost)
    {
        SpriteRenderer ghostRenderer = ghost.GetComponent<SpriteRenderer>();
        Color originalColor = ghostRenderer.color;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration); // Giảm dần alpha
            ghostRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
            yield return null;
        }

        // done fading, return ghost to pool
        ghostRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, 1f); // Reset alpha về 1
        ghostRenderer.sprite = null; // trong pool không giữ sprite (skin bộ đã tháo phải giải phóng được)


        ObjectPool.Recycle(ghost);
    }

}
