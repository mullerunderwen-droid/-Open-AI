using GothicRunner.Core;

namespace GothicRunner.Combat
{
    public interface IDamageable
    {
        bool TakeDamage(DamageInfo info);
    }
}
