using UnityEngine;

namespace RyLib
{
    internal static class MapShrink
    {
        private const float KeptShare = (float)MapPieces.TileSide / MapPieces.GuardedSide;
        private const float GuardShare = (float)MapPieces.Guard / MapPieces.GuardedSide;

        internal static void Into(RenderTexture whole, RenderTexture tile, Rect share)
        {
            RectInt place = MapTiles.InPixels(share, whole.width);
            RenderTexture previous = RenderTexture.active;
            RenderTexture small = RenderTexture.GetTemporary(place.width, place.height, 0, whole.format);

            tile.GenerateMips();
            Graphics.Blit(tile, small, Vector2.one * KeptShare, Vector2.one * GuardShare);
            Graphics.CopyTexture(small, 0, 0, 0, 0, place.width, place.height, whole, 0, 0, place.x, place.y);
            whole.GenerateMips();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(small);
        }
    }
}
