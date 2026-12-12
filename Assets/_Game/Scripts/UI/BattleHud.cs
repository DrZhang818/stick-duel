using System;
using StickDuel.Core;
using StickDuel.Map;
using UnityEngine;

namespace StickDuel.UI
{
    [RequireComponent(typeof(BattleSession))]
    public sealed class BattleHud : MonoBehaviour
    {
        [Serializable]
        private sealed class ArenaOption
        {
            public string id;
            public Texture2D scenery;
            [NonSerialized] public string Title;
        }

        [SerializeField] private Sprite square;
        [SerializeField] private Sprite circle;
        [SerializeField] private Material unlit;
        [SerializeField] private Font interfaceFont;
        [SerializeField] private Texture2D wordmark;
        [SerializeField] private Texture2D[] icons;
        [SerializeField] private ArenaOption[] arenas;

        private static readonly Color Night = new Color32(13, 15, 35, 255);
        private static readonly Color Panel = new Color32(37, 40, 67, 250);
        private static readonly Color Dim = new Color32(174, 183, 213, 255);
        private static readonly Color Cream = new Color32(255, 248, 223, 255);
        private static readonly Color Gold = ArenaView.Gold;
        private readonly int[] _choice = { 0, 1 };
        private int _arena;
        private bool _dual;
        private bool _help;
        private BattleSession _game;
        private DuelAudio _sound;
        private ArenaView _view;
        private CombatFeedback _feedback;
        private GUIStyle _type;

        private void Awake()
        {
            _game = GetComponent<BattleSession>();
            _sound = new DuelAudio(gameObject);
            _view = new ArenaView(square, circle, unlit);
            _feedback = new CombatFeedback(_game, _view, _sound);
            _game.RoundCreated += OnRound;
            _game.RoundEnded += OnResult;
            _game.LoadoutOpened += OnLoadout;
            foreach (var entry in arenas)
                entry.Title = MapData.TryLoad(entry.id, out var map, out _) ? map.DisplayName : entry.id;
        }

        private void OnDestroy()
        {
            _game.RoundCreated -= OnRound;
            _game.RoundEnded -= OnResult;
            _game.LoadoutOpened -= OnLoadout;
            _view.Clear();
            _sound.Dispose();
        }

        private void OnRound()
        {
            _arena = Array.FindIndex(arenas, item => item.id == _game.Arena.Data.MapId);
            if (_arena < 0)
                _arena = 0;
            _view.Build(_game, arenas[_arena].scenery);
            _feedback.Bind();
        }

        private void OnLoadout()
        {
            _feedback.Clear();
            _view.Clear();
        }

        private void OnResult() => _sound.Play(Cue.Finish);

        private void LateUpdate()
        {
            if (_game.Arena != null)
                _feedback.Tick();
        }

