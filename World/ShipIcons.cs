using System;
using System.Collections.Generic;
using HoldfastGame;
using UnityEngine;

namespace RyLib
{
    internal static class ShipIcons
    {
        private static readonly Dictionary<ShipType, Sprite> Cache = new Dictionary<ShipType, Sprite>();
        private static readonly HashSet<ShipType> Missing = new HashSet<ShipType>();

        internal static Sprite Icon(ShipType type)
        {
            Sprite icon;
            if (Cache.TryGetValue(type, out icon) && icon != null) return icon;
            if (Missing.Contains(type)) return Fallback;

            icon = FromDetails(type);
            if (icon == null)
            {
                Missing.Add(type);
                Log.Warn("map icon for ship type " + type + " was not found, so it is drawn as a diamond until the next round.");
                return Fallback;
            }

            Cache[type] = icon;
            return icon;
        }

        internal static void Prepare(ShipType type)
        {
            Sprite known;
            if (Cache.TryGetValue(type, out known) && known != null) return;

            Sprite icon = FromDetails(type);
            if (icon != null) Cache[type] = icon;
        }

        internal static void Retry()
        {
            Missing.Clear();
        }

        internal static string Label(ShipType type)
        {
            switch (type)
            {
                case ShipType.Schooner2Gun: return "2-Gun Schooner";
                case ShipType.Schooner8Gun: return "8-Gun Schooner";
                case ShipType.SchoonerLanding: return "Landing Schooner";
                case ShipType.Brigsloop13Gun: return "13-Gun Brig-Sloop";
                case ShipType.Corvette8Gun: return "8-Gun Corvette";
                case ShipType.Frigate50Gun: return "50-Gun Frigate";
                case ShipType.Gunboat: return "Gunboat";
                case ShipType.Rocketboat: return "Rocket Boat";
                case ShipType.Rowboat: return "Rowboat";
                case ShipType.WW1Rowboat: return "Rowboat";
                case ShipType.WW1Gunboat: return "Gunboat";
                case ShipType.WW1Steamboat2Gun: return "Steamboat";
                default: return type.ToString();
            }
        }

        private static Sprite Fallback
        {
            get { return Glyphs.Class(ClassShape.Diamond); }
        }

        private static Sprite FromDetails(ShipType type)
        {
            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null || client.shipClientDetailsRespository == null) return null;

            try
            {
                ShipClientDetailsInfo details = client.shipClientDetailsRespository.ResolveDetails(type);
                if (details == null) return null;

                Sprite source = (details.topBarSprite != null) ? details.topBarSprite : details.thumbnailSprite;
                if (source == null) return null;

                Sprite icon = Tintable.From(source);
                if (icon != null) Log.Info("map icon for ship type " + type + ": " + source.name + ".");
                return icon;
            }
            catch (Exception error)
            {
                Log.Warn("map icon for ship type " + type + " could not be converted: " + error.Message);
                return null;
            }
        }
    }
}
