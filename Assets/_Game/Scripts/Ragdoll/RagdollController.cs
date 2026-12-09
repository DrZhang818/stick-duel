using System;
using StickDuel.Combat;
using StickDuel.Input;
using UnityEngine;

namespace StickDuel.Ragdoll
{
    [RequireComponent(typeof(Combatant))]
    public sealed class RagdollController : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D torso;
        [SerializeField] private Rigidbody2D leftLeg;
        [SerializeField] private Rigidbody2D rightLeg;
        [SerializeField] private Rigidbody2D upperHand;
        [SerializeField] private Rigidbody2D lowerHand;
        [SerializeField] private MeleeBlade blade;

        private const float JumpChargeLimit = 0.6f;
        private const float GuardChargeLimit = 0.55f;
        private const float RunSpeed = 4.0f;
        private const float StepContactGrace = 0.10f;
        private const float StanceFraction = 0.56f;

        private readonly ContactPoint2D[] _footContacts = new ContactPoint2D[12];
        private Rigidbody2D[] _parts;
        private Vector2[] _restPositions;
        private float[] _restAngles;
        private Rigidbody2D _bladeBody;
        private Collider2D _leftFoot;
        private Collider2D _rightFoot;
        private int _terrainLayer;
        private float _mass;
        private float _stepPhase;
        private float _stride;
        private float _stepContactRemaining;
        private Vector2 _aim;
        private Vector2 _initialAim = Vector2.right;
        private PlayerInputEdge? _charge;
        private float _heldSeconds;

        public IPlayerInput InputSource { get; set; }
        public Combatant Fighter { get; private set; }
        public Rigidbody2D Torso => torso;
        public Rigidbody2D BladeBody => _bladeBody;
        public MeleeBlade Blade => blade;
        public bool IsGrounded { get; private set; }
        public bool IsCharging => _charge.HasValue;
        public float ChargeFraction => _charge.HasValue ? _heldSeconds / ChargeLimit : 0f;
        public event Action SkillRequested;

        private float ChargeLimit => _charge == PlayerInputEdge.BeginJump ? JumpChargeLimit : GuardChargeLimit;

        private void Awake()
        {
            Fighter = GetComponent<Combatant>();
            _bladeBody = blade.GetComponent<Rigidbody2D>();
            _parts = GetComponentsInChildren<Rigidbody2D>();
            _restPositions = new Vector2[_parts.Length];
            _restAngles = new float[_parts.Length];
            _leftFoot = leftLeg.GetComponent<Collider2D>();
            _rightFoot = rightLeg.GetComponent<Collider2D>();
            _terrainLayer = LayerMask.NameToLayer("Terrain");
            for (int i = 0; i < _parts.Length; i++)
            {
                Transform part = _parts[i].transform;
                _restPositions[i] = transform.InverseTransformPoint(part.position);
                _restAngles[i] = part.eulerAngles.z - transform.eulerAngles.z;
                _mass += _parts[i].mass;
            }
            _aim = _initialAim;
        }

        public void ConfigureRig(Rigidbody2D torsoBody, Rigidbody2D leftLegBody, Rigidbody2D rightLegBody,
                                 Rigidbody2D upperHandBody, Rigidbody2D lowerHandBody, MeleeBlade weapon)
        {
            torso = torsoBody;
            leftLeg = leftLegBody;
            rightLeg = rightLegBody;
            upperHand = upperHandBody;
            lowerHand = lowerHandBody;
            blade = weapon;
        }

