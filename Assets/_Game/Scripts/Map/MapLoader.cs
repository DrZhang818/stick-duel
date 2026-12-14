using System.Collections.Generic;
using UnityEngine;

namespace StickDuel.Map
{
    public sealed class MapLoader : MonoBehaviour
    {
        private readonly List<(MapElementData data, Rigidbody2D body)> _platforms = new();
        private readonly List<(MapElementData data, BoxCollider2D box)> _pieces = new();
        private readonly List<(MapElementData data, BoxCollider2D box)> _lava = new();
        private float _elapsed;

        public MapData Data { get; private set; }
        public IReadOnlyList<(MapElementData data, BoxCollider2D box)> Pieces => _pieces;
        public bool Running { get; set; }

        public void Build(MapData data)
        {
            Data = data;
            foreach (MapElementData e in data.Elements)
            {
                if (e.Type == "RopeBridge")
                {
                    Bridge(e);
                    continue;
                }

                if (e.Type == "RisingLava")
                {
                    MapCameraBounds bounds = data.CameraBounds;
                    float depth = Mathf.Max(e.MaxY - data.KillY, 1f);
                    BoxCollider2D lava = Piece(e, new Vector2((bounds.MinX + bounds.MaxX) / 2, e.StartY - depth / 2),
                                              new Vector2(bounds.MaxX - bounds.MinX, depth));
                    lava.isTrigger = true;
                    lava.gameObject.layer = LayerMask.NameToLayer("Hazard");
                    _lava.Add((e, lava));
                    continue;
                }

                BoxCollider2D box = Piece(e, new Vector2(e.X, e.Y), new Vector2(e.Width, e.Height));
                box.transform.rotation = Quaternion.Euler(0, 0, e.RotationDegrees);
                if (e.Type == "BouncePad")
                    box.gameObject.AddComponent<BouncePad>().Impulse = e.LaunchImpulse;
                else if (e.Type == "MovingPlatform")
                {
                    Rigidbody2D body = box.gameObject.AddComponent<Rigidbody2D>();
                    body.bodyType = RigidbodyType2D.Kinematic;
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    _platforms.Add((e, body));
                }
            }
        }

        private BoxCollider2D Piece(MapElementData data, Vector2 position, Vector2 size)
        {
            var obj = new GameObject(data.Type) { layer = LayerMask.NameToLayer("Terrain") };
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            BoxCollider2D box = obj.AddComponent<BoxCollider2D>();
            box.size = size;
            _pieces.Add((data, box));
            return box;
        }

        private void Bridge(MapElementData e)
        {
            float length = (e.EndX - e.StartX) / e.Segments;
            Vector2 end = Vector2.right * (length * 0.5f);
            Rigidbody2D previous = null;
            for (int i = 0; i < e.Segments; ++i)
            {
                Vector2 center = new(e.StartX + (i + 0.5f) * length, e.Y);
                var plank = Piece(e, center, new Vector2(length, e.Height)).gameObject.AddComponent<Rigidbody2D>();
                plank.gravityScale = Data.GravityScale;
                plank.interpolation = RigidbodyInterpolation2D.Interpolate;
                // 两侧固定到世界坐标，相邻桥板用各自局部端点连接。
                Connect(plank, -end, previous, previous == null ? center - end : end);
                if (i == e.Segments - 1)
                    Connect(plank, end, null, center + end);
                previous = plank;
            }
        }

        private static void Connect(Rigidbody2D plank, Vector2 anchor, Rigidbody2D previous, Vector2 target)
        {
            var joint = plank.gameObject.AddComponent<HingeJoint2D>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = previous;
            joint.anchor = anchor;
            joint.connectedAnchor = target;
        }

        private void FixedUpdate()
        {
            if (!Running)
                return;
            _elapsed += Time.fixedDeltaTime;
            foreach (var (e, body) in _platforms)
            {
                Vector2 start = new(e.X, e.Y);
                Vector2 path = new Vector2(e.EndX, e.EndY) - start;
                body.MovePosition(start + path.normalized * Mathf.PingPong(_elapsed * e.Speed, path.magnitude));
            }
            foreach (var (e, lava) in _lava)
            {
                if (_elapsed <= e.Delay)
                    continue;
                Vector3 p = lava.transform.position;
                p.y = Mathf.Min(e.MaxY, e.StartY + (_elapsed - e.Delay) * e.RiseSpeed) - lava.size.y / 2;
                lava.transform.position = p;
            }
        }

        public bool IsLethal(Collider2D torso)
        {
            if (torso.bounds.min.y <= Data.KillY)
                return true;
            foreach (var (_, lava) in _lava)
                if (lava.Distance(torso).isOverlapped)
                    return true;
            return false;
        }
    }
}
