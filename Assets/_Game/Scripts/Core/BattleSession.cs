using System;
using System.Collections.Generic;
using StickDuel.Combat;
using StickDuel.Input;
using StickDuel.Map;
using StickDuel.Ragdoll;
using UnityEngine;

namespace StickDuel.Core
{
    public enum BattlePhase { Loadout, Countdown, Fighting, Result }

    // 等两个角色及命中队列完成本步结算，再统一检查胜负。
    [DefaultExecutionOrder(100)]
    public sealed class BattleSession : MonoBehaviour
    {
        [SerializeField] private RagdollController fighterPrefab;
        [SerializeField] private WeaponConfig[] weapons;

        private readonly LocalPlayerInput[] _inputs = { new(true), new(false) };
        private readonly RagdollController[] _players = new RagdollController[2];
        private readonly WeaponAction[] _actions = new WeaponAction[2];
        private readonly Collider2D[] _torsos = new Collider2D[2];
        private readonly int[] _loadout = new int[2];
        private readonly int[] _scores = new int[2];
        private MapData _map;

        public BattlePhase Phase { get; private set; }
        public float TimeLeft { get; private set; }
        public int Round { get; private set; }
        public int Winner { get; private set; }
        public bool DualControl { get; private set; }
        public MapLoader Arena { get; private set; }
        public DualStickState Sticks => _inputs[0].Sticks;
        public IReadOnlyList<WeaponConfig> Weapons => weapons;
        public IReadOnlyList<RagdollController> Players => _players;
        public IReadOnlyList<WeaponAction> Actions => _actions;
        public IReadOnlyList<int> Scores => _scores;
        public event Action LoadoutOpened;
        public event Action RoundCreated;
        public event Action RoundEnded;

        public void StartMatch(string map, int blue, int red, bool dual)
        {
            if (!MapData.TryLoad(map, out MapData data, out string error))
            {
                Debug.LogError(error);
                return;
            }
            _map = data;
            _loadout[0] = blue;
            _loadout[1] = red;
            DualControl = dual;
            _scores[0] = _scores[1] = 0;
            Round = 1;
            RestartRound();
        }

        public void RestartRound()
        {
            if (_map == null)
                return;
            ClearRound();
            Arena = new GameObject(_map.MapId).AddComponent<MapLoader>();
            Arena.transform.SetParent(transform, false);
            Arena.Build(_map);
            foreach (MapSpawnPoint spawn in _map.SpawnPoints)
            {
                int i = spawn.PlayerIndex;
                Vector2 position = new(spawn.X, spawn.Y);
                Vector2 torsoOffset = fighterPrefab.Torso.transform.localPosition;
                var player = Instantiate(fighterPrefab, position - torsoOffset, Quaternion.identity, Arena.transform);
                player.AssignPlayer(i, i == 0 ? Vector2.right : Vector2.left);
                _players[i] = player;
                _torsos[i] = player.Torso.GetComponent<Collider2D>();
                foreach (var body in player.GetComponentsInChildren<Rigidbody2D>())
                    body.gravityScale *= _map.GravityScale;
            }
            for (int i = 0; i < 2; ++i)
            {
                var player = _players[i];
                var action = player.Blade.gameObject.AddComponent<WeaponAction>();
                var config = weapons[_loadout[i]];
                player.SetWeaponMass(config.Mass);
                action.Equip(player.Blade, config, player.Fighter, _players[1 - i].Torso,
                             Arena.transform, _map.GravityScale);
                player.SkillRequested += action.Request;
                _actions[i] = action;
            }
            _inputs[0].UpdateLayout();
            Physics2D.SyncTransforms();
            Phase = BattlePhase.Countdown;
            TimeLeft = 3f;
            Winner = -1;
            RoundCreated?.Invoke();
        }

        public void ReturnToLoadout()
        {
            ClearRound();
            _map = null;
            Phase = BattlePhase.Loadout;
            LoadoutOpened?.Invoke();
        }

        private void ClearRound()
        {
            CancelInput(true);
            if (Arena == null)
                return;
            Arena.gameObject.SetActive(false);
            Destroy(Arena.gameObject);
            Arena = null;
            Array.Clear(_players, 0, 2);
            Array.Clear(_actions, 0, 2);
            Array.Clear(_torsos, 0, 2);
        }

        private void Update()
        {
            if (Phase == BattlePhase.Loadout)
                return;
            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
                ReturnToLoadout();
            else if (LocalPlayerInput.ResetPressed && Phase == BattlePhase.Fighting)
                RestartRound();
            else if (Phase == BattlePhase.Fighting)
            {
                _inputs[0].Sample();
                if (DualControl)
                    _inputs[1].Sample();
            }
        }

        private void FixedUpdate()
        {
            if (Phase == BattlePhase.Loadout)
                return;

            float dt = Time.fixedDeltaTime;
            if (Phase != BattlePhase.Fighting)
            {
                TimeLeft -= dt;
                if (TimeLeft > 0.00001f)
                    return;
                if (Phase == BattlePhase.Result)
                {
                    ++Round;
                    RestartRound();
                    return;
                }

                Phase = BattlePhase.Fighting;
                Arena.Running = true;
                _players[0].InputSource = _inputs[0];
                _players[1].InputSource = DualControl ? _inputs[1] : null;
                return;
            }

            for (int i = 0; i < 2; ++i)
                if (Arena.IsLethal(_torsos[i]))
                    _players[i].Fighter.Eliminate();

            bool blue = _players[0].Fighter.IsAlive;
            bool red = _players[1].Fighter.IsAlive;
            if (blue && red)
            {
                foreach (var action in _actions)
                    action.Step(dt);
                return;
            }

            Winner = blue ? 0 : red ? 1 : -1;
            if (Winner >= 0)
                ++_scores[Winner];
            Phase = BattlePhase.Result;
            TimeLeft = 2f;
            Arena.Running = false;
            // 结算后保留布娃娃运动，但不让在途投射物或延迟接触改变胜者血量。
            foreach (var player in _players)
            {
                player.InputSource = null;
                player.Blade.ClearContacts();
                player.Blade.enabled = false;
            }
            foreach (var arrow in Arena.GetComponentsInChildren<EnergyArrow>())
            {
                arrow.gameObject.SetActive(false);
                Destroy(arrow.gameObject);
            }
            CancelInput();
            RoundEnded?.Invoke();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                CancelInput();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                CancelInput();
        }

        private void CancelInput(bool resetAim = false)
        {
            foreach (var input in _inputs)
                input.Cancel(resetAim);
        }
    }
}
