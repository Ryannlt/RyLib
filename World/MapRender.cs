using System;
using System.Collections.Generic;
using HarmonyLib;
using HoldfastGame;
using UnityEngine;

namespace RyLib
{
    internal static class MapRender
    {
        private const float BattlePadShare = 0.15f;
        private const float BattlePadMinimum = 80f;
        private const float Headroom = 150f;
        private const float SettleSeconds = 1f;
        private const float NoSignalSeconds = 45f;
        private const float TerrainSwapSeconds = 10f;

        private static readonly List<Vector2> Points = new List<Vector2>();
        private static readonly List<Terrain> Chosen = new List<Terrain>();

        private static readonly AccessTools.FieldRef<UIMinimapPanelMapBorderAreaTrackingPointer, BoxCollider> BorderField =
            AccessTools.FieldRefAccess<UIMinimapPanelMapBorderAreaTrackingPointer, BoxCollider>("borderArea");

        internal enum State
        {
            Empty,
            Working,
            Ready,
            Failed
        }

        internal static State Status;
        internal static Rect Area;
        internal static Rect Battle;
        internal static float Top;

        private static readonly List<MapTile> NoTiles = new List<MapTile>();

        private static MapCapture _capture;
        private static float _bottom;
        private static int _steppedFrame = -1;
        private static float _loadedAt = -1f;
        private static float _settledAt;
        private static float _heldUntil;
        private static RoundGameDetails _settledRound;

        internal static Texture Preview
        {
            get { return (_capture == null) ? null : _capture.Preview; }
        }

        internal static List<MapTile> Tiles
        {
            get { return (_capture == null) ? NoTiles : _capture.Tiles; }
        }

        internal static void Tick()
        {
            if (_steppedFrame == Time.frameCount) return;
            _steppedFrame = Time.frameCount;

            if (!IsMapReady()) return;
            Request();
            Step();
        }

        private static bool IsMapReady()
        {
            if (!ClientHoldfastGameStateManager.Instance.LevelRunning)
            {
                _loadedAt = -1f;
                return false;
            }

            if (_loadedAt < 0f) _loadedAt = Time.unscaledTime;
            if (Time.unscaledTime < _heldUntil) return false;
            if (_settledRound != null && _settledRound == CurrentRound()) return Time.unscaledTime - _settledAt > SettleSeconds;
            return Time.unscaledTime - _loadedAt > NoSignalSeconds;
        }

        internal static RoundGameDetails CurrentRound()
        {
            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            return (client == null || client.clientGameManager == null) ? null : client.clientGameManager.CurrentRoundGameDetails;
        }

        internal static void MarkSettled(RoundGameDetails round)
        {
            _settledRound = round;
            _settledAt = Time.unscaledTime;
            _heldUntil = 0f;
        }

        internal static void HoldForTerrainSwap()
        {
            _heldUntil = Time.unscaledTime + TerrainSwapSeconds;
        }

        private static void Request()
        {
            if (Status != State.Empty) return;

            if (!MeasureSafely())
            {
                Status = State.Failed;
                Log.Warn("no map border or terrain was found, so the map shows a plain grid sized to the players.");
                return;
            }

            MapSpace space = new MapSpace();
            space.Area = Area;
            space.First = Battle.center;
            space.Top = Top;
            space.Bottom = _bottom;
            _capture = new MapCapture(space);
            Status = State.Working;
        }

        private static bool MeasureSafely()
        {
            try
            {
                return Measure();
            }
            catch (Exception error)
            {
                Log.Error("the map could not be measured: " + error);
                return false;
            }
        }

        private static void Step()
        {
            if (_capture == null) return;

            _capture.Step();
            if (_capture.HasFailed) Status = State.Failed;
            else if (_capture.IsShowable) Status = State.Ready;
        }

        internal static void Invalidate()
        {
            if (_capture != null) _capture.Close();
            _capture = null;
            _loadedAt = -1f;
            _settledRound = null;
            Status = State.Empty;
        }

        private static bool Measure()
        {
            Bounds bounds = new Bounds();
            bool found = false;

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            UIMinimapPanelTracking tracking = (client == null) ? null : client.uiMinimapPanelTracking;
            if (tracking != null)
            {
                for (int i = 0; i < tracking.allTrackingPointers.Count; i++)
                {
                    UIMinimapPanelMapBorderAreaTrackingPointer border =
                        tracking.allTrackingPointers[i] as UIMinimapPanelMapBorderAreaTrackingPointer;
                    if (border == null) continue;

                    BoxCollider box = BorderField(border);
                    if (box == null) continue;

                    if (found) bounds.Encapsulate(box.bounds);
                    else bounds = box.bounds;
                    found = true;
                }
            }

            bool fromBorder = found;
            float top = float.MinValue;
            Terrain[] terrains = fromBorder ? Terrain.activeTerrains : PlayTerrains();
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                if (terrain == null || terrain.terrainData == null) continue;

                Vector3 size = terrain.terrainData.size;
                Vector3 origin = terrain.transform.position;
                top = Mathf.Max(top, origin.y + size.y);

                if (fromBorder) continue;

                Bounds piece = new Bounds(origin + size * 0.5f, size);
                if (found) bounds.Encapsulate(piece);
                else bounds = piece;
                found = true;
            }

            if (!found || bounds.size.x < 10f || bounds.size.z < 10f) return false;

