using System.Collections;
using System.Collections.Generic;
using HoldfastGame;

namespace RyLib
{
    internal static class MapIcons
    {
        internal static IEnumerator Prepare()
        {
            IEnumerator classes = ClassIcons.Prepare();
            while (classes.MoveNext()) yield return null;

            foreach (ShipType type in ShipTypes())
            {
                ShipIcons.Prepare(type);
                yield return null;
            }
        }

        private static HashSet<ShipType> ShipTypes()
        {
            HashSet<ShipType> types = new HashSet<ShipType>();
            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null || client.clientShipManager == null) return types;

            dfList<RoundShipRepresentation> ships = client.clientShipManager.GetAllRoundShips();
            if (ships == null) return types;

            for (int i = 0; i < ships.Count; i++)
            {
                if (ships[i] != null && ships[i].ShipCommon != null) types.Add(ships[i].ShipCommon.shipType);
            }

            ships.Release();
            return types;
        }
    }
}
