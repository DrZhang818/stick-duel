using StickDuel.Combat;
using StickDuel.Core;
using StickDuel.Ragdoll;
using UnityEngine;

namespace StickDuel.UI
{
    [RequireComponent(typeof(M1PhysicsLab))]
    public sealed class M1LabHud : MonoBehaviour
    {
        private M1PhysicsLab _lab;
        private string _lastEvent = "Ready";
        private float _flashOneUntil;
        private float _flashTwoUntil;
        private Vector2 _clashPoint;
        private float _clashUntil;
        private float _skillUntil;
        private GUIStyle _text;
        private GUIStyle _centered;

        private void Start()
        {
            _lab = GetComponent<M1PhysicsLab>();
            _lab.PlayerOne.Fighter.Hit += OnPlayerOneHit;
            _lab.PlayerTwo.Fighter.Hit += OnPlayerTwoHit;
            _lab.PlayerOne.Blade.Clashed += OnClash;
            _lab.PlayerOne.SkillRequested += OnPlayerOneSkill;
            _lab.PlayerTwo.SkillRequested += OnPlayerTwoSkill;
            _lab.FightersReset += OnReset;
        }

        private void OnDestroy()
        {
            if (_lab == null)
                return;

            // 场景卸载时角色可能已经销毁，只处理还在场的订阅源。
            if (_lab.PlayerOne != null)
            {
                _lab.PlayerOne.SkillRequested -= OnPlayerOneSkill;
                if (_lab.PlayerOne.Fighter != null)
                    _lab.PlayerOne.Fighter.Hit -= OnPlayerOneHit;
                if (_lab.PlayerOne.Blade != null)
                    _lab.PlayerOne.Blade.Clashed -= OnClash;
            }
            if (_lab.PlayerTwo != null)
            {
                _lab.PlayerTwo.SkillRequested -= OnPlayerTwoSkill;
                if (_lab.PlayerTwo.Fighter != null)
                    _lab.PlayerTwo.Fighter.Hit -= OnPlayerTwoHit;
            }
            _lab.FightersReset -= OnReset;
        }

        private void OnPlayerOneHit(HitResult hit)
        {
            _flashOneUntil = Time.time + 0.18f;
            ShowHit(1, hit);
        }

        private void OnPlayerTwoHit(HitResult hit)
        {
            _flashTwoUntil = Time.time + 0.18f;
            ShowHit(2, hit);
        }

        private void ShowHit(int player, HitResult hit)
        {
            _lastEvent = $"P{player}  {hit.Region}  " +
                         (hit.Sustained ? "Burn" : $"{hit.Speed:F2} m/s") +
                         $"  -{hit.Damage:F1} HP" +
                         (hit.Guarded ? "  (Guard)" : "");
        }

        private void OnClash(Vector2 point)
        {
            _clashPoint = point;
            _clashUntil = Time.time + 0.22f;
            _lastEvent = "Blade clash";
        }

        private void OnPlayerOneSkill()
        {
            _skillUntil = Time.unscaledTime + 0.3f;
            _lastEvent = "P1 skill requested";
        }

        private void OnPlayerTwoSkill() => _lastEvent = "P2 skill requested";

        private void OnReset()
        {
            _flashOneUntil = _flashTwoUntil = _clashUntil = _skillUntil = 0f;
            _lastEvent = "Ready";
        }

        private void OnGUI()
        {
            if (_lab == null || _lab.PlayerOne.Fighter == null || _lab.PlayerTwo.Fighter == null)
                return;

            Color previous = GUI.color;
            Rect safe = Screen.safeArea;
            float top = Screen.height - safe.yMax;
            float bottom = Screen.height - safe.yMin;
            float unit = Mathf.Min(safe.height / 36f, safe.width / 60f);
            _text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            _centered ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            _text.fontSize = _centered.fontSize = Mathf.Max(9, Mathf.RoundToInt(unit));
            GUI.color = Time.time < _flashOneUntil ? new Color(1f, 0.5f, 0.5f) : Color.white;
            GUI.Label(new Rect(safe.x + unit, top + unit, 23 * unit, 2 * unit),
                      FighterStatus("P1", _lab.PlayerOne), _text);
            GUI.color = Time.time < _flashTwoUntil ? new Color(1f, 0.5f, 0.5f) : Color.white;
            GUI.Label(new Rect(safe.xMax - 18 * unit, top + unit, 18 * unit, 2 * unit),
                      FighterStatus("P2", _lab.PlayerTwo), _text);
            GUI.color = Color.white;
            GUI.Label(new Rect(safe.x + unit, top + 3 * unit, 38 * unit, 2 * unit),
                      (_lab.DualControl ? "Dual control" : "Dummy") + "   " + _lastEvent, _text);
            DualStickHud.Draw(_lab.Sticks, _lab.PlayerOne, Time.unscaledTime < _skillUntil);
            if (Application.isMobilePlatform)
            {
                Rect reset = new(safe.center.x - 4 * unit, bottom - 4 * unit, 8 * unit, 3 * unit);
                if (GUI.Button(reset, GUIContent.none))
                    _lab.ResetFighters();
                GUI.Label(reset, "Reset", _centered);
            }
            else
            {
                GUI.Label(new Rect(safe.x, bottom - 4.5f * unit, safe.width, 2 * unit),
                          "A/D move   W/S charge   Tab mode   R reset", _centered);
                GUI.Label(new Rect(safe.x, bottom - 2.7f * unit, safe.width, 2 * unit),
                          _lab.DualControl ? "P2 arrows   IJKL aim   U x2 skill" : "Hold top/bottom to charge   Double-tap the same spot for skill",
                          _centered);
            }
            if (Time.time < _clashUntil)
            {
                Vector3 flash = _lab.ArenaCamera.WorldToScreenPoint(_clashPoint);
                GUI.color = Color.yellow;
                GUI.Label(new Rect(flash.x - 12f, Screen.height - flash.y - 12f, 65f, 27f), "CLASH");
            }
            GUI.color = previous;
        }

        private static string FighterStatus(string name, RagdollController player)
        {
            string action = player.Fighter.IsGuarding ? "Guard" :
                            player.IsCharging ? $"Charge {player.ChargeFraction:P0}" : "";
            return $"{name}   {player.Fighter.Health:F0} HP   {action}";
        }
    }
}
