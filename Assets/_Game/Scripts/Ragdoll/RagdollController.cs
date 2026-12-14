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
        [SerializeField] private Rigidbody2D leftThigh;
        [SerializeField] private Rigidbody2D leftShin;
        [SerializeField] private Rigidbody2D rightThigh;
        [SerializeField] private Rigidbody2D rightShin;
        [SerializeField] private Rigidbody2D upperHand;
        [SerializeField] private Rigidbody2D lowerHand;
        [SerializeField] private MeleeBlade blade;

        private const float JumpChargeLimit = 0.6f;
        private const float GuardChargeLimit = 0.55f;

        private Rigidbody2D[] _parts;
        private Vector2[] _restPositions;
        private float[] _restAngles;
        private Rigidbody2D _bladeBody;
        private HingeJoint2D _shoulder;
        private HingeJoint2D _elbow;
        private HingeJoint2D _wrist;
        private GroundSupport _ground;
        private RagdollLocomotion _locomotion;
        private Vector2 _aim;
        private Vector2 _initialAim = Vector2.right;
        private PlayerInputEdge? _charge;
        private float _heldSeconds;

        public IPlayerInput InputSource { get; set; }
        public Combatant Fighter { get; private set; }
        public Rigidbody2D Torso => torso;
        public Rigidbody2D BladeBody => _bladeBody;
        public MeleeBlade Blade => blade;
        public bool IsGrounded => _ground != null && _ground.IsGrounded;
        public bool IsCharging => _charge.HasValue;
        public float ChargeFraction => _charge.HasValue ? _heldSeconds / ChargeLimit : 0f;
        public Vector2 SkillDirection { get; private set; }
        public event Action SkillRequested;

        private bool JumpCharge => _charge is PlayerInputEdge.BeginJump or PlayerInputEdge.BeginAutoJump;
        private bool AutoCharge => _charge is PlayerInputEdge.BeginAutoJump or PlayerInputEdge.BeginAutoGuard;
        private float ChargeLimit => JumpCharge ? JumpChargeLimit : GuardChargeLimit;

        private void Awake()
        {
            Fighter = GetComponent<Combatant>();
            _bladeBody = blade.GetComponent<Rigidbody2D>();
            _shoulder = upperHand.GetComponent<HingeJoint2D>();
            _elbow = lowerHand.GetComponent<HingeJoint2D>();
            _wrist = _bladeBody.GetComponent<HingeJoint2D>();
            _parts = GetComponentsInChildren<Rigidbody2D>();
            _restPositions = new Vector2[_parts.Length];
            _restAngles = new float[_parts.Length];
            float mass = CalculateMass();
            for (int i = 0; i < _parts.Length; i++)
            {
                Transform part = _parts[i].transform;
                _restPositions[i] = transform.InverseTransformPoint(part.position);
                _restAngles[i] = part.eulerAngles.z - transform.eulerAngles.z;
            }

            _ground = new GroundSupport(leftShin.GetComponent<Collider2D>(), rightShin.GetComponent<Collider2D>());
            _locomotion = new RagdollLocomotion(torso, leftThigh, leftShin, rightThigh, rightShin,
                                               FindPart("Upper Arm L"), FindPart("Lower Arm L"), mass);
            _aim = _initialAim;
        }

        private float CalculateMass()
        {
            float mass = 0f;
            foreach (var part in _parts)
                mass += part.mass;
            return mass;
        }

        public void SetWeaponMass(float mass)
        {
            // 换装发生在 Awake 之后，水平驱动和竖直支撑需要使用同一份新总质量。
            _bladeBody.mass = mass;
            _locomotion.SetMass(CalculateMass());
        }

        private Rigidbody2D FindPart(string partName)
        {
            Transform child = transform.Find(partName);
            return child != null ? child.GetComponent<Rigidbody2D>() : null;
        }

        private void OnDestroy()
        {
            _locomotion?.ReleaseMaterials();
        }

        public void ConfigureRig(Rigidbody2D torsoBody, Rigidbody2D leftThighBody, Rigidbody2D leftShinBody,
                                 Rigidbody2D rightThighBody, Rigidbody2D rightShinBody,
                                 Rigidbody2D upperHandBody, Rigidbody2D lowerHandBody, MeleeBlade weapon)
        {
            torso = torsoBody;
            leftThigh = leftThighBody;
            leftShin = leftShinBody;
            rightThigh = rightThighBody;
            rightShin = rightShinBody;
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
            _ground.Sample(dt);
            if (!Fighter.IsAlive)
            {
                ClearCharge();
                _locomotion.RestoreStanceFriction();
                DrainInput();
                return;
            }

            float movement = ReadInput(dt);
            float strength = Fighter.MuscleStrength;
            _locomotion.Step(movement, strength, _ground, dt);
            AimWeapon(strength);
        }

        private void DrainInput()
        {
            if (InputSource == null)
                return;

            while (InputSource.TryDequeue(out _))
            {
            }
        }

        private float ReadInput(float dt)
        {
            if (_charge.HasValue)
                _heldSeconds = Mathf.Min(ChargeLimit, _heldSeconds + dt);

            if (InputSource == null)
            {
                ClearCharge();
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
                    case PlayerInputEdge.BeginAutoJump:
                    case PlayerInputEdge.BeginAutoGuard:
                        if (!_charge.HasValue)
                        {
                            _charge = edge;
                            _heldSeconds = 0f;
                        }
                        break;
                    case PlayerInputEdge.ReleaseCharge:
                        if (!AutoCharge)
                            ReleaseCharge();
                        break;
                    case PlayerInputEdge.CancelCharge:
                        ClearCharge();
                        break;
                    case PlayerInputEdge.RequestSkill:
                        // 上、下臂的中心连线平行于肩到腕的连线。记录物理朝向，避免用目标角度抢先出招。
                        Vector2 arm = lowerHand.position - upperHand.position;
                        SkillDirection = arm.sqrMagnitude > 0.0001f ? arm.normalized :
                            (Vector2)(lowerHand.transform.right);
                        SkillRequested?.Invoke();
                        break;
                }
            }
            // 先消费同一物理步中已到达的取消事件，避免离开判定区时误触发。
            if (AutoCharge && _heldSeconds + 0.000001f >= ChargeLimit)
            {
                _heldSeconds = ChargeLimit;
                ReleaseCharge();
            }
            return Mathf.Clamp(InputSource.Movement, -1f, 1f);
        }

        private void ReleaseCharge()
        {
            if (_charge is PlayerInputEdge.BeginGuard or PlayerInputEdge.BeginAutoGuard)
            {
                Fighter.OpenGuard(Mathf.Lerp(0.16f, 0.75f, ChargeFraction));
            }
            else if (JumpCharge && _ground.CanJump)
            {
                float liftSpeed = Mathf.Lerp(3.5f, 7.3f, ChargeFraction);
                // 给各刚体相同速度增量，避免起跳冲量集中在一个关节上。
                foreach (Rigidbody2D part in _parts)
                    part.AddForce(Vector2.up * (liftSpeed * part.mass), ForceMode2D.Impulse);
                _ground.OnJump();
            }

            ClearCharge();
        }

        private void ClearCharge()
        {
            _charge = null;
            _heldSeconds = 0f;
        }

        private void AimWeapon(float strength)
        {
            float aimAngle = Mathf.Atan2(_aim.y, _aim.x) * Mathf.Rad2Deg;
            float horizontal = _aim.x;
            // 水平突然反向时，肩、肘各自取最短转角会向相反方向转。先一起向上转过死点。
            if (Mathf.Abs(horizontal) > 0.95f && horizontal * Mathf.Cos(upperHand.rotation * Mathf.Deg2Rad) < -0.65f)
            {
                aimAngle = 90f;
                horizontal = 0f;
            }
            float swingSpeed = blade.Config.SwingDegreesPerSecond;
            // 左右平举时肘部都自然下垂，经过正上或正下方时弯曲量连续过零。
            float upperTarget = aimAngle - 16f * horizontal;
            float lowerTarget = aimAngle + 5f * horizontal;

            // 落地时逐段抵消重力矩。腾空时骨架一起下落，无需继续向上托举。
            float gravity = _ground.CanSupportHeight ? -Physics2D.gravity.y * strength : 0f;
            float wristLoad = _bladeBody.mass * _bladeBody.gravityScale;
            float elbowLoad = wristLoad + lowerHand.mass * lowerHand.gravityScale;
            float moment = wristLoad * (_bladeBody.centerOfMass - _wrist.anchor).magnitude;

            // 快速屈伸时两段角速度相反。整臂转动共用阻尼，肘部只需较小的独立制动。
            float swing = (upperHand.angularVelocity + lowerHand.angularVelocity + _bladeBody.angularVelocity) / 3f;
            float drag = swing * Mathf.Deg2Rad * Mathf.Max(0.65f, 1.6f * moment);
            HoldArm(upperHand, upperTarget, swingSpeed, 16f * strength, 0.9f,
                    gravity * LoadMoment(upperHand, _shoulder, _elbow, elbowLoad) - drag);
            HoldArm(lowerHand, lowerTarget, swingSpeed, 9f * strength, 0.42f,
                    gravity * LoadMoment(lowerHand, _elbow, _wrist, wristLoad) - drag);
            // 偏心负载的静态重力矩可能超过原有扭矩上限，须给转向留出余量。
            float wristTorque = Mathf.Max(9f, 1.5f * moment * Mathf.Abs(Physics2D.gravity.y));
            HoldArm(_bladeBody, aimAngle, swingSpeed, wristTorque * strength, 1.4f,
                    gravity * LoadMoment(_bladeBody, _wrist, null, 0f) - drag);
        }

        private static float LoadMoment(Rigidbody2D body, HingeJoint2D pivot, HingeJoint2D next, float load)
        {
            // 自重作用在本段质心，后续各段的重量通过下一个铰链传入。
            Vector2 lever = (body.centerOfMass - pivot.anchor) * (body.mass * body.gravityScale);
            if (next != null)
                lever += (next.connectedAnchor - pivot.anchor) * load;
            return body.GetVector(lever).x;
        }

        private static void HoldArm(Rigidbody2D body, float target, float speed, float limit,
                                    float damping, float bias)
        {
            float error = Mathf.DeltaAngle(body.rotation, target);
            float desired = Mathf.Clamp(error * 16f, -speed, speed);
            float torque = damping * (desired - body.angularVelocity) * Mathf.Deg2Rad;
            body.AddTorque(Mathf.Clamp(torque + bias, -limit, limit));
        }

        public void ResetPose()
        {
            blade.ClearContacts();
            Fighter.ResetState();
            SkillDirection = Vector2.zero;
            DrainInput();
            ClearCharge();
            _aim = _initialAim;
            _ground.Reset();
            _locomotion.Reset();

            foreach (Rigidbody2D part in _parts)
                part.simulated = false;

            for (int i = 0; i < _parts.Length; i++)
            {
                Rigidbody2D part = _parts[i];
                Vector2 position = transform.TransformPoint(_restPositions[i]);
                float rotation = transform.eulerAngles.z + _restAngles[i];
                // 同步插值使用的 Transform，避免重开模拟时刚体恢复旧位置。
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
