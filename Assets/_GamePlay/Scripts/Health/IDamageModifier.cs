// Đổi damage nhận SAU khi các IDamageBlocker (khiên, đỡ đòn) không chặn — vd giảm damage của bộ Iron (EQ-04).
// Damageable giữ 1 modifier (SetModifier); trả về damage cuối trừ vào Health.
public interface IDamageModifier
{
    int ModifyIncoming(int damage, AttackData data);
}
