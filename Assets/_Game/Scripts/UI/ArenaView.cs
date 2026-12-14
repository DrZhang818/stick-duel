using StickDuel.Combat;
using StickDuel.Core;
using StickDuel.Map;
using StickDuel.Ragdoll;
using UnityEngine;

namespace StickDuel.UI
{
    internal sealed class ArenaView
    {
        public static readonly Color Blue = new Color32(55, 204, 255, 255);
        public static readonly Color Red = new Color32(255, 81, 85, 255);
        public static readonly Color Gold = new Color32(255, 196, 66, 255);
        public static readonly Color Ink = new Color32(22, 23, 45, 255);
        private static readonly Color Steel = new Color32(66, 69, 104, 255);
        private readonly Sprite _square;
        private readonly Sprite _circle;
        private readonly Material _material;
        private readonly Camera _camera;
        private float _minimumSize;
        private float _upperFloor;
        private Sprite _sky;
        private Transform _background;

        public ArenaView(Sprite square, Sprite circle, Material material)
        {
            _square = square;
            _circle = circle;
            _material = material;
            _camera = Camera.main;
        }

        public void Build(BattleSession game, Texture2D scenery)
        {
            Clear();
            _sky = Sprite.Create(scenery, new Rect(0, 0, scenery.width, scenery.height), Vector2.one * 0.5f,
                                 scenery.height, 0, SpriteMeshType.FullRect);
            _background = Shape(game.Arena.transform, 0, 0, 1, 1, Color.white, -100).transform;
            _background.GetComponent<SpriteRenderer>().sprite = _sky;
            _minimumSize = 4.2f;
            _upperFloor = float.NegativeInfinity;
            foreach (var (data, box) in game.Arena.Pieces)
            {
                Platform(data, box);
                if (data.Type == "StaticPlatform")
                {
                    _upperFloor = Mathf.Max(_upperFloor, box.bounds.max.y);
                    float aboveSpawn = _upperFloor - game.Arena.Data.SpawnPoints[0].Y;
                    _minimumSize = Mathf.Max(_minimumSize, aboveSpawn * 1.65f);
                }
            }
            Fighter(game.Players[0], Blue, 1);
            Fighter(game.Players[1], Red, -1);
            Follow(game, 0, true);
        }

        public void Clear()
        {
            if (_sky != null)
                Object.Destroy(_sky);
        }

        public void Follow(BattleSession game, float shake, bool snap = false)
        {
            if (game.Phase == BattlePhase.Result)
                return;
            Vector2 a = game.Players[0].Torso.position;
            Vector2 b = game.Players[1].Torso.position;
            MapCameraBounds bounds = game.Arena.Data.CameraBounds;
            float aspect = _camera.aspect;
            float horizontal = (Mathf.Abs(a.x - b.x) * 0.5f + 2.5f) / aspect;
            float vertical = Mathf.Abs(a.y - b.y) * 0.65f + 2.6f;
            float limit = Mathf.Min(bounds.MaxY - bounds.MinY, (bounds.MaxX - bounds.MinX) / aspect) / 2f;
            float goal = Mathf.Min(limit, Mathf.Max(_minimumSize, Mathf.Max(horizontal, vertical)));
            // 拉远立即容纳两人，靠近时缓慢收镜，避免碰撞后突然放大。
            float ease = snap ? 1f : 1 - Mathf.Exp(-7 * Time.deltaTime);
            float size = Mathf.Max(goal, Mathf.Lerp(_camera.orthographicSize, goal, ease));
            _camera.orthographicSize = size;
            // 让地面留在轮盘上方，同时给向上弹跳的角色留出镜头空间。
            Vector2 target = (a + b) / 2 - Vector2.up * (size * 0.095f);
            target.y = Mathf.Max(target.y, _upperFloor - size * 0.60f);
            Vector2 center = Vector2.Lerp(_camera.transform.position, target, ease);
            center.x = Mathf.Clamp(center.x, bounds.MinX + size * aspect, bounds.MaxX - size * aspect);
            center.y = Mathf.Clamp(center.y, bounds.MinY + size, bounds.MaxY - size);
            _background.position = new Vector3(center.x * 0.96f, center.y * 0.96f, 5);
            _background.localScale = Vector3.one * (2.24f * size * Mathf.Max(1, aspect / _sky.bounds.size.x));
            float t = Time.unscaledTime * 95;
            _camera.transform.position = new Vector3(center.x + shake * Mathf.Sin(t), center.y + shake * Mathf.Cos(1.7f*t), -10);
        }

        public SpriteRenderer Shape(Transform parent, float x, float y, float w, float h, Color color,
                                    int order, float angle = 0, bool round = false)
        {
            var sprite = new GameObject("Art").AddComponent<SpriteRenderer>();
            sprite.sprite = round ? _circle : _square;
            sprite.sharedMaterial = _material;
            sprite.color = color;
            sprite.sortingOrder = order;
            var tr = sprite.transform;
            tr.SetParent(parent, false);
            tr.localPosition = new Vector3(x, y);
            tr.localScale = new Vector3(w, h, 1);
            tr.localRotation = Quaternion.Euler(0, 0, angle);
            return sprite;
        }