        public void AssignPlayer(int playerIndex, Vector2 initialAim)
        {
            int bodyLayer = LayerMask.NameToLayer(playerIndex == 0 ? "P1_Body" : "P2_Body");
            int weaponLayer = LayerMask.NameToLayer(playerIndex == 0 ? "P1_Weapon" : "P2_Weapon");
            foreach (Rigidbody2D part in _parts)
                part.gameObject.layer = part == _bladeBody ? weaponLayer : bodyLayer;

            _initialAim = _aim = initialAim.normalized;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Fighter.AdvanceTimers(dt);
            IsGrounded = HasFloorSupport(_leftFoot) || HasFloorSupport(_rightFoot);
            _stepContactRemaining = IsGrounded ? StepContactGrace : Mathf.Max(0f, _stepContactRemaining - dt);
            if (!Fighter.IsAlive)
            {
                _charge = null;
                _heldSeconds = 0f;
                DrainInput();
                return;
            }

            float movement = ReadInput(dt);
            Move(movement, dt);
            BalanceAndAim();
        }

        private void DrainInput()
        {
            if (InputSource == null)
                return;

            while (InputSource.TryDequeue(out _))
            {
            }
        }

        private bool HasFloorSupport(Collider2D foot)
        {
            int count = foot.GetContacts(_footContacts);
            for (int i = 0; i < count; i++)
            {
                ContactPoint2D contact = _footContacts[i];
                Collider2D other = contact.collider == foot ? contact.otherCollider : contact.collider;
                if (other != null && other.gameObject.layer == _terrainLayer &&
                    Vector2.Dot(contact.normal, foot.bounds.center - (Vector3)contact.point) > 0f &&
                    contact.normal.y > 0.45f)
                    return true;
            }
            return false;
        }

        private float ReadInput(float dt)
        {
            if (_charge.HasValue)
                _heldSeconds = Mathf.Min(ChargeLimit, _heldSeconds + dt);

            if (InputSource == null)
            {
                _charge = null;
                _heldSeconds = 0f;
                return 0f;
            }

            Vector2 aim = InputSource.AimDirection;
            if (aim.sqrMagnitude > 0.0001f)
                _aim = aim.normalized;

            while (InputSource.TryDequeue(out PlayerInputEdge edge))
            {
                switch (edge)
                {
                    case PlayerInputEdge.BeginJump:
                    case PlayerInputEdge.BeginGuard:
                        if (!_charge.HasValue)
                        {
                            _charge = edge;
                            _heldSeconds = 0f;
                        }
                        break;
                    case PlayerInputEdge.ReleaseCharge:
                        ReleaseCharge();
                        break;
                    case PlayerInputEdge.CancelCharge:
                        _charge = null;
                        _heldSeconds = 0f;
                        break;
                    case PlayerInputEdge.RequestSkill:
                        SkillRequested?.Invoke();
                        break;
                }
            }
            return Mathf.Clamp(InputSource.Movement, -1f, 1f);
        }

        private void ReleaseCharge()
        {
            if (_charge == PlayerInputEdge.BeginGuard)
            {
                Fighter.OpenGuard(Mathf.Lerp(0.16f, 0.75f, ChargeFraction));
            }
            else if (_charge == PlayerInputEdge.BeginJump && IsGrounded)
            {
                float liftSpeed = Mathf.Lerp(3.5f, 7.3f, ChargeFraction);
                // 各刚体获得相同的竖直速度增量，起跳时关节无需兜住整副骨架。
                foreach (Rigidbody2D part in _parts)
                    part.AddForce(Vector2.up * (liftSpeed * part.mass), ForceMode2D.Impulse);
                IsGrounded = false;
                _stepContactRemaining = 0f;
            }

            _charge = null;
            _heldSeconds = 0f;
        }

