using System.Collections.Generic;
using UnityEngine;

namespace RyLib
{
    internal static class MapTiles
    {
        private const int LongSide = 4;

        internal static List<Rect> Shares(Rect area, Vector2 first)
        {
            int columns = Count(area.width, area.height);
            int rows = Count(area.height, area.width);
            Vector2 size = new Vector2(1f / columns, 1f / rows);

            List<Rect> shares = new List<Rect>();
            for (int i = 0; i < columns * rows; i++)
            {
                shares.Add(new Rect(i % columns * size.x, i / columns * size.y, size.x, size.y));
            }

            shares.Sort(delegate(Rect left, Rect right)
            {
                return Distance(area, left, first).CompareTo(Distance(area, right, first));
            });
            return shares;
        }

        internal static Rect InWorld(Rect area, Rect share)
        {
            return new Rect(area.xMin + share.x * area.width, area.yMin + share.y * area.height, share.width * area.width, share.height * area.height);
        }

        internal static RectInt InPixels(Rect share, int side)
        {
            Vector2Int low = Vector2Int.RoundToInt(share.min * side);
            Vector2Int high = Vector2Int.RoundToInt(share.max * side);
            return new RectInt(low, high - low);
        }

        internal static Rect Widen(Rect part, float share)
        {
            Vector2 extra = part.size * share;
            return Rect.MinMaxRect(part.xMin - extra.x, part.yMin - extra.y, part.xMax + extra.x, part.yMax + extra.y);
        }

        internal static Rect InView(Rect view, Rect share)
        {
            return new Rect((share.x - view.x) / view.width, (share.y - view.y) / view.height, share.width / view.width, share.height / view.height);
        }

        private static int Count(float side, float other)
        {
            if (side >= other) return LongSide;
            return Mathf.Clamp(Mathf.CeilToInt(LongSide * side / other), 1, LongSide);
        }

        private static float Distance(Rect area, Rect share, Vector2 point)
        {
            return (InWorld(area, share).center - point).sqrMagnitude;
        }
    }
}
