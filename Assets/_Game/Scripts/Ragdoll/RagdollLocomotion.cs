using UnityEngine;

namespace StickDuel.Ragdoll
{
    internal sealed class RagdollLocomotion
    {
        private const float RunSpeed = 4.6f;
        private const float StrideForwardBias = 11f;
        private const float StrideAmplitude = 32f;
        private const float TargetTorsoHeight = 1.15f;
        private const float MaxLeanAngle = 5f;
        private const float StanceFriction = 0.50f;
        private const float SwingFriction = 0.02f;

        private readonly Rigidbody2D _torso;
        private readonly Rigidbody2D _leftLeg;
        private readonly Rigidbody2D _rightLeg;
        private readonly Rigidbody2D _offUpperArm;
        private readonly Rigidbody2D _offLowerArm;
        private readonly Collider2D _leftFoot;
        private readonly Collider2D _rightFoot;
        private float _mass;
        private readonly PhysicsMaterial2D _stanceFootMaterial;
        private readonly PhysicsMaterial2D _swingFootMaterial;
        private float _stepPhase;
        private float _stride;

        public RagdollLocomotion(Rigidbody2D torso, Rigidbody2D leftLeg, Rigidbody2D rightLeg,
                                 Rigidbody2D offUpperArm, Rigidbody2D offLowerArm, float mass)
        {
            _torso = torso;
            _leftLeg = leftLeg;
            _rightLeg = rightLeg;
            _offUpperArm = offUpperArm;
            _offLowerArm = offLowerArm;
            _leftFoot = leftLeg.GetComponent<Collider2D>();
            _rightFoot = rightLeg.GetComponent<Collider2D>();
            _mass = mass;

            // 摆动脚减小摩擦，避免单段直腿前摆时刮地刹车。
            _stanceFootMaterial = new PhysicsMaterial2D("FootStance") { friction = StanceFriction, bounciness = 0f };
            _swingFootMaterial = new PhysicsMaterial2D("FootSwing") { friction = SwingFriction, bounciness = 0f };
            SetFootFriction(false, false);
        }

        public void SetMass(float mass) => _mass = mass;

        public void Step(float movement, float muscleStrength, GroundSupport support, float dt)
        {
            bool grounded = support.HasStepSupport;
            Move(movement, grounded, muscleStrength, dt);
            if (support.CanSupportHeight)
                SupportHipHeight(support.FloorY, muscleStrength);

            Balance(grounded, muscleStrength);
        }

        private void Move(float movement, bool grounded, float strength, float dt)
        {
            float vx = _torso.linearVelocityX;
            float targetSpeed = movement * RunSpeed;
            bool stopping = Mathf.Abs(movement) < 0.05f;
            bool turning = !stopping && movement * vx < -0.1f;
            float groundAcceleration = turning ? 36f : (stopping ? 30f : 26f);
            float maxAcceleration = grounded ? groundAcceleration : 9f;
            float gain = stopping ? 11f : 9f;

            // 把有限驱动力分给躯干和双腿，减少起步和急停时的前后仰。
            float acceleration = Mathf.Clamp((targetSpeed - vx) * gain, -maxAcceleration, maxAcceleration);
            float totalForce = acceleration * _mass * strength;
            _torso.AddForce(Vector2.right * (totalForce * 0.72f));
            _leftLeg.AddForce(Vector2.right * (totalForce * 0.14f));
            _rightLeg.AddForce(Vector2.right * (totalForce * 0.14f));

            // 步幅跟随输入和实际速度，松手后还在移动时逐步收步。
            float speedRatio = Mathf.Clamp(vx / RunSpeed, -1f, 1f);
            float strideTarget = 0f;
            if (grounded)
            {
                if (!stopping)
                    strideTarget = Mathf.Lerp(movement, speedRatio, 0.35f);
                else if (Mathf.Abs(vx) > 0.35f)
                    strideTarget = speedRatio * 0.75f;
            }

            if (_stride == 0f && Mathf.Abs(strideTarget) > 0.01f)
                _stepPhase = strideTarget > 0f ? 0.5f : 0f;

            bool reversing = _stride * strideTarget < 0f;
            float strideRate = reversing ? 16f : (grounded ? 9f : 12f);
            _stride = Mathf.MoveTowards(_stride, reversing ? 0f : strideTarget, dt * strideRate);

            if (Mathf.Abs(_stride) > 0.01f)
            {
                float effectiveSpeed = Mathf.Max(Mathf.Abs(vx), Mathf.Abs(movement) * 1.4f);
                float cyclesPerSecond = Mathf.Clamp(effectiveSpeed / 2.15f, 0.9f, 2.4f);
                _stepPhase = Mathf.Repeat(_stepPhase + dt * cyclesPerSecond, 1f);
            }
        }