        private void Move(float movement, float dt)
        {
            float targetSpeed = movement * RunSpeed;
            bool turning = movement * torso.linearVelocityX < 0f;
            float groundAcceleration = turning ? 28f : 22f;
            float maxAcceleration = IsGrounded ? groundAcceleration : 7f;
            // 只施加有上限的力，让转向和停靠保留击退带来的速度。
            float acceleration = Mathf.Clamp((targetSpeed - torso.linearVelocityX) * 7f,
                                              -maxAcceleration, maxAcceleration);
            torso.AddForce(Vector2.right * (acceleration * _mass * Fighter.MuscleStrength));

            // 短暂离地属于换脚过程，保持节拍。主动起跳时则由跳跃动作清除接地余量。
            float strideTarget = _stepContactRemaining > 0f ? movement : 0f;
            if (_stride == 0f && strideTarget != 0f)
                _stepPhase = strideTarget > 0f ? 0.5f : 0f;
            // 掉头时先收旧步，再以新方向的前脚起步，避免两腿在半个周期中互换职责。
            bool closingStride = _stride * strideTarget < 0f;
            _stride = Mathf.MoveTowards(_stride, closingStride ? 0f : strideTarget,
                                        dt * (closingStride ? 12f : 6f));
            if (_stride != 0f)
                _stepPhase = Mathf.Repeat(_stepPhase + dt * Mathf.Lerp(1.3f, 1.9f, Mathf.Abs(_stride)), 1f);
        }

        private void BalanceAndAim()
        {
            float strength = Fighter.MuscleStrength;
            HoldAngle(torso, 0f, 360f, 55f * strength, 0.45f);
            HoldAngle(leftLeg, LegAngle(_stepPhase, -10f), 650f, 42f * strength, 0.24f, 20f);
            HoldAngle(rightLeg, LegAngle(Mathf.Repeat(_stepPhase + 0.5f, 1f), 10f),
                      650f, 42f * strength, 0.24f, 20f);

            float aimAngle = Mathf.Atan2(_aim.y, _aim.x) * Mathf.Rad2Deg;
            float swingSpeed = blade.Config.SwingDegreesPerSecond;
            // 肩、肘和手腕承载下游肢体，控制增益不能只按单一刚体的惯量估算。
            HoldAngle(upperHand, aimAngle - 16f, swingSpeed, 16f * strength, 0.13f);
            HoldAngle(lowerHand, aimAngle + 5f, swingSpeed, 9f * strength, 0.07f);
            HoldAngle(_bladeBody, aimAngle, swingSpeed, 9f * strength, 0.06f);
        }

        private float LegAngle(float phase, float idleAngle)
        {
            // 每条腿缓慢后蹬，再向前摆。两条腿相差半个周期，步幅方向随移动方向翻转。
            float step = phase < StanceFraction
                ? Mathf.Lerp(1f, -1f, phase / StanceFraction)
                : Mathf.SmoothStep(-1f, 1f, (phase - StanceFraction) / (1f - StanceFraction));
            return idleAngle * (1f - Mathf.Abs(_stride)) + step * _stride * 44f;
        }

        private static void HoldAngle(Rigidbody2D body, float angle, float maxSpeed, float maxTorque,
                                      float loadedInertia, float response = 12f)
        {
            float error = Mathf.DeltaAngle(body.rotation, angle);
            float desiredSpeed = Mathf.Clamp(error * response, -maxSpeed, maxSpeed);
            float inertia = Mathf.Max(body.inertia, loadedInertia);
            float torque = (desiredSpeed - body.angularVelocity) * Mathf.Deg2Rad * 24f * inertia;
            body.AddTorque(Mathf.Clamp(torque, -maxTorque, maxTorque));
        }

        public void ResetPose()
        {
            blade.ClearContacts();
            Fighter.ResetState();
            DrainInput();
            _charge = null;
            _heldSeconds = 0f;
            _aim = _initialAim;
            _stepPhase = 0f;
            _stride = 0f;
            _stepContactRemaining = 0f;
            IsGrounded = false;

            foreach (Rigidbody2D part in _parts)
                part.simulated = false;

            for (int i = 0; i < _parts.Length; i++)
            {
                Rigidbody2D part = _parts[i];
                Vector2 position = transform.TransformPoint(_restPositions[i]);
                float rotation = transform.eulerAngles.z + _restAngles[i];
                // 同步插值使用的 Transform，避免重开模拟时刚体从旧的画面位置恢复。
                part.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
                part.position = position;
                part.rotation = rotation;
                part.linearVelocity = Vector2.zero;
                part.angularVelocity = 0f;
            }

            foreach (Rigidbody2D part in _parts)
                part.simulated = true;
        }
    }
}
