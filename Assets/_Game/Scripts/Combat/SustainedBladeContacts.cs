using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StickDuel.Combat
{
    internal sealed class SustainedBladeContacts
    {
        private readonly Dictionary<Combatant, Contact> _samples = new();
        private readonly Dictionary<Combatant, float> _durations = new();
        private readonly List<Combatant> _ended = new();
        private readonly Func<Combatant, bool> _hasImpact;

        private readonly struct Contact
        {
            public readonly Hurtbox Part;
            public readonly Vector2 Point;
            public readonly Vector2 PushDirection;

            public Contact(Hurtbox part, Vector2 point, Vector2 pushDirection)
            {
                Part = part;
                Point = point;
                PushDirection = pushDirection;
            }
        }

        public SustainedBladeContacts(Func<Combatant, bool> hasImpact)
        {
            _hasImpact = hasImpact;
        }

        public void Record(Hurtbox part, Vector2 point, Vector2 pushDirection)
        {
            // 同一目标一物理步只保留一个部位，按战斗层已有的部位倍率排序。
            if (_samples.TryGetValue(part.Owner, out Contact existing) &&
                Combatant.PartMultiplier(existing.Part.Region) >= Combatant.PartMultiplier(part.Region))
                return;

            _samples[part.Owner] = new Contact(part, point, pushDirection);
        }

        public void Restart(Combatant target)
        {
            _durations[target] = 0f;
        }

        public void Resolve(Object source, WeaponConfig config, double physicsTime, float dt)
        {
            if (config == null || !config.HasSustainedContactDamage)
            {
                Clear();
                return;
            }

            _ended.Clear();
            foreach (Combatant target in _durations.Keys)
            {
                if (target == null || !target.IsAlive || !_samples.ContainsKey(target))
                    _ended.Add(target);
            }
            foreach (Combatant target in _ended)
                _durations.Remove(target);

            float interval = config.SustainedContactInterval;
            foreach (KeyValuePair<Combatant, Contact> entry in _samples)
            {
                Combatant target = entry.Key;
                // 冲击候选优先，持续接触等下一物理步再计时。
                if (_hasImpact(target))
                    continue;

                Contact sample = entry.Value;
                float duration = (_durations.TryGetValue(target, out float previous) ? previous : 0f) + dt;
                if (duration + 0.000001f >= interval)
                {
                    bool applied = target.ReceiveSustainedHit(
                        source, config, sample.Part, sample.Point, sample.PushDirection, physicsTime);
                    _durations[target] = applied ? 0f : interval;
                }
                else
                {
                    _durations[target] = duration;
                }
            }
            _samples.Clear();
        }

        public void Clear()
        {
            _samples.Clear();
            _durations.Clear();
            _ended.Clear();
        }
    }
}
