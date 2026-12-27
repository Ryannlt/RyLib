using System.Collections.Generic;
using HoldfastGame;
using UnityEngine;
using VolumetricFogAndMist2;

namespace RyLib
{
    internal sealed class MapScene
    {
        private const float TreeMeters = 5000f;
        private const float FullGroundDetail = 0f;

        private static readonly string[] FogKeywords = { "FOG_LINEAR", "FOG_EXP", "FOG_EXP2" };
        private static readonly int HeightFog = Shader.PropertyToID("AHF_Enabled");

        private struct TerrainState
        {
            public Terrain Terrain;
            public bool Heightmap;
            public bool Foliage;
            public float TreeDistance;
            public float PixelError;
        }

        private readonly List<string> _keywords = new List<string>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<TerrainState> _terrains = new List<TerrainState>();

        private bool _isHidden;
        private bool _fog;
        private float _heightFog;
        private float _ambient;
        private float _lodBias;
        private TerrainQualityOverrides _terrainOverrides;

        internal void Hide(float lodBias)
        {
            _isHidden = true;
            HideFog();

            _ambient = RenderSettings.ambientIntensity;
            _lodBias = QualitySettings.lodBias;
            _terrainOverrides = QualitySettings.terrainQualityOverrides;
            RenderSettings.ambientIntensity = Mathf.Max(_ambient, 1f);
            QualitySettings.lodBias = Mathf.Max(_lodBias, lodBias);
            QualitySettings.terrainQualityOverrides = TerrainQualityOverrides.None;

            HideMovers();
            HideAll(Object.FindObjectsOfType<ParticleSystemRenderer>());
            HideAll(Object.FindObjectsOfType<TrailRenderer>());
            Hide(World.Root.gameObject);
            ShowTerrains();
        }

        internal void Restore()
        {
            if (!_isHidden) return;
            _isHidden = false;

            RestoreFog();
            RenderSettings.ambientIntensity = _ambient;
            QualitySettings.lodBias = _lodBias;
            QualitySettings.terrainQualityOverrides = _terrainOverrides;

            for (int i = 0; i < _hidden.Count; i++)
            {
                if (_hidden[i] != null) _hidden[i].enabled = true;
            }

            _hidden.Clear();
            RestoreTerrains();
        }

        private void HideFog()
        {
            _fog = RenderSettings.fog;
            _heightFog = Shader.GetGlobalFloat(HeightFog);
            RenderSettings.fog = false;
            Shader.SetGlobalFloat(HeightFog, 0f);

            for (int i = 0; i < FogKeywords.Length; i++)
            {
                if (!Shader.IsKeywordEnabled(FogKeywords[i])) continue;
                Shader.DisableKeyword(FogKeywords[i]);
                _keywords.Add(FogKeywords[i]);
            }

            for (int i = 0; i < VolumetricFog.volumetricFogs.Count; i++) Hide(VolumetricFog.volumetricFogs[i]);

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client != null) Hide(client.heightFogGlobal);
        }

        private void RestoreFog()
        {
            RenderSettings.fog = _fog;
            Shader.SetGlobalFloat(HeightFog, _heightFog);
            for (int i = 0; i < _keywords.Count; i++) Shader.EnableKeyword(_keywords[i]);
            _keywords.Clear();
        }

        private void ShowTerrains()
        {
            Terrain[] terrains = Terrain.activeTerrains;
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                TerrainState state = new TerrainState();
                state.Terrain = terrain;
                state.Heightmap = terrain.drawHeightmap;
                state.Foliage = terrain.drawTreesAndFoliage;
                state.TreeDistance = terrain.treeDistance;
                state.PixelError = terrain.heightmapPixelError;
                _terrains.Add(state);

                terrain.drawHeightmap = true;
                terrain.drawTreesAndFoliage = true;
                terrain.treeDistance = Mathf.Max(terrain.treeDistance, TreeMeters);
                terrain.heightmapPixelError = FullGroundDetail;
            }
        }

        private void RestoreTerrains()
        {
            for (int i = 0; i < _terrains.Count; i++)
            {
                TerrainState state = _terrains[i];
                if (state.Terrain == null) continue;

                state.Terrain.drawHeightmap = state.Heightmap;
                state.Terrain.drawTreesAndFoliage = state.Foliage;
                state.Terrain.treeDistance = state.TreeDistance;
                state.Terrain.heightmapPixelError = state.PixelError;
            }

            _terrains.Clear();
        }

        private void HideMovers()
        {
            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null) return;

            HidePlayers(client.clientRoundPlayerManager);
            HideHorses(client.clientVehicleManager);
            if (client.clientShipManager != null) HideShips(client.clientShipManager.GetAllRoundShips());
        }

        private void HidePlayers(ClientRoundPlayerManager players)
        {
            if (players == null) return;

            List<ClientRoundPlayerProxy> remotes = players.roundPlayersList;
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i] != null) Hide(remotes[i].PlayerObject);
            }

            if (players.LocalPlayer != null) Hide(players.LocalPlayer.PlayerObject);
        }

        private void HideHorses(ClientVehicleManager vehicles)
        {
            if (vehicles == null || vehicles.RoundVehicles == null) return;

            foreach (RoundVehicleRepresentation vehicle in vehicles.RoundVehicles.Values)
            {
                if (vehicle != null) Hide(vehicle.VehicleObject);
            }
        }

        private void HideShips(dfList<RoundShipRepresentation> ships)
        {
            if (ships == null) return;

            for (int i = 0; i < ships.Count; i++)
            {
                if (ships[i] != null && ships[i].ShipObject != null) HideShip(ships[i]);
            }

            ships.Release();
        }

        private void HideShip(RoundShipRepresentation ship)
        {
            Hide(ship.ShipObject);

            SmoothMover smoother = ship.ShipObject.GetComponent<SmoothMover>();
            if (smoother != null && smoother.smoothedBody != null) Hide(smoother.smoothedBody.gameObject);

            ShipCommon common = ship.ShipCommon;
            if (common != null && common.walkablePlatformColliderGroup != null) Hide(common.walkablePlatformColliderGroup.dynamicColliderObject);
        }

        private void Hide(Component part)
        {
            if (part != null) Hide(part.gameObject);
        }

        private void Hide(GameObject root)
        {
            if (root != null) HideAll(root.GetComponentsInChildren<Renderer>(true));
        }

        private void HideAll(Renderer[] renderers)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || !renderers[i].enabled) continue;

                renderers[i].enabled = false;
                _hidden.Add(renderers[i]);
            }
        }
    }
}