        private void SupportHipHeight(float floorY, float strength)
        {
            // 用地面接触点作为高度基准，补足直腿跨步时的下沉。
            float heightError = floorY + TargetTorsoHeight - _torso.position.y;
            if (heightError <= 0f && _torso.linearVelocityY >= -0.2f)
                return;

            float supportAccel = Mathf.Max(0f, heightError) * 58f - Mathf.Min(0f, _torso.linearVelocityY) * 8f;
            _torso.AddForce(Vector2.up * (Mathf.Clamp(supportAccel, 0f, 12f) * _mass * strength));
        }

        private void Balance(bool grounded, float strength)
        {
            float speedLean = Mathf.Clamp(-_torso.linearVelocityX * (MaxLeanAngle / RunSpeed), -MaxLeanAngle, MaxLeanAngle);
            float targetTorsoAngle = grounded ? speedLean : speedLean * 0.45f;
            JointDrive.HoldAngle(_torso, targetTorsoAngle, 360f, 64f * strength, 0.45f, 14f);

            float leftPhase = _stepPhase;
            float rightPhase = Mathf.Repeat(_stepPhase + 0.5f, 1f);
            bool stepping = grounded && Mathf.Abs(_stride) > 0.14f;
            bool leftSwing = stepping && leftPhase >= 0.5f;
            bool rightSwing = stepping && rightPhase >= 0.5f;
            SetFootFriction(leftSwing, rightSwing);

            // 支撑腿保留更强的扭矩，前摆腿用较低扭矩配合低摩擦过渡。
            JointDrive.HoldAngle(_leftLeg, LegAngle(leftPhase, -10f), 620f,
                                 (leftSwing ? 32f : 40f) * strength, 0.24f, 20f);
            JointDrive.HoldAngle(_rightLeg, LegAngle(rightPhase, 10f), 620f,
                                 (rightSwing ? 32f : 40f) * strength, 0.24f, 20f);

            // 副臂随步态反摆，缓和持械侧配重带来的左右不对称。
            if (_offUpperArm != null)
            {
                float armSwing = Mathf.Cos(leftPhase * Mathf.PI * 2f) * _stride * 24f;
                float upperTarget = targetTorsoAngle - 122f - armSwing;
                JointDrive.HoldAngle(_offUpperArm, upperTarget, 360f, 6f * strength, 0.08f, 10f);
                if (_offLowerArm != null)
                    JointDrive.HoldAngle(_offLowerArm, upperTarget + 22f, 360f, 3.5f * strength, 0.05f, 10f);
            }
        }

        private float LegAngle(float phase, float idleAngle)
        {
            float wave = StrideForwardBias + Mathf.Cos(phase * Mathf.PI * 2f) * StrideAmplitude;
            return idleAngle * (1f - Mathf.Abs(_stride)) + wave * _stride;
        }

        public void RestoreStanceFriction()
        {
            SetFootFriction(false, false);
        }

        private void SetFootFriction(bool leftSwing, bool rightSwing)
        {
            PhysicsMaterial2D leftTarget = leftSwing ? _swingFootMaterial : _stanceFootMaterial;
            PhysicsMaterial2D rightTarget = rightSwing ? _swingFootMaterial : _stanceFootMaterial;
            if (_leftFoot != null && _leftFoot.sharedMaterial != leftTarget)
                _leftFoot.sharedMaterial = leftTarget;
            if (_rightFoot != null && _rightFoot.sharedMaterial != rightTarget)
                _rightFoot.sharedMaterial = rightTarget;
        }

        public void Reset()
        {
            _stepPhase = 0f;
            _stride = 0f;
            RestoreStanceFriction();
        }

        public void ReleaseMaterials()
        {
            Object.Destroy(_stanceFootMaterial);
            Object.Destroy(_swingFootMaterial);
        }
    }
}
