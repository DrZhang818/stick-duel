using StickDuel.Combat;
using StickDuel.Core;
using StickDuel.Map;
using UnityEngine;

namespace StickDuel.UI
{
    internal sealed class CombatFeedback
    {
        private struct Spark
        {
            public SpriteRenderer Sprite;
            public Vector2 Speed;
            public float Life;
            public float Duration;
            public Color Tint;
        }

        private readonly (Vector2 point, string label, Color color, float time)[] _numbers =
            new (Vector2, string, Color, float)[8];
        private int _numberIndex;
        private readonly Spark[] _sparks = new Spark[96];
        private int _cursor;
        private readonly BattleSession _game;
        private readonly ArenaView _art;
        private readonly DuelAudio _sound;
        private readonly float[] _flash = new float[2];
        private readonly SpriteRenderer[][] _skins = new SpriteRenderer[2][];
        private readonly Color[][] _tints = new Color[2][];
        private readonly bool[] _swinging = new bool[2];
        private readonly Vector2[] _lastTip = new Vector2[2];
        private float _shake;

        public CombatFeedback(BattleSession game, ArenaView art, DuelAudio sound)
        {
            _game = game;
            _art = art;
            _sound = sound;
            for (int i = 0; i < _sparks.Length; ++i)
            {
                var sprite = art.Shape(game.transform, 0, 0, 1, 1, Color.white, 12);
                sprite.enabled = false;
                _sparks[i].Sprite = sprite;
            }
        }

        public void Clear()
        {
            _shake = 0;
            System.Array.Clear(_numbers, 0, _numbers.Length);
            for (int i = 0; i < _sparks.Length; ++i)
            {
                _sparks[i].Life = 0;
                _sparks[i].Sprite.enabled = false;
            }
        }

        public void Bind()
        {
            Clear();
            BindPlayer(0);
            BindPlayer(1);
            // 双方都收到拼刀事件，只订阅一次。
            _game.Players[0].Blade.Clashed += point => Burst(point, ArenaView.Gold, Cue.Clash, 21);
            foreach (var pad in _game.Arena.GetComponentsInChildren<BouncePad>())
                pad.Launched += point => Burst(point, ArenaView.Gold, Cue.Bounce, 12);
        }

        private void BindPlayer(int i)
        {
            var player = _game.Players[i];
            var action = _game.Actions[i];
            _flash[i] = 0;
            _swinging[i] = false;
            _lastTip[i] = Tip(i);
            _skins[i] = player.GetComponentsInChildren<SpriteRenderer>();
            _tints[i] = System.Array.ConvertAll(_skins[i], s => s.color);
            player.Fighter.Hit += hit =>
            {
                _flash[i] = 0.13f;
                Color color = hit.Guarded ? ArenaView.Blue : hit.Sustained ? ArenaView.Gold : Color.white;
                string prefix = hit.Guarded ? "格挡 " : hit.Sustained ? "灼烧 " : hit.Region == HitRegion.Head ? "头部 " : "";
                _numbers[_numberIndex++ % _numbers.Length] = (hit.Point, $"{prefix}-{hit.Damage:F1}", color, Time.time);
                Burst(hit.Point, color, hit.Guarded ? Cue.Guard : Cue.Hit, hit.Sustained ? 5 : 14);
            };
            player.Fighter.GuardStarted += () => Ring(player.Torso.position, 0.72f, ArenaView.Blue, Cue.Guard);
            action.Activated += () =>
            {
                switch (action.Config.Skill.Kind)
                {
                    case WeaponSkillKind.DashSlash:
                        Burst(player.Torso.position, ArenaView.Blue, Cue.Dash, 22);
                        break;
                    case WeaponSkillKind.GroundShockwave:
                        Ring(player.BladeBody.worldCenterOfMass, action.Config.Skill.ShockwaveRadius, ArenaView.Gold, Cue.Wave);
                        _shake = 0.13f;
                        break;
                    case WeaponSkillKind.BurstShot:
                        Ring(player.BladeBody.position, 0.42f, Color.cyan, Cue.Select);
                        break;
                }
            };
            action.Fired += arrow =>
            {
                _art.Shape(arrow.transform, -0.21f, 0, 0.53f, 0.085f, Color.cyan, 8);
                _art.Shape(arrow.transform, -0.23f, 0, 0.54f, 0.032f, Color.white, 9);
                _art.Shape(arrow.transform, 0, 0, 0.13f, 0.13f, Color.white, 9, 45);
                _sound.Play(Cue.Arrow);
            };
        }

