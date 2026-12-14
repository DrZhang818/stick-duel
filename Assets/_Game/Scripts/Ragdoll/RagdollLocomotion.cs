using UnityEngine;

namespace StickDuel.Ragdoll
{
    internal sealed class RagdollLocomotion
    {
        private const float WalkSpeed = 1.675f;
        private const float StepSeconds = 0.70f;
        private const float AirSpeed = 4.6f;
        private const float MovementDeadZone = 0.05f;
        private const float StartAcceleration = 13f;
        private const float TurnDeceleration = 15f;
        private const float CoastDistance = 0.5f;
        private const float CoastDeceleration = WalkSpeed * WalkSpeed / (2f * CoastDistance);
        private const float StrideAmplitude = 40f;
        private const float TargetTorsoHeight = 1.20f;
        private const float StepHeightAmplitude = 0.19f;
        private const float MaxAirLeanAngle = 2.25f;
        private const float StanceFriction = 0.50f;
        private const float SwingFriction = 0.02f;

        private readonly Rigidbody2D _torso;
        private readonly Rigidbody2D _leftThigh;
        private readonly Rigidbody2D _leftShin;
        private readonly Rigidbody2D _rightThigh;
        private readonly Rigidbody2D _rightShin;
        private readonly Rigidbody2D _offUpperArm;
        private readonly Rigidbody2D _offLowerArm;
        private readonly Collider2D _leftFoot;
        private readonly Collider2D _rightFoot;
        private float _mass;
        private readonly PhysicsMaterial2D _stanceFootMaterial;
        private readonly PhysicsMaterial2D _swingFootMaterial;
        private float _stepPhase;
        private float _stride;
        private float _coastSpeed;
        private float _strideRemaining;
        private float _leftRestSide = -1f;

        // 一轮迈两步。双腿跨开时为 -1，支撑腿经过躯干下方时为 +1。
        private float StepLift => -Mathf.Cos(_stepPhase * 4f * Mathf.PI);

        public RagdollLocomotion(Rigidbody2D torso, Rigidbody2D leftThigh, Rigidbody2D leftShin,
                                 Rigidbody2D rightThigh, Rigidbody2D rightShin,
                                 Rigidbody2D offUpperArm, Rigidbody2D offLowerArm, float mass)
        {
            _torso = torso;
            _leftThigh = leftThigh;
            _leftShin = leftShin;
            _rightThigh = rightThigh;
            _rightShin = rightShin;
            _offUpperArm = offUpperArm;
            _offLowerArm = offLowerArm;
            _leftFoot = leftShin.GetComponent<Collider2D>();
            _rightFoot = rightShin.GetComponent<Collider2D>();
            _mass = mass;

            // 摆动脚减小摩擦，换脚时仍由支撑脚抓地。
            _stanceFootMaterial = new PhysicsMaterial2D("FootStance") { friction = StanceFriction, bounciness = 0f };
            _swingFootMaterial = new PhysicsMaterial2D("FootSwing") { friction = SwingFriction, bounciness = 0f };
            SetFootFriction(false, false);
        }

        public void SetMass(float mass) => _mass = mass;

        public void Step(float movement, float muscleStrength, GroundSupport support, float dt)
        {
            // 大步换脚可能短暂双脚离地。延续步频和步速，但不提供额外起跳机会或托举。
            if (support.JumpSuppressesSupport)
                _strideRemaining = 0f;
            else if (support.IsGrounded && Mathf.Abs(_stride) > 0.5f)
                _strideRemaining = StepSeconds * 0.5f;
            else
                _strideRemaining = Mathf.Max(0f, _strideRemaining - dt);

            bool walking = support.HasStepSupport || _strideRemaining > 0f;
            Move(movement, walking, muscleStrength, dt);
            if (support.CanSupportHeight)
                SupportHipHeight(support, muscleStrength);

            // 站姿比头宽，下落时提前收脚，避免双腿跨过对手的头。
            bool narrowStance = support.OnHead || (!walking && _torso.linearVelocityY < -0.5f);
            Balance(walking, narrowStance, support, muscleStrength);
        }

