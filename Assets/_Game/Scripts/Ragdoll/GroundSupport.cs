using StickDuel.Combat;
using UnityEngine;

namespace StickDuel.Ragdoll
{
    internal sealed class GroundSupport
    {
        private const float StepContactGrace = 0.10f;
        private const float JumpSupportSuppress = 0.18f;

        private readonly Collider2D _leftFoot;
        private readonly Collider2D _rightFoot;
        private readonly int _terrainLayer = LayerMask.NameToLayer("Terrain");
        private readonly ContactPoint2D[] _contacts = new ContactPoint2D[12];
        private float _stepContactRemaining;
        private float _jumpSuppressRemaining;

        public bool LeftSupported { get; private set; }
        public bool RightSupported { get; private set; }
        public bool IsGrounded => LeftSupported || RightSupported;
        public bool OnHead { get; private set; }
        public float FloorY { get; private set; }
        public bool HasStepSupport => _stepContactRemaining > 0f;
        public bool CanJump => IsGrounded || HasStepSupport;
        public bool JumpSuppressesSupport => _jumpSuppressRemaining > 0f;
        public bool CanSupportHeight => HasStepSupport && !JumpSuppressesSupport;

        public GroundSupport(Collider2D leftFoot, Collider2D rightFoot)
        {
            _leftFoot = leftFoot;
            _rightFoot = rightFoot;
        }

        public void Sample(float dt)
        {
            _jumpSuppressRemaining = Mathf.Max(0f, _jumpSuppressRemaining - dt);
            bool wasOnHead = OnHead;
            OnHead = false;
            LeftSupported = FindFloor(_leftFoot, out float leftFloorY);
            RightSupported = FindFloor(_rightFoot, out float rightFloorY);
            if (IsGrounded)
            {
                FloorY = LeftSupported && RightSupported
                    ? Mathf.Max(leftFloorY, rightFloorY)
                    : (LeftSupported ? leftFloorY : rightFloorY);
                if (_jumpSuppressRemaining <= 0f)
                    _stepContactRemaining = StepContactGrace;
            }
            else
            {
                _stepContactRemaining = Mathf.Max(0f, _stepContactRemaining - dt);
                // 头部本身也会起伏，短暂失去接触时保持收脚，不延长实际接地时间。
                OnHead = wasOnHead && HasStepSupport;
            }
        }

        private bool FindFloor(Collider2D foot, out float floorY)
        {
            floorY = 0f;
            int count = foot.GetContacts(_contacts);
            bool supported = false;
            for (int i = 0; i < count; i++)
            {
                ContactPoint2D contact = _contacts[i];
                Collider2D other = contact.collider == foot ? contact.otherCollider : contact.collider;
                if (other == null || contact.normal.y <= 0.45f ||
                    Vector2.Dot(contact.normal, foot.bounds.center - (Vector3)contact.point) <= 0f)
                    continue;

                // 对手头顶能承重。侧面擦碰、己方肢体、对手的肩臂都不算落地。
                if (other.gameObject.layer != _terrainLayer)
                {
                    if (other.gameObject.layer == foot.gameObject.layer ||
                        !other.TryGetComponent(out Hurtbox hurtbox) || hurtbox.Region != HitRegion.Head ||
                        contact.point.y <= other.bounds.center.y)
                        continue;
                    OnHead = true;
                }
                if (!supported || contact.point.y > floorY)
                    floorY = contact.point.y;
                supported = true;
            }
            return supported;
        }

        public void OnJump()
        {
            LeftSupported = RightSupported = false;
            OnHead = false;
            _stepContactRemaining = 0f;
            _jumpSuppressRemaining = JumpSupportSuppress;
        }

        public void Reset()
        {
            LeftSupported = RightSupported = false;
            OnHead = false;
            FloorY = 0f;
            _stepContactRemaining = 0f;
            _jumpSuppressRemaining = 0f;
        }
    }
}
