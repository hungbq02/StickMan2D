using System.Collections.Generic;
using Kore.Utils.Core;
using UnityEngine;

// Triệu hồi minion ở mốc trúng của đòn có EnemyAttackSO.summon (qua ObjectPool), xen kẽ 2 bên thân.
// Giới hạn số minion còn sống (maxSummons) để boss không đẻ vô hạn.
public class EnemySummoner : MonoBehaviour, IEnemyAttackHandler
{
    private readonly List<EnemyController> alive = new List<EnemyController>();

    public int AliveCount
    {
        get
        {
            alive.RemoveAll(m => m == null || !m.gameObject.activeInHierarchy || !m.Health.IsAlive);
            return alive.Count;
        }
    }

    public void OnAttackHit(EnemyController enemy, EnemyAttackSO attack, int hitIndex)
    {
        if (attack.summon == null) return;

        int room = attack.maxSummons - AliveCount;
        int count = Mathf.Min(Mathf.Max(1, attack.summonCount), room);
        for (int i = 0; i < count; i++)
        {
            float side = i % 2 == 0 ? enemy.FacingDirection : -enemy.FacingDirection;
            float dist = attack.summonDistance * (1 + i / 2);
            Vector3 pos = enemy.transform.position + Vector3.right * (side * dist);
            EnemyController minion = ObjectPool.Spawn(attack.summon, pos, Quaternion.identity);
            minion.NoLoot = true;
            alive.Add(minion);
            SpawnSmoke(enemy, minion);
        }
    }

    // Khói đỏ bốc lên chỗ minion hiện ra, cao hơn minion một chút (art cao 3.12u ở cỡ 1, tâm ở giữa)
    private static void SpawnSmoke(EnemyController summoner, EnemyController minion)
    {
        var reg = Service.Get<PrefabRegistrySO>();
        if (reg == null || reg.spawnFx == null) return;
        Physics2D.SyncTransforms();
        Bounds b = minion.BodyBounds;
        float feet = summoner.BodyBounds.min.y;
        float scale = Mathf.Clamp(b.size.y * 1.3f / 3.12f, 0.3f, 1.2f);
        var fx = ObjectPool.Spawn(reg.spawnFx, new Vector2(b.center.x, feet + 1.56f * scale * 0.85f), Quaternion.identity);
        fx.Init(1f, scale);
    }

    // Boss chết / encounter reset => dọn minion
    // Boss chết: minion chết theo (phát animation / khói chết của chính nó) thay vì biến mất
    public void KillAll()
    {
        foreach (EnemyController m in alive)
            if (m != null && m.gameObject.activeInHierarchy && m.Health.IsAlive)
                m.Health.TakeDamage(m.Health.Current);
        alive.Clear();
    }

    public void DespawnAll()
    {
        foreach (EnemyController m in alive)
        {
            if (m == null || !m.gameObject.activeInHierarchy) continue;
            if (ObjectPool.IsSpawned(m.gameObject)) ObjectPool.Recycle(m.gameObject);
            else m.gameObject.SetActive(false);
        }
        alive.Clear();
    }
}
