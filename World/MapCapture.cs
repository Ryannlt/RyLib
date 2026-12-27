using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace RyLib
{
    internal sealed class MapTile
    {
        public Rect Share;
        public Texture2D Texture;
    }

    internal struct MapSpace
    {
        public Rect Area;
        public Vector2 First;
        public float Top;
        public float Bottom;
    }

    internal sealed class MapCapture
    {
        private const int DepthBits = 24;
        private const float QuickLodBias = 4f;
        private const float MetersPerLodBias = 40f;
        private const float GuardShare = (float)MapPieces.Guard / MapPieces.TileSide;
        private const int CheckLevel = 6;
        private const int LayerCount = 32;
        private const float DifferentColor = 0.06f;
        private const int DifferentShare = 30;

        private static readonly Color Background = new Color(0.15f, 0.25f, 0.35f, 1f);
        private static readonly int[] HiddenLayers = { 5, 7, 8, 11, 12, 26, 29 };
        private static readonly string[] HiddenLayerWords = { "player", "character", "actor", "ragdoll", "horse" };

        internal readonly List<MapTile> Tiles = new List<MapTile>();

        private readonly MapSpace _space;
        private readonly MapScene _scene = new MapScene();
        private readonly MapPieces _pieces = new MapPieces();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Dictionary<string, double> _slowest = new Dictionary<string, double>();

        private IEnumerator _work;
        private IEnumerator _part;
        private Camera _camera;
        private RenderTexture _target;
        private Color32[] _samples;
        private string _step;
        private int _frames;

        internal RenderTexture Preview { get; private set; }

        internal bool IsShowable { get; private set; }

        internal bool HasFailed { get; private set; }

        internal MapCapture(MapSpace space)
        {
            _space = space;
            _work = Work();
        }

        internal void Step()
        {
            if (_work == null) return;

            _clock.Restart();
            bool isMore = false;
            try
            {
                isMore = Advance();
            }
            catch (Exception error)
            {
                Log.Error("the map image stopped at '" + _step + "': " + error);
                HasFailed = !IsShowable;
            }

            Time();
            if (!isMore) Finish();
        }

        internal void Close()
        {
            _work = null;
            _pieces.Close();
            ReleaseWorkspace();

            for (int i = 0; i < Tiles.Count; i++) UnityEngine.Object.Destroy(Tiles[i].Texture);
            Tiles.Clear();

            if (Preview != null) Release(Preview);
            Preview = null;
            IsShowable = false;
        }

        private bool Advance()
        {
            if (_part != null && _part.MoveNext()) return true;

            _part = null;
            return _work.MoveNext();
        }

        private IEnumerator Work()
        {
            _step = "preview";
            CreateCamera();
            DrawPreview();
            while (_samples == null) yield return null;

            if (IsOneColor(_samples))
            {
                Log.Warn("the overhead map came back as one flat color, so the map shows a plain grid instead.");
                HasFailed = true;
                yield break;
            }

            IsShowable = true;
            _step = "icons";
            _part = MapIcons.Prepare();
            yield return null;

            _target = CreateTarget(MapPieces.GuardedSide, true);
            _target.filterMode = FilterMode.Trilinear;
            List<Rect> shares = MapTiles.Shares(_space.Area, _space.First);
            for (int i = 0; i < shares.Count; i++)
            {
                yield return null;

                _step = "tile";
                DrawTile(MapTiles.Widen(MapTiles.InWorld(_space.Area, shares[i]), GuardShare));
                yield return null;

                _step = "shrink";
                MapShrink.Into(Preview, _target, shares[i]);
                yield return null;

                _step = "piece";
                _part = _pieces.Copy(_target);
                yield return null;

                AddTile(shares[i]);
            }
        }

        private void DrawPreview()
        {
            Preview = CreateTarget(MapPieces.TileSide, true);
            Draw(_space.Area, Preview, QuickLodBias);
            Preview.GenerateMips();
            AsyncGPUReadback.Request(Preview, CheckLevel, TextureFormat.RGBA32, delegate(AsyncGPUReadbackRequest request)
            {
                if (request.hasError) Log.Warn("the map image could not be checked.");
                _samples = request.hasError ? new Color32[0] : request.GetData<Color32>().ToArray();
            });
        }

        private void DrawTile(Rect part)
        {
            Draw(part, _target, Mathf.Max(part.width, part.height) / MetersPerLodBias);
        }

        private void AddTile(Rect share)
        {
            MapTile tile = new MapTile();
            tile.Share = share;
            tile.Texture = _pieces.TakeTile();
            Tiles.Add(tile);
        }

        private void Time()
        {
            _frames++;
            double time;
            _slowest.TryGetValue(_step, out time);
            _slowest[_step] = Math.Max(time, _clock.Elapsed.TotalMilliseconds);
        }

        private void Finish()
        {
            _work = null;
            _pieces.Close();
            ReleaseWorkspace();

            List<string> times = new List<string>();
            foreach (KeyValuePair<string, double> pair in _slowest) times.Add(pair.Key + " " + pair.Value.ToString("0.0"));
            Log.Info("map image of " + _space.Area.width.ToString("0") + " x " + _space.Area.height.ToString("0") + " m: " + Tiles.Count +
                     " tiles over " + _frames + " frames, slowest steps in ms: " + string.Join(", ", times.ToArray()) + ".");
        }

        private void ReleaseWorkspace()
        {
            if (_camera != null) UnityEngine.Object.Destroy(_camera.gameObject);
            _camera = null;
            if (_target != null) Release(_target);
            _target = null;
        }

        private static void Release(RenderTexture texture)
        {
            texture.Release();
            UnityEngine.Object.Destroy(texture);
        }

        private static RenderTexture CreateTarget(int side, bool hasZoomLevels)
        {
            RenderTexture target = new RenderTexture(side, side, DepthBits, RenderTextureFormat.ARGB32);
            target.name = "RyLib Map";
            target.useMipMap = hasZoomLevels;
            target.autoGenerateMips = false;
            target.wrapMode = TextureWrapMode.Clamp;
            target.Create();
            return target;
        }

        private void CreateCamera()
        {
            GameObject host = new GameObject("RyLib_MapCamera");
            host.transform.SetParent(World.Root, false);
            host.transform.position = new Vector3(_space.Area.center.x, _space.Top, _space.Area.center.y);
            host.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            _camera = host.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            _camera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Background;
            _camera.cullingMask = Mask();
            _camera.orthographic = true;
            _camera.nearClipPlane = 1f;
            _camera.farClipPlane = _space.Top - _space.Bottom;
            MatchMainCamera();
        }

        private void MatchMainCamera()
        {
            Camera main = GameView.ActiveCamera;
            if (main == null) return;

            _camera.renderingPath = main.renderingPath;
            _camera.allowHDR = main.allowHDR;
        }

        private void Draw(Rect part, RenderTexture target, float lodBias)
        {
            _camera.targetTexture = target;
            _camera.orthographicSize = part.yMax - part.center.y;
            _camera.aspect = part.width / part.height;
            _camera.projectionMatrix = Window(part);

            RenderTexture previous = RenderTexture.active;
            try
            {
                _scene.Hide(lodBias);
                _camera.Render();
            }
            finally
            {
                _scene.Restore();
                RenderTexture.active = previous;
            }
        }

        private Matrix4x4 Window(Rect part)
        {
            Vector2 low = part.min - _space.Area.center;
            Vector2 high = part.max - _space.Area.center;
            return Matrix4x4.Ortho(low.x, high.x, low.y, high.y, _camera.nearClipPlane, _camera.farClipPlane);
        }

        private static int Mask()
        {
            int mask = ~0;
            for (int i = 0; i < HiddenLayers.Length; i++) mask &= ~(1 << HiddenLayers[i]);

            for (int layer = 0; layer < LayerCount; layer++)
            {
                string name = LayerMask.LayerToName(layer).ToLowerInvariant();
                if (Array.Exists(HiddenLayerWords, name.Contains)) mask &= ~(1 << layer);
            }

            return mask;
        }

        private static bool IsOneColor(Color32[] samples)
        {
            if (samples.Length == 0) return false;

            Color mean = Color.clear;
            for (int i = 0; i < samples.Length; i++) mean += samples[i];
            mean /= samples.Length;

            int different = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                Color color = samples[i];
                float delta = Mathf.Abs(color.r - mean.r) + Mathf.Abs(color.g - mean.g) + Mathf.Abs(color.b - mean.b);
                if (delta > DifferentColor) different++;
            }

            return different < samples.Length / DifferentShare;
        }
    }
}