        private void Platform(MapElementData data, BoxCollider2D box)
        {
            Transform tr = box.transform;
            float w = box.size.x;
            float h = box.size.y;
            float top = h * 0.5f;
            if (data.Type == "RisingLava")
            {
                Shape(tr, 0, 0, w, h, new Color32(195, 34, 26, 255), -3);
                Shape(tr, 0, top - 0.22f, w, 0.44f, new Color(1, 0.34f, 0.06f), -2);
                Shape(tr, 0, top - 0.045f, w, 0.09f, Gold, -1);
                for (int i = 0; i < w * 2; ++i)
                    Shape(tr, i * 0.5f - w/2, top - 0.09f, 0.58f, 0.22f, Gold, 0, 0, true);
                return;
            }

            bool pad = data.Type == "BouncePad";
            bool bridge = data.Type == "RopeBridge";
            bool moving = data.Type == "MovingPlatform";
            Color trim = pad ? Gold : moving ? Blue : bridge ? new Color32(230, 136, 87, 255) : new Color32(255, 225, 170, 255);
            Shape(tr, 0, 0, w, h, Ink, -6);
            Shape(tr, 0, top - 0.11f, w, 0.15f, Steel, -5);
            Shape(tr, 0, top - 0.034f, w, 0.068f, trim, -4);
            if (pad)
            {
                for (int i = -1; i <= 1; ++i)
                    for (int sign = -1; sign <= 1; sign += 2)
                        Shape(tr, i * 0.45f + sign * 0.08f, -0.04f, 0.22f, 0.064f, Gold, -2, -sign * 35);
            }
            else if (bridge || moving)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Shape(tr, sign * (w/2 - 0.12f), 0, 0.14f, 0.14f, Ink, -3, 0, true);
                    Shape(tr, sign * (w/2 - 0.12f), 0, 0.07f, 0.07f, trim, -2, 0, true);
                }
                if (moving)
                    Shape(tr, 0, -0.14f, w * 0.68f, 0.045f, Blue, -3);
            }
            else
            {
                int n = Mathf.CeilToInt(w / 0.68f);
                for (int i = 0; i < n; ++i)
                {
                    float x = -w / 2 + (i + 0.5f) * w/n;
                    float depth = h * (0.47f + 0.35f * Mathf.Sin(19.7f * i));
                    Shape(tr, x, -top, w/n * 0.97f, depth, Ink, -7);
                    Shape(tr, x, top - 0.19f, w/n * 0.92f, 0.09f, Steel * 0.8f, -5);
                    if (i % 3 == 1)
                        Shape(tr, x, top - 0.33f, 0.08f, 0.08f, trim, -4, 45);
                }
            }
        }

        private void Fighter(RagdollController player, Color color, int side)
        {
            foreach (var part in player.GetComponentsInChildren<Hurtbox>())
            {
                SpriteRenderer skin = part.GetComponentInChildren<SpriteRenderer>();
                if (skin == null)
                    continue;
                skin.color = color;
                Transform tr = part.transform;
                if (part.Region == HitRegion.Head)
                {
                    Shape(tr, 0, 0, 0.49f, 0.49f, Ink, 1, 0, true);
                    Shape(tr, side * 0.049f, 0.01f, 0.355f, 0.106f, Ink, 4, side * -6, true);
                    Shape(tr, side * 0.13f, 0.005f, 0.11f, 0.039f, Color.white, 5, side * -8);
                    Shape(tr, -side * 0.31f, 0.045f, 0.34f, 0.064f, color, 2, -side * 13);
                    Shape(tr, -side * 0.29f, -0.048f, 0.29f, 0.056f, color, 2, side * 14);
                }
                else
                {
                    Vector3 size = skin.transform.localScale;
                    Shape(tr, 0, 0, size.x + 0.05f, size.y + 0.05f, Ink, 1);
                }
            }
            Weapon(player.Blade);
        }

        private void Weapon(MeleeBlade blade)
        {
            Transform tr = blade.transform;
            foreach (var original in blade.GetComponentsInChildren<SpriteRenderer>())
                original.enabled = false;
            Vector2 size = blade.Config.HitboxSize;
            float x = blade.Config.HitboxCenter.x;
            Shape(tr, 0, 0, 0.29f, 0.095f, Ink, 6);
            switch (blade.Config.Skill.Kind)
            {
                case WeaponSkillKind.DashSlash:
                    Shape(tr, x, 0, size.x, size.y * 1.9f, new Color(0.1f, 0.9f, 1f, 0.28f), 5);
                    Shape(tr, x, 0, size.x, size.y, Blue, 6);
                    Shape(tr, x, 0, size.x, size.y * 0.56f, Color.white, 7);
                    Shape(tr, 0.1f, 0, 0.065f, 0.29f, Gold, 8);
                    break;
                case WeaponSkillKind.GroundShockwave:
                    Shape(tr, x/2, 0, x, 0.09f, Ink, 5);
                    Shape(tr, x/2, 0, x, 0.035f, Gold, 6);
                    Shape(tr, x, 0, size.x, size.y, Ink, 7);
                    Shape(tr, x, 0, size.x * 0.58f, size.y * 0.9f, Steel, 8);
                    Shape(tr, x, 0, 0.16f, 0.16f, Gold, 9, 45);
                    for (int i = -1; i <= 1; i += 2)
                        Shape(tr, x, i * size.y * 0.42f, size.x * 1.12f, 0.074f, Gold, 9);
                    break;
                case WeaponSkillKind.BurstShot:
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Shape(tr, x, i * 0.15f, 0.31f, 0.08f, Ink, 6, i * 90);
                        Shape(tr, x - 0.106f, i * 0.4f, 0.34f, 0.07f, Gold, 7, -i * 47);
                        Shape(tr, x - 0.32f, i * 0.26f, 0.56f, 0.023f, Color.white, 5, i * 70);
                    }
                    Shape(tr, 0.075f, 0, 0.7f, 0.045f, Blue, 7);
                    Shape(tr, 0.42f, 0, 0.095f, 0.095f, Color.white, 8, 45);
                    break;
            }
        }
    }
}