        private void Emit(Vector2 point, Vector2 speed, Color tint, float length, float width, float life, float angle)
        {
            ref Spark fx = ref _sparks[_cursor];
            _cursor = (_cursor + 1) % _sparks.Length;
            fx.Speed = speed;
            fx.Tint = tint;
            fx.Life = fx.Duration = life;
            fx.Sprite.enabled = true;
            fx.Sprite.color = tint;
            fx.Sprite.transform.SetPositionAndRotation(point, Quaternion.Euler(0, 0, angle));
            fx.Sprite.transform.localScale = new Vector3(length, width, 1);
        }

        private void Burst(Vector2 point, Color color, Cue cue, int count)
        {
            _sound.Play(cue);
            if (count >= 12)
                _shake = 0.075f;
            for (int n = 0; n < count; ++n)
            {
                float angle = n * 137.51f;
                Vector2 dir = Quaternion.Euler(0, 0, angle) * Vector2.right;
                Emit(point, dir * (2.2f + n % 6), n % 3 == 0 ? Color.white : color,
                     0.12f + n % 4 * 0.06f, 0.047f, 0.14f + n % 4 * 0.05f, angle);
            }
        }

        private void Ring(Vector2 point, float radius, Color color, Cue cue)
        {
            _sound.Play(cue);
            for (int n = 0; n < 36; ++n)
            {
                float angle = n * 10;
                Vector2 dir = Quaternion.Euler(0, 0, angle) * Vector2.right;
                Emit(point + dir * radius * 0.4f, dir * radius * 2, color, radius * 0.11f, 0.053f, 0.30f, angle + 90);
            }
        }

        private Vector2 Tip(int index)
        {
            MeleeBlade blade = _game.Players[index].Blade;
            return blade.transform.TransformPoint(blade.Config.HitboxCenter + Vector2.right * blade.Config.HitboxSize.x / 2);
        }

        public void DrawHits(GUIStyle style)
        {
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = Mathf.Max(14, Screen.height / 29);
            foreach (var (point, label, color, time) in _numbers)
            {
                float age = Time.time - time;
                if (label == null || age > 0.68f)
                    continue;
                Vector3 p = Camera.main.WorldToScreenPoint(point + Vector2.up * (0.32f + age * 1.8f));
                Rect rect = new(p.x - style.fontSize * 4, Screen.height - p.y - style.fontSize,
                                style.fontSize * 8, style.fontSize * 2);
                style.normal.textColor = ArenaView.Ink;
                GUI.Label(rect, label, style);
                rect.y -= 2;
                style.normal.textColor = color;
                GUI.Label(rect, label, style);
            }
        }

        public void Tick()
        {
            float dt = Time.deltaTime;
            _shake = Mathf.MoveTowards(_shake, 0, 0.68f * dt);
            _art.Follow(_game, _shake);
            for (int n = 0; n < _sparks.Length; ++n)
            {
                ref Spark fx = ref _sparks[n];
                if (fx.Life <= 0)
                    continue;
                fx.Life -= dt;
                fx.Sprite.enabled = fx.Life > 0;
                fx.Sprite.transform.position += (Vector3)(fx.Speed * dt);
                Color tint = fx.Tint;
                tint.a *= Mathf.Clamp01(fx.Life / fx.Duration);
                fx.Sprite.color = tint;
            }
            for (int i = 0; i < 2; ++i)
            {
                var player = _game.Players[i];
                if (_flash[i] > 0)
                {
                    _flash[i] = Mathf.Max(0, _flash[i] - dt);
                    for (int n = 0; n < _skins[i].Length; ++n)
                        _skins[i][n].color = Color.Lerp(_tints[i][n], Color.white, _flash[i] / 0.13f);
                }
                Vector2 tip = Tip(i);
                Vector2 delta = tip - _lastTip[i];
                bool fast = Mathf.Abs(player.BladeBody.angularVelocity) > 300 && player.Fighter.IsAlive &&
                            _game.Phase == BattlePhase.Fighting && player.Blade.Config.Kind == WeaponKind.Melee;
                if (fast && !_swinging[i])
                    _sound.Play(Cue.Swing);
                if (fast && delta.sqrMagnitude > 0.0001f)
                    Emit(tip - delta / 2, Vector2.zero, i == 0 ? ArenaView.Blue : ArenaView.Red,
                         delta.magnitude + 0.04f, 0.085f, 0.12f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                _lastTip[i] = tip;
                _swinging[i] = fast;
            }
        }
    }
}
