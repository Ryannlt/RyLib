using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RyLib
{
    internal sealed class MapPieces
    {
        internal const int TileSide = 2048;
        internal const int Guard = 32;
        internal const int GuardedSide = TileSide + Guard + Guard;

        private const int PieceSide = 512;
        private const int PiecesAcross = TileSide / PieceSide;
        private const int PieceCount = PiecesAcross * PiecesAcross;
        private const int ZoomLevels = 6;
        private const int BytesPerPixel = 3;

        private const int GrainSide = 4;
        private const float CoarseStep = 8f;
        private const float FineStep = 4f;
        private const float Half = 0.5f;

        private static readonly int[] GrainOrder = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        private static readonly int[] CoarseGrain = Grain(CoarseStep);
        private static readonly int[] FineGrain = Grain(FineStep);

        private sealed class Piece
        {
            public int Index;
            public Texture2D Texture;
        }

        private readonly Color32[] _pixels = new Color32[PieceSide * PieceSide];
        private readonly byte[] _bytes = new byte[PieceSide * PieceSide * BytesPerPixel];
        private readonly Queue<Piece> _ready = new Queue<Piece>();

        private Texture2D _tile;
        private bool _isClosed;
        private bool _hasFailed;

        internal Texture2D TakeTile()
        {
            Texture2D tile = _tile;
            _tile = null;
            return tile;
        }

        internal IEnumerator Copy(RenderTexture source)
        {
            CreateTile();
            int asked = 0;
            int placed = 0;
            while (placed < PieceCount)
            {
                yield return null;

                if (_hasFailed) throw new InvalidOperationException("a piece of the map could not be read back");
                if (asked < PieceCount) Ask(source, asked++);
                if (_ready.Count == 0) continue;

                Place(_ready.Dequeue());
                placed++;
            }
        }

        private void CreateTile()
        {
            _tile = new Texture2D(TileSide, TileSide, TextureFormat.DXT1, ZoomLevels, false);
            _tile.name = "RyLib Map Tile";
            _tile.wrapMode = TextureWrapMode.Clamp;
            _tile.Apply(false, true);
        }

        internal void Close()
        {
            _isClosed = true;
            while (_ready.Count > 0) UnityEngine.Object.Destroy(_ready.Dequeue().Texture);
            if (_tile != null) UnityEngine.Object.Destroy(_tile);
            _tile = null;
        }

        private void Ask(RenderTexture source, int index)
        {
            AsyncGPUReadback.Request(source, 0, Guard + Left(index), PieceSide, Guard + Bottom(index), PieceSide, 0, 1, TextureFormat.RGBA32,
                delegate(AsyncGPUReadbackRequest request) { Receive(request, index); });
        }

        private void Receive(AsyncGPUReadbackRequest request, int index)
        {
            if (_isClosed) return;

            if (request.hasError)
            {
                _hasFailed = true;
                return;
            }

            request.GetData<Color32>().CopyTo(_pixels);
            FillBytes();

            Piece piece = new Piece();
            piece.Index = index;
            piece.Texture = new Texture2D(PieceSide, PieceSide, TextureFormat.RGB24, true);
            piece.Texture.SetPixelData(_bytes, 0);
            _ready.Enqueue(piece);
        }

        private static int[] Grain(float step)
        {
            int[] grain = new int[GrainOrder.Length];
            for (int i = 0; i < grain.Length; i++) grain[i] = Mathf.RoundToInt(((GrainOrder[i] + Half) / grain.Length - Half) * step);
            return grain;
        }

        private static byte Shift(byte value, int by)
        {
            int moved = value + by;
            if (moved < 0) return 0;
            return moved > byte.MaxValue ? byte.MaxValue : (byte)moved;
        }

        private void FillBytes()
        {
            int at = 0;
            for (int i = 0; i < _pixels.Length; i++)
            {
                Color32 pixel = _pixels[i];
                int cell = i / PieceSide % GrainSide * GrainSide + i % GrainSide;
                _bytes[at++] = Shift(pixel.r, CoarseGrain[cell]);
                _bytes[at++] = Shift(pixel.g, FineGrain[cell]);
                _bytes[at++] = Shift(pixel.b, CoarseGrain[cell]);
            }
        }

        private void Place(Piece piece)
        {
            Texture2D texture = piece.Texture;
            texture.Apply(true, false);
            texture.Compress(false);
            texture.Apply(false, false);

            for (int level = 0; level < ZoomLevels; level++)
            {
                int side = PieceSide >> level;
                Graphics.CopyTexture(texture, 0, level, 0, 0, side, side, _tile, 0, level, Left(piece.Index) >> level, Bottom(piece.Index) >> level);
            }

            UnityEngine.Object.Destroy(texture);
        }

        private static int Left(int index)
        {
            return index % PiecesAcross * PieceSide;
        }

        private static int Bottom(int index)
        {
            return index / PiecesAcross * PieceSide;
        }
    }
}
