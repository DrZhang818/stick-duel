using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using StickDuel.Combat;
using StickDuel.Core;
using StickDuel.Input;
using StickDuel.Ragdoll;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StickDuel.Tests
{
    public sealed class M1PhysicsTests
    {
        private M1PhysicsLab _lab;
        private float _previousTimeScale;
        private readonly List<GameObject> _probes = new();

        [UnitySetUp]
        public IEnumerator LoadLab()
        {
            _previousTimeScale = Time.timeScale;
            Time.timeScale = 6f;
            yield return SceneManager.LoadSceneAsync("M1PhysicsLab");
            yield return new WaitForFixedUpdate();
            _lab = Object.FindFirstObjectByType<M1PhysicsLab>();
            Assert.That(_lab, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator RemoveProbes()
        {
            foreach (GameObject probe in _probes)
                Object.Destroy(probe);
            _probes.Clear();
            Time.timeScale = _previousTimeScale;
            yield return null;
        }

        [UnityTest]
        public IEnumerator LayerMatrixAndTenSecondsOfIdleRemainStable()
        {
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(0.02f).Within(0.000001f));
            Assert.That(GraphicsSettings.currentRenderPipeline.GetType().Name, Is.EqualTo("UniversalRenderPipelineAsset"));
            string[] names = { "Terrain", "Hazard", "P1_Body", "P1_Weapon", "P2_Body", "P2_Weapon", "Projectile" };
            string[] rows = { "0011111", "0010100", "1100111", "1000111", "1111001", "1011001", "1011110" };
            for (int a = 0; a < names.Length; a++)
            {
                int layer = LayerMask.NameToLayer(names[a]);
                Assert.That(layer, Is.GreaterThanOrEqualTo(0), names[a]);
                for (int b = 0; b < names.Length; b++)
                {
                    bool allowed = !Physics2D.GetIgnoreLayerCollision(layer, LayerMask.NameToLayer(names[b]));
                    Assert.That(allowed, Is.EqualTo(rows[a][b] == '1'), names[a] + " / " + names[b]);
                }
            }

            var input = new TestInput();
            _lab.SetInputSources(input, null);
            yield return Ticks(500);
            foreach (RagdollController fighter in new[] { _lab.PlayerOne, _lab.PlayerTwo })
            {
                Assert.That(fighter.GetComponentsInChildren<Rigidbody2D>().Length, Is.EqualTo(11));
                HingeJoint2D[] joints = fighter.GetComponentsInChildren<HingeJoint2D>();
                Assert.That(joints.Length, Is.EqualTo(10));
                foreach (HingeJoint2D joint in joints)
                    Assert.That(joint.useLimits, Is.EqualTo(joint.name != "Upper Arm R"), joint.name);
                foreach (string side in new[] { "L", "R" })
                {
                    Rigidbody2D thigh = fighter.transform.Find("Thigh " + side).GetComponent<Rigidbody2D>();
                    HingeJoint2D knee = fighter.transform.Find("Shin " + side).GetComponent<HingeJoint2D>();
                    Assert.That(knee.connectedBody, Is.EqualTo(thigh));
                    float bend = Mathf.DeltaAngle(knee.GetComponent<Rigidbody2D>().rotation, thigh.rotation);
                    Assert.That(side == "L" ? -bend : bend, Is.InRange(12f, 85f), knee.name);
                }
                Assert.That(fighter.IsGrounded, Is.True);
                Assert.That(fighter.Torso.position.y, Is.InRange(0.92f, 1.38f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, fighter.Torso.rotation)), Is.LessThan(18f), fighter.name);
                Assert.That(fighter.Fighter.Health, Is.EqualTo(100f));
            }

            float x = _lab.PlayerOne.Torso.position.x;
            input.Movement = 1f;
            yield return Ticks(35);
            Assert.That(_lab.PlayerOne.Torso.position.x - x, Is.GreaterThan(0.5f));
        }

        [UnityTest]
        public IEnumerator BothPlayersKeepTheirElbowsLowWhenAimingLeftAndRight()
        {
            var first = new TestInput();
            var second = new TestInput();
            _lab.SetInputSources(first, second);
            foreach (float direction in new[] { 1f, -1f })
            {
                first.AimDirection = Vector2.right * direction;
                second.AimDirection = -first.AimDirection;
                // 连续观察正反两个方向，避免只在振荡的某一个相位采样。
                yield return Ticks(79);
                var wait = new WaitForFixedUpdate();
                float lastFirst = 0f, lastSecond = 0f;
                for (int step = 80; step <= 200; step++)
                {
                    yield return wait;
                    float a = AssertHorizontalArm(_lab.PlayerOne, direction, step);
                    float b = AssertHorizontalArm(_lab.PlayerTwo, -direction, step);
                    if (step > 80)
                    {
                        Assert.That(Mathf.Abs(a - lastFirst), Is.LessThan(3f), $"P1 elbow jitter at step {step}");
                        Assert.That(Mathf.Abs(b - lastSecond), Is.LessThan(3f), $"P2 elbow jitter at step {step}");
                    }
                    lastFirst = a;
                    lastSecond = b;
                }
            }
        }

        private static float AssertHorizontalArm(RagdollController fighter, float direction, int step)
        {
            var upper = fighter.transform.Find("Upper Arm R").GetComponent<Rigidbody2D>();
            var lower = fighter.transform.Find("Lower Arm R").GetComponent<Rigidbody2D>();
            float horizontal = direction > 0f ? 0f : 180f;
            float upperSlope = direction * Mathf.DeltaAngle(horizontal, upper.rotation);
            float lowerSlope = direction * Mathf.DeltaAngle(horizontal, lower.rotation);
            string pose = $"{fighter.name} aiming {horizontal}° step {step}";
            Assert.That(upperSlope, Is.InRange(-35f, -5f), pose + " elbow below shoulder");
            Assert.That(lowerSlope - upperSlope, Is.GreaterThan(5f), pose + " elbow below shoulder-wrist line");
            Assert.That(Mathf.Abs(lowerSlope), Is.LessThan(20f), pose + " forearm near level");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(horizontal, fighter.BladeBody.rotation)),
                        Is.LessThan(15f), pose + " horizontal aim");
            return lowerSlope - upperSlope;
        }

        [UnityTest]
        public IEnumerator ShoulderTurnsTwiceInEitherDirectionWithoutSelfCollision()
        {
            var input = new TestInput();
            _lab.SetInputSources(input, null);
            RagdollController fighter = _lab.PlayerOne;
            // 抬高整套骨架以隔离地面阻挡，保留头、躯干、手臂和武器的碰撞配置。
            foreach (Rigidbody2D body in fighter.GetComponentsInChildren<Rigidbody2D>())
            {
                body.position += Vector2.up * 4f;
                body.gravityScale = 0f;
            }
            fighter.Torso.constraints = RigidbodyConstraints2D.FreezeAll;
            Rigidbody2D shoulder = fighter.transform.Find("Upper Arm R").GetComponent<Rigidbody2D>();
            yield return Ticks(20);
            foreach (float sign in new[] { 1f, -1f })
            {
                float previous = shoulder.rotation;
                float rotation = 0f;
                for (int i = 1; i <= 240; i++)
                {
                    float angle = sign * i * 3f * Mathf.Deg2Rad;
                    input.AimDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    yield return new WaitForFixedUpdate();
                    rotation += Mathf.DeltaAngle(previous, shoulder.rotation);
                    previous = shoulder.rotation;
                }
                Assert.That(rotation * sign, Is.InRange(640f, 780f));
                Assert.That(fighter.Fighter.Health, Is.EqualTo(100f));
            }
        }

        [UnityTest]
        public IEnumerator OpposingHeadSupportsARealShin()
        {
            _lab.SetInputSources(null, null);
            RagdollController top = _lab.PlayerOne;
            RagdollController bottom = _lab.PlayerTwo;
            CircleCollider2D head = bottom.transform.Find("Head").GetComponent<CircleCollider2D>();
            Assert.That(head.isTrigger, Is.False);
            // 只固定下方角色，排除两人同时移动时平衡的影响。
            foreach (Rigidbody2D body in bottom.GetComponentsInChildren<Rigidbody2D>())
                body.constraints = RigidbodyConstraints2D.FreezeAll;
            var left = top.transform.Find("Shin L").GetComponent<CapsuleCollider2D>();
            var right = top.transform.Find("Shin R").GetComponent<CapsuleCollider2D>();
            // 从正上方落下，验证空中收脚后能接住比站距窄的圆形头顶。
            Vector2 offset = new(head.bounds.center.x - top.Torso.position.x,
                                 head.bounds.max.y - Mathf.Min(left.bounds.min.y, right.bounds.min.y) + 0.7f);
            foreach (Rigidbody2D body in top.GetComponentsInChildren<Rigidbody2D>())
            {
                body.position += offset;
                body.linearVelocity = Vector2.down * 0.6f;
            }
            int supportedTicks = 0;
            for (int i = 0; i < 45; i++)
            {
                yield return new WaitForFixedUpdate();
                if ((left.IsTouching(head) || right.IsTouching(head)) && top.IsGrounded &&
                    top.Torso.position.y > head.bounds.max.y + 0.85f)
                    supportedTicks++;
            }
            Assert.That(supportedTicks, Is.GreaterThanOrEqualTo(5));
        }

        [UnityTest]
        public IEnumerator DualControlMovesIndependentlyAndCanReverse()
        {
            RagdollController one = _lab.PlayerOne;
            RagdollController two = _lab.PlayerTwo;
            var first = new TestInput { Movement = 1f, AimDirection = new Vector2(-1f, 1f) };
            var second = new TestInput { Movement = -1f, AimDirection = new Vector2(1f, 1f) };
            _lab.SetInputSources(first, second);
            // 慢步需要更长时间到达相同的测试位置。
            yield return Ticks(60);
            Assert.That(one.Torso.position.x, Is.GreaterThan(-2.1f));
            Assert.That(two.Torso.position.x, Is.LessThan(2.1f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(one.BladeBody.rotation, 135f)), Is.LessThan(45f),
                        $"P1 blade at {one.BladeBody.rotation:F1}° while moving");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(two.BladeBody.rotation, 45f)), Is.LessThan(45f),
                        $"P2 blade at {two.BladeBody.rotation:F1}° while moving");

            first.Movement = -1f;
            second.Movement = 1f;
            yield return Ticks(18);
            Assert.That(one.Torso.linearVelocityX, Is.LessThan(-0.6f));
            Assert.That(two.Torso.linearVelocityX, Is.GreaterThan(0.6f));
            first.Movement = second.Movement = 0f;
            yield return Ticks(40);
            Assert.That(Mathf.Abs(one.Torso.linearVelocityX), Is.LessThan(0.9f));
            Assert.That(Mathf.Abs(two.Torso.linearVelocityX), Is.LessThan(0.9f));

            _lab.ResetFighters();
            yield return Ticks(25);
            Assert.That(one.Torso.position.x, Is.EqualTo(one.transform.position.x).Within(0.25f));
            Assert.That(two.Torso.position.x, Is.EqualTo(two.transform.position.x).Within(0.25f));
            Assert.That(one.Fighter.Health, Is.EqualTo(100f));
            Assert.That(two.Fighter.Health, Is.EqualTo(100f));
        }

        [UnityTest]
        public IEnumerator WalkingAlternatesTheLeadingLeg()
        {
            const int ticksPerStep = 35; // 0.70 秒，按 50 Hz 采样。
            RagdollController fighter = _lab.PlayerOne;
            var input = new TestInput();
            _lab.SetInputSources(input, null);
            yield return Ticks(15);

            foreach (float direction in new[] { -1f, 1f })
            {
                input.Movement = 0f;
                _lab.ResetFighters();
                yield return Ticks(15);
                float startX = fighter.Torso.position.x;
                input.Movement = direction;
                Rigidbody2D left = fighter.transform.Find("Shin L").GetComponent<Rigidbody2D>();
                Rigidbody2D right = fighter.transform.Find("Shin R").GetComponent<Rigidbody2D>();
                HingeJoint2D leftKnee = left.GetComponent<HingeJoint2D>();
                HingeJoint2D rightKnee = right.GetComponent<HingeJoint2D>();
                int leftScoops = 0;
                int rightScoops = 0;
                float previousLeft = (FootX(left) - fighter.Torso.position.x) * direction;
                float previousRight = (FootX(right) - fighter.Torso.position.x) * direction;
                float leftBend = leftKnee.jointAngle;
                float rightBend = rightKnee.jointAngle;
                float leftFlex = 0f;
                float rightFlex = 0f;
                Collider2D leftFoot = left.GetComponent<Collider2D>();
                Collider2D rightFoot = right.GetComponent<Collider2D>();
                float maximumSeparation = 0f;
                float minimumSeparation = 0f;
                float leftLift = 0f;
                float rightLift = 0f;
                float maximumLean = 0f;
                float lowest = float.PositiveInfinity;
                float highest = float.NegativeInfinity;
                float smallestBob = float.PositiveInfinity;
                int changes = 0;
                int leading = 0;
                for (int i = 0; i < ticksPerStep * 3; i++)
                {
                    yield return new WaitForFixedUpdate();
                    leftFlex = Mathf.Max(leftFlex, Mathf.Abs(Mathf.DeltaAngle(leftBend, leftKnee.jointAngle)));
                    rightFlex = Mathf.Max(rightFlex, Mathf.Abs(Mathf.DeltaAngle(rightBend, rightKnee.jointAngle)));
                    // 在随躯干移动的坐标中，前脚向后退，后脚尚未越过髋部时膝盖已向前送。
                    float leftX = (FootX(left) - fighter.Torso.position.x) * direction;
                    float rightX = (FootX(right) - fighter.Torso.position.x) * direction;
                    if (leftX < -0.05f && rightX > 0.05f && leftX > previousLeft && rightX < previousRight &&
                        KneeLeads(leftKnee, direction))
                        leftScoops++;
                    if (rightX < -0.05f && leftX > 0.05f && rightX > previousRight && leftX < previousLeft &&
                        KneeLeads(rightKnee, direction))
                        rightScoops++;
                    previousLeft = leftX;
                    previousRight = rightX;
                    float separation = (leftX - rightX) * direction;
                    maximumSeparation = Mathf.Max(maximumSeparation, separation);
                    minimumSeparation = Mathf.Min(minimumSeparation, separation);
                    float leftHeight = leftFoot.bounds.min.y;
                    float rightHeight = rightFoot.bounds.min.y;
                    if (rightHeight < 0.04f)
                        leftLift = Mathf.Max(leftLift, leftHeight);
                    if (leftHeight < 0.04f)
                        rightLift = Mathf.Max(rightLift, rightHeight);
                    maximumLean = Mathf.Max(maximumLean, Mathf.Abs(Mathf.DeltaAngle(0f, fighter.Torso.rotation)));
                    // 排除起步时的瞬时颠动，两个连续采样窗口都应有明显起伏。
                    if (i >= ticksPerStep)
                    {
                        float y = fighter.Torso.position.y;
                        lowest = Mathf.Min(lowest, y);
                        highest = Mathf.Max(highest, y);
                        if ((i + 1) % ticksPerStep == 0)
                        {
                            smallestBob = Mathf.Min(smallestBob, highest - lowest);
                            lowest = float.PositiveInfinity;
                            highest = float.NegativeInfinity;
                        }
                    }
                    int next = separation > 0.15f ? 1 : separation < -0.15f ? -1 : 0;
                    if (next == 0 || next == leading)
                        continue;

                    if (leading != 0)
                        changes++;
                    leading = next;
                }
                float advance = (fighter.Torso.position.x - startX) * direction;
                TestContext.WriteLine($"advance {advance:F2} m, minimum torso excursion {smallestBob:F3} m");
                Assert.That(advance / (ticksPerStep * 3 * Time.fixedDeltaTime), Is.InRange(1.05f, 2.0f));
                Assert.That(smallestBob, Is.GreaterThan(0.15f), $"direction {direction}, torso bob");
                Assert.That(changes, Is.InRange(2, 4),
                            $"direction {direction}, foot separation {minimumSeparation:F2} to {maximumSeparation:F2} m");
                Assert.That(leftLift, Is.GreaterThan(0.06f), $"direction {direction}, left foot lift");
                Assert.That(rightLift, Is.GreaterThan(0.06f), $"direction {direction}, right foot lift");
                Assert.That(Mathf.Min(leftFlex, rightFlex), Is.GreaterThan(12f), "both knees flex");
                Assert.That(Mathf.Min(leftScoops, rightScoops), Is.GreaterThanOrEqualTo(2),
                            $"direction {direction}, knee-led steps L/R (ticks) {leftScoops}/{rightScoops}");
                Assert.That(maximumLean, Is.LessThan(25f), $"direction {direction}, torso");
                Assert.That(fighter.Torso.position.y, Is.InRange(0.85f, 1.45f));
                TestContext.WriteLine($"{direction:+0;-0}: {changes} foot switches, " +
                                      $"lift {leftLift:F2} / {rightLift:F2} m, peak lean {maximumLean:F1}°");
            }
        }

        [UnityTest]
        public IEnumerator PartialAndFullStickWalkAtTheSameSpeedAndCoastOnRelease()
        {
            var input = new TestInput();
            _lab.SetInputSources(input, null);
            Rigidbody2D torso = _lab.PlayerOne.Torso;
            // 向场地外侧走，避开站桩角色。用一段位移消除换脚时的瞬时速度波动。
            float partialDistance = 0f;
            foreach (float amount in new[] { 0.25f, 1f })
            {
                input.Movement = 0f;
                _lab.ResetFighters();
                yield return Ticks(20);
                input.Movement = -amount;
                yield return Ticks(35);
                float startX = torso.position.x;
                yield return Ticks(35);
                float releaseX = torso.position.x;
                float distance = startX - releaseX;
                Assert.That(distance, Is.InRange(0.70f, 1.45f));
                if (amount < 1f)
                    partialDistance = distance;
                else
                    Assert.That(distance, Is.EqualTo(partialDistance).Within(0.15f));

                input.Movement = 0f;
                yield return Ticks(40);
                float coast = releaseX - torso.position.x;
                TestContext.WriteLine($"input {amount:F2}, walk {distance:F2} m, coast {coast:F2} m");
                // 身高约 2 m，滑行目标约 0.5 m，给落脚相位和躯干回摆留出余量。
                Assert.That(coast, Is.InRange(0.30f, 0.70f));
                Assert.That(Mathf.Abs(torso.linearVelocityX), Is.LessThan(0.9f));
            }
        }

        [UnityTest]
        public IEnumerator ReversingBrakesBeforeChangingDirection()
        {
            var input = new TestInput();
            _lab.SetInputSources(input, null);
            Rigidbody2D torso = _lab.PlayerOne.Torso;
            yield return Ticks(20);
            foreach (float direction in new[] { -1f, 1f })
            {
                input.Movement = direction;
                yield return Ticks(18);
                float before = torso.linearVelocityX * direction;
                Assert.That(before, Is.GreaterThan(1f));
                input.Movement = -direction;
                yield return Ticks(2);
                Assert.That(torso.linearVelocityX * direction, Is.InRange(0f, before));
                yield return Ticks(16);
                Assert.That(torso.linearVelocityX * direction, Is.LessThan(-0.6f));
            }
        }

        private static bool KneeLeads(HingeJoint2D knee, float direction)
        {
            float thigh = Mathf.DeltaAngle(0f, knee.connectedBody.rotation) * direction;
            float shin = Mathf.DeltaAngle(0f, knee.GetComponent<Rigidbody2D>().rotation) * direction;
            return thigh > 5f && shin < -10f;
        }

        private static float FootX(Rigidbody2D leg)
        {
            return leg.position.x + 0.25f * Mathf.Sin(leg.rotation * Mathf.Deg2Rad);
        }

        [UnityTest]
        public IEnumerator ReleaseChargesJumpAndGuardAndCancelClearsCharge()
        {
            var input = new TestInput();
            _lab.SetInputSources(input, null);
            RagdollController fighter = _lab.PlayerOne;
            yield return Ticks(12);
            Assert.That(fighter.IsGrounded, Is.True);

            input.Push(PlayerInputEdge.BeginJump);
            yield return Ticks(3);
            input.Push(PlayerInputEdge.ReleaseCharge);
            yield return Ticks(2);
            float shortLift = fighter.Torso.linearVelocityY;
            Assert.That(shortLift, Is.GreaterThan(2f));
            _lab.ResetFighters();
            yield return Ticks(12);

            input.Push(PlayerInputEdge.BeginJump);
            yield return Ticks(35);
            input.Push(PlayerInputEdge.ReleaseCharge);
            yield return Ticks(2);
            Assert.That(fighter.Torso.linearVelocityY, Is.GreaterThan(shortLift + 2f));
            _lab.ResetFighters();
            yield return Ticks(12);

            input.Push(PlayerInputEdge.BeginGuard);
            yield return Ticks(32);
            input.Push(PlayerInputEdge.CancelCharge);
            input.Push(PlayerInputEdge.ReleaseCharge);
            yield return Ticks(2);
            Assert.That(fighter.IsCharging || fighter.Fighter.IsGuarding, Is.False);

            input.Push(PlayerInputEdge.BeginGuard);
            input.Push(PlayerInputEdge.ReleaseCharge);
            yield return Ticks(13);
            Assert.That(fighter.Fighter.IsGuarding, Is.False);
            input.Push(PlayerInputEdge.BeginGuard);
            yield return Ticks(32);
            input.Push(PlayerInputEdge.ReleaseCharge);
            yield return Ticks(13);
            Assert.That(fighter.Fighter.IsGuarding, Is.True);
            yield return Ticks(30);
            Assert.That(fighter.Fighter.IsGuarding, Is.False);
        }

        [UnityTest]
        public IEnumerator ContactThresholdMultipliersAndGuardUseRealCollisions()
        {
            float ordinaryKnockback = 0f;
            float guardedKnockback = 0f;
            yield return CheckHit(new Vector2(30f, 20f), HitRegion.Torso, 2.4f, false, 0f);
            yield return CheckHit(new Vector2(30f, 22f), HitRegion.Torso, 2.5f, false, 9f);
            yield return CheckHit(new Vector2(30f, 24f), HitRegion.Head, 5f, false, 27f);
            yield return CheckHit(new Vector2(30f, 26f), HitRegion.Torso, 5f, false, 18f,
                                  velocity => ordinaryKnockback = velocity);
            yield return CheckHit(new Vector2(30f, 28f), HitRegion.Limb, 5f, false, 12.6f);
            yield return CheckHit(new Vector2(30f, 30f), HitRegion.Torso, 5f, true, 7.2f,
                                  velocity => guardedKnockback = velocity);
            Assert.That(ordinaryKnockback - guardedKnockback, Is.GreaterThan(1f));
        }

        [UnityTest]
        public IEnumerator BladeRotationCanHitWithoutTranslation()
        {
            Vector2 origin = new(35f, 20f);
            MeleeBlade blade = CreateBlade(origin, 0);
            var collider = blade.GetComponent<BoxCollider2D>();
            collider.size = new Vector2(1f, 0.12f);
            collider.offset = new Vector2(0.6f, 0f);
            Rigidbody2D body = blade.GetComponent<Rigidbody2D>();
            body.centerOfMass = Vector2.zero;
            body.angularVelocity = 330f;
            Hurtbox target = CreateTarget(origin + new Vector2(1f, 0.25f), HitRegion.Head);
            HitResult result = default;
            target.Owner.Hit += hit => result = hit;
            yield return Ticks(7);
            Assert.That(result.Speed, Is.GreaterThanOrEqualTo(Combatant.MinimumHitSpeed));
            Assert.That(target.Owner.Health, Is.LessThan(100f));
        }

        [UnityTest]
        public IEnumerator CooldownRejectsRecontactAndAllowsHitAfterExpiry()
        {
            Vector2 origin = new(44f, 20f);
            MeleeBlade blade = CreateBlade(origin, 0);
            Rigidbody2D sword = blade.GetComponent<Rigidbody2D>();
            Hurtbox target = CreateTarget(origin + Vector2.right * 0.45f, HitRegion.Torso);
            int hits = 0;
            target.Owner.Hit += _ => hits++;
            sword.linearVelocity = Vector2.right * 5f;
            yield return Ticks(3);
            Assert.That(hits, Is.EqualTo(1));

            yield return Recontact(sword, target.Body, origin);
            Assert.That(hits, Is.EqualTo(1), "快速分离后的重撞仍然受同源冷却约束");
            yield return Ticks(10);
            yield return Recontact(sword, target.Body, origin);
            Assert.That(hits, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator FastestOfTwoBodyContactsWinsThePhysicsStep()
        {
            Vector2 origin = new(38f, 20f);
            MeleeBlade blade = CreateBlade(origin, 0);
            Rigidbody2D sword = blade.GetComponent<Rigidbody2D>();
            sword.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            blade.GetComponent<BoxCollider2D>().size = new Vector2(0.4f, 0.9f);
            Hurtbox torso = CreateTarget(origin + new Vector2(0.44f, -0.24f), HitRegion.Torso);
            Hurtbox head = CreateTarget(origin + new Vector2(0.49f, 0.24f), HitRegion.Head, torso.Owner);
            torso.Body.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            head.Body.collisionDetectionMode = CollisionDetectionMode2D.Discrete;

            var hits = new List<HitResult>();
            torso.Owner.Hit += hits.Add;
            head.Body.linearVelocity = Vector2.left * 2f;
            sword.linearVelocity = Vector2.right * 5f;
            yield return Ticks(3);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Region, Is.EqualTo(HitRegion.Head));
            Assert.That(hits[0].Speed, Is.GreaterThan(6f));
        }

        [UnityTest]
        public IEnumerator SustainedContactBurnsPeriodicallyOnlyForBurnWeapons()
        {
            // 光剑：高速砍中并持续抵住，按配置间隔周期性灼烧扣血，不会每帧刷屏。
            Vector2 origin = new(39f, 24f);
            MeleeBlade lightBlade = CreateBlade(origin, 0);
            Rigidbody2D sword = lightBlade.GetComponent<Rigidbody2D>();
            Hurtbox target = CreateTarget(origin + Vector2.right * 0.45f, HitRegion.Torso);
            target.Body.bodyType = RigidbodyType2D.Kinematic;
            var hits = new List<HitResult>();
            target.Owner.Hit += hits.Add;
            sword.linearVelocity = Vector2.right * 5f;
            yield return Ticks(3);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Sustained, Is.False);
            for (int i = 0; i < 24; i++)
            {
                sword.linearVelocity = Vector2.right * 5f;
                yield return Ticks(1);
                Assert.That(sword.IsTouching(target.GetComponent<Collider2D>()), Is.True);
            }
            Assert.That(hits.Count, Is.InRange(2, 4));
            Assert.That(hits[1].Sustained, Is.True);
            Assert.That(hits[1].Damage, Is.EqualTo(lightBlade.Config.SustainedContactDamage).Within(0.05f));

            // 非灼烧武器（默认 sustainedContactDamage = 0）：持续贴住不会再次扣血。
            Vector2 plainOrigin = new(39f, 28f);
            MeleeBlade plainBlade = CreateBlade(plainOrigin, 0);
            WeaponConfig plainConfig = ScriptableObject.CreateInstance<WeaponConfig>();
            plainBlade.Configure(plainBlade.transform.parent.GetComponent<Combatant>(), plainConfig);
            Rigidbody2D plainBody = plainBlade.GetComponent<Rigidbody2D>();
            Hurtbox plainTarget = CreateTarget(plainOrigin + Vector2.right * 0.45f, HitRegion.Torso);
            plainTarget.Body.bodyType = RigidbodyType2D.Kinematic;
            int plainHits = 0;
            plainTarget.Owner.Hit += _ => plainHits++;
            plainBody.linearVelocity = Vector2.right * 5f;
            yield return Ticks(3);
            Assert.That(plainHits, Is.EqualTo(1));
            for (int i = 0; i < 20; i++)
            {
                plainBody.linearVelocity = Vector2.right * 5f;
                yield return Ticks(1);
                Assert.That(plainBody.IsTouching(plainTarget.GetComponent<Collider2D>()), Is.True);
            }
            Assert.That(plainHits, Is.EqualTo(1));
            Object.Destroy(plainConfig);
        }

        [UnityTest]
        public IEnumerator BreakingContactRestartsTheBurnTimer()
        {
            Vector2 origin = new(42f, 24f);
            MeleeBlade blade = CreateBlade(origin, 0);
            Rigidbody2D sword = blade.GetComponent<Rigidbody2D>();
            Hurtbox target = CreateTarget(origin + Vector2.right * 0.45f, HitRegion.Torso);
            target.Body.bodyType = RigidbodyType2D.Kinematic;
            var hits = new List<HitResult>();
            target.Owner.Hit += hits.Add;

            sword.linearVelocity = Vector2.right * 5f;
            yield return Ticks(3);
            Assert.That(hits.Count, Is.EqualTo(1));
            for (int i = 0; i < 6; i++)
            {
                sword.linearVelocity = Vector2.right;
                yield return Ticks(1);
            }
            Assert.That(hits.Count, Is.EqualTo(1));

            sword.position = origin - Vector2.right * 2f;
            sword.linearVelocity = Vector2.zero;
            yield return Ticks(2);
            Assert.That(sword.IsTouching(target.GetComponent<Collider2D>()), Is.False);

            sword.position = origin + Vector2.right * 0.05f;
            for (int i = 0; i < 7; i++)
            {
                sword.linearVelocity = Vector2.right;
                yield return Ticks(1);
            }
            Assert.That(sword.IsTouching(target.GetComponent<Collider2D>()), Is.True);
            Assert.That(hits.Count, Is.EqualTo(1), "分离前的接触时长不能带到重接触");

            for (int i = 0; i < 7; i++)
            {
                sword.linearVelocity = Vector2.right;
                yield return Ticks(1);
            }
            Assert.That(hits.Count, Is.EqualTo(2));
            Assert.That(hits[1].Sustained, Is.True);
        }

        [UnityTest]
        public IEnumerator WeaponClashRecoilsWithoutDamage()
        {
            Vector2 origin = new(48f, 22f);
            MeleeBlade one = CreateBlade(origin, 0);
            MeleeBlade two = CreateBlade(origin + Vector2.right * 0.8f, 1);
            Rigidbody2D first = one.GetComponent<Rigidbody2D>();
            Rigidbody2D second = two.GetComponent<Rigidbody2D>();
            int clashes = 0;
            one.Clashed += _ => clashes++;
            two.Clashed += _ => clashes++;
            first.linearVelocity = Vector2.right * 5f;
            second.linearVelocity = Vector2.left * 5f;
            yield return Ticks(8);
            Assert.That(clashes, Is.EqualTo(2));
            Assert.That(first.linearVelocityX, Is.LessThan(-0.5f));
            Assert.That(second.linearVelocityX, Is.GreaterThan(0.5f));
            foreach (Combatant owner in new[] { one.transform.parent.GetComponent<Combatant>(), two.transform.parent.GetComponent<Combatant>() })
                Assert.That(owner.Health, Is.EqualTo(100f));
        }

        [UnityTest]
        public IEnumerator LethalHitsDisableSupportAndResetRestoresFighter()
        {
            var secondInput = new TestInput();
            _lab.SetInputSources(null, secondInput);
            RagdollController fighter = _lab.PlayerTwo;
            Vector2 origin = new(52f, 24f);
            Rigidbody2D sword = CreateBlade(origin, 0).GetComponent<Rigidbody2D>();
            Hurtbox target = CreateTarget(origin + Vector2.right * 0.45f, HitRegion.Head, fighter.Fighter);
            int eliminations = 0;
            fighter.Fighter.Eliminated += () => eliminations++;

            for (int i = 0; i < 4; i++)
            {
                yield return Recontact(sword, target.Body, origin);
                yield return Ticks(9);
            }
            Assert.That(fighter.Fighter.Health, Is.Zero);
            Assert.That(eliminations, Is.EqualTo(1));
            Assert.That(fighter.Fighter.MuscleStrength, Is.Zero);

            secondInput.Push(PlayerInputEdge.BeginGuard);
            secondInput.Push(PlayerInputEdge.ReleaseCharge);
            fighter.Torso.AddForce(Vector2.right * 6f, ForceMode2D.Impulse);
            fighter.Torso.AddTorque(1.8f, ForceMode2D.Impulse);
            yield return Ticks(100);
            Assert.That(fighter.Fighter.IsGuarding, Is.False);
            Assert.That(fighter.Torso.position.y, Is.LessThan(0.8f));

            _lab.ResetFighters();
            Assert.That(fighter.Fighter.Health, Is.EqualTo(100f));
            Assert.That(fighter.Torso.linearVelocity, Is.EqualTo(Vector2.zero));
            yield return Ticks(14);
            Assert.That(fighter.IsGrounded, Is.True);
            Assert.That(fighter.Torso.position.x, Is.EqualTo(fighter.transform.position.x).Within(0.25f));
        }

        private IEnumerator CheckHit(Vector2 origin, HitRegion region, float speed, bool guard, float expectedDamage,
                                     System.Action<float> captureKnockback = null)
        {
            MeleeBlade blade = CreateBlade(origin, 0);
            Hurtbox target = CreateTarget(origin + Vector2.right * 0.46f, region);
            if (guard)
                target.Owner.OpenGuard(0.5f);
            int hitCount = 0;
            HitResult result = default;
            target.Owner.Hit += hit => { hitCount++; result = hit; };
            blade.GetComponent<Rigidbody2D>().linearVelocity = Vector2.right * speed;
            yield return Ticks(10);
            Assert.That(target.Owner.Health, Is.EqualTo(100f - expectedDamage).Within(0.05f), $"{region} @ {speed} m/s");
            Assert.That(hitCount, Is.EqualTo(expectedDamage > 0f ? 1 : 0));
            if (hitCount > 0)
            {
                Assert.That(result.Region, Is.EqualTo(region));
                Assert.That(result.Guarded, Is.EqualTo(guard));
                Assert.That(target.Body.linearVelocityX, Is.GreaterThan(0f));
                captureKnockback?.Invoke(target.Body.linearVelocityX);
            }
        }

        private static IEnumerator Recontact(Rigidbody2D sword, Rigidbody2D target, Vector2 origin)
        {
            target.position = origin + Vector2.right * 0.45f;
            target.linearVelocity = Vector2.zero;
            sword.position = origin - Vector2.right * 2f;
            sword.linearVelocity = Vector2.zero;
            yield return Ticks(1);
            sword.position = origin;
            sword.linearVelocity = Vector2.right * 5f;
            yield return Ticks(3);
        }

        private MeleeBlade CreateBlade(Vector2 position, int slot)
        {
            var host = new GameObject("Probe attacker");
            _probes.Add(host);
            Combatant attacker = host.AddComponent<Combatant>();
            Rigidbody2D body = ProbeBody(position, slot == 0 ? "P1_Weapon" : "P2_Weapon");
            body.transform.SetParent(host.transform);
            var blade = body.gameObject.AddComponent<MeleeBlade>();
            blade.Configure(attacker, _lab.PlayerOne.Blade.Config);
            return blade;
        }

        private Hurtbox CreateTarget(Vector2 position, HitRegion region, Combatant owner = null)
        {
            var host = new GameObject("Probe target");
            _probes.Add(host);
            Combatant target = owner != null ? owner : host.AddComponent<Combatant>();
            Rigidbody2D body = ProbeBody(position, "P2_Body");
            body.transform.SetParent(host.transform);
            var hurtbox = body.gameObject.AddComponent<Hurtbox>();
            hurtbox.Configure(target, region);
            return hurtbox;
        }

        private static Rigidbody2D ProbeBody(Vector2 position, string layer)
        {
            var probe = new GameObject("Contact probe") { layer = LayerMask.NameToLayer(layer) };
            probe.transform.position = position;
            probe.AddComponent<BoxCollider2D>().size = new Vector2(0.4f, 0.4f);
            var body = probe.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            return body;
        }

        private static IEnumerator Ticks(int count)
        {
            var wait = new WaitForFixedUpdate();
            for (int i = 0; i < count; i++)
                yield return wait;
        }

        private sealed class TestInput : IPlayerInput
        {
            private readonly Queue<PlayerInputEdge> _edges = new();
            public float Movement { get; set; }
            public Vector2 AimDirection { get; set; }
            public void Push(PlayerInputEdge edge) => _edges.Enqueue(edge);
            public bool TryDequeue(out PlayerInputEdge edge) => _edges.TryDequeue(out edge);
        }
    }
}
