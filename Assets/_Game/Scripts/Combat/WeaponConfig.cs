using System;
using UnityEngine;

namespace StickDuel.Combat
{
    public enum WeaponKind
    {
        Melee = 0,
        Ranged = 1
    }

    public enum WeaponSkillKind
    {
        DashSlash = 0,
        GroundShockwave = 1,
        BurstShot = 2
    }

    [Serializable]
    public sealed class WeaponSkillConfig
    {
        [SerializeField] private WeaponSkillKind kind;
        [SerializeField, Min(0f)] private float cooldownSeconds = 5f;

        [Header("冲刺斩")]
        [SerializeField, Min(0f)] private float dashImpulse;

        [Header("震地冲击")]
        [SerializeField, Min(0f)] private float shockwaveRadius;
        [SerializeField, Min(0f)] private float shockwaveImpulse;

        [Header("蓄力连射")]
        [SerializeField, Min(0f)] private float chargeSeconds;
        [SerializeField, Min(0)] private int burstCount;
        [SerializeField, Min(0f)] private float burstIntervalSeconds;
        [SerializeField, Min(0f)] private float projectileSpeed;
        [SerializeField, Min(0f)] private float projectileGravityScale;
        [SerializeField, Min(0f)] private float projectileLifetimeSeconds;

        public WeaponSkillKind Kind => kind;
        public float CooldownSeconds => cooldownSeconds;
        public float DashImpulse => dashImpulse;
        public float ShockwaveRadius => shockwaveRadius;
        public float ShockwaveImpulse => shockwaveImpulse;
        public float ChargeSeconds => chargeSeconds;
        public int BurstCount => burstCount;
        public float BurstIntervalSeconds => burstIntervalSeconds;
        public float ProjectileSpeed => projectileSpeed;
        public float ProjectileGravityScale => projectileGravityScale;
        public float ProjectileLifetimeSeconds => projectileLifetimeSeconds;
    }

    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "Stick Duel/Weapon Config")]
    public sealed class WeaponConfig : ScriptableObject
    {
        [SerializeField] private string weaponId;
        [SerializeField] private string displayName;
        [SerializeField] private WeaponKind kind;
        [SerializeField, Min(0.01f)] private float mass = 1f;
        [SerializeField, Min(1f)] private float swingDegreesPerSecond = 360f;
        [SerializeField, Min(0f)] private float baseDamage = 10f;
        [SerializeField, Min(0.01f)] private float referenceHitSpeed = 5f;
        [SerializeField, Min(0f)] private float knockbackImpulse = 2f;
        [SerializeField] private WeaponSkillConfig skill = new WeaponSkillConfig();

        public string WeaponId => weaponId;
        public string DisplayName => displayName;
        public WeaponKind Kind => kind;
        public float Mass => mass;
        public float SwingDegreesPerSecond => swingDegreesPerSecond;
        public float BaseDamage => baseDamage;
        public float ReferenceHitSpeed => referenceHitSpeed;
        public float KnockbackImpulse => knockbackImpulse;
        public WeaponSkillConfig Skill => skill;
    }
}
