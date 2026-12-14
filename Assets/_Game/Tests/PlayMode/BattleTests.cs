using System.Collections;
using System.Linq;
using NUnit.Framework;
using StickDuel.Combat;
using StickDuel.Core;
using StickDuel.Input;
using StickDuel.Map;
using StickDuel.Ragdoll;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StickDuel.Tests
{
    public sealed class BattleTests
    {
        [UnityTest]
        public IEnumerator BattleOpensWithLoadoutAndKeepsTheLabAvailable()
        {
            Assert.That(Application.CanStreamedLevelBeLoaded("Battle"), Is.True);
            Assert.That(Application.CanStreamedLevelBeLoaded("M1PhysicsLab"), Is.True);
            yield return SceneManager.LoadSceneAsync("Battle");
            yield return null;
            Assert.That(Camera.main, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<Rigidbody2D>(FindObjectsSortMode.None), Is.Empty);
            var font = System.Array.Find(Resources.FindObjectsOfTypeAll<Font>(), f => f.name == "DuelUI");
            Assert.That(font, Is.Not.Null);
            foreach (char ch in "选择竞技场光剑重锤能量弓蓝方胜利")
                Assert.That(font.HasCharacter(ch), Is.True, ch.ToString());
        }

        private BattleSession _session;
        private RagdollController _one;
        private RagdollController _two;
        private float _speed;

        [SetUp]
        public void SpeedUp()
        {
            _speed = Time.timeScale;
            Time.timeScale = 4;
        }

        [TearDown]
        public void RestoreClock() => Time.timeScale = _speed;

        private IEnumerator Play(string map, int first, int second)
        {
            yield return SceneManager.LoadSceneAsync("Battle");
            yield return null;
            _session = Object.FindFirstObjectByType<BattleSession>();
            _session.StartMatch(map, first, second, true);
            yield return Ticks(165);
            var fighters = Object.FindObjectsByType<RagdollController>(FindObjectsSortMode.None);
            Assert.That(fighters.Length, Is.EqualTo(2));
            _one = fighters[0].Torso.position.x < fighters[1].Torso.position.x ? fighters[0] : fighters[1];
            _two = _one == fighters[0] ? fighters[1] : fighters[0];
            Assert.That(_one.IsGrounded && _two.IsGrounded, Is.True);
            Assert.That(_one.Fighter.IsAlive && _two.Fighter.IsAlive, Is.True);
        }

        private static IEnumerator Ticks(int n)
        {
            for (int i = 0; i < n; ++i)
                yield return new WaitForFixedUpdate();
        }

        private sealed class FixedInput : IPlayerInput
        {
            public float Movement { get; set; }
            public Vector2 AimDirection { get; set; } = Vector2.right;

            public bool TryDequeue(out PlayerInputEdge edge)
            {
                edge = default;
                return false;
            }
        }

        [UnityTest]
        public IEnumerator WeaponMassDoesNotChangeAirAcceleration()
        {
            yield return SceneManager.LoadSceneAsync("Battle");
            _session = Object.FindFirstObjectByType<BattleSession>();
            _session.StartMatch("classic_cliff", 0, 1, true);
            foreach (var player in _session.Players)
                player.InputSource = new FixedInput { Movement = 1f };

            // 出生后第一步尚未接地，用质心速度排除关节内力和脚底摩擦的影响。
            yield return new WaitForFixedUpdate();
            float Speed(RagdollController player)
            {
                var parts = player.GetComponentsInChildren<Rigidbody2D>();
                return parts.Sum(p => p.mass * p.linearVelocityX) / parts.Sum(p => p.mass);
            }
            float light = Speed(_session.Players[0]);
            Assert.That(light, Is.GreaterThan(0f));
            Assert.That(Speed(_session.Players[1]), Is.EqualTo(light).Within(0.002f));
        }

        [UnityTest]
        public IEnumerator BridgeIsAnchoredAndLavaRisesAfterDelay()
        {
            yield return Play("lava_bridge", 0, 0);
            var pieces = _session.Arena.Pieces;
            var bridge = _session.Arena.Data.Elements.Single(e => e.Type == "RopeBridge");
            var planks = pieces.Where(p => p.data == bridge).Select(p => p.box).ToArray();
            Assert.That(planks.Length, Is.EqualTo(bridge.Segments));
            Assert.That(planks.Sum(p => p.GetComponents<HingeJoint2D>().Length), Is.EqualTo(bridge.Segments + 1));
            var lava = pieces.Single(p => p.data.Type == "RisingLava").box;
            Assert.That(lava.bounds.max.y, Is.EqualTo(-9).Within(0.01f));
            yield return Ticks(550);
            Assert.That(lava.bounds.max.y, Is.InRange(-8.9f, -8.6f));
            float anchorX = planks[0].transform.TransformPoint(-planks[0].size.x / 2, 0, 0).x;
            Assert.That(anchorX, Is.EqualTo(bridge.StartX).Within(0.08f));
            Assert.That(planks[planks.Length / 2].transform.position.y, Is.InRange(-1.4f, 0.2f));
            Move(_one, new Vector2(0, -9));
            yield return Ticks(2);
            Assert.That(_session.Winner, Is.EqualTo(1));
            Assert.That(_session.Scores[1], Is.EqualTo(1));
            yield return Ticks(105);
            Assert.That(_session.Round, Is.EqualTo(2));
            var newLava = _session.Arena.Pieces.Single(p => p.data.Type == "RisingLava").box;
            Assert.That(newLava.bounds.max.y, Is.EqualTo(-9).Within(0.01f));
            Assert.That(_session.Scores[1], Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator WorkshopMovesAndLaunchesFighters()
        {
            yield return Play("bounce_arena", 1, 2);
            Assert.That(_one.Blade.Config.Skill.Kind, Is.EqualTo(WeaponSkillKind.GroundShockwave));
            Assert.That(_two.Blade.Config.Skill.Kind, Is.EqualTo(WeaponSkillKind.BurstShot));
            var platform = _session.Arena.Pieces[4].box;
            float x = platform.transform.position.x;
            yield return Ticks(12);
            Assert.That(platform.transform.position.x, Is.GreaterThan(x + 0.35f));
            Move(_one, new Vector2(-5.1f, 2.25f));
            float peak = 0;
            int launches = 0;
            _session.Arena.Pieces[2].box.GetComponent<BouncePad>().Launched += _ => launches++;
            // 从移到垫子上方开始计时，留出落垫和上升至最高点的时间。
            for (int i = 0; i < 80; ++i)
            {
                yield return new WaitForFixedUpdate();
                peak = Mathf.Max(peak, _one.Torso.position.y);
            }
            Debug.Log($"Workshop peak {peak}, launches {launches}");
            Assert.That(launches, Is.EqualTo(1));
            Assert.That(peak, Is.GreaterThan(6.5f));
        }

        [UnityTest]
        public IEnumerator CliffSupportsCombatAndRestart()
        {
            yield return Play("classic_cliff", 0, 1);
            Assert.That(_one.Torso.position.x, Is.EqualTo(-4).Within(0.7f));
            Assert.That(_two.BladeBody.mass, Is.EqualTo(1.6f).Within(0.01f));
            Assert.That(_session.Arena.Pieces[1].box.transform.eulerAngles.z, Is.EqualTo(348).Within(0.01f));
            Move(_one, new Vector2(0, -11));
            Move(_two, new Vector2(3, -11));
            yield return Ticks(2);
            Assert.That(_session.Phase, Is.EqualTo(BattlePhase.Result));
            Assert.That(_session.Winner, Is.EqualTo(-1));
            Assert.That(_session.Scores, Is.EqualTo(new[] { 0, 0 }));
            _session.ReturnToLoadout();
            Assert.That(_session.Arena, Is.Null);
            Assert.That(_session.Phase, Is.EqualTo(BattlePhase.Loadout));
        }

        [UnityTest]
        public IEnumerator DashUsesPhysicalDirectionAndConsumesDoubleTapOnce()
        {
            yield return Play("classic_cliff", 0, 0);
            var action = _session.Actions[0];
            int count = 0;
            action.Activated += () => count++;
            Vector2 origin = _one.Torso.position;
            Vector2 forward = _one.Blade.transform.right;
            var sticks = _session.Sticks;
            for (int i = 0; i < 4; ++i)
            {
                sticks.Press(41, sticks.RightCenter, i * 0.07f);
                sticks.Release(41, sticks.RightCenter, i * 0.07f + 0.04f);
            }
            yield return Ticks(12);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(action.Cooldown, Is.InRange(4.7f, 4.9f));
            float travel = Vector2.Dot(_one.Torso.position - origin, forward);
            Debug.Log($"Dash travel {travel}");
            Assert.That(travel, Is.InRange(0.65f, 3.5f));
        }

        [UnityTest]
        public IEnumerator ShockwaveOnlyLaunchesNearbyOpponent()
        {
            yield return Play("classic_cliff", 1, 1);
            _session.Actions[0].Request();
            yield return Ticks(3);
            Assert.That(_two.Torso.position.x, Is.EqualTo(4).Within(0.6f));
            Vector2 source = _two.BladeBody.worldCenterOfMass;
            Move(_one, source - new Vector2(1.95f, 0.15f));
            float x = _one.Torso.position.x;
            _session.Actions[1].Request();
            yield return Ticks(10);
            Debug.Log($"Shockwave travel {x - _one.Torso.position.x}");
            Assert.That(x - _one.Torso.position.x, Is.GreaterThan(0.5f));
            Assert.That(_session.Actions[1].Cooldown, Is.InRange(5.7f, 5.9f));
        }

        [UnityTest]
        public IEnumerator BowChargesFiresAndClearsProjectilesOnReset()
        {
            yield return Play("classic_cliff", 2, 2);
            int shots = 0;
            EnergyArrow first = null;
            _session.Actions[0].Fired += arrow => { if (++shots == 1) first = arrow; };
            _session.Actions[0].Request();
            _session.Actions[0].Request();
            yield return Ticks(10);
            Assert.That(shots, Is.Zero);
            yield return Ticks(6);
            Assert.That(shots, Is.EqualTo(1));
            var body = first.GetComponent<Rigidbody2D>();
            Assert.That(Physics2D.GetIgnoreCollision(first.GetComponent<Collider2D>(), _one.Torso.GetComponent<Collider2D>()), Is.True);
            float vy = body.linearVelocityY;
            yield return Ticks(12);
            Assert.That(body.linearVelocityY, Is.LessThan(vy));
            Assert.That(shots, Is.EqualTo(3));
            Assert.That(_one.Fighter.Health, Is.EqualTo(100));
            _session.RestartRound();
            yield return null;
            Assert.That(Object.FindObjectsByType<EnergyArrow>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(_session.Actions[0].Cooldown, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ArrowHitsTheOpponentThroughPhysics()
        {
            yield return Play("classic_cliff", 2, 2);
            // 让对手抬高手臂，避免持械姿势变化使武器先于身体挡下箭矢。
            _two.InputSource = new FixedInput { AimDirection = Vector2.up };
            yield return Ticks(100);
            Assert.That(_two.BladeBody.position.y, Is.GreaterThan(_two.Torso.position.y));
            Move(_two, new Vector2(1.25f, 1.2f));
            int hits = 0;
            _two.Fighter.Hit += hit => { if (hit.Speed > 8) ++hits; };
            _session.Actions[0].Request();
            yield return Ticks(70);
            Debug.Log($"Arrow hits {hits}, HP {_two.Fighter.Health}, angle {_one.BladeBody.rotation}");
            Assert.That(hits, Is.GreaterThan(0));
            Assert.That(_one.Fighter.Health, Is.EqualTo(100));
            Assert.That(_two.Fighter.Health, Is.LessThan(100));
        }

        [UnityTest]
        public IEnumerator CameraFollowsBothPlayersAndSkillHasAudio()
        {
            yield return Play("classic_cliff", 0, 0);
            var camera = Camera.main;
            float initial = camera.orthographicSize;
            Move(_one, new Vector2(-8.3f, 3.1f));
            Move(_two, new Vector2(8.3f, 3.1f));
            yield return new WaitForSeconds(0.35f);
            Assert.That(camera.orthographicSize, Is.GreaterThan(initial));
            foreach (var player in _session.Players)
                Assert.That(camera.WorldToViewportPoint(player.Torso.position).x, Is.InRange(0.03f, 0.97f));
            _session.Actions[0].Request();
            Assert.That(_session.GetComponent<AudioSource>().isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator ResultStopsUnfinishedBurstAndNewMatchResetsScores()
        {
            yield return Play("classic_cliff", 2, 1);
            _session.Actions[0].Request();
            yield return Ticks(15);
            Assert.That(Object.FindFirstObjectByType<EnergyArrow>(), Is.Not.Null);
            _one.Fighter.Eliminate();
            yield return Ticks(3);
            Assert.That(_session.Scores, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(Object.FindFirstObjectByType<EnergyArrow>(), Is.Null);
            _session.ReturnToLoadout();
            _session.StartMatch("bounce_arena", 0, 2, false);
            yield return Ticks(160);
            Assert.That(_session.Scores, Is.EqualTo(new[] { 0, 0 }));
            Assert.That(_session.Round, Is.EqualTo(1));
            Assert.That(_session.Players[1].InputSource, Is.Null);
        }

        [UnityTest]
        public IEnumerator SpawnFeetAreAboveTouchControls()
        {
            yield return Play("lava_bridge", 1, 0);
            var sticks = _session.Sticks;
            float y = Camera.main.WorldToScreenPoint(new Vector3(-7.5f, 0.6f, 0)).y;
            Assert.That(y, Is.GreaterThan(sticks.LeftCenter.Y + sticks.Radius));
        }

        private static void Move(RagdollController player, Vector2 torso)
        {
            Vector2 delta = torso - player.Torso.position;
            foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
            {
                body.position += delta;
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0;
            }
            Physics2D.SyncTransforms();
        }
    }
}
