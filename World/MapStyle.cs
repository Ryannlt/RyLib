using BepInEx.Configuration;

namespace RyLib
{
    public static class MapStyle
    {
        public static ConfigEntry<float> IconSize;
        public static ConfigEntry<bool> ShowShips;
        public static ConfigEntry<bool> HideCrew;
        public static ConfigEntry<bool> SharpGround;

        internal static void Bind(ConfigFile config)
        {
            IconSize = config.Bind("Map", "IconSize", 22f, new ConfigDescription(
                "Size of the class icons on the P menu map, in pixels.", new AcceptableValueRange<float>(10f, 40f)));
            ShowShips = config.Bind("Map", "ShowShips", true,
                "Draw ships and boats on the P menu map.");
            HideCrew = config.Bind("Map", "HideCrew", true,
                "Hide the players aboard a ship on the P menu map. They are listed when the ship is selected.");
            SharpGround = config.Bind("Map", "SharpGround", false,
                "Draw distant ground in full shape while you play, so it stops covering rivers and lakes. Costs some frame rate. The map image is always drawn this way.");
        }
    }
}
