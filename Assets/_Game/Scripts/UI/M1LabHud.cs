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

        private void Start()
        {
            _lab = GetComponent<M1PhysicsLab>();
            _lab.PlayerOne.Fighter.Hit += OnPlayerOneHit;
            _lab.PlayerTwo.Fighter.Hit += OnPlayerTwoHit;
            _lab.PlayerOne.Blade.Clashed += OnClash;
            _lab.FightersReset += OnReset;
        }

        private void OnDestroy()
        {
            if (_lab == null)
                return;

            // 场景卸载时角色可能已经销毁，只处理还在场的订阅源。
            if (_lab.PlayerOne != null)
            {
                if (_lab.PlayerOne.Fighter != null)
                    _lab.PlayerOne.Fighter.Hit -= OnPlayerOneHit;
                if (_lab.PlayerOne.Blade != null)
                    _lab.PlayerOne.Blade.Clashed -= OnClash;
            }
            if (_lab.PlayerTwo != null && _lab.PlayerTwo.Fighter != null)
                _lab.PlayerTwo.Fighter.Hit -= OnPlayerTwoHit;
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

        private void OnReset()
        {
            _flashOneUntil = _flashTwoUntil = _clashUntil = 0f;
            _lastEvent = "Ready";
        }

        private void OnGUI()
        {
            if (_lab == null || _lab.PlayerOne.Fighter == null || _lab.PlayerTwo.Fighter == null)
                return;

            Color previous = GUI.color;
            int p2X = Mathf.Max(300, Screen.width - 230);
            GUI.color = Time.time < _flashOneUntil ? new Color(1f, 0.5f, 0.5f) : Color.white;
            GUI.Label(new Rect(18, 15, 250, 26), FighterStatus("P1", _lab.PlayerOne));
            GUI.color = Time.time < _flashTwoUntil ? new Color(1f, 0.5f, 0.5f) : Color.white;
            GUI.Label(new Rect(p2X, 15, 230, 26), FighterStatus("P2", _lab.PlayerTwo));
            GUI.color = Color.white;
            GUI.Label(new Rect(18, 44, 510, 26), (_lab.DualControl ? "Dual control" : "Dummy") + "   " + _lastEvent);
            GUI.Label(new Rect(18, Screen.height - 50, 900, 27),
                      "P1 A/D move, W jump, S guard, hold LMB to aim   |   Tab mode   R reset");
            if (_lab.DualControl)
                GUI.Label(new Rect(18, Screen.height - 28, 800, 26),
                          "P2 arrows move/jump/guard, IJKL aim");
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
