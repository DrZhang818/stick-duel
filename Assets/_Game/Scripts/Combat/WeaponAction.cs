using System;
using UnityEngine;

namespace StickDuel.Combat
{
    public sealed class WeaponAction : MonoBehaviour
    {
        private Combatant _owner;
        private Combatant _opponent;
        private Rigidbody2D _target;
        private Rigidbody2D _body;
        private Transform _round;
        private Collider2D[] _ownColliders;
        private float _gravity;
        private int _remaining;
        private float _delay;

        public WeaponConfig Config { get; private set; }
        public float Cooldown { get; private set; }
        public bool Charging => _remaining > 0;
        public event Action Activated;
        public event Action<EnergyArrow> Fired;

        public void Equip(MeleeBlade blade, WeaponConfig config, Combatant owner, Rigidbody2D target,
                          Transform round, float gravity)
        {
            _owner = owner;
            _opponent = target.GetComponent<Hurtbox>().Owner;
            _target = target;
            _round = round;
            _gravity = gravity;
            _body = blade.GetComponent<Rigidbody2D>();
            _ownColliders = owner.GetComponentsInChildren<Collider2D>();
            Config = config;
            blade.Configure(owner, config);
            _body.mass = config.Mass;
            var shape = blade.GetComponent<BoxCollider2D>();
            shape.size = config.HitboxSize;
            shape.offset = config.HitboxCenter;
        }

        public void Request()
        {
            if (!_owner.IsAlive || Cooldown > 0 || Charging)
                return;

            WeaponSkillConfig skill = Config.Skill;
            Cooldown = skill.CooldownSeconds;
            switch (skill.Kind)
            {
                case WeaponSkillKind.DashSlash:
                    _owner.Push(transform.right * skill.DashImpulse);
                    break;
                case WeaponSkillKind.GroundShockwave:
                    Vector2 away = _target.position - _body.worldCenterOfMass;
                    if (_opponent.IsAlive && away.magnitude <= skill.ShockwaveRadius)
                    {
                        Vector2 direction = (away.normalized + Vector2.up * 0.8f).normalized;
                        float scale = _opponent.IsGuarding ? Combatant.GuardImpulseScale : 1f;
                        _opponent.Push(direction * (skill.ShockwaveImpulse * scale));
                    }
                    break;
                case WeaponSkillKind.BurstShot:
                    _remaining = skill.BurstCount;
                    _delay = skill.ChargeSeconds;
                    break;
            }
            Activated?.Invoke();
        }

        public void Step(float dt)
        {
            Cooldown = Mathf.Max(0, Cooldown - dt);
            if (!_owner.IsAlive)
                _remaining = 0;
            if (!Charging)
                return;
            _delay -= dt;
            if (_delay > 0.00001f)
                return;

            // 每支箭离弦时采样当前物理朝向，蓄力与连射期间仍可转向。
            WeaponSkillConfig skill = Config.Skill;
            var obj = new GameObject("Energy Arrow") { layer = LayerMask.NameToLayer("Projectile") };
            obj.transform.SetParent(_round, false);
            obj.transform.SetPositionAndRotation(transform.TransformPoint(Config.HitboxCenter), transform.rotation);
            var arrow = obj.AddComponent<EnergyArrow>();
            arrow.Launch(_owner, this, _ownColliders, _gravity);
            Fired?.Invoke(arrow);
            --_remaining;
            _delay += skill.BurstIntervalSeconds;
        }
    }
}