        private void OnGUI()
        {
            _type ??= new GUIStyle(GUI.skin.label) { font = interfaceFont, padding = new RectOffset(), wordWrap = false };
            bool menu = _game.Phase == BattlePhase.Loadout;
            if (menu)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), arenas[_arena].scenery, ScaleMode.ScaleAndCrop);
                Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.025f, 0.035f, 0.11f, 0.84f));
            }
            else if (_game.Phase == BattlePhase.Fighting)
                DualStickHud.Draw(_game.Sticks, _game.Players[0], _game.Actions[0].Charging);
            if (!menu)
                _feedback.DrawHits(_type);

            Rect safe = Screen.safeArea;
            float scale = Mathf.Min(safe.width / 1280, safe.height / 720);
            if (scale <= 0)
                return;
            Matrix4x4 previous = GUI.matrix;
            float width = safe.width / scale;
            float height = safe.height / scale;
            Vector3 origin = new(safe.xMin, Screen.height - safe.yMax);
            if (menu)
                origin += new Vector3((width - 1280) / 2, (height - 720) / 2) * scale;
            GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1));
            if (menu)
                Loadout();
            else
                InGame(width, height);
            GUI.matrix = previous;
        }

        private void Loadout()
        {
            GUI.DrawTexture(new Rect(59, 31, 390, 69), wordmark);
            if (Button(new Rect(915, 46, 140, 48), "操作说明", Panel, Cream))
                _help = !_help;
            if (Button(new Rect(1069, 46, 147, 48), _sound.Muted ? "音效  关" : "音效  开", Panel, Cream))
                _sound.Muted = !_sound.Muted;
            if (_help)
            {
                Help();
                return;
            }

            Text(new Rect(65, 127, 330, 40), "选择竞技场", 23, Cream, TextAnchor.MiddleLeft);
            Text(new Rect(900, 130, 313, 36), $"0{_arena+1}   /   0{arenas.Length}", 18, Gold, TextAnchor.MiddleRight);
            for (int i = 0; i < arenas.Length; ++i)
            {
                float x = 64 + i * 390;
                Rect tile = new(x, 181, 372, 192);
                bool selected = i == _arena;
                Box(new Rect(x-4, 177, 380, 200), selected ? Gold : Panel, 6);
                GUI.DrawTexture(tile, arenas[i].scenery, ScaleMode.ScaleAndCrop);
                Box(new Rect(x, 320, 372, 53), new Color(0.03f, 0.035f, 0.10f, 0.85f));
                Text(new Rect(x+19, 320, 260, 53), arenas[i].Title, 24, selected ? Gold : Cream, TextAnchor.MiddleLeft);
                if (selected)
                    Text(new Rect(x+273, 320, 92, 53), "已选择", 16, Gold);
                if (Click(tile))
                    _arena = i;
            }
            for (int i = 0; i < 2; ++i)
            {
                float x = i == 0 ? 64 : 665;
                Color team = i == 0 ? ArenaView.Blue : ArenaView.Red;
                string role = i == 0 ? "P1    蓝方" : _dual ? "P2    红方" : "P2    训练木桩";
                Text(new Rect(x, 407, 230, 34), role, 22, team, TextAnchor.MiddleLeft);
                for (int n = 0; n < _game.Weapons.Count; ++n)
                {
                    Rect slot = new(x + n * 187, 454, 176, 85);
                    bool active = n == _choice[i];
                    Box(slot, active ? team : Panel, 7);
                    if (active)
                        Box(new Rect(slot.x+3, slot.y+3, 170, 79), Color.Lerp(Night, team, 0.2f), 6);
                    GUI.DrawTexture(new Rect(slot.x+13, slot.y+17, 50, 50), icons[n]);
                    Text(new Rect(slot.x+67, slot.y, 97, 85), _game.Weapons[n].DisplayName, 22, active ? team : Cream);
                    if (Click(slot))
                        _choice[i] = n;
                }
            }

            Box(new Rect(64, 578, 1152, 2), Panel);
            if (Button(new Rect(64, 610, 174, 67), "单人练习", !_dual ? Cream : Panel, !_dual ? Night : Dim))
                _dual = false;
            if (Button(new Rect(248, 610, 174, 67), "本地双人", _dual ? Cream : Panel, _dual ? Night : Dim))
                _dual = true;
            if (Button(new Rect(844, 602, 372, 80), "开 始 对 战   ›", Gold, Night, 30))
                _game.StartMatch(arenas[_arena].id, _choice[0], _choice[1], _dual);
        }

        private void Help()
        {
            Box(new Rect(64, 151, 1152, 493), Night, 14);
            Text(new Rect(120, 181, 1040, 59), "操作说明", 35, Gold);
            string[] rows = {
                "左轮盘    左右移动，上划蓄力跳跃，下划蓄力防御。松手施放，回中取消。",
                "右轮盘    拖动瞄准，双击中心使用技能。松手保留方向。",
                "P1    A / D 移动，W / S 蓄力。鼠标模拟轮盘，R 重开，Esc 返回。",
                "P2    方向键移动和蓄力，I J K L 瞄准，双击 U 使用技能。",
                "光剑突进    ·    重锤震开附近对手    ·    能量弓蓄力后连射"
            };
            for (int i = 0; i < rows.Length; ++i)
                Text(new Rect(130, 255+i*54, 1020, 50), rows[i], 23, i == 4 ? Gold : Cream, TextAnchor.MiddleLeft);
            if (Button(new Rect(504, 556, 272, 60), "返回选装", Gold, Night))
                _help = false;
        }

        private void InGame(float width, float height)
        {
            float center = width / 2;
            PlayerBar(0, 38);
            PlayerBar(1, width - 468);
            Box(new Rect(center - 104, 18, 208, 90), Night, 14);
            Text(new Rect(center - 98, 20, 196, 34), $"第 {_game.Round} 回合", 18, Dim);
            Text(new Rect(center - 100, 47, 200, 56), $"{_game.Scores[0]}    :    {_game.Scores[1]}", 34, Cream);

            if (_game.Phase == BattlePhase.Countdown)
            {
                Text(new Rect(center-200, 119, 400, 45), _game.Arena.Data.DisplayName, 26, Cream);
                Text(new Rect(center-140, height * 0.33f, 280, 148), Mathf.CeilToInt(_game.TimeLeft).ToString(), 114, Gold);
            }
            else if (_game.Phase == BattlePhase.Result)
            {
                Box(new Rect(center-236, height/2-67, 472, 134), Night, 13);
                string result = _game.Winner < 0 ? "平局" : _game.Winner == 0 ? "蓝方胜利" : "红方胜利";
                Text(new Rect(center-230, height/2-60, 460, 74), result, 44, Gold);
                Text(new Rect(center-230, height/2+11, 460, 43), "下一回合即将开始", 21, Cream);
            }

            if (Button(new Rect(center - 138, height - 70, 130, 51), "返回选装", Night, Cream))
            {
                _game.ReturnToLoadout();
                return;
            }
            if (_game.Phase == BattlePhase.Fighting &&
                Button(new Rect(center + 8, height - 70, 130, 51), "重开回合", Night, Cream))
                _game.RestartRound();
        }

        private void PlayerBar(int i, float x)
        {
            var player = _game.Players[i];
            var action = _game.Actions[i];
            Color team = i == 0 ? ArenaView.Blue : ArenaView.Red;
            Box(new Rect(x, 24, 430, 92), Night, 10);
            int icon = (int)action.Config.Skill.Kind;
            GUI.DrawTexture(new Rect(x + 14, 40, 57, 57), icons[icon]);
            string name = i == 1 && !_game.DualControl ? "木桩" : $"P{i+1}";
            string state = !player.Fighter.IsAlive ? "出局" : player.Fighter.IsGuarding ? "防御" : player.IsCharging ? $"蓄力 {player.ChargeFraction:P0}" :
                           action.Charging ? "连射" : action.Cooldown > 0 ? $"{action.Cooldown:F1}s" : "就绪";
            Text(new Rect(x+83, 28, 215, 48), $"{name}   {action.Config.DisplayName}", 21, team, TextAnchor.MiddleLeft);
            Text(new Rect(x+245, 28, 165, 48), state, 20, Gold, TextAnchor.MiddleRight);
            float health = player.Fighter.Health;
            Box(new Rect(x+83, 78, 327, 18), Panel, 4);
            if (health > 0)
                Box(new Rect(x+83, 78, 327 * health / Combat.Combatant.MaximumHealth, 18), team, 4);
            for (int n = 1; n < 10; ++n)
                Box(new Rect(x+83+n*32.7f, 78, 2, 18), Night);
        }

        private static void Box(Rect rect, Color color, float radius = 0)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                            QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color, 0, radius);
        }

        private void Text(Rect rect, string value, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            _type.fontSize = size;
            _type.alignment = align;
            _type.normal.textColor = color;
            GUI.Label(rect, value, _type);
        }

        private bool Click(Rect rect)
        {
            if (!GUI.Button(rect, GUIContent.none, GUIStyle.none))
                return false;
            _sound.Play(Cue.Select);
            return true;
        }

        private bool Button(Rect rect, string label, Color bg, Color fg, int size = 21)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Box(rect, hover ? Color.Lerp(bg, Color.white, 0.14f) : bg, 9);
            Text(rect, label, size, fg);
            return Click(rect);
        }
    }
}
