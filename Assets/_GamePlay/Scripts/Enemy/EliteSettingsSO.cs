using UnityEngine;

// Enemy tinh anh (EnemyController.forceElite / eliteChance): to hơn, nhiều máu, đánh mạnh, tô viền cam đỏ nhấp nháy, chết rơi bình máu.
[CreateAssetMenu(fileName = "EliteSettings", menuName = "Data/Elite Settings")]
public class EliteSettingsSO : ScriptableObject
{
    public float healthMultiplier = 2.5f;
    public float damageMultiplier = 1.5f;
    public float scaleMultiplier = 1.25f;
    [Tooltip("Tô màu (nhân với màu phase) — nhịp giữa trắng và màu này")]
    public Color tint = new Color(1f, 0.55f, 0.4f);
    public float pulseSpeed = 4f;
    [Tooltip("Số bình máu rơi khi chết")]
    public int healthDrops = 1;
}
