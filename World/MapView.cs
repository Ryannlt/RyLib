using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using HoldfastGame;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RyLib
{
    internal sealed class MapSurface : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        internal MapView View;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (View != null) View.Click(eventData);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (View != null) View.BeginDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (View != null) View.Drag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (View != null) View.EndDrag();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (View != null) View.Scroll(eventData);
        }
    }

    internal sealed class MapView
    {
        private const float MapSize = 780f;
        private const float PanelWidth = 250f;
        private const float LegendGap = 10f;
        private const float LegendCellWidth = 150f;
        private const float AvailableSeconds = 2f;
        private const float Margin = 25f;
        private const float Gap = 20f;
        private const float TopOffset = 135f;
        private const float RefreshSeconds = 0.1f;
        private const float FillSeconds = 0.2f;
        private const float CountSeconds = 0.5f;
        private const float CameraSize = 22f;
        private const float MarkerSize = 30f;
        private const float MarkerSeconds = 1.5f;
        private const float LegendRowHeight = 22f;
        private const float LegendIcon = 15f;
        private const float ButtonHeight = 44f;
        private const float GridMeters = 100f;
        private const float ZoomStep = 1.25f;
        private const float MinView = 0.125f;
        private const float FullViewShare = 0.85f;
        private const float HaloScale = 1.25f;
        private const float SlayArmSeconds = 4f;
        private const float IconStep = 2f;
        private const float ShipScale = 2f;
        private const float BoatScale = 1.3f;
        private const float ShipPick = 1.6f;
        private const float SinkingAlpha = 0.4f;
        private const float CrewRowHeight = 24f;
        private const float ShipSendSeconds = 1f;
        private const float LandMargin = 1f;

        private static readonly Color SelfColor = Color.white;
        private static readonly Color SelectedColor = new Color(1f, 0.9f, 0.3f);
        private static readonly Color TargetColor = new Color(0.35f, 1f, 0.45f);
        private static readonly Color LegendColor = new Color(0.85f, 0.86f, 0.88f);
        private static readonly Color FrameColor = new Color(0.05f, 0.06f, 0.07f, 0.92f);
        private static readonly Color TipColor = new Color(0.05f, 0.05f, 0.06f, 0.9f);
        private static readonly Rect FullView = new Rect(0f, 0f, 1f, 1f);
        private static readonly List<MapView> Views = new List<MapView>();

        private sealed class Dot
        {
            public int PlayerId;
            public RectTransform Root;
            public Image Halo;
            public Image Icon;
            public Vector2 Local;
            public string Name;
            public string Detail;
            public bool Seen;
            public bool Hidden;
        }

        private sealed class ShipDot
        {
            public int ShipId;
            public Image Icon;
            public ShipCommon Common;
            public Vector2 Local;
            public Vector3 World;
            public Vector3 Deck;
            public float Size;
            public string Name;
            public string Detail;
            public FactionCountry Faction;
            public int Crew;
            public bool Seen;
            public bool Hidden;
        }

        private sealed class CrewRow
        {
            public GameObject Root;
            public Image Icon;
            public TMP_Text Text;
            public int PlayerId = -1;
        }

        private struct CrewMember
        {
            public int PlayerId;
            public string Name;
            public string Detail;
            public FactionCountry Faction;
            public ClassKind Kind;
        }

        private sealed class Overlay
        {
            public Image Image;
            public Vector3 World;
            public Vector2 Local;
            public string Tooltip;
            public bool OnPlayer;
            public int PlayerId;
            public bool Active;
        }

        private sealed class LegendRow
        {
            public GameObject Root;
            public Image Icon;
            public TMP_Text Text;
        }

        private static float IconSize
        {
            get { return (MapStyle.IconSize == null) ? 22f : Mathf.Clamp(MapStyle.IconSize.Value, 10f, 40f); }
        }

        private static float PickRadius
        {
            get { return Mathf.Max(10f, IconSize * 0.55f); }
        }

        private readonly Page _page;
        private readonly TMP_Text _template;
        private readonly Dictionary<int, Dot> _dots = new Dictionary<int, Dot>();
        private readonly List<Dot> _dotPool = new List<Dot>();
        private readonly List<int> _gone = new List<int>();
        private readonly List<Overlay> _overlays = new List<Overlay>();
        private readonly Dictionary<int, Color> _outlines = new Dictionary<int, Color>();
        private readonly Dictionary<int, string> _outlineTips = new Dictionary<int, string>();
        private readonly StringBuilder _text = new StringBuilder();

        private readonly Dictionary<FactionCountry, int> _factionTotals = new Dictionary<FactionCountry, int>();
        private readonly Dictionary<FactionCountry, int> _factionAlive = new Dictionary<FactionCountry, int>();
        private readonly List<FactionCountry> _factionOrder = new List<FactionCountry>();
        private readonly List<LegendRow> _factionRows = new List<LegendRow>();
        private readonly Comparison<FactionCountry> _byTotal;
        private readonly int[] _kindCounts = new int[ClassIcons.KindCount];
        private readonly bool[] _kindAvailable = new bool[ClassIcons.KindCount];
        private readonly List<LegendRow> _classRows = new List<LegendRow>();
        private readonly Dictionary<int, ShipDot> _ships = new Dictionary<int, ShipDot>();
        private readonly List<ShipDot> _shipPool = new List<ShipDot>();
        private readonly List<int> _goneShips = new List<int>();
        private readonly Dictionary<int, int> _crewOf = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _crewCount = new Dictionary<int, int>();
        private readonly HashSet<int> _crewMatch = new HashSet<int>();
        private readonly List<CrewMember> _crew = new List<CrewMember>();
        private readonly List<CrewRow> _crewRows = new List<CrewRow>();
        private readonly List<FactionCountry> _teams = new List<FactionCountry>();
        private readonly StringBuilder _crewKey = new StringBuilder();
        private readonly Comparison<CrewMember> _byFaction;

        private readonly RectTransform _frame;
        private readonly RawImage _image;
        private readonly AspectRatioFitter _fitter;
        private readonly RectTransform _tileRoot;
        private readonly List<RawImage> _tiles = new List<RawImage>();
        private readonly RectTransform _shipRoot;
        private readonly RectTransform _dotRoot;
        private readonly RectTransform _overlayRoot;
        private readonly RectTransform _markRoot;
        private readonly Image _cameraMark;
        private readonly Image _selectMark;
        private readonly Image _selfMark;
        private readonly Image _targetMark;
        private readonly TMP_Text _heading;
        private readonly TMP_Text _info;
        private readonly RectTransform _buttons;
        private readonly TMP_Text _count;
        private readonly RectTransform _factionRoot;
        private readonly RectTransform _legendRoot;
        private readonly RectTransform _tip;
        private readonly TMP_Text _tipText;
        private readonly GameObject _crewView;
        private readonly RectTransform _crewContent;
        private readonly GameObject _spacer;
        private readonly GameObject _teamRow;

        private bool _showing;
        private string[] _filter = new string[0];
        private float _nextRefresh;
        private float _nextFill;
        private float _nextCount;
        private float _nextAvailable;
        private int _selected = -1;
        private string _selectedName;
        private string _selectedDetail;
        private int _selfId = -1;
        private bool _panning;
        private Vector2 _panLast;
        private bool _sending;
        private int _sendTarget = -1;
        private string _sendName;
        private Vector3 _targetWorld;
        private float _targetUntil;
        private int _slayArmed = -1;
        private float _slayArmedUntil;
        private Rect _area;
        private bool _hasArea;
        private bool _grid;
        private Rect _view = FullView;
        private MapRender.State _shown = (MapRender.State)(-1);
        private bool _admin;
        private FactionCountry _viewer = FactionCountry.None;
        private FactionCountry _team = FactionCountry.None;
        private int _ship = -1;
        private string _shownCrew;
        private int _backShip = -1;
        private int _sendShip = -1;
        private int _pendingShip = -1;
        private float _pendingAt;
        private int _removeArmed = -1;
        private float _removeArmedUntil;

        internal MapView(Page page, RectTransform root, TMP_Text template, TMP_InputField search)
        {
            _page = page;
            _template = template;
            _byTotal = delegate(FactionCountry left, FactionCountry right)
            {
                int order = _factionTotals[right].CompareTo(_factionTotals[left]);
                return (order != 0) ? order : ((int)left).CompareTo((int)right);
            };
            _byFaction = delegate(CrewMember left, CrewMember right)
            {
                int order = ((int)left.Faction).CompareTo((int)right.Faction);
                return (order != 0) ? order : string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
            };

            _frame = Box("Map Frame", root, new Vector2(Margin, -TopOffset), new Vector2(MapSize, MapSize));
            Image back = _frame.gameObject.AddComponent<Image>();
            back.color = FrameColor;
            back.raycastTarget = false;

            GameObject imageHost = new GameObject("Map Image", typeof(RectTransform));
            imageHost.transform.SetParent(_frame, false);
            Stretch((RectTransform)imageHost.transform);

            _image = imageHost.AddComponent<RawImage>();
            _image.color = Color.white;
            _image.raycastTarget = true;
            imageHost.AddComponent<RectMask2D>();

            _fitter = imageHost.AddComponent<AspectRatioFitter>();
            _fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            _fitter.aspectRatio = 1f;

            imageHost.AddComponent<MapSurface>().View = this;

            _tileRoot = Layer("Tiles", _image.rectTransform);
            _shipRoot = Layer("Ships", _image.rectTransform);
            _dotRoot = Layer("Dots", _image.rectTransform);
            _overlayRoot = Layer("Overlays", _image.rectTransform);
            _markRoot = Layer("Marks", _image.rectTransform);

            _cameraMark = Mark(_overlayRoot, Glyphs.Arrow, CameraSize);
            _cameraMark.color = SelfColor;
            _cameraMark.gameObject.SetActive(false);

            _selfMark = Mark(_markRoot, Glyphs.Ring, IconSize * 1.7f);
            _selfMark.color = SelfColor;
            _selfMark.gameObject.SetActive(false);

            _selectMark = Mark(_markRoot, Glyphs.Brackets, IconSize + 16f);
            _selectMark.color = SelectedColor;
            _selectMark.gameObject.SetActive(false);

            _targetMark = Mark(_markRoot, Glyphs.Crosshair, MarkerSize);
            _targetMark.color = TargetColor;
            _targetMark.gameObject.SetActive(false);

            RectTransform panel = Box("Map Panel", root, new Vector2(Margin + MapSize + Gap, -TopOffset), new Vector2(PanelWidth, MapSize));
            VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 8f;
            column.childAlignment = TextAnchor.UpperLeft;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            _heading = Text(template, panel, 22f, TextAlignmentOptions.TopLeft);
            _heading.enableWordWrapping = false;
            _heading.overflowMode = TextOverflowModes.Ellipsis;
            _heading.fontSizeMin = 12f;
            _heading.fontSizeMax = 22f;
            _heading.enableAutoSizing = true;
            Height(_heading.gameObject, 34f);

            _info = Text(template, panel, 15f, TextAlignmentOptions.TopLeft);
            _info.enableWordWrapping = true;
            Height(_info.gameObject, 70f);

            _buttons = Stack("Buttons", panel, 6f);
            _crewView = CrewView(panel, out _crewContent);

            _spacer = new GameObject("Spacer", typeof(RectTransform));
            _spacer.transform.SetParent(panel, false);
            Element(_spacer).flexibleHeight = 1f;

            RectTransform views = Pair("View Buttons", panel);
            AddAction(views, RyLibPlugin.Guid, "Battle Area", StockIcon.Maps, delegate { SetView(BattleView()); }, true);
            AddAction(views, RyLibPlugin.Guid, "Whole Map", StockIcon.Maps, delegate { SetView(FullView); }, true);

            RectTransform sizes = Pair("Icon Size Buttons", panel);
            AddAction(sizes, RyLibPlugin.Guid, "Icons -", StockIcon.Players, delegate { Resize(-IconStep); }, true);
            AddAction(sizes, RyLibPlugin.Guid, "Icons +", StockIcon.Players, delegate { Resize(IconStep); }, true);

            Control teams = AddControl(panel, TeamSpec(), false);
            _teamRow = (teams == null) ? null : teams.Root;
            if (_teamRow != null) _teamRow.SetActive(false);

            _count = Text(template, panel, 16f, TextAlignmentOptions.Left);
            Height(_count.gameObject, 24f);

            _factionRoot = Stack("Factions", panel, 2f);

            float legendWidth = MapSize + Gap + PanelWidth;
            float legendTop = TopOffset + MapSize + LegendGap;
            _legendRoot = Box("Map Legend", root, new Vector2(Margin, -legendTop), new Vector2(legendWidth, LegendRowHeight * 3f + 4f));
            GridLayoutGroup grid = _legendRoot.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(LegendCellWidth, LegendRowHeight);
            grid.spacing = new Vector2(0f, 2f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt(legendWidth / LegendCellWidth));

            GameObject tip = new GameObject("Map Tooltip", typeof(RectTransform));
            tip.transform.SetParent(root, false);
            _tip = (RectTransform)tip.transform;
            _tip.anchorMin = _tip.anchorMax = new Vector2(0.5f, 0.5f);
            _tip.pivot = new Vector2(0f, 0f);
            Image tipBack = tip.AddComponent<Image>();
            tipBack.color = TipColor;
            tipBack.raycastTarget = false;

            _tipText = Text(template, _tip, 15f, TextAlignmentOptions.TopLeft);
            Stretch(_tipText.rectTransform);
            _tipText.rectTransform.offsetMin = new Vector2(8f, 5f);
            _tipText.rectTransform.offsetMax = new Vector2(-8f, -5f);
            tip.SetActive(false);

            if (search != null)
            {
                search.onValueChanged = new TMP_InputField.OnChangeEvent();
                search.text = string.Empty;
                search.onValueChanged.AddListener(Filter);
            }

            Views.Add(this);
            ShowSelection();
        }

        internal static void TickAll()
        {
            for (int i = Views.Count - 1; i >= 0; i--)
            {
                MapView view = Views[i];
                if (view._frame == null)
                {
                    Views.RemoveAt(i);
                    continue;
                }

                view.SendPending();
                if (view._showing) view.Update();
                else if (view._page.Visible) MapRender.Tick();
            }
        }

        internal void Show(bool show)
        {
            _showing = show;
            if (!show)
            {
                StopSending();
                _panning = false;
                HideTip();
                return;
            }

            _nextRefresh = 0f;
            _nextFill = 0f;
            _nextCount = 0f;
            _nextAvailable = 0f;
            ApplyMode();
            ShowSelection();
        }

        internal void Invalidate()
        {
            MapRender.Invalidate();
            _hasArea = false;
            _grid = false;
            _view = FullView;
            _shown = (MapRender.State)(-1);
            if (_image != null) _image.texture = null;
            ShowTiles();

            foreach (KeyValuePair<int, Dot> pair in _dots) Park(pair.Value);
            _dots.Clear();
            foreach (KeyValuePair<int, ShipDot> pair in _ships) ParkShip(pair.Value);
            _ships.Clear();
            _crewOf.Clear();

            ClearPicks();
            ClassIcons.Retry();
            ShipIcons.Retry();
            _nextAvailable = 0f;
            StopSending();
            HideMark(_selectMark);
            HideMark(_selfMark);
            HideMark(_targetMark);
            if (_buttons != null) ShowSelection();
        }

        private void ClearPicks()
        {
            _selected = -1;
            _selfId = -1;
            _slayArmed = -1;
            _ship = -1;
            _backShip = -1;
            _pendingShip = -1;
            _removeArmed = -1;
            _team = FactionCountry.None;
            _targetUntil = 0f;
        }

        private static void HideMark(Component mark)
        {
            if (mark != null) mark.gameObject.SetActive(false);
        }

        private void Update()
        {
            ApplyMode();
            Sync();

            if (!_hasArea)
            {
                HideTip();
                return;
            }

            float now = Time.unscaledTime;
            if (_slayArmed >= 0 && now > _slayArmedUntil)
            {
                _slayArmed = -1;
                ShowSelection();
            }

            if (_removeArmed >= 0 && now > _removeArmedUntil)
            {
                _removeArmed = -1;
                ShowSelection();
            }

            if (_sending && Input.GetMouseButtonDown(1) && Inside())
            {
                StopSending();
                ShowSelection();
            }

            if (now >= _nextFill)
            {
                _nextFill = now + FillSeconds;
                RefreshOverlays();
            }

            if (now >= _nextRefresh)
            {
                _nextRefresh = now + RefreshSeconds;
                RefreshPlayers();
                RefreshCamera();
                RefreshTarget();
            }

            if (now >= _nextCount)
            {
                _nextCount = now + CountSeconds;
                RefreshCounts();
            }

            Hover();
        }

        private void SendPending()
        {
            if (_pendingShip < 0 || Time.unscaledTime < _pendingAt) return;

            int ship = _pendingShip;
            _pendingShip = -1;
            if (ClientRemoteConsoleAccessManager.loggedOn) PlayerActions.BringShip(ship);
        }

        private void ApplyMode()
        {
            bool admin = ClientRemoteConsoleAccessManager.loggedOn;
            FactionCountry viewer = LocalFaction();
            if (admin == _admin && viewer == _viewer) return;

            _admin = admin;
            _viewer = viewer;
            StopSending();
            _pendingShip = -1;
            _slayArmed = -1;
            _removeArmed = -1;
            _selected = -1;
            _ship = -1;
            _backShip = -1;
            if (_teamRow != null && _teamRow.activeSelf != admin) _teamRow.SetActive(admin);

            _nextRefresh = 0f;
            _nextFill = 0f;
            _nextCount = 0f;
            _nextAvailable = 0f;
            ShowSelection();
        }

        private void SetInfo(string text)
        {
            if (_info.text != text) _info.text = text;

            float width = _info.rectTransform.rect.width;
            if (width < 1f) width = PanelWidth;
            float height = Mathf.Ceil(_info.GetPreferredValues(text, width, 0f).y) + 4f;
            LayoutElement size = Element(_info.gameObject);
            if (Mathf.Abs(size.preferredHeight - height) < 0.5f) return;

            size.minHeight = height;
            size.preferredHeight = height;
        }

        private static void Paint(Image image, Sprite sprite, FactionCountry faction, float alpha)
        {
            Color color = Factions.Color(faction);
            Sprite shown = sprite;
            if (Factions.Dark(faction))
            {
                Sprite inverted = Glyphs.Inverted(sprite);
                if (inverted != null)
                {
                    shown = inverted;
                    color = Color.white;
                }
                else
                {
                    color = Factions.DarkFallback;
                }
            }

            color.a = alpha;
            if (image.sprite != shown) image.sprite = shown;
            image.color = color;
        }

        private bool Allowed(FactionCountry faction)
        {
            if (_admin) return _team == FactionCountry.None || faction == _team;
            return _viewer != FactionCountry.None && faction == _viewer;
        }

        private bool Allowed(RoundPlayer player)
        {
            return player != null && player.PlayerStartData != null && Allowed(player.PlayerStartData.Faction);
        }

        private static FactionCountry LocalFaction()
        {
            ClientRoundPlayerManager manager = Players();
            if (manager == null || manager.LocalPlayer == null || manager.LocalPlayer.PlayerStartData == null) return FactionCountry.None;
            return manager.LocalPlayer.PlayerStartData.Faction;
        }

        private ControlSpec TeamSpec()
        {
            ControlSpec spec = Controls.Button(RyLibPlugin.Guid, "Teams", NextTeam, StockIcon.Players);
            spec.Text = delegate { return (_team == FactionCountry.None) ? "Both Teams" : Factions.Name(_team) + " Only"; };
            return spec;
        }

        private void NextTeam()
        {
            _teams.Clear();
            _teams.Add(FactionCountry.None);

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            RoundGameDetails details = (client == null || client.clientGameModeManager == null)
                ? null
                : client.clientGameModeManager.CurrentRoundGameDetails;

            if (details != null)
            {
                if (details.AttackingFaction != FactionCountry.None) _teams.Add(details.AttackingFaction);
                if (details.DefendingFaction != FactionCountry.None && !_teams.Contains(details.DefendingFaction)) _teams.Add(details.DefendingFaction);
            }

            int index = _teams.IndexOf(_team);
            _team = _teams[(index + 1) % _teams.Count];
            _nextCount = 0f;
            _nextAvailable = 0f;
            _nextFill = 0f;
            if (_hasArea) RefreshPlayers();
        }

        private void Sync()
        {
            MapRender.Tick();
            ShowTiles();

            MapRender.State state = MapRender.Status;
            if (state == _shown && _hasArea) return;
            _shown = state;

            if (state == MapRender.State.Failed && _hasArea) return;

            bool isReady = state == MapRender.State.Ready;
            _image.texture = isReady ? MapRender.Preview : Glyphs.Grid;
            if (state == MapRender.State.Empty) return;

            _grid = !isReady;
            if (state != MapRender.State.Failed || HasRenderArea()) UseArea(MapRender.Area);
            else PlayerArea();
        }

        private static bool HasRenderArea()
        {
            return MapRender.Area.width > 1f && MapRender.Area.height > 1f;
        }

        private bool IsCloseUp()
        {
            Canvas canvas = _image.canvas;
            if (canvas == null) return false;

            Vector2 size = _image.rectTransform.rect.size * canvas.rootCanvas.scaleFactor;
            return Mathf.Max(size.x / _view.width, size.y / _view.height) > MapPieces.TileSide;
        }

        private void ShowTiles()
        {
            if (_image == null || _tileRoot == null) return;

            _tileRoot.gameObject.SetActive(IsCloseUp());

            List<MapTile> tiles = MapRender.Tiles;
            for (int i = _tiles.Count; i < tiles.Count; i++) _tiles.Add(Layer("Tile", _tileRoot).gameObject.AddComponent<RawImage>());

            for (int i = 0; i < _tiles.Count; i++)
            {
                RawImage image = _tiles[i];
                image.enabled = i < tiles.Count;
                image.texture = image.enabled ? tiles[i].Texture : null;
                if (image.enabled) PlaceTile(image, tiles[i].Share);
            }
        }

        private void PlaceTile(RawImage image, Rect share)
        {
            Rect place = MapTiles.InView(_view, share);
            image.raycastTarget = false;
            image.rectTransform.anchorMin = place.min;
            image.rectTransform.anchorMax = place.max;
        }

        private void UseArea(Rect area)
        {
            _area = area;
            _hasArea = area.width > 1f && area.height > 1f;
            _fitter.aspectRatio = _hasArea ? area.width / area.height : 1f;
            _view = BattleView();
            ApplyView();
        }

        private void PlayerArea()
        {
            ClientRoundPlayerManager manager = Players();
            if (manager == null) return;

            bool found = false;
            Vector2 min = Vector2.zero;
            Vector2 max = Vector2.zero;

            List<ClientRoundPlayerProxy> remotes = manager.roundPlayersList;
            for (int i = 0; i < remotes.Count; i++)
            {
                Vector3 position;
                if (!Allowed(remotes[i]) || !Where(remotes[i], out position)) continue;

                Vector2 flat = new Vector2(position.x, position.z);
                if (!found)
                {
                    min = max = flat;
                    found = true;
                }
                else
                {
                    min = Vector2.Min(min, flat);
                    max = Vector2.Max(max, flat);
                }
            }

            if (!found) return;

            Vector2 size = Vector2.Max(max - min, new Vector2(200f, 200f));
            Vector2 center = (min + max) * 0.5f;
            size *= 1.3f;
            UseArea(new Rect(center - size * 0.5f, size));
        }

        private Rect BattleView()
        {
            if (!_hasArea) return FullView;

            Rect battle = MapRender.FreshBattle();
            if (battle.width < 1f || battle.height < 1f) return FullView;

            float share = Mathf.Max(battle.width / _area.width, battle.height / _area.height);
            if (share >= FullViewShare) return FullView;

            float centerX = (battle.center.x - _area.xMin) / _area.width;
            float centerY = (battle.center.y - _area.yMin) / _area.height;
            return ClampView(new Rect(centerX - share * 0.5f, centerY - share * 0.5f, share, share));
        }

        private static Rect ClampView(Rect view)
        {
            float size = Mathf.Clamp(view.width, MinView, 1f);
            float x = Mathf.Clamp(view.x, 0f, 1f - size);
            float y = Mathf.Clamp(view.y, 0f, 1f - size);
            return new Rect(x, y, size, size);
        }

        private void ApplyView()
        {
            if (_grid)
            {
                float across = _area.width / GridMeters;
                float down = _area.height / GridMeters;
                _image.uvRect = new Rect(_view.x * across, _view.y * down, _view.width * across, _view.height * down);
            }
            else
            {
                _image.uvRect = _view;
            }

            ShowTiles();

            _nextRefresh = 0f;
            _nextFill = 0f;
        }

        private void SetView(Rect view)
        {
            if (!_hasArea) return;

            _view = ClampView(view);
            ApplyView();
            RefreshPlayers();
            RefreshCamera();
            RefreshTarget();
            RefreshOverlayPositions();
        }

        private void Resize(float delta)
        {
            ConfigEntry<float> entry = MapStyle.IconSize;
            if (entry == null) return;

            float value = entry.Value + delta;
            AcceptableValueBase range = entry.Description.AcceptableValues;
            entry.Value = (range != null) ? (float)range.Clamp(value) : value;
            GlowStyle.Saved();

            if (_hasArea) RefreshPlayers();
        }

        internal void Scroll(PointerEventData eventData)
        {
            if (!_hasArea) return;

            Vector2 local;
            if (!ToImage(eventData.position, eventData.enterEventCamera, out local)) return;

            Rect rect = _image.rectTransform.rect;
            float fx = local.x / rect.width + 0.5f;
            float fy = local.y / rect.height + 0.5f;
            float u = _view.x + fx * _view.width;
            float v = _view.y + fy * _view.height;

            float size = Mathf.Clamp(_view.width / Mathf.Pow(ZoomStep, eventData.scrollDelta.y), MinView, 1f);
            SetView(new Rect(u - fx * size, v - fy * size, size, size));
        }

        private void RefreshPlayers()
        {
            ClientRoundPlayerManager manager = Players();
            if (manager == null) return;

            RefreshShips();

            foreach (KeyValuePair<int, Dot> pair in _dots) pair.Value.Seen = false;

            List<ClientRoundPlayerProxy> remotes = manager.roundPlayersList;
            for (int i = 0; i < remotes.Count; i++) Place(remotes[i], false);

            _selfId = (manager.LocalPlayer == null) ? -1 : manager.LocalPlayer.NetworkPlayerID;
            Place(manager.LocalPlayer, true);

            _gone.Clear();
            foreach (KeyValuePair<int, Dot> pair in _dots)
            {
                if (!pair.Value.Seen) _gone.Add(pair.Key);
            }

            for (int i = 0; i < _gone.Count; i++)
            {
                Park(_dots[_gone[i]]);
                _dots.Remove(_gone[i]);
            }

            for (int i = 0; i < _overlays.Count; i++)
            {
                Overlay overlay = _overlays[i];
                if (!overlay.Active || !overlay.OnPlayer) continue;

                Dot dot;
                bool shown = _dots.TryGetValue(overlay.PlayerId, out dot) && !dot.Hidden;
                if (shown)
                {
                    overlay.Local = dot.Local;
                    overlay.Image.rectTransform.anchoredPosition = dot.Local;
                }

                if (overlay.Image.gameObject.activeSelf != shown) overlay.Image.gameObject.SetActive(shown);
            }

            float size = IconSize;
            _selfMark.rectTransform.sizeDelta = new Vector2(size * 1.7f, size * 1.7f);
            _selectMark.rectTransform.sizeDelta = new Vector2(size + 16f, size + 16f);
            Pin(_selfMark, _selfId);

            int crewShip;
            if (_ship >= 0) PinShip(_ship);
            else if (_selected >= 0 && HiddenCrew(_selected, out crewShip)) PinShip(crewShip);
            else Pin(_selectMark, _selected);
        }

        private bool HiddenCrew(int playerId, out int shipId)
        {
            shipId = -1;
            if (MapStyle.HideCrew != null && !MapStyle.HideCrew.Value) return false;
            return _crewOf.TryGetValue(playerId, out shipId) && _ships.ContainsKey(shipId);
        }

        private void Place(RoundPlayer player, bool self)
        {
            Vector3 position;
            if (!Where(player, out position)) return;

            FactionCountry faction = player.PlayerStartData.Faction;
            if (!Allowed(faction)) return;

            int id = player.NetworkPlayerID;

            Dot dot;
            if (!_dots.TryGetValue(id, out dot))
            {
                dot = TakeDot();
                dot.PlayerId = id;
                _dots[id] = dot;
            }

            PlayerClass type = player.PlayerStartData.ClassType;
            ClassKind kind = ClassIcons.Of(player);

            dot.Seen = true;
            dot.Local = ToLocal(position);
            dot.Root.anchoredPosition = dot.Local;
            dot.Name = NameOf(player);
            dot.Detail = Factions.Name(faction) + " " + ((kind == ClassKind.Other) ? Factions.ClassName(type) : ClassIcons.Label(kind));

            float size = self ? IconSize + 4f : IconSize;
            dot.Root.sizeDelta = new Vector2(size, size);
            dot.Halo.rectTransform.sizeDelta = new Vector2(size * HaloScale, size * HaloScale);

            Sprite icon = ClassIcons.Icon(kind);
            Paint(dot.Icon, icon, faction, 1f);

            Color outline;
            Sprite halo = _outlines.TryGetValue(id, out outline) ? Glyphs.Halo(icon) : null;
            if (halo != null)
            {
                dot.Halo.sprite = halo;
                dot.Halo.color = outline;
            }

            bool haloShown = halo != null;
            if (dot.Halo.gameObject.activeSelf != haloShown) dot.Halo.gameObject.SetActive(haloShown);

            int ship;
            dot.Hidden = HiddenCrew(id, out ship) || !Matches(dot);
            if (dot.Root.gameObject.activeSelf == dot.Hidden) dot.Root.gameObject.SetActive(!dot.Hidden);
        }

        private void Filter(string text)
        {
            _filter = string.IsNullOrEmpty(text)
                ? new string[0]
                : text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            if (_hasArea) RefreshPlayers();
        }

        private bool Matches(Dot dot)
        {
            return Matches(dot.Name, dot.Detail);
        }

        private bool Matches(string name, string detail)
        {
            if (_filter.Length == 0) return true;

            string haystack = ((name ?? string.Empty) + " " + (detail ?? string.Empty)).ToLowerInvariant();
            for (int i = 0; i < _filter.Length; i++)
            {
                if (haystack.IndexOf(_filter[i], StringComparison.Ordinal) < 0) return false;
            }

            return true;
        }

        private void RefreshShips()
        {
            CollectCrew();
            foreach (KeyValuePair<int, ShipDot> pair in _ships) pair.Value.Seen = false;

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            bool show = MapStyle.ShowShips == null || MapStyle.ShowShips.Value;
            if (show && client != null && client.clientShipManager != null)
            {
                dfList<RoundShipRepresentation> ships = client.clientShipManager.GetAllRoundShips();
                if (ships != null)
                {
                    try
                    {
                        for (int i = 0; i < ships.Count; i++) PlaceShip(client, ships[i]);
                    }
                    finally
                    {
                        ships.Release();
                    }
                }
            }

            _goneShips.Clear();
            foreach (KeyValuePair<int, ShipDot> pair in _ships)
            {
                if (!pair.Value.Seen) _goneShips.Add(pair.Key);
            }

            for (int i = 0; i < _goneShips.Count; i++)
            {
                ParkShip(_ships[_goneShips[i]]);
                _ships.Remove(_goneShips[i]);
            }

            bool lost = (_ship >= 0 && !_ships.ContainsKey(_ship)) || (_sendShip >= 0 && !_ships.ContainsKey(_sendShip));
            if (!lost) return;

            if (_sendShip >= 0) StopSending();
            _ship = -1;
            _removeArmed = -1;
            ShowSelection();
        }

        private void PlaceShip(ClientComponentReferenceManager client, RoundShipRepresentation ship)
        {
            if (ship == null || ship.ShipObject == null || ship.ShipCommon == null || ship.StartData == null) return;

            ShipCommon common = ship.ShipCommon;
            if (!ship.ShipObject.activeInHierarchy || common.IsShipDeadForUI) return;

            ShipStartData data = ship.StartData;
            FactionCountry owner = data.Faction;
            if (!Allowed(owner)) return;

            int id = data.ShipID;
            ShipDot dot;
            if (!_ships.TryGetValue(id, out dot))
            {
                dot = TakeShip();
                dot.ShipId = id;
                _ships[id] = dot;
            }

            dot.Seen = true;
            dot.Common = common;
            dot.World = ship.ShipTransform.position;
            dot.Deck = (common.MainSpawnSection != null) ? common.MainSpawnSection.WorldPosition : dot.World + Vector3.up * 3f;
            dot.Local = ToLocal(dot.World);

            if (dot.Name == null) dot.Name = ShipName(client, data);
            if (dot.Detail == null || dot.Faction != owner)
            {
                dot.Faction = owner;
                dot.Detail = Factions.Name(owner) + " " + ShipIcons.Label(data.ShipType);
            }

            int crew;
            _crewCount.TryGetValue(id, out crew);
            dot.Crew = crew;
            bool crewMatch = _crewMatch.Contains(id);

            float size = IconSize * (common.IsRowboat ? BoatScale : ShipScale);
            dot.Size = size;
            dot.Icon.rectTransform.sizeDelta = new Vector2(size, size);
            dot.Icon.rectTransform.anchoredPosition = dot.Local;
            Paint(dot.Icon, ShipIcons.Icon(data.ShipType), owner, common.currentlySinking ? SinkingAlpha : 1f);

            dot.Hidden = !crewMatch && !Matches(dot.Name, dot.Detail);
            if (dot.Icon.gameObject.activeSelf == dot.Hidden) dot.Icon.gameObject.SetActive(!dot.Hidden);
        }

        private void CollectCrew()
        {
            _crewOf.Clear();
            _crewCount.Clear();
            _crewMatch.Clear();

            ClientRoundPlayerManager manager = Players();
            if (manager == null) return;

            List<ClientRoundPlayerProxy> remotes = manager.roundPlayersList;
            for (int i = 0; i < remotes.Count; i++) CollectCrew(remotes[i]);
            CollectCrew(manager.LocalPlayer);
        }

        private void CollectCrew(RoundPlayer player)
        {
            if (!Crewing(player)) return;

            ShipCommon ship = BoardedShip(player);
            if (ship == null || ship.StartData == null) return;

            int shipId = ship.StartData.ShipID;
            _crewOf[player.NetworkPlayerID] = shipId;

            int count;
            _crewCount.TryGetValue(shipId, out count);
            _crewCount[shipId] = count + 1;

            if (_filter.Length > 0 && !_crewMatch.Contains(shipId) && Matches(NameOf(player), null)) _crewMatch.Add(shipId);
        }

        private bool Crewing(RoundPlayer player)
        {
            if (player == null || player.PlayerBase == null || !player.PlayerBase.SpawnedAndAlive || player.PlayerStartData == null) return false;
            return _admin || player.PlayerStartData.Faction == _viewer;
        }

        private static ShipCommon BoardedShip(RoundPlayer player)
        {
            RigidbodyCharacter body = player.RigidbodyCharacter;
            if (body == null || !body.OnWalkablePlatform || body.boardedPlatform == null) return null;

            WalkablePlatformColliderGroup group = body.boardedPlatform.walkablePlatformColliderGroup;
            return (group == null) ? null : group.Ship;
        }

        private static string ShipName(ClientComponentReferenceManager client, ShipStartData data)
        {
            string name = null;
            try
            {
                if (client.shipNameList != null) name = client.shipNameList.GetActualShipName(data);
            }
            catch (Exception)
            {
                name = null;
            }

            return string.IsNullOrEmpty(name) ? ShipIcons.Label(data.ShipType) : name;
        }

        private void PinShip(int shipId)
        {
            ShipDot dot = null;
            bool shown = shipId >= 0 && _ships.TryGetValue(shipId, out dot) && !dot.Hidden;
            if (shown)
            {
                _selectMark.rectTransform.sizeDelta = new Vector2(dot.Size + 16f, dot.Size + 16f);
                _selectMark.rectTransform.anchoredPosition = dot.Local;
            }

            if (_selectMark.gameObject.activeSelf != shown) _selectMark.gameObject.SetActive(shown);
        }

        private int PickShip(Vector2 local)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            Rect rect = _image.rectTransform.rect;

            foreach (KeyValuePair<int, ShipDot> pair in _ships)
            {
                ShipDot dot = pair.Value;
                if (dot.Hidden || !rect.Contains(dot.Local)) continue;

                float radius = Mathf.Max(PickRadius * ShipPick, dot.Size * 0.5f);
                float distance = (dot.Local - local).sqrMagnitude;
                if (distance > radius * radius || distance >= bestDistance) continue;

                bestDistance = distance;
                best = pair.Key;
            }

            return best;
        }

        private void ShipTip(ShipDot dot)
        {
            _text.Append(dot.Name).Append('\n').Append(dot.Detail).Append("\nCrew ").Append(dot.Crew);

            ShipCommon common = dot.Common;
            if (common == null || common.StartData == null) return;

            FactionCountry owner = common.StartData.Faction;
            if (common.StartData.FactionOnSpawn != owner) _text.Append("\nCaptured from ").Append(Factions.Name(common.StartData.FactionOnSpawn));
            if (common.VisibleFaction != owner) _text.Append("\nFlying ").Append(Factions.Name(common.VisibleFaction)).Append(" colors");
            if (common.currentlySinking) _text.Append("\nSinking");
        }

        private void Pin(Image mark, int id)
        {
            Dot dot = null;
            bool shown = id >= 0 && _dots.TryGetValue(id, out dot) && !dot.Hidden;
            if (shown) mark.rectTransform.anchoredPosition = dot.Local;
            if (mark.gameObject.activeSelf != shown) mark.gameObject.SetActive(shown);
        }

        private void RefreshTarget()
        {
            bool shown = Time.unscaledTime < _targetUntil;
            if (shown) _targetMark.rectTransform.anchoredPosition = ToLocal(_targetWorld);
            if (_targetMark.gameObject.activeSelf != shown) _targetMark.gameObject.SetActive(shown);
        }

        private void RefreshCounts()
        {
            ClientRoundPlayerManager manager = Players();
            if (manager == null) return;

            _factionTotals.Clear();
            _factionAlive.Clear();
            _factionOrder.Clear();
            Array.Clear(_kindCounts, 0, _kindCounts.Length);

            RefreshCrew(false);

            int total = 0;
            int alive = 0;
            int unassigned = 0;

            List<ClientRoundPlayerProxy> remotes = manager.roundPlayersList;
            for (int i = 0; i < remotes.Count; i++) Count(remotes[i], ref total, ref alive, ref unassigned);
            Count(manager.LocalPlayer, ref total, ref alive, ref unassigned);

            _factionOrder.Sort(_byTotal);

            SetText(_count, "Spawned " + alive + " / " + total);

            int used = 0;
            for (int i = 0; i < _factionOrder.Count; i++)
            {
                FactionCountry faction = _factionOrder[i];
                LegendRow row = FactionRow(used++);
                Paint(row.Icon, Glyphs.Class(ClassShape.Circle), faction, 1f);
                SetText(row.Text, Factions.Name(faction) + "  " + _factionAlive[faction] + " / " + _factionTotals[faction]);
            }

            if (unassigned > 0)
            {
                LegendRow row = FactionRow(used++);
                Paint(row.Icon, Glyphs.Class(ClassShape.Circle), FactionCountry.None, 1f);
                SetText(row.Text, "Unassigned  " + unassigned);
            }

            for (int i = 0; i < _factionRows.Count; i++)
            {
                bool shown = i < used;
                if (_factionRows[i].Root.activeSelf != shown) _factionRows[i].Root.SetActive(shown);
            }

            if (Time.unscaledTime >= _nextAvailable)
            {
                _nextAvailable = Time.unscaledTime + AvailableSeconds;
                RefreshAvailable();
            }

            int listed = 0;
            for (int i = 0; i < _kindCounts.Length; i++)
            {
                if (!_kindAvailable[i] && _kindCounts[i] == 0) continue;

                ClassKind kind = (ClassKind)i;
                LegendRow row = ClassRow(listed++);
                row.Icon.sprite = ClassIcons.Icon(kind);
                SetText(row.Text, ClassIcons.Label(kind) + "  " + _kindCounts[i]);
            }

            for (int i = 0; i < _classRows.Count; i++)
            {
                bool shown = i < listed;
                if (_classRows[i].Root.activeSelf != shown) _classRows[i].Root.SetActive(shown);
            }
        }

        private void RefreshAvailable()
        {
            Array.Clear(_kindAvailable, 0, _kindAvailable.Length);

            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null || client.clientSpawnSectionManager == null || client.clientGameModeManager == null) return;

            RoundGameDetails details = client.clientGameModeManager.CurrentRoundGameDetails;
            if (details == null) return;

            Available(client.clientSpawnSectionManager, details.AttackingFaction, details.FrontlinesMode);
            Available(client.clientSpawnSectionManager, details.DefendingFaction, details.FrontlinesMode);
        }

        private void Available(ClientSpawnSectionManager spawns, FactionCountry faction, bool frontlines)
        {
            if (faction == FactionCountry.None || !Allowed(faction)) return;

            foreach (PlayerClass type in spawns.ResolveCurrentlyAvailableClasses(faction).Keys)
            {
                _kindAvailable[(int)ClassIcons.OfClass(type, frontlines)] = true;
            }
        }

        private void Count(RoundPlayer player, ref int total, ref int alive, ref int unassigned)
        {
            if (player == null) return;

            FactionCountry team = (player.PlayerStartData == null) ? FactionCountry.None : player.PlayerStartData.Faction;
            if (!Allowed(team)) return;
            total++;

            bool living = player.PlayerBase != null && player.PlayerBase.SpawnedAndAlive && player.PlayerStartData != null;
            if (living)
            {
                alive++;
                _kindCounts[(int)ClassIcons.Of(player)]++;
            }

            FactionCountry faction = (player.PlayerStartData == null) ? FactionCountry.None : player.PlayerStartData.Faction;
            if (faction == FactionCountry.None)
            {
                unassigned++;
                return;
            }

            int count;
            if (!_factionTotals.TryGetValue(faction, out count))
            {
                _factionOrder.Add(faction);
                _factionAlive[faction] = 0;
            }

            _factionTotals[faction] = count + 1;
            if (living) _factionAlive[faction] = _factionAlive[faction] + 1;
        }

        private LegendRow FactionRow(int index)
        {
            while (_factionRows.Count <= index)
            {
                _factionRows.Add(Row(_factionRoot, Glyphs.Class(ClassShape.Circle), Factions.Neutral, string.Empty));
            }

            return _factionRows[index];
        }

        private LegendRow ClassRow(int index)
        {
            while (_classRows.Count <= index)
            {
                _classRows.Add(Row(_legendRoot, Glyphs.Class(ClassShape.Circle), LegendColor, string.Empty));
            }

            return _classRows[index];
        }

        private void RefreshCamera()
        {
            Camera camera = GameView.ActiveCamera;
            if (camera == null)
            {
                _cameraMark.gameObject.SetActive(false);
                return;
            }

            Vector2 local;
            Dot anchor;
            int followed = Followed();
            if (followed >= 0 && _dots.TryGetValue(followed, out anchor)) local = anchor.Local;
            else local = ToLocal(camera.transform.position);

            _cameraMark.rectTransform.anchoredPosition = local;
            _cameraMark.rectTransform.localEulerAngles = new Vector3(0f, 0f, -camera.transform.eulerAngles.y);
            if (!_cameraMark.gameObject.activeSelf) _cameraMark.gameObject.SetActive(true);
            _cameraMark.transform.SetAsLastSibling();
        }

        private int Followed()
        {
            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            if (client == null || PlayerActions.Freeflight(client)) return -1;

            ClientSpectatorManager spectator = client.clientSpectatorManager;
            if (spectator != null && spectator.CurrentlySpectating && spectator.currentlySpectatingPlayer != null)
            {
                return spectator.currentlySpectatingPlayer.NetworkPlayerID;
            }

            return _selfId;
        }

        private void RefreshOverlays()
        {
            int used = 0;
            _outlines.Clear();
            _outlineTips.Clear();

            for (int i = 0; i < _page.MapLayers.Count; i++)
            {
                MapLayerSpec layer = _page.MapLayers[i];
                layer.Marks.Clear();
                Owners.Run(layer.Owner, "map layer", delegate { layer.Fill(layer.Marks); });

                for (int j = 0; j < layer.Marks.Count; j++)
                {
                    MapMark mark = layer.Marks[j];
                    if (!_admin && !mark.OnPlayer) continue;

                    if (mark.Shape == MapShape.Outline)
                    {
                        if (!mark.OnPlayer || _outlines.ContainsKey(mark.PlayerId)) continue;
                        _outlines[mark.PlayerId] = mark.Color;
                        if (!string.IsNullOrEmpty(mark.Tooltip)) _outlineTips[mark.PlayerId] = mark.Tooltip;
                        continue;
                    }

                    Overlay overlay = TakeOverlay(used++);

                    overlay.Active = true;
                    overlay.OnPlayer = mark.OnPlayer;
                    overlay.PlayerId = mark.PlayerId;
                    overlay.Tooltip = mark.Tooltip;
                    overlay.World = mark.Position;

                    overlay.Image.sprite = Glyphs.Mark(mark.Shape);
                    overlay.Image.color = mark.Color;

                    float size = (mark.Size > 0f) ? mark.Size : DefaultSize(mark.Shape);
                    overlay.Image.rectTransform.sizeDelta = new Vector2(size, size);

                    Dot dot;
                    if (mark.OnPlayer && _dots.TryGetValue(mark.PlayerId, out dot)) overlay.Local = dot.Local;
                    else overlay.Local = ToLocal(mark.Position);

                    overlay.Image.rectTransform.anchoredPosition = overlay.Local;
                    bool shown = !mark.OnPlayer || (_dots.TryGetValue(mark.PlayerId, out dot) && !dot.Hidden);
                    if (overlay.Image.gameObject.activeSelf != shown) overlay.Image.gameObject.SetActive(shown);
                }
            }

            for (int i = used; i < _overlays.Count; i++)
            {
                _overlays[i].Active = false;
                if (_overlays[i].Image.gameObject.activeSelf) _overlays[i].Image.gameObject.SetActive(false);
            }
        }

        private void RefreshOverlayPositions()
        {
            for (int i = 0; i < _overlays.Count; i++)
            {
                Overlay overlay = _overlays[i];
                if (!overlay.Active || overlay.OnPlayer) continue;

                overlay.Local = ToLocal(overlay.World);
                overlay.Image.rectTransform.anchoredPosition = overlay.Local;
            }
        }

        private void Hover()
        {
            Vector2 local;
            if (!Mouse(out local))
            {
                HideTip();
                return;
            }

            if (_sending)
            {
                string tip = (_sendShip >= 0) ? "Move " + _sendName + " here" : (_sendTarget >= 0) ? "Send " + _sendName + " here" : "Go here";
                ShowTip(tip, local);
                return;
            }

            int id = Pick(local);
            _text.Length = 0;

            if (id >= 0)
            {
                Dot dot = _dots[id];
                _text.Append(dot.Name).Append('\n').Append(dot.Detail);

                string outlineTip;
                if (_outlineTips.TryGetValue(id, out outlineTip)) _text.Append('\n').Append(outlineTip);

                for (int i = 0; i < _overlays.Count; i++)
                {
                    Overlay overlay = _overlays[i];
                    if (overlay.Active && overlay.OnPlayer && overlay.PlayerId == id && !string.IsNullOrEmpty(overlay.Tooltip))
                    {
                        _text.Append('\n').Append(overlay.Tooltip);
                    }
                }
            }
            else
            {
                int ship = PickShip(local);
                if (ship >= 0)
                {
                    ShipTip(_ships[ship]);
                    ShowTip(_text.ToString(), local);
                    return;
                }

                float best = PickRadius * PickRadius;
                string tooltip = null;
                for (int i = 0; i < _overlays.Count; i++)
                {
                    Overlay overlay = _overlays[i];
                    if (!overlay.Active || overlay.OnPlayer || string.IsNullOrEmpty(overlay.Tooltip)) continue;

                    float distance = (overlay.Local - local).sqrMagnitude;
                    if (distance > best) continue;
                    best = distance;
                    tooltip = overlay.Tooltip;
                }

                if (tooltip == null)
                {
                    HideTip();
                    return;
                }

                _text.Append(tooltip);
            }

            ShowTip(_text.ToString(), local);
        }

        private void ShowTip(string text, Vector2 local)
        {
            if (_tipText.text != text)
            {
                _tipText.text = text;
                _tip.sizeDelta = _tipText.GetPreferredValues(text) + new Vector2(16f, 10f);
            }

            _tip.position = _image.rectTransform.TransformPoint(new Vector3(local.x + 14f, local.y + 14f, 0f));
            _tip.SetAsLastSibling();
            if (!_tip.gameObject.activeSelf) _tip.gameObject.SetActive(true);
        }

        internal void Click(PointerEventData eventData)
        {
            if (eventData.dragging) return;
            if (eventData.button != PointerEventData.InputButton.Left || !_hasArea) return;

            Vector2 local;
            if (!ToImage(eventData.position, eventData.pressEventCamera, out local)) return;

            if (_sending && _admin)
            {
                Vector3 world = ToWorld(local);
                world.y = PlayerActions.Ground(world);

                if (_sendShip >= 0 && !MoveShip(_sendShip, world)) return;

                int target = _sendTarget;
                bool ship = _sendShip >= 0;
                StopSending();

                if (!ship)
                {
                    if (target >= 0) PlayerActions.Teleport(target, world);
                    else PlayerActions.GoThere(world);
                }

                _targetWorld = world;
                _targetUntil = Time.unscaledTime + MarkerSeconds;
                RefreshTarget();
                ShowSelection();
                return;
            }

            int id = Pick(local);
            if (id >= 0)
            {
                _backShip = -1;
                Select(id);
                return;
            }

            int picked = PickShip(local);
            if (picked >= 0) SelectShip(picked);
        }

        private bool MoveShip(int shipId, Vector3 world)
        {
            ShipDot dot;
            if (!_ships.TryGetValue(shipId, out dot))
            {
                StopSending();
                ShowSelection();
                return false;
            }

            if (!PlayerActions.Freeflight())
            {
                SetInfo("Move Ship needs free flight.\nRight-click cancels.");
                return false;
            }

            if (world.y > dot.World.y - LandMargin)
            {
                SetInfo("That spot is land. Click water.\nRight-click cancels.");
                return false;
            }

            PlayerActions.ShipGoTo(new Vector3(world.x, dot.World.y, world.z), dot.Deck);
            _pendingShip = shipId;
            _pendingAt = Time.unscaledTime + ShipSendSeconds;
            return true;
        }

        internal void BeginDrag(PointerEventData eventData)
        {
            _panning = false;
            if (eventData.button != PointerEventData.InputButton.Left || !_hasArea) return;

            Vector2 local;
            if (!ToImage(eventData.pressPosition, eventData.pressEventCamera, out local)) return;

            _panning = true;
            _panLast = local;
            Drag(eventData);
        }

        internal void Drag(PointerEventData eventData)
        {
            if (!_panning) return;

            Vector2 local;
            if (!ToImage(eventData.position, eventData.pressEventCamera, out local)) return;

            Rect rect = _image.rectTransform.rect;
            Vector2 delta = local - _panLast;
            _panLast = local;
            if (delta.sqrMagnitude < 0.01f) return;

            SetView(new Rect(_view.x - delta.x / rect.width * _view.width, _view.y - delta.y / rect.height * _view.height,
                _view.width, _view.height));
        }

        internal void EndDrag()
        {
            _panning = false;
        }

        private void StartSending(int target, string name)
        {
            _sending = true;
            _sendTarget = target;
            _sendName = name;
            ShowSelection();
        }

        private void StopSending()
        {
            _sending = false;
            _sendTarget = -1;
            _sendShip = -1;
            _sendName = null;
        }

        private void StartMovingShip(int shipId)
        {
            ShipDot dot;
            if (!_ships.TryGetValue(shipId, out dot)) return;

            _sending = true;
            _sendTarget = -1;
            _sendShip = shipId;
            _sendName = dot.Name;
            _removeArmed = -1;
            ShowSelection();
        }

        private void SelectShip(int shipId)
        {
            if (!_ships.ContainsKey(shipId)) return;

            _selected = -1;
            _slayArmed = -1;
            _removeArmed = -1;
            _backShip = -1;
            _ship = shipId;
            _shownCrew = null;
            PinShip(_ship);
            ShowSelection();
        }

        private void SelectCrew(int playerId)
        {
            int ship = _ship;
            string name = "Player " + playerId;
            string detail = string.Empty;
            for (int i = 0; i < _crew.Count; i++)
            {
                if (_crew[i].PlayerId != playerId) continue;
                name = _crew[i].Name;
                detail = Factions.Name(_crew[i].Faction) + " " + _crew[i].Detail;
                break;
            }

            _ship = -1;
            _removeArmed = -1;
            _backShip = ship;
            _selected = playerId;
            _slayArmed = -1;
            _selectedName = name;
            _selectedDetail = detail;
            PinShip(ship);
            ShowSelection();
        }

        private void Select(int id)
        {
            Dot dot;
            _selected = id;
            _ship = -1;
            _removeArmed = -1;
            _slayArmed = -1;
            _selectedName = _dots.TryGetValue(id, out dot) ? dot.Name : ("Player " + id);
            _selectedDetail = (dot != null) ? dot.Detail : string.Empty;
            Pin(_selectMark, _selected);
            ShowSelection();
        }

        private void ShowSelection()
        {
            for (int i = _buttons.childCount - 1; i >= 0; i--)
            {
                GameObject child = _buttons.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }

            ShowCrew(false);

            if (_sending)
            {
                if (_sendShip >= 0)
                {
                    _heading.text = "Move " + _sendName;
                    SetInfo("Click water where the ship should go.\nRight-click cancels.");
                }
                else
                {
                    _heading.text = (_sendTarget >= 0) ? "Teleport " + _sendName : "Teleport yourself";
                    SetInfo((_sendTarget >= 0)
                        ? "Click the map where " + _sendName + " should go.\nRight-click cancels."
                        : "Click the map where you should go.\nRight-click cancels.");
                }

                AddAction(_buttons, RyLibPlugin.Guid, "Cancel", StockIcon.Rules, delegate
                {
                    StopSending();
                    ShowSelection();
                }, false);
                return;
            }

            if (_ship >= 0)
            {
                ShowShip();
                return;
            }

            if (_selected < 0)
            {
                _heading.text = _page.Name;
                if (!_admin)
                {
                    SetInfo((_viewer == FactionCountry.None)
                        ? "Join a team to see it here."
                        : "Shows your team only.\nScroll: zoom   Drag: pan");
                    return;
                }

                SetInfo("Click a player or ship: actions\nScroll: zoom   Drag: pan");
                AddAction(_buttons, RyLibPlugin.Guid, "Teleport Me", StockIcon.Maps, delegate { StartSending(-1, null); }, false);
                return;
            }

            _heading.text = _selectedName;
            SetInfo(_selectedDetail);

            int id = _selected;
            string name = _selectedName;
            if (_admin) PlayerButtons(id, name);

            RectTransform closeRow = _buttons;
            bool back = _backShip >= 0 && _ships.ContainsKey(_backShip);
            if (back)
            {
                int ship = _backShip;
                closeRow = Pair("Back Buttons", _buttons);
                AddAction(closeRow, RyLibPlugin.Guid, "Back to Ship", StockIcon.Maps, delegate { SelectShip(ship); }, true);
            }

            AddAction(closeRow, RyLibPlugin.Guid, "Close", StockIcon.Rules, delegate
            {
                _selected = -1;
                _slayArmed = -1;
                _backShip = -1;
                Pin(_selectMark, _selected);
                ShowSelection();
            }, back);
        }

        private void PlayerButtons(int id, string name)
        {
            AddAction(_buttons, RyLibPlugin.Guid, "Spectate", StockIcon.Unspawned, delegate { PlayerActions.Spectate(id); }, false);
            AddAction(_buttons, RyLibPlugin.Guid, "Go To", StockIcon.Maps, delegate { PlayerActions.GoTo(id); }, false);
            AddAction(_buttons, RyLibPlugin.Guid, "Bring", StockIcon.Players, delegate { PlayerActions.Bring(id); }, false);
            AddAction(_buttons, RyLibPlugin.Guid, "Teleport To", StockIcon.Maps, delegate { StartSending(id, name); }, false);

            bool armed = _slayArmed == id && Time.unscaledTime <= _slayArmedUntil;
            AddAction(_buttons, RyLibPlugin.Guid, armed ? "Confirm Slay" : "Slay", StockIcon.Skull, delegate
            {
                if (_slayArmed == id && Time.unscaledTime <= _slayArmedUntil)
                {
                    _slayArmed = -1;
                    PlayerActions.Slay(id);
                }
                else
                {
                    _slayArmed = id;
                    _slayArmedUntil = Time.unscaledTime + SlayArmSeconds;
                }

                ShowSelection();
            }, false);

            for (int i = 0; i < PlayerRow.ActionCount; i++)
            {
                if (!PlayerRow.ActionVisible(i)) continue;

                int index = i;
                AddAction(_buttons, PlayerRow.ActionOwner(i), PlayerRow.ActionLabel(i), StockIcon.Admin,
                    delegate { PlayerRow.RunAction(index, id); }, false);
            }
        }

        private void ShowShip()
        {
            ShipDot dot;
            if (!_ships.TryGetValue(_ship, out dot))
            {
                _ship = -1;
                ShowSelection();
                return;
            }

            int id = _ship;
            _heading.text = dot.Name;
            SetInfo(ShipInfo(dot, dot.Crew));

            if (_admin)
            {
                RectTransform first = Pair("Ship Actions", _buttons);
                AddAction(first, RyLibPlugin.Guid, "Go To", StockIcon.Maps, delegate
                {
                    ShipDot target;
                    if (_ships.TryGetValue(id, out target)) PlayerActions.ShipGoTo(target.World, target.Deck);
                }, true);
                AddAction(first, RyLibPlugin.Guid, "Bring Ship", StockIcon.Players, delegate { PlayerActions.BringShip(id); }, true);

                RectTransform second = Pair("Ship Actions", _buttons);
                if (PlayerActions.Freeflight())
                {
                    AddAction(second, RyLibPlugin.Guid, "Move Ship", StockIcon.Maps, delegate { StartMovingShip(id); }, true);
                }

                bool armed = _removeArmed == id && Time.unscaledTime <= _removeArmedUntil;
                AddAction(second, RyLibPlugin.Guid, armed ? "Confirm Remove" : "Remove Ship", StockIcon.Skull, delegate
                {
                    if (_removeArmed == id && Time.unscaledTime <= _removeArmedUntil)
                    {
                        _removeArmed = -1;
                        PlayerActions.RemoveShip(id);
                    }
                    else
                    {
                        _removeArmed = id;
                        _removeArmedUntil = Time.unscaledTime + SlayArmSeconds;
                    }

                    ShowSelection();
                }, true);
            }

            AddAction(_buttons, RyLibPlugin.Guid, "Close", StockIcon.Rules, delegate
            {
                _ship = -1;
                _removeArmed = -1;
                Pin(_selectMark, _selected);
                ShowSelection();
            }, false);

            ShowCrew(true);
            _shownCrew = null;
            RefreshCrew(true);
        }

        private string ShipInfo(ShipDot dot, int crew)
        {
            string info = dot.Detail + "\nCrew " + crew;
            return _admin ? info + "\nBring Ship moves it to you." : info;
        }

        private void ShowCrew(bool show)
        {
            if (_crewView != null && _crewView.activeSelf != show) _crewView.SetActive(show);
            if (_spacer != null && _spacer.activeSelf == show) _spacer.SetActive(!show);
        }

        private void RefreshCrew(bool force)
        {
            if (_ship < 0 || _crewView == null || !_crewView.activeSelf) return;

            ShipDot dot;
            if (!_ships.TryGetValue(_ship, out dot) || dot.Common == null) return;

            _crew.Clear();
            ClientRoundPlayerManager manager = Players();
            if (manager != null)
            {
                List<ClientRoundPlayerProxy> remotes = manager.roundPlayersList;
                for (int i = 0; i < remotes.Count; i++) AddCrew(remotes[i]);
                AddCrew(manager.LocalPlayer);
            }

            _crew.Sort(_byFaction);
            SetInfo(ShipInfo(dot, _crew.Count));

            _crewKey.Length = 0;
            for (int i = 0; i < _crew.Count; i++) _crewKey.Append(_crew[i].PlayerId).Append(',').Append(_crew[i].Name).Append(';');
            string key = _crewKey.ToString();
            if (!force && key == _shownCrew) return;
            _shownCrew = key;

            for (int i = 0; i < _crew.Count; i++)
            {
                CrewMember member = _crew[i];
                CrewRow row = CrewRowAt(i);
                row.PlayerId = member.PlayerId;
                Paint(row.Icon, ClassIcons.Icon(member.Kind), member.Faction, 1f);
                SetText(row.Text, member.Name + "  " + member.Detail);
                if (!row.Root.activeSelf) row.Root.SetActive(true);
            }

            for (int i = _crew.Count; i < _crewRows.Count; i++)
            {
                _crewRows[i].PlayerId = -1;
                if (_crewRows[i].Root.activeSelf) _crewRows[i].Root.SetActive(false);
            }
        }

        private void AddCrew(RoundPlayer player)
        {
            int shipId;
            if (!Crewing(player) || !_crewOf.TryGetValue(player.NetworkPlayerID, out shipId) || shipId != _ship) return;

            ClassKind kind = ClassIcons.Of(player);
            CrewMember member;
            member.PlayerId = player.NetworkPlayerID;
            member.Name = NameOf(player);
            member.Faction = player.PlayerStartData.Faction;
            member.Kind = kind;
            member.Detail = (kind == ClassKind.Other) ? Factions.ClassName(player.PlayerStartData.ClassType) : ClassIcons.Label(kind);
            _crew.Add(member);
        }

        private CrewRow CrewRowAt(int index)
        {
            while (_crewRows.Count <= index)
            {
                LegendRow line = Row(_crewContent, Glyphs.Class(ClassShape.Circle), LegendColor, string.Empty);
                Height(line.Root, CrewRowHeight);

                CrewRow row = new CrewRow();
                row.Root = line.Root;
                row.Icon = line.Icon;
                row.Text = line.Text;

                Image hit = line.Root.AddComponent<Image>();
                hit.color = Color.white;
                hit.raycastTarget = true;

                Button button = line.Root.AddComponent<Button>();
                button.targetGraphic = hit;
                ColorBlock colors = button.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0.03f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0.14f);
                colors.pressedColor = new Color(1f, 1f, 1f, 0.24f);
                colors.selectedColor = colors.normalColor;
                button.colors = colors;
                button.onClick.AddListener(delegate
                {
                    if (row.PlayerId >= 0) SelectCrew(row.PlayerId);
                });

                _crewRows.Add(row);
            }

            return _crewRows[index];
        }

        private GameObject CrewView(RectTransform parent, out RectTransform content)
        {
            GameObject view = new GameObject("Crew", typeof(RectTransform));
            view.transform.SetParent(parent, false);

            LayoutElement size = Element(view);
            size.minHeight = CrewRowHeight * 2f;
            size.flexibleHeight = 1f;

            Image back = view.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.25f);
            back.raycastTarget = true;
            view.AddComponent<RectMask2D>();

            GameObject list = new GameObject("Crew List", typeof(RectTransform));
            list.transform.SetParent(view.transform, false);
            content = (RectTransform)list.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup stack = list.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 1f;
            stack.padding = new RectOffset(4, 4, 4, 4);
            stack.childAlignment = TextAnchor.UpperLeft;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;

            ContentSizeFitter fitter = list.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = view.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = (RectTransform)view.transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = CrewRowHeight;

            view.SetActive(false);
            return view;
        }

        private static void AddAction(RectTransform parent, string owner, string label, string icon, System.Action click, bool compact)
        {
            AddControl(parent, Controls.Button(owner, label, click, icon), compact);
        }

        private static Control AddControl(RectTransform parent, ControlSpec spec, bool compact)
        {
            Control control = Controls.Make(spec, parent, Menu.ControlTemplate);
            if (control == null) return null;

            LayoutElement size = Element(control.Root);
            size.minHeight = ButtonHeight;
            size.preferredHeight = ButtonHeight;
            size.flexibleHeight = 0f;
            size.minWidth = -1f;
            size.preferredWidth = -1f;
            size.flexibleWidth = 1f;

            if (!compact || control.Label == null) return control;

            control.Label.enableWordWrapping = false;
            control.Label.fontSizeMax = control.Label.fontSize;
            control.Label.fontSizeMin = 9f;
            control.Label.enableAutoSizing = true;
            return control;
        }

        private int Pick(Vector2 local)
        {
            int best = -1;
            float bestDistance = PickRadius * PickRadius;
            Rect rect = _image.rectTransform.rect;

            foreach (KeyValuePair<int, Dot> pair in _dots)
            {
                if (pair.Value.Hidden || !rect.Contains(pair.Value.Local)) continue;

                float distance = (pair.Value.Local - local).sqrMagnitude;
                if (distance > bestDistance) continue;

                bestDistance = distance;
                best = pair.Key;
            }

            return best;
        }

        private bool Inside()
        {
            Vector2 local;
            return Mouse(out local);
        }

        private bool Mouse(out Vector2 local)
        {
            Canvas canvas = Menu.PanelCanvas;
            Camera camera = (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : canvas.worldCamera;

            if (!ToImage(Input.mousePosition, camera, out local)) return false;
            return _image.rectTransform.rect.Contains(local);
        }

        private bool ToImage(Vector2 screen, Camera camera, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_image.rectTransform, screen, camera, out local);
        }

        private Vector2 ToLocal(Vector3 world)
        {
            Rect rect = _image.rectTransform.rect;
            float u = (world.x - _area.xMin) / _area.width;
            float v = (world.z - _area.yMin) / _area.height;
            float x = (u - _view.x) / _view.width;
            float y = (v - _view.y) / _view.height;
            return new Vector2((x - 0.5f) * rect.width, (y - 0.5f) * rect.height);
        }

        private Vector3 ToWorld(Vector2 local)
        {
            Rect rect = _image.rectTransform.rect;
            float u = _view.x + (local.x / rect.width + 0.5f) * _view.width;
            float v = _view.y + (local.y / rect.height + 0.5f) * _view.height;
            return new Vector3(_area.xMin + u * _area.width, 0f, _area.yMin + v * _area.height);
        }

        private static ClientRoundPlayerManager Players()
        {
            ClientComponentReferenceManager client = ClientComponentReferenceManager.ClientInstance;
            return (client == null) ? null : client.clientRoundPlayerManager;
        }

        private static bool Where(RoundPlayer player, out Vector3 position)
        {
            position = Vector3.zero;
            if (player == null || player.PlayerBase == null || !player.PlayerBase.SpawnedAndAlive) return false;
            if (player.PlayerStartData == null) return false;

            if (player.PlayerObject != null)
            {
                position = player.PlayerObject.transform.position;
                return true;
            }

            if (player.PlayerTransformData == null) return false;
            position = player.PlayerTransformData.position;
            return true;
        }

        private static string NameOf(RoundPlayer player)
        {
            RoundPlayerInformation info = player.PlayerRoundInformation;
            if (info == null || info.InitialDetails == null || string.IsNullOrEmpty(info.InitialDetails.DisplayName))
            {
                return "Player " + player.NetworkPlayerID;
            }

            return info.InitialDetails.DisplayName;
        }

        private Dot TakeDot()
        {
            Dot dot;
            if (_dotPool.Count > 0)
            {
                dot = _dotPool[_dotPool.Count - 1];
                _dotPool.RemoveAt(_dotPool.Count - 1);
                return dot;
            }

            dot = new Dot();

            GameObject host = new GameObject("Dot", typeof(RectTransform));
            host.transform.SetParent(_dotRoot, false);
            dot.Root = (RectTransform)host.transform;
            dot.Root.anchorMin = dot.Root.anchorMax = new Vector2(0.5f, 0.5f);
            dot.Root.pivot = new Vector2(0.5f, 0.5f);
            dot.Root.sizeDelta = new Vector2(IconSize, IconSize);

            dot.Halo = Mark(dot.Root, null, IconSize * HaloScale);
            dot.Halo.gameObject.SetActive(false);

            dot.Icon = Mark(dot.Root, Glyphs.Class(ClassShape.Circle), IconSize);
            Stretch(dot.Icon.rectTransform);
            return dot;
        }

        private void Park(Dot dot)
        {
            if (dot.Root != null) dot.Root.gameObject.SetActive(false);
            _dotPool.Add(dot);
        }

        private ShipDot TakeShip()
        {
            ShipDot dot;
            if (_shipPool.Count > 0)
            {
                dot = _shipPool[_shipPool.Count - 1];
                _shipPool.RemoveAt(_shipPool.Count - 1);
                return dot;
            }

            dot = new ShipDot();
            dot.Icon = Mark(_shipRoot, Glyphs.Class(ClassShape.Diamond), IconSize * ShipScale);
            dot.Icon.gameObject.SetActive(false);
            return dot;
        }

        private void ParkShip(ShipDot dot)
        {
            if (dot.Icon != null) dot.Icon.gameObject.SetActive(false);
            dot.Common = null;
            dot.Name = null;
            dot.Detail = null;
            dot.Hidden = true;
            _shipPool.Add(dot);
        }

        private Overlay TakeOverlay(int index)
        {
            while (_overlays.Count <= index)
            {
                Overlay overlay = new Overlay();
                overlay.Image = Mark(_overlayRoot, Glyphs.Ring, 20f);
                _overlays.Add(overlay);
            }

            return _overlays[index];
        }

        private static float DefaultSize(MapShape shape)
        {
            switch (shape)
            {
                case MapShape.Flag: return IconSize * 1.1f;
                case MapShape.Dot: return IconSize * 0.6f;
                default: return IconSize * 1.6f;
            }
        }

        private void HideTip()
        {
            if (_tip != null && _tip.gameObject.activeSelf) _tip.gameObject.SetActive(false);
        }

        private LegendRow Row(RectTransform parent, Sprite sprite, Color color, string label)
        {
            GameObject host = new GameObject("Legend Row", typeof(RectTransform));
            host.transform.SetParent(parent, false);
            Height(host, LegendRowHeight);
            RectTransform line = (RectTransform)host.transform;

            Image icon = Mark(line, sprite, LegendIcon);
            icon.color = color;
            RectTransform iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;

            TMP_Text text = Text(_template, line, 14f, TextAlignmentOptions.Left);
            LayoutElement stray = text.GetComponent<LayoutElement>();
            if (stray != null) stray.ignoreLayout = true;

            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.pivot = new Vector2(0f, 0.5f);
            textRect.offsetMin = new Vector2(LegendIcon + 7f, 0f);
            textRect.offsetMax = Vector2.zero;
            text.margin = Vector4.zero;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 14f;
            text.text = label;

            LegendRow row = new LegendRow();
            row.Root = host;
            row.Icon = icon;
            row.Text = text;
            return row;
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text.text != value) text.text = value;
        }

        private static Image Mark(RectTransform parent, Sprite sprite, float size)
        {
            GameObject host = new GameObject("Mark", typeof(RectTransform));
            host.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)host.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);

            Image image = host.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Layer(string name, RectTransform parent)
        {
            GameObject host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)host.transform;
            Stretch(rect);
            return rect;
        }

        private static RectTransform Stack(string name, RectTransform parent, float spacing)
        {
            GameObject host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);

            VerticalLayoutGroup stack = host.AddComponent<VerticalLayoutGroup>();
            stack.spacing = spacing;
            stack.childAlignment = TextAnchor.UpperLeft;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            return (RectTransform)host.transform;
        }

        private static RectTransform Pair(string name, RectTransform parent)
        {
            GameObject host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);

            HorizontalLayoutGroup pair = host.AddComponent<HorizontalLayoutGroup>();
            pair.spacing = 6f;
            pair.childAlignment = TextAnchor.MiddleCenter;
            pair.childControlWidth = true;
            pair.childControlHeight = true;
            pair.childForceExpandWidth = true;
            pair.childForceExpandHeight = false;
            Height(host, ButtonHeight);
            return (RectTransform)host.transform;
        }

        private static RectTransform Box(string name, RectTransform parent, Vector2 position, Vector2 size)
        {
            GameObject host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)host.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static LayoutElement Element(GameObject host)
        {
            LayoutElement element = host.GetComponent<LayoutElement>();
            if (element == null) element = host.AddComponent<LayoutElement>();
            return element;
        }

        private static void Height(GameObject host, float height)
        {
            LayoutElement element = Element(host);
            element.minHeight = height;
            element.preferredHeight = height;
            element.flexibleHeight = 0f;
        }

        private static TMP_Text Text(TMP_Text template, RectTransform parent, float size, TextAlignmentOptions alignment)
        {
            TMP_Text text = UnityEngine.Object.Instantiate(template, parent);
            text.name = "Text";
            text.text = string.Empty;
            text.fontSize = size;
            text.enableAutoSizing = false;
            text.alignment = alignment;
            text.raycastTarget = false;

            ContentSizeFitter fitter = text.GetComponent<ContentSizeFitter>();
            if (fitter != null) UnityEngine.Object.DestroyImmediate(fitter);

            return text;
        }
    }
}
