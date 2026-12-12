using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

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
        public readonly bool Sustained;

        public HitResult(HitRegion region, Vector2 point, float speed, float damage, bool guarded,
                         bool sustained = false)
        {
            Region = region;
            Point = point;
            Speed = speed;
            Damage = damage;
            Guarded = guarded;
            Sustained = sustained;
        }
    }

    public sealed class Combatant : MonoBehaviour
    {
        public const float MaximumHealth = 100f;
        public const float HitCooldown = 0.18f;
        public const float MinimumHitSpeed = 2.5f;
        public const float GuardDamageScale = 0.4f;
        public const float GuardImpulseScale = 0.45f;

        private readonly Dictionary<Object, double> _lastHit = new();
        private float _bounceRemaining;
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
            _bounceRemaining = Mathf.Max(0f, _bounceRemaining - dt);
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

        internal bool ReceiveHit(Object source, WeaponConfig weapon, Hurtbox part, Vector2 point, Vector2 velocity,
                                 double physicsTime)
        {
            float speed = velocity.magnitude;
            if (!IsAlive || speed < MinimumHitSpeed ||
                (_lastHit.TryGetValue(source, out double lastHit) &&
                 physicsTime - lastHit + 0.000001 < HitCooldown))
                return false;

            _lastHit[source] = physicsTime;
            float damage = weapon.BaseDamage * PartMultiplier(part.Region) *
                           Mathf.Clamp(speed / weapon.ReferenceHitSpeed, 0.4f, 1.5f);
            bool guarded = IsGuarding;
            if (guarded)
                damage *= GuardDamageScale;

            float impulse = weapon.KnockbackImpulse * (guarded ? GuardImpulseScale : 1f);
            part.Body.AddForce(velocity.normalized * impulse, ForceMode2D.Impulse);
            if (!guarded && speed >= weapon.ReferenceHitSpeed * 1.25f)
                _staggerRemaining = 0.3f;

            ApplyDamage(part.Region, point, speed, damage, guarded, false);
            return true;
        }

        internal bool ReceiveSustainedHit(Object source, WeaponConfig weapon, Hurtbox part, Vector2 point,
                                          Vector2 pushDirection, double physicsTime)
        {
            if (!IsAlive || weapon == null || !weapon.HasSustainedContactDamage)
                return false;

            if (_lastHit.TryGetValue(source, out double lastHit) &&
                physicsTime - lastHit + 0.000001 < weapon.SustainedContactInterval)
                return false;

            _lastHit[source] = physicsTime;
            float damage = weapon.SustainedContactDamage * PartMultiplier(part.Region);
            bool guarded = IsGuarding;
            if (guarded)
                damage *= GuardDamageScale;

            float impulse = weapon.SustainedContactImpulse * (guarded ? GuardImpulseScale : 1f);
            if (impulse > 0f && pushDirection.sqrMagnitude > 0.0001f)
                part.Body.AddForce(pushDirection.normalized * impulse, ForceMode2D.Impulse);

            ApplyDamage(part.Region, point, 0f, damage, guarded, true);
            return true;
        }

        private void ApplyDamage(HitRegion region, Vector2 point, float speed, float damage, bool guarded,
                                 bool sustained)
        {
            Health = Mathf.Max(0f, Health - damage);
            Hit?.Invoke(new HitResult(region, point, speed, damage, guarded, sustained));
            if (!IsAlive)
            {
                _guardRemaining = 0f;
                Eliminated?.Invoke();
            }
        }

        public void Eliminate()
        {
            if (!IsAlive)
                return;
            Health = _guardRemaining = 0f;
            Eliminated?.Invoke();
        }

        public bool TryBounce(Vector2 impulse)
        {
            // 多个肢体在同一步着地只弹一次。
            if (!IsAlive || _bounceRemaining > 0)
                return false;
            _bounceRemaining = 0.25f;
            Push(impulse);
            return true;
        }

        public void Push(Vector2 impulse)
        {
            // 依质量分摊总冲量，避免把铰链的一端单独弹飞。
            Rigidbody2D[] parts = GetComponentsInChildren<Rigidbody2D>();
            float total = 0;
            foreach (var part in parts)
                total += part.mass;
            foreach (var part in parts)
                part.AddForce(impulse * (part.mass / total), ForceMode2D.Impulse);
        }

        public void ResetState()
        {
            _bounceRemaining = 0;
            _lastHit.Clear();
            Health = MaximumHealth;
            _guardRemaining = 0f;
            _staggerRemaining = 0f;
        }

        internal static float PartMultiplier(HitRegion region)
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
