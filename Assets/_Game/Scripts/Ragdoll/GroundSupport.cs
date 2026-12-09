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

        public bool IsGrounded { get; private set; }
        public float FloorY { get; private set; }
        public bool HasStepSupport => _stepContactRemaining > 0f;
        public bool CanJump => IsGrounded || HasStepSupport;
        public bool CanSupportHeight => HasStepSupport && _jumpSuppressRemaining <= 0f;

        public GroundSupport(Collider2D leftFoot, Collider2D rightFoot)
        {
            _leftFoot = leftFoot;
            _rightFoot = rightFoot;
        }

        public void Sample(float dt)
        {
            _jumpSuppressRemaining = Mathf.Max(0f, _jumpSuppressRemaining - dt);
            bool leftSupport = FindFloor(_leftFoot, out float leftFloorY);
            bool rightSupport = FindFloor(_rightFoot, out float rightFloorY);
            IsGrounded = leftSupport || rightSupport;
            if (IsGrounded)
            {
                FloorY = leftSupport && rightSupport
                    ? Mathf.Max(leftFloorY, rightFloorY)
                    : (leftSupport ? leftFloorY : rightFloorY);
                if (_jumpSuppressRemaining <= 0f)
                    _stepContactRemaining = StepContactGrace;
            }
            else
            {
                _stepContactRemaining = Mathf.Max(0f, _stepContactRemaining - dt);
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
                if (other != null && other.gameObject.layer == _terrainLayer &&
                    Vector2.Dot(contact.normal, foot.bounds.center - (Vector3)contact.point) > 0f &&
                    contact.normal.y > 0.45f)
                {
                    if (!supported || contact.point.y > floorY)
                        floorY = contact.point.y;
                    supported = true;
                }
            }
            return supported;
        }

        public void OnJump()
        {
            IsGrounded = false;
            _stepContactRemaining = 0f;
            _jumpSuppressRemaining = JumpSupportSuppress;
        }

        public void Reset()
        {
            IsGrounded = false;
            FloorY = 0f;
            _stepContactRemaining = 0f;
            _jumpSuppressRemaining = 0f;
        }
    }
}