        private void Move(float movement, bool grounded, float strength, float dt)
        {
            float vx = _torso.linearVelocityX;
            // 地面只取方向，轮盘推幅不改变步速或步幅。空中保留原来的操控。
            if (grounded)
                movement = Mathf.Abs(movement) < MovementDeadZone ? 0f : Mathf.Sign(movement);
            bool stopping = Mathf.Abs(movement) < MovementDeadZone;
            bool braking = grounded && movement * vx < -0.1f;
            UpdateStride(movement, grounded, braking, vx, dt);

            float targetSpeed;
            float maxAcceleration;
            float gain;
            if (!grounded)
            {
                _coastSpeed = 0f;
                targetSpeed = movement * AirSpeed;
                maxAcceleration = 9f;
                gain = stopping ? 11f : 9f;
            }
            else if (braking)
            {
                // 先抵消当前速度，过零后再用正常的起步加速度。
                _coastSpeed = 0f;
                targetSpeed = 0f;
                maxAcceleration = TurnDeceleration;
                gain = 1f / dt;
            }
            else if (stopping)
            {
                // 收步时让速度逐渐衰减，遇阻或反向受力后不再向原方向推进。
                if (vx * _coastSpeed <= 0f)
                    _coastSpeed = 0f;
                _coastSpeed = Mathf.MoveTowards(_coastSpeed, 0f, CoastDeceleration * dt);
                targetSpeed = _coastSpeed;
                maxAcceleration = StartAcceleration;
                gain = 12f;
            }
            else
            {
                // 落脚时稍停，迈过支撑脚时加快。完整一步的目标均速与轮盘推幅无关。
                targetSpeed = movement * WalkSpeed * (1f + 0.45f * StepLift);
                maxAcceleration = StartAcceleration;
                gain = 12f;
                _coastSpeed = Mathf.MoveTowards(_coastSpeed, movement * WalkSpeed, StartAcceleration * dt);
            }

            // 把有限驱动力分给躯干和双腿，减少起步和急停时的前后仰。
            float acceleration = Mathf.Clamp((targetSpeed - vx) * gain, -maxAcceleration, maxAcceleration);
            float totalForce = acceleration * _mass * strength;
            _torso.AddForce(Vector2.right * (totalForce * 0.72f));
            _leftThigh.AddForce(Vector2.right * (totalForce * 0.14f));
            _rightThigh.AddForce(Vector2.right * (totalForce * 0.14f));
        }

        private void UpdateStride(float movement, bool grounded, bool braking, float vx, float dt)
        {
            // 步频独立于躯干瞬时速度，避免落脚减速时迈不开下一步。
            float strideTarget = grounded && !braking ? movement : 0f;
            if (grounded && strideTarget == 0f && Mathf.Abs(vx) > 0.35f)
                strideTarget = Mathf.Clamp(vx / WalkSpeed, -1f, 1f) * 0.45f;

            // 双腿可以交叉，收步时就近落脚。下次起步总是先提当前的后脚。
            if (Mathf.Abs(_stride) > 0.95f)
            {
                float separation = _leftShin.position.x - _rightShin.position.x;
                if (Mathf.Abs(separation) > 0.08f)
                    _leftRestSide = Mathf.Sign(separation);
            }
            if (_stride == 0f && Mathf.Abs(strideTarget) > 0.01f)
                _stepPhase = _leftRestSide * strideTarget < 0f ? 0.5f : 0f;

            bool reversing = _stride * strideTarget < 0f;
            float strideRate = reversing || !grounded ? 12f : 5f;
            _stride = Mathf.MoveTowards(_stride, reversing ? 0f : strideTarget, dt * strideRate);

            if (Mathf.Abs(_stride) > 0.01f)
                _stepPhase = Mathf.Repeat(_stepPhase + dt / (2f * StepSeconds), 1f);
        }

