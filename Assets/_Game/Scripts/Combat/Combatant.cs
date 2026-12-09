using System;
using System.Collections.Generic;
using UnityEngine;

namespace StickDuel.Combat
{
    public enum HitRegion
    {
        Head,
        Torso,
        Limb
    }

    public readonly struct HitResult
    {
        public readonly HitRegion Region;
        public readonly Vector2 Point;
        public readonly float Speed;
        public readonly float Damage;
        public readonly bool Guarded;

        public HitResult(HitRegion region, Vector2 point, float speed, float damage, bool guarded)
        {
            Region = region;
            Point = point;
            Speed = speed;
            Damage = damage;
            Guarded = guarded;
        }
    }

    public sealed class Combatant : MonoBehaviour
    {
        public const float MaximumHealth = 100f;
        public const float HitCooldown = 0.18f;
        public const float MinimumHitSpeed = 2.5f;
        public const float GuardDamageScale = 0.4f;
        public const float GuardImpulseScale = 0.45f;

        private readonly Dictionary<MeleeBlade, double> _lastHit = new();
        private float _guardRemaining;
        private float _staggerRemaining;

        public float Health { get; private set; } = MaximumHealth;
        public bool IsAlive => Health > 0f;
        public bool IsGuarding => _guardRemaining > 0f;
        public float MuscleStrength => IsAlive ? (_staggerRemaining > 0f ? 0.2f : 1f) : 0f;
        public event Action<HitResult> Hit;
        public event Action Eliminated;
        public event Action GuardStarted;

        public void AdvanceTimers(float dt)
        {
            _guardRemaining = Mathf.Max(0f, _guardRemaining - dt);
            _staggerRemaining = Mathf.Max(0f, _staggerRemaining - dt);
        }

        public void OpenGuard(float seconds)
        {
            if (!IsAlive)
                return;

            _guardRemaining = Mathf.Max(_guardRemaining, seconds);
            GuardStarted?.Invoke();
        }

        internal void ReceiveHit(MeleeBlade source, Hurtbox part, Vector2 point, Vector2 velocity,
                                 double physicsTime)
        {
            float speed = velocity.magnitude;
            if (!IsAlive || speed < MinimumHitSpeed ||
                (_lastHit.TryGetValue(source, out double lastHit) &&
                 physicsTime - lastHit + 0.000001 < HitCooldown))
                return;

            _lastHit[source] = physicsTime;
            WeaponConfig weapon = source.Config;
            float damage = weapon.BaseDamage * PartMultiplier(part.Region) *
                           Mathf.Clamp(speed / weapon.ReferenceHitSpeed, 0.4f, 1.5f);
            bool guarded = IsGuarding;
            if (guarded)
                damage *= GuardDamageScale;

            float impulse = weapon.KnockbackImpulse * (guarded ? GuardImpulseScale : 1f);
            part.Body.AddForce(velocity.normalized * impulse, ForceMode2D.Impulse);
            if (!guarded && speed >= weapon.ReferenceHitSpeed * 1.25f)
                _staggerRemaining = 0.3f;

            Health = Mathf.Max(0f, Health - damage);
            Hit?.Invoke(new HitResult(part.Region, point, speed, damage, guarded));
            if (!IsAlive)
            {
                _guardRemaining = 0f;
                Eliminated?.Invoke();
            }
        }

        public void ResetState()
        {
            _lastHit.Clear();
            Health = MaximumHealth;
            _guardRemaining = 0f;
            _staggerRemaining = 0f;
        }

        private static float PartMultiplier(HitRegion region)
        {
            return region switch
            {
                HitRegion.Head => 1.5f,
                HitRegion.Torso => 1f,
                _ => 0.7f
            };
        }
    }
}
