using System;
using StickDuel.Combat;
using UnityEngine;

namespace StickDuel.Map
{
    public sealed class BouncePad : MonoBehaviour
    {
        public float Impulse { get; set; }
        public event Action<Vector2> Launched;

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!collision.collider.TryGetComponent(out Hurtbox part) || part.Region != HitRegion.Limb ||
                !part.Owner.IsAlive || collision.contactCount == 0)
                return;

            ContactPoint2D point = collision.GetContact(0);
            if (Vector2.Dot(point.normal, transform.up) > -0.5f)
                return;

            if (part.Owner.TryBounce(transform.up * Impulse))
                Launched?.Invoke(point.point);
        }
    }
}