        private void SupportHipHeight(GroundSupport support, float strength)
        {
            float heightError = support.FloorY + TargetTorsoHeight - _torso.position.y;
            float vy = _torso.linearVelocityY;
            // 屈膝站立时分担一部分重力，避免小腿在负载下不断外滑。
            float supportAccel = Mathf.Max(0f, heightError) * 115f - Mathf.Min(0f, vy) * 10f;
            if (support.IsGrounded)
                supportAccel += 5f;
            supportAccel = Mathf.Clamp(supportAccel, 0f, 12f);

            // 双腿每交替一轮，重心起伏两次。跨开时下沉，支撑腿经过身体下方时抬起。
            // 只在脚实际触地时施加步态力，收步时渐退，避免借换脚余量在空中蹬地。
            if (support.IsGrounded)
            {
                float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, Mathf.Abs(_stride)));
                float lift = StepLift * StepHeightAmplitude;
                // 主要靠支撑腿伸直抬身，向上的额外加速度低于重力，避免每步都变成起跳。
                float stepAccel = Mathf.Clamp(4f + (heightError + lift) * 100f - vy * 16f, -2f, 6f);
                supportAccel = Mathf.Lerp(supportAccel, stepAccel, weight);
            }
            _torso.AddForce(Vector2.up * (supportAccel * _mass * strength));
        }

        private void Balance(bool grounded, bool narrowStance, GroundSupport support, float strength)
        {
            // 行走时仍向直立姿势回正，略放松关节响应，让换脚和惯性带来摆动。
            float walking = grounded ? Mathf.Abs(_stride) : 0f;
            float targetTorsoAngle = grounded ? 0f :
                Mathf.Clamp(-_torso.linearVelocityX / AirSpeed, -1f, 1f) * MaxAirLeanAngle;
            JointDrive.HoldAngle(_torso, targetTorsoAngle, 360f, 64f * strength, 0.45f,
                                 Mathf.Lerp(14f, 10f, walking));

            float leftPhase = _stepPhase;
            float rightPhase = Mathf.Repeat(_stepPhase + 0.5f, 1f);
            bool stepping = grounded && Mathf.Abs(_stride) > 0.14f;
            bool leftSwing = stepping && leftPhase >= 0.5f;
            bool rightSwing = stepping && rightPhase >= 0.5f;
            SetFootFriction(leftSwing, rightSwing);

            DriveLeg(_leftThigh, _leftShin, leftPhase, _leftRestSide, leftSwing,
                     support.LeftSupported, narrowStance, strength);
            DriveLeg(_rightThigh, _rightShin, rightPhase, -_leftRestSide, rightSwing,
                     support.RightSupported, narrowStance, strength);

            // 副臂随步态反摆，缓和持械侧配重带来的左右不对称。
            if (_offUpperArm != null)
            {
                float armSwing = Mathf.Cos(leftPhase * Mathf.PI * 2f) * _stride * 32f;
                float shoulderAngle = Mathf.LerpAngle(targetTorsoAngle, _torso.rotation, walking * 0.5f);
                float upperTarget = shoulderAngle - 107f - armSwing;
                JointDrive.HoldAngle(_offUpperArm, upperTarget, 360f, 6f * strength, 0.08f, 10f);
                if (_offLowerArm != null)
                {
                    // 前臂部分跟随上臂的实际角度，换向时自然滞后。
                    float elbowTarget = Mathf.LerpAngle(upperTarget, _offUpperArm.rotation, walking * 0.4f);
                    JointDrive.HoldAngle(_offLowerArm, elbowTarget + 22f, 360f, 3.5f * strength, 0.05f, 10f);
                }
            }
        }

        private void DriveLeg(Rigidbody2D thigh, Rigidbody2D shin, float phase, float restSide,
                              bool swinging, bool supported, bool narrowStance, float strength)
        {
            // 用两段的平均方向控制整腿摆动。只给整腿一个目标，小腿可相对大腿自由转动。
            float bend = Mathf.DeltaAngle(shin.rotation, thigh.rotation);
            float axis = thigh.rotation - 0.5f * bend;
            float axisSpeed = 0.5f * (thigh.angularVelocity + shin.angularVelocity);
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Abs(_stride));
            float direction = Mathf.Sign(_stride);
            float swing = Mathf.Cos(phase * Mathf.PI * 2f);
            float spread = swing * (1.1f - 0.1f * swing * swing);
            float restAxis = restSide * (narrowStance ? 7.5f : 30.5f);
            float target = Mathf.Lerp(restAxis, direction * spread * StrideAmplitude, weight);
            float drive = (58f * Mathf.DeltaAngle(axis, target) - 3.8f * axisSpeed) * Mathf.Deg2Rad;
            float driveLimit = (swinging ? 21f : 32f) * strength;
            drive = Mathf.Clamp(drive, -driveLimit, driveLimit);

            // 膝盖用相反的内力矩屈伸。承重时抗塌，卸载后减小刚度，让脚跟随惯性甩出。
            bool loaded = supported && !swinging;
            float stiffness = (loaded ? 12f : 6f) + (swinging ? 0f : 6f * weight);
            float damping = loaded ? 0.42f : 0.31f;
            float restBend = restSide * (narrowStance ? 45f : 34f) * (1f - weight);
            float knee = (stiffness * (restBend - bend) -
                          damping * (thigh.angularVelocity - shin.angularVelocity)) * Mathf.Deg2Rad;
            if (swinging)
            {
                // 后脚离地时先送膝，随后撤力伸腿。两条腿都能向行进方向掏出。
                float progress = phase * 2f - 1f;
                float lift = Mathf.Sin(progress * Mathf.PI) * (1.35f - 0.8f * progress);
                knee += direction * weight * 7.2f * lift;
            }
            else
            {
                // 支撑脚相对髋部后移时，少量前向力矩避免触地瞬间膝盖向后塌。
                knee += direction * weight * 0.85f;
            }
            float kneeLimit = (loaded ? 14f : 9f) * strength;
            knee = Mathf.Clamp(knee, -kneeLimit, kneeLimit);
            float thighShare = swinging ? 0.65f : 0.65f - 0.07f * weight;
            thigh.AddTorque(thighShare * drive + knee);
            shin.AddTorque((1f - thighShare) * drive - knee);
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
            _leftRestSide = -1f;
            _stepPhase = 0f;
            _stride = 0f;
            _coastSpeed = 0f;
            _strideRemaining = 0f;
            RestoreStanceFriction();
        }

        public void ReleaseMaterials()
        {
            Object.Destroy(_stanceFootMaterial);
            Object.Destroy(_swingFootMaterial);
        }
    }
}