            float margin = Mathf.Max(bounds.size.x, bounds.size.z) * 0.02f;
            Area = new Rect(bounds.min.x - margin, bounds.min.z - margin, bounds.size.x + margin * 2f, bounds.size.z + margin * 2f);
            Top = Mathf.Max(top, bounds.max.y) + Headroom;
            _bottom = Mathf.Min(bounds.min.y, 0f) - 100f;
            Battle = BattleArea();
            return true;
        }

        internal static Rect FreshBattle()
        {
            if (Area.width > 1f && Area.height > 1f) Battle = BattleArea();
            return Battle;
        }

        private static Rect BattleArea()
        {
            CollectBattlePoints(Points);

            int count = 0;
            Vector2 min = Vector2.zero;
            Vector2 max = Vector2.zero;
            for (int i = 0; i < Points.Count; i++)
            {
                Vector2 flat = Points[i];
                if (!Area.Contains(flat)) continue;

                if (count == 0)
                {
                    min = max = flat;
                }
                else
                {
                    min = Vector2.Min(min, flat);
                    max = Vector2.Max(max, flat);
                }

                count++;
            }

            Points.Clear();
            if (count < 2) return Area;

            Vector2 size = max - min;
            float pad = Mathf.Max(Mathf.Max(size.x, size.y) * BattlePadShare, BattlePadMinimum);
            return Rect.MinMaxRect(Mathf.Max(min.x - pad, Area.xMin), Mathf.Max(min.y - pad, Area.yMin),
                Mathf.Min(max.x + pad, Area.xMax), Mathf.Min(max.y + pad, Area.yMax));
        }

        private static void CollectBattlePoints(List<Vector2> into)
        {
            into.Clear();

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null || client.clientSpawnSectionManager == null) return;

            Dictionary<int, SpawnSection> sections = client.clientSpawnSectionManager.availableSpawnSections;
            if (sections == null) return;

            foreach (SpawnSection section in sections.Values)
            {
                if (section == null || !section.gameObject.activeInHierarchy) continue;

                Vector3 position = section.WorldPosition;
                if (position.sqrMagnitude >= 0.01f) into.Add(new Vector2(position.x, position.z));

                SpawnSectionCapturePoint point = section.spawnSectionCapturePoint;
                if (point == null || !point.gameObject.activeInHierarchy) continue;

                Vector3 objective = point.transform.position;
                if (objective.sqrMagnitude >= 0.01f) into.Add(new Vector2(objective.x, objective.z));
            }
        }

        private static Terrain[] PlayTerrains()
        {
            Terrain[] all = Terrain.activeTerrains;
            Chosen.Clear();

            CollectBattlePoints(Points);
            for (int i = 0; i < all.Length; i++)
            {
                if (Covers(all[i], Points)) Chosen.Add(all[i]);
            }

            if (Chosen.Count == 0)
            {
                PlayerPoints(Points);
                if (Points.Count > 0)
                {
                    Vector2 centroid = Vector2.zero;
                    for (int i = 0; i < Points.Count; i++) centroid += Points[i];
                    centroid /= Points.Count;
                    Points.Clear();
                    Points.Add(centroid);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (Covers(all[i], Points)) Chosen.Add(all[i]);
                    }
                }
            }

            if (Chosen.Count == 0)
            {
                Terrain largest = null;
                float area = 0f;
                for (int i = 0; i < all.Length; i++)
                {
                    Terrain terrain = all[i];
                    if (terrain == null || terrain.terrainData == null) continue;

                    float size = terrain.terrainData.size.x * terrain.terrainData.size.z;
                    if (size <= area) continue;

                    area = size;
                    largest = terrain;
                }

                if (largest != null) Chosen.Add(largest);
            }

            Points.Clear();
            if (Chosen.Count == 0) return all;

            if (Chosen.Count < all.Length) Log.Info("map area fitted to " + Chosen.Count + " of " + all.Length + " terrains.");
            return Chosen.ToArray();
        }

        private static bool Covers(Terrain terrain, List<Vector2> points)
        {
            if (terrain == null || terrain.terrainData == null) return false;

            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 point = points[i];
                if (point.x >= origin.x && point.y >= origin.z && point.x <= origin.x + size.x && point.y <= origin.z + size.z) return true;
            }

            return false;
        }

        private static void PlayerPoints(List<Vector2> into)
        {
            into.Clear();

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null || client.clientRoundPlayerManager == null) return;

            List<ClientRoundPlayerProxy> players = client.clientRoundPlayerManager.roundPlayersList;
            for (int i = 0; i < players.Count; i++)
            {
                ClientRoundPlayerProxy player = players[i];
                if (player == null || player.PlayerTransformData == null || player.PlayerBase == null || !player.PlayerBase.SpawnedAndAlive) continue;

                Vector3 position = player.PlayerTransformData.position;
                into.Add(new Vector2(position.x, position.z));
            }
        }
    }

    [HarmonyPatch(typeof(GameOptionsManagerCollection), nameof(GameOptionsManagerCollection.InitializeOnMap))]
    internal static class MapSettledPatch
    {
        private static void Prefix(ref Action callback)
        {
            Action original = callback;
            RoundGameDetails round = MapRender.CurrentRound();
            MapRender.MarkSettled(null);
            callback = delegate
            {
                MapRender.MarkSettled(round);
                if (original != null) original();
            };
        }
    }

    [HarmonyPatch(typeof(GraphicsOptionsManager), nameof(GraphicsOptionsManager.ReplaceMicroSplatData))]
    internal static class TerrainSwapPatch
    {
        private static void Prefix(bool switchMicroSplat)
        {
            if (switchMicroSplat) MapRender.HoldForTerrainSwap();
        }
    }
}
