using Kore.Utils.Core;
using UnityEngine;

// Hiệu ứng lặp bám theo 1 object (lửa cháy, sao choáng, băng, cổng ra): pool, đi theo target mỗi frame,
// tự Recycle khi target tắt / bị huỷ. Chủ gọi Release() khi hết hiệu ứng.
[RequireComponent(typeof(SpriteSequence))]
public class AttachedFx : MonoBehaviour
{
    private Transform target;
    private Vector3 offset;

    public Transform Target => target;

    public static AttachedFx Spawn(AttachedFx prefab, Transform target, Vector3 offset, float scale)
    {
        if (prefab == null || target == null) return null;
        var fx = ObjectPool.Spawn(prefab, target.position + offset, Quaternion.identity);
        fx.target = target;
        fx.offset = offset;
        fx.transform.localScale = new Vector3(scale, scale, 1f);
        return fx;
    }

    public void Release()
    {
        target = null;
        if (gameObject.activeSelf && ObjectPool.IsSpawned(gameObject)) ObjectPool.Recycle(gameObject);
    }

    private void LateUpdate()
    {
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            Release();
            return;
        }
        transform.position = target.position + offset;
    }
}
