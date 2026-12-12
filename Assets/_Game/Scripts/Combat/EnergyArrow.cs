using UnityEngine;

namespace StickDuel.Combat
{
    public sealed class EnergyArrow : MonoBehaviour
    {
        private Combatant _owner;
        private WeaponAction _source;
        private Rigidbody2D _body;
        private bool _spent;

        public void Launch(Combatant owner, WeaponAction source, Collider2D[] ownColliders, float gravity)
        {
            _owner = owner;
            _source = source;
            WeaponSkillConfig skill = source.Config.Skill;
            _body = gameObject.AddComponent<Rigidbody2D>();
            _body.mass = 0.01f;
            _body.gravityScale = skill.ProjectileGravityScale * gravity;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.linearVelocity = transform.right * skill.ProjectileSpeed;
            var tip = gameObject.AddComponent<CircleCollider2D>();
            tip.radius = 0.07f;
            foreach (var collider in ownColliders)
                Physics2D.IgnoreCollision(tip, collider);
            Destroy(gameObject, skill.ProjectileLifetimeSeconds);
        }

        private void FixedUpdate()
        {
            Vector2 v = _body.linearVelocity;
            _body.rotation = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (_spent || collision.contactCount == 0)
                return;
            ContactPoint2D contact = collision.GetContact(0);
            if (collision.collider.TryGetComponent(out Hurtbox part) && part.Owner != _owner)
            {
                Vector2 velocity = contact.relativeVelocity;
                if (Vector2.Dot(velocity, transform.right) < 0)
                    velocity = -velocity;
                // 同一把弓的连射共用受击方的同源冷却。
                part.Owner.ReceiveHit(_source, _source.Config, part, contact.point, velocity, Time.fixedTimeAsDouble);
            }
            _spent = true;
            _body.simulated = false;
            Destroy(gameObject);
        }
    }
}
