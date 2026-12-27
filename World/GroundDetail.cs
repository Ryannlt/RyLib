using System.Collections.Generic;
using UnityEngine;

namespace RyLib
{
    internal static class GroundDetail
    {
        private const float SharpPixelError = 1f;

        private struct GameValue
        {
            internal float PixelError;
            internal TerrainQualityOverrides Overrides;
        }

        private static readonly Dictionary<int, GameValue> GameValues = new Dictionary<int, GameValue>();

        internal static void Tick()
        {
            int level = QualitySettings.GetQualityLevel();
            bool isSharp = GameValues.ContainsKey(level);
            bool wantsSharp = MapStyle.SharpGround != null && MapStyle.SharpGround.Value;
            if (isSharp == wantsSharp) return;

            if (wantsSharp) Sharpen(level);
            else Restore(level);
        }

        private static void Sharpen(int level)
        {
            GameValue value;
            value.PixelError = QualitySettings.terrainPixelError;
            value.Overrides = QualitySettings.terrainQualityOverrides;
            GameValues[level] = value;

            QualitySettings.terrainPixelError = SharpPixelError;
            QualitySettings.terrainQualityOverrides = value.Overrides | TerrainQualityOverrides.PixelError;
        }

        private static void Restore(int level)
        {
            GameValue value = GameValues[level];
            GameValues.Remove(level);

            QualitySettings.terrainPixelError = value.PixelError;
            QualitySettings.terrainQualityOverrides = value.Overrides;
        }
    }
}
