using System;
using System.Collections.Generic;
using UnityEngine;

namespace StickDuel.Combat
{
    // 下一步开始先结算上一轮 Physics2D 回调，再推进角色的防御计时。
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class MeleeBlade : MonoBehaviour
    {
        [SerializeField] private WeaponConfig config;
        [SerializeField] private Combatant owner;

        private readonly Dictionary<Combatant, PendingHit> _hits = new();
        private readonly List<PendingClash> _clashes = new();
        private Rigidbody2D _body;
        private SustainedBladeContacts _sustainedContacts;

        private const float ClashImpulse = 0.75f;

        public WeaponConfig Config => config;
        public event Action<Vector2> Clashed;

        private readonly struct PendingHit
        {
            public readonly Hurtbox Part;
            public readonly Vector2 Point;
            public readonly Vector2 Velocity;

            public PendingHit(Hurtbox part, Vector2 point, Vector2 velocity)
            {
                Part = part;
                Point = point;
                Velocity = velocity;
            }
        }

        private readonly struct PendingClash
        {
            public readonly MeleeBlade Other;
            public readonly Vector2 Point;

            public PendingClash(MeleeBlade other, Vector2 point)
            {
                Other = other;
                Point = point;
            }
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _sustainedContacts = new SustainedBladeContacts(_hits.ContainsKey);
        }

        public void Configure(Combatant newOwner, WeaponConfig weaponConfig)
        {
            owner = newOwner;
            config = weaponConfig;
        }

        private void FixedUpdate()
        {
            ResolveContacts(Time.fixedTimeAsDouble, Time.fixedDeltaTime);
        }

        private void ResolveContacts(double physicsTime, float dt)
        {
            foreach (PendingHit hit in _hits.Values)
            {
                if (hit.Part.Owner.ReceiveHit(this, config, hit.Part, hit.Point, hit.Velocity, physicsTime))
                    _sustainedContacts.Restart(hit.Part.Owner);
            }
            _sustainedContacts.Resolve(this, config, physicsTime, dt);

            foreach (PendingClash clash in _clashes)
            {
                if (clash.Other == null)
                    continue;

                Vector2 away = (_body.worldCenterOfMass - clash.Other._body.worldCenterOfMass).normalized;
                if (away == Vector2.zero)
                    away = Vector2.right;
                _body.AddForce(away * ClashImpulse, ForceMode2D.Impulse);
                clash.Other._body.AddForce(-away * ClashImpulse, ForceMode2D.Impulse);
                Clashed?.Invoke(clash.Point);
                clash.Other.Clashed?.Invoke(clash.Point);
            }

            _hits.Clear();
            _clashes.Clear();
        }

        public void ClearContacts()
        {
            _hits.Clear();
            _sustainedContacts?.Clear();
            _clashes.Clear();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (owner == null || config == null || collision.contactCount == 0)
                return;

            if (collision.collider.TryGetComponent(out MeleeBlade other))
            {
                // 同一个武器对会收到两次回调，由一侧发出双方共用的事件和冲量。
                if (other.owner != null && owner != other.owner && GetInstanceID() < other.GetInstanceID())
                    _clashes.Add(new PendingClash(other, collision.GetContact(0).point));
                return;
            }

            if (config.Kind != WeaponKind.Melee || !TryGetEnemyHurtbox(collision, out Hurtbox part))
                return;

            if (config.HasSustainedContactDamage)
                RecordSustainedContact(part, collision.GetContact(0).point);

            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint2D contact = collision.GetContact(i);
                Vector2 velocity = contact.relativeVelocity;
                float speedSquared = velocity.sqrMagnitude;
                if (speedSquared < Combatant.MinimumHitSpeed * Combatant.MinimumHitSpeed ||
                    (_hits.TryGetValue(part.Owner, out PendingHit previous) &&
                     previous.Velocity.sqrMagnitude >= speedSquared))
                    continue;

                // 接触点的速度包含线速度和角速度，碰撞对的朝向统一为向受击部位推进。
                if (Vector2.Dot(velocity, part.Body.worldCenterOfMass - _body.worldCenterOfMass) < 0f)
                    velocity = -velocity;
                _hits[part.Owner] = new PendingHit(part, contact.point, velocity);
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (owner == null || config == null || !config.HasSustainedContactDamage || collision.contactCount == 0)
                return;

            if (!TryGetEnemyHurtbox(collision, out Hurtbox part))
                return;

            RecordSustainedContact(part, collision.GetContact(0).point);
        }

        private bool TryGetEnemyHurtbox(Collision2D collision, out Hurtbox part)
        {
            part = null;
            return owner.IsAlive &&
                   collision.collider.TryGetComponent(out part) &&
                   part.Owner != null &&
                   part.Owner != owner &&
                   part.Owner.IsAlive;
        }

        private void RecordSustainedContact(Hurtbox part, Vector2 point)
        {
            Vector2 push = part.Body.worldCenterOfMass - _body.worldCenterOfMass;
            _sustainedContacts.Record(part, point, push);
        }
    }
}
