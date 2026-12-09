using System;
using System.Collections.Generic;
using UnityEngine;

namespace StickDuel.Map
{
    [Serializable]
    public sealed class MapData
    {
        [SerializeField] private string mapId;
        [SerializeField] private string displayName;
        [SerializeField] private float gravityScale;
        [SerializeField] private float killY;
        [SerializeField] private MapCameraBounds cameraBounds;
        [SerializeField] private MapSpawnPoint[] spawnPoints;
        [SerializeField] private MapElementData[] elements;

        public string MapId => mapId;
        public string DisplayName => displayName;
        public float GravityScale => gravityScale;
        public float KillY => killY;
        public MapCameraBounds CameraBounds => cameraBounds;
        public IReadOnlyList<MapSpawnPoint> SpawnPoints => spawnPoints;
        public IReadOnlyList<MapElementData> Elements => elements;

        public static bool TryLoad(string id, out MapData data, out string error)
        {
            data = null;
            if (!IsValidId(id))
            {
                error = "地图 ID 仅支持小写字母、数字和下划线。";
                return false;
            }

            TextAsset asset = Resources.Load<TextAsset>($"Maps/{id}");
            if (asset == null)
            {
                error = $"找不到地图配置 Maps/{id}.json。";
                return false;
            }

            if (!TryParse(asset.text, out MapData parsed, out error))
            {
                error = $"地图 {id} 配置无效。{error}";
                return false;
            }

            if (parsed.MapId != id)
            {
                error = $"地图文件名 {id} 与 mapId {parsed.MapId} 不一致。";
                return false;
            }

            data = parsed;
            return true;
        }

        public static bool TryParse(string json, out MapData data, out string error)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "地图 JSON 为空。";
                return false;
            }

            // 保留未提供的淘汰线为 NaN，以区分缺少字段和合法的 Y = 0。
            MapData parsed = new MapData { killY = float.NaN };
            try
            {
                JsonUtility.FromJsonOverwrite(json, parsed);
            }
            catch (ArgumentException exception)
            {
                error = $"地图 JSON 无法解析。{exception.Message}";
                return false;
            }

            error = parsed.Validate();
            if (error != null)
            {
                return false;
            }

            data = parsed;
            return true;
        }

        private string Validate()
        {
            if (!IsValidId(mapId) || string.IsNullOrWhiteSpace(displayName))
            {
                return "地图需要合法的 mapId 和非空的 displayName。";
            }

            if (!IsFinite(gravityScale) || gravityScale <= 0f || !IsFinite(killY))
            {
                return "gravityScale 必须为正数，killY 必须为有限数值。";
            }

            if (cameraBounds == null || !cameraBounds.IsValid)
            {
                return "cameraBounds 的各轴下界必须小于上界。";
            }

            if (spawnPoints == null || spawnPoints.Length != 2)
            {
                return "spawnPoints 需要两个出生点。";
            }

            int playerMask = 0;
            foreach (MapSpawnPoint spawn in spawnPoints)
            {
                if (spawn == null || spawn.PlayerIndex < 0 || spawn.PlayerIndex > 1 ||
                    spawn.Y <= killY || !cameraBounds.Contains(spawn.X, spawn.Y))
                {
                    return "出生点需要玩家编号 0 或 1，并位于相机边界内和淘汰线之上。";
                }

                playerMask |= 1 << spawn.PlayerIndex;
            }

            if (playerMask != 3 || (spawnPoints[0].X == spawnPoints[1].X && spawnPoints[0].Y == spawnPoints[1].Y))
            {
                return "两个出生点需要分别分配给玩家 0、1，且位置不能相同。";
            }

            if (elements == null || elements.Length == 0)
            {
                return "地图至少需要一个地形或机关元素。";
            }

            for (int i = 0; i < elements.Length; i++)
            {
                MapElementData element = elements[i];
                if (element == null || !element.IsValid)
                {
                    return $"elements[{i}] 的类型或参数无效（{element?.Type ?? "空元素"}）。";
                }
            }

            return null;
        }

        private static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            foreach (char c in id)
            {
                if ((c < 'a' || c > 'z') && (c < '0' || c > '9') && c != '_')
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    [Serializable]
    public sealed class MapCameraBounds
    {
        [SerializeField] private float minX;
        [SerializeField] private float maxX;
        [SerializeField] private float minY;
        [SerializeField] private float maxY;

        public float MinX => minX;
        public float MaxX => maxX;
        public float MinY => minY;
        public float MaxY => maxY;

        internal bool IsValid => MapData.IsFinite(minX) && MapData.IsFinite(maxX) &&
                                 MapData.IsFinite(minY) && MapData.IsFinite(maxY) &&
                                 minX < maxX && minY < maxY;

        internal bool Contains(float x, float y)
        {
            return minX <= x && x <= maxX && minY <= y && y <= maxY;
        }
    }

    [Serializable]
    public sealed class MapSpawnPoint
    {
        [SerializeField] private int playerIndex;
        [SerializeField] private float x;
        [SerializeField] private float y;

        public int PlayerIndex => playerIndex;
        public float X => x;
        public float Y => y;
    }

    [Serializable]
    public sealed class MapElementData
    {
        [SerializeField] private string type;
        [SerializeField] private float x;
        [SerializeField] private float y;
        [SerializeField] private float w;
        [SerializeField] private float h;
        [SerializeField] private float rot;
        [SerializeField] private float startX;
        [SerializeField] private float startY;
        [SerializeField] private float endX;
        [SerializeField] private float endY;
        [SerializeField] private float maxY;
        [SerializeField] private int segments;
        [SerializeField] private float riseSpeed;
        [SerializeField] private float delay;
        [SerializeField] private float speed;
        [SerializeField] private float launchImpulse;

        public string Type => type;
        public float X => x;
        public float Y => y;
        public float Width => w;
        public float Height => h;
        public float RotationDegrees => rot;
        public float StartX => startX;
        public float StartY => startY;
        public float EndX => endX;
        public float EndY => endY;
        public float MaxY => maxY;
        public int Segments => segments;
        public float RiseSpeed => riseSpeed;
        public float Delay => delay;
        public float Speed => speed;
        public float LaunchImpulse => launchImpulse;

        private bool HasPlatformGeometry => MapData.IsFinite(x) && MapData.IsFinite(y) &&
                                            IsPositive(w) && IsPositive(h) && MapData.IsFinite(rot);

        private static bool IsPositive(float value)
        {
            return MapData.IsFinite(value) && value > 0f;
        }

        internal bool IsValid
        {
            get
            {
                // JsonUtility 按同一个结构读取 elements，校验时只检查对应类型的字段。
                switch (type)
                {
                    case "StaticPlatform":
                        return HasPlatformGeometry;
                    case "MovingPlatform":
                        return HasPlatformGeometry && IsPositive(speed) &&
                               MapData.IsFinite(endX) && MapData.IsFinite(endY) && (x != endX || y != endY);
                    case "BouncePad":
                        return HasPlatformGeometry && IsPositive(launchImpulse);
                    case "RopeBridge":
                        return MapData.IsFinite(startX) && MapData.IsFinite(endX) && startX < endX &&
                               MapData.IsFinite(y) && IsPositive(h) && segments >= 2;
                    case "RisingLava":
                        return MapData.IsFinite(startY) && MapData.IsFinite(maxY) && startY < maxY &&
                               IsPositive(riseSpeed) && MapData.IsFinite(delay) && delay >= 0f;
                    default:
                        return false;
                }
            }
        }
    }
}
