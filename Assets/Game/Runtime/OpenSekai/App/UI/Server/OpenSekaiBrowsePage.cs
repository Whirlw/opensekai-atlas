using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenSekai.App.Server;
using OpenSekai.Infrastructure.OpenSekaiSite;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Diagnostics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// opensekai.com's catalog, browsed in the game through the site's JSON API: a grid that
    /// loads the next page as it is scrolled, with the site's own search, sorts, zones and
    /// difficulties. 网页 opens the site itself, for what the game does not do (comments, upload).
    /// </summary>
    internal sealed class OpenSekaiBrowsePage : ServerPage
    {
        private const int GRID_COLUMNS = 6;
        private const float GRID_SPACING_X = 26f;
        private const float GRID_SPACING_Y = 30f;
        private const float FILTER_HEIGHT = 48f;
        private const float GROUP_GAP = 28f;
        private static readonly (string Value, string Label)[] _zones =
        {
            (null, "全部分区"), ("quality", "上架"), ("beginner", "未上架"), ("abstract", "抽象区")
        };

        private readonly OpenSekaiSession _session;
        private readonly Func<OpenSekaiCatalogQuery, int, CancellationToken, UniTask<OpenSekaiCatalogPage>> _list;
        private readonly TMP_InputField _search;
        private readonly List<FilterChip> _sortChips = new List<FilterChip>();
        private readonly List<FilterChip> _zoneChips = new List<FilterChip>();

        // The filters and the grid are built in Steps, after the bar when the page is opened stepwise.
        private RectTransform _filters;
        private FilterChip _difficultyChip;
        private TextMeshProUGUI _pageInfo;
        private ScrollRect _gridScroll;
        private VirtualListView _grid;
        private ServerStatusView _status;
        private readonly Dictionary<RectTransform, SonolusLevelTile> _tiles = new Dictionary<RectTransform, SonolusLevelTile>();
        private readonly Dictionary<SonolusLevelTile, OpenSekaiChart> _shown = new Dictionary<SonolusLevelTile, OpenSekaiChart>();
        private readonly List<OpenSekaiChart> _results = new List<OpenSekaiChart>();
        private readonly HashSet<long> _resultIds = new HashSet<long>();
        private HashSet<long> _installed = new HashSet<long>();

        private OpenSekaiCatalogQuery _query = new OpenSekaiCatalogQuery();
        private CancellationTokenSource _load;
        private CancellationTokenSource _prewarm;
        private CancellationTokenSource _fill;
        private int _nextPage = 1;
        private int _pageCount;
        private long _total;
        private bool _hasMore = true;
        private bool _loading;
        private bool _started;

        /// <param name="stepwise">
        /// Leaves the filters and the grid to <see cref="Steps"/>: the page opens with its bar, and the caller runs
        /// a step a frame while it slides in (the whole page took 15–21 ms of a phone's tap frame).
        /// </param>
        internal OpenSekaiBrowsePage(ServerScreen screen, OpenSekaiSession session,
            Func<OpenSekaiCatalogQuery, int, CancellationToken, UniTask<OpenSekaiCatalogPage>> list = null, bool stepwise = false)
            : base(screen, "OpenSekaiBrowse")
        {
            _session = session;
            _list = list ?? session.Client.ListAsync;
            RectTransform bar = ServerWidgets.TopBar(Root, session.Entry.Name, screen.Back, screen.OpenSettings, out _, out TextMeshProUGUI subtitle, out float rightInset);
            subtitle.text = "opensekai.com";
            float height = LibraryTheme.Layout.CONTROL_HEIGHT;
            Vector2 right = new Vector2(1f, 0.5f);

            Button refresh = ServerWidgets.IconButton(bar, "Refresh", LibraryIcon.Refresh, Restart);
            LibraryWidgets.Place((RectTransform)refresh.transform, right, right, new Vector2(-rightInset, 0f), new Vector2(height, height));

            const float WEB_WIDTH = 150f;
            Button web = ServerWidgets.LabelledButton(bar, "Web", "网页", LibraryIcon.Browser, OpenWebsite, WEB_WIDTH, height,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, UiCue.Forward);
            LibraryWidgets.Outline((Image)web.targetGraphic, height * 0.5f);
            LibraryWidgets.Place((RectTransform)web.transform, right, right, new Vector2(-(rightInset + height + 16f), 0f), new Vector2(WEB_WIDTH, height));
            web.gameObject.SetActive(ServerChartDownloads.IsAvailable);
            float webSpace = ServerChartDownloads.IsAvailable ? WEB_WIDTH + 16f : 0f;

            _search = LibraryWidgets.TextField("Search", bar, height, "搜索曲名、谱师或标签", LibraryIcon.Search);
            _search.characterLimit = 100;
            var searchRect = (RectTransform)_search.transform;
            searchRect.anchorMin = new Vector2(0.5f, 0.5f);
            searchRect.anchorMax = right;
            searchRect.offsetMin = new Vector2(16f, -height * 0.5f);
            searchRect.offsetMax = new Vector2(-(rightInset + height + 16f + webSpace), height * 0.5f);
            _search.onSubmit.AddListener(Search);
            _search.onEndEdit.AddListener(text =>
            {
                // A phone keyboard's done key ends the edit without a submit event.
                if (TouchScreenKeyboard.isSupported && _search.wasCanceled == false)
                {
                    Search(text);
                }
            });

            Steps = BuildBody();
            if (!stepwise) LibraryUi.RunSteps(Steps);
        }

        internal IEnumerator<object> Steps { get; }

        private IEnumerator<object> BuildBody()
        {
            using (FrameSpans.Measure("OpenSekaiBrowse:filters")) BuildFilters();
            yield return null;

            using (FrameSpans.Measure("OpenSekaiBrowse:grid")) BuildGrid();
            if (_started) StartListing();
        }

        private void BuildFilters()
        {
            float margin = LibraryTheme.Spacing.PAGE_MARGIN;
            float top = LibraryTheme.Layout.TOP_BAR_HEIGHT;
            _filters = LibraryUi.CreateRect("Filters", Root);
            LibraryWidgets.TopStrip(_filters, margin, margin, top, FILTER_HEIGHT);
            foreach ((string value, string label) in OpenSekaiCatalogQuery.SORTS)
            {
                string sort = value;
                _sortChips.Add(new FilterChip(_filters, label, () => SetSort(sort)));
            }

            foreach ((string value, string label) in _zones)
            {
                string zone = value;
                _zoneChips.Add(new FilterChip(_filters, label, () => SetZone(zone)));
            }

            _difficultyChip = new FilterChip(_filters, DifficultyLabel(null), NextDifficulty);
            _pageInfo = LibraryWidgets.Label("PageInfo", _filters, string.Empty, LibraryTheme.FontSize.CAPTION, LibraryTheme.Colors.TextMuted,
                FontStyles.Normal, TextAlignmentOptions.Right);
            LibraryUi.Stretch(_pageInfo.rectTransform);
            ApplyFilters();
        }

        private void BuildGrid()
        {
            float margin = LibraryTheme.Spacing.PAGE_MARGIN;
            float top = LibraryTheme.Layout.TOP_BAR_HEIGHT;
            RectTransform body = LibraryUi.CreateRect("Body", Root);
            LibraryWidgets.Inset(body, margin - 20f, 0f, margin - 20f, top + FILTER_HEIGHT + 14f);
            _gridScroll = CreateGridScroll(body);
            _grid = VirtualListView.Attach(
                _gridScroll,
                width => VirtualListLayout.Grid(width, GRID_COLUMNS, GRID_SPACING_X, GRID_SPACING_Y, SonolusLevelTile.TEXT_HEIGHT, 16f, 72f, 20f, 20f),
                parent =>
                {
                    var tile = new SonolusLevelTile(parent, OnTileClicked);
                    _tiles[tile.Root] = tile;
                    return tile.Root;
                },
                BindTile,
                root => Release(_tiles[root]));
            _gridScroll.onValueChanged.AddListener(_ => MaybeLoadMore());
            _status = new ServerStatusView(body);
        }

        // ---------------------------------------------------------------- tools (tests, screenshots)

        internal bool IsListReady => _started && !_loading && _results.Count > 0;

        /// <summary>Whether a new listing is still binding its tiles, one a frame.</summary>
        internal bool IsFilling => _fill != null;

        internal IReadOnlyList<OpenSekaiChart> Results => _results;

        internal OpenSekaiCatalogQuery Query => _query.Clone();

        internal override void OnShown()
        {
            if (!_started)
            {
                _started = true;
                // Opened stepwise, the grid's step starts the listing.
                if (_grid != null) StartListing();
            }

            RefreshInstalled();
        }

        private void StartListing()
        {
            Restart();
            _prewarm = new CancellationTokenSource();
            PrewarmTilesAsync(_prewarm.Token).Forget();
        }

        internal override void OnHidden()
        {
            if (_search.isFocused)
            {
                _search.DeactivateInputField();
            }
        }

        internal override bool TryHandleBack()
        {
            // Back first clears a search, then leaves.
            if (_query.Keywords.Length == 0)
            {
                return false;
            }

            UiSound.Play(UiCue.Back);
            _search.SetTextWithoutNotify(string.Empty);
            Search(string.Empty);
            return true;
        }

        protected override void OnDispose()
        {
            Cancel(ref _load);
            Cancel(ref _prewarm);
            StopFill();
            foreach (SonolusLevelTile tile in _tiles.Values)
            {
                tile.Release();
            }

            _status?.Dispose();
        }

        // ---------------------------------------------------------------- query

        internal void Search(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (text == _query.Keywords)
            {
                return;
            }

            UiSound.Play(UiCue.Press);
            OpenSekaiCatalogQuery query = _query.Clone();
            query.Keywords = text;
            Apply(query);
        }

        private void SetSort(string sort)
        {
            if (_query.Sort == sort)
            {
                return;
            }

            OpenSekaiCatalogQuery query = _query.Clone();
            query.Sort = sort;
            Apply(query);
        }

        private void SetZone(string zone)
        {
            if (_query.Zone == zone)
            {
                return;
            }

            OpenSekaiCatalogQuery query = _query.Clone();
            query.Zone = zone;
            Apply(query);
        }

        private void NextDifficulty()
        {
            string[] all = OpenSekaiChart.DIFFICULTIES;
            int index = Array.IndexOf(all, _query.Difficulty);
            OpenSekaiCatalogQuery query = _query.Clone();
            query.Difficulty = index + 1 < all.Length ? all[index + 1] : null;
            Apply(query);
        }

        internal void Apply(OpenSekaiCatalogQuery query)
        {
            _query = query;
            ApplyFilters();
            Restart();
        }

        private void ApplyFilters()
        {
            float x = 0f;
            for (int i = 0; i < _sortChips.Count; i++)
            {
                _sortChips[i].Set(OpenSekaiCatalogQuery.SORTS[i].Value == _query.Sort);
                x = _sortChips[i].Place(x);
            }

            x += GROUP_GAP;
            for (int i = 0; i < _zoneChips.Count; i++)
            {
                _zoneChips[i].Set(_zones[i].Value == _query.Zone);
                x = _zoneChips[i].Place(x);
            }

            x += GROUP_GAP;
            _difficultyChip.SetLabel(DifficultyLabel(_query.Difficulty));
            _difficultyChip.Set(_query.Difficulty != null, _query.Difficulty != null ? LibraryTheme.Colors.Difficulty(_query.Difficulty) : (Color32?)null);
            _difficultyChip.Place(x);
        }

        private static string DifficultyLabel(string difficulty) => "难度：" + (difficulty?.ToUpperInvariant() ?? "全部");

        // ---------------------------------------------------------------- loading

        // The tiles a first page fills, made one a frame while the site answers, so the answer only binds them;
        // then, once those are filled, two more rows: a scrolled grid also shows a buffer row above and a row cut in
        // half, so scrolling recycles tiles instead of making them.
        private async UniTaskVoid PrewarmTilesAsync(CancellationToken cancellationToken)
        {
            try
            {
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                while (_results.Count == 0 && _grid.PrewarmCell(OpenSekaiSiteClient.PER_PAGE))
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }

                await UniTask.WaitUntil(() => _results.Count > 0 && !IsFilling, PlayerLoopTiming.Update, cancellationToken);
                while (_grid.PrewarmCell(OpenSekaiSiteClient.PER_PAGE, 2 * GRID_COLUMNS))
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async UniTaskVoid FillAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!_grid.BindNextVisibleCell())
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            StopFill();
        }

        // Ends a tile-a-frame fill; what is still unbound binds at the next scroll or listing.
        private void StopFill()
        {
            Cancel(ref _fill);
            if (_grid != null) _grid.DeferBinding = false;
        }

        private void Restart()
        {
            // The bar's refresh, pressed before the grid's step, has nothing to list into yet.
            if (_grid == null) return;
            Cancel(ref _load);
            StopFill();
            _results.Clear();
            _resultIds.Clear();
            _nextPage = 1;
            _pageCount = 0;
            _total = 0;
            _hasMore = true;
            _loading = false;
            _grid.SetItemCount(0);
            LoadPage();
        }

        private void LoadPage()
        {
            if (_loading || !_hasMore)
            {
                return;
            }

            _loading = true;
            _load = new CancellationTokenSource();
            if (_nextPage == 1)
            {
                _status.ShowLoading("正在加载谱面…");
            }

            LoadPageAsync(_query, _load.Token).Forget();
            UpdatePageInfo();
        }

        private async UniTaskVoid LoadPageAsync(OpenSekaiCatalogQuery query, CancellationToken cancellationToken)
        {
            int page = _nextPage;
            try
            {
                OpenSekaiCatalogPage result = await _list(query, page, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                // The new titles' glyphs a few a frame before the tiles show them, rather than all of
                // them in the frame the tiles draw or scroll in.
                var titles = new System.Text.StringBuilder();
                var names = new System.Text.StringBuilder("等");
                foreach (OpenSekaiChart chart in result.Items)
                {
                    titles.Append(chart.Title);
                    names.Append(Subtitle(chart));
                }

                await LibraryUi.AddGlyphsAsync(names.ToString(), titles.ToString(), cancellationToken);
                _load.Dispose();
                _load = null;
                _loading = false;
                int before = _results.Count;
                // A chart published while scrolling shifts the pages: skip what is already listed.
                foreach (OpenSekaiChart chart in result.Items)
                {
                    if (_resultIds.Add(chart.Id))
                    {
                        _results.Add(chart);
                    }
                }

                _pageCount = result.Pages;
                _total = result.Total;
                _hasMore = result.Items.Count > 0 && result.HasMore;
                _nextPage = page + 1;
                if (before == 0)
                {
                    // A new listing binds a tile a frame: a screenful at once took 28–35 ms on a Dimensity 8100.
                    StopFill();
                    _grid.DeferBinding = true;
                    _grid.SetItemCount(_results.Count);
                    _fill = new CancellationTokenSource();
                    FillAsync(_fill.Token).Forget();
                    PlayGridEnter();
                }
                else
                {
                    // The next page: the tiles on screen keep their charts.
                    _grid.AppendItems(_results.Count);
                }

                if (_results.Count == 0)
                {
                    _status.ShowMessage(query.Keywords.Length > 0 || query.IsFiltered ? "没有找到符合条件的谱面" : "网站上还没有谱面");
                }
                else
                {
                    _status.Hide();
                }

                UpdatePageInfo();
                MaybeLoadMore();
            }
            catch (OperationCanceledException)
            {
            }
            catch (SonolusException exception)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                _load.Dispose();
                _load = null;
                _loading = false;
                if (_results.Count == 0)
                {
                    _status.ShowError(exception.Message, Restart);
                }
                else
                {
                    Screen.ShowToast(exception.Message);
                }

                UpdatePageInfo(exception.Message);
            }
        }

        private void MaybeLoadMore()
        {
            if (_loading || !_hasMore || _results.Count == 0)
            {
                return;
            }

            if (_grid.EndActiveIndex >= _results.Count - GRID_COLUMNS)
            {
                LoadPage();
            }
        }

        private void UpdatePageInfo(string error = null)
        {
            string text = _total > 0 ? _results.Count + " / " + _total + " 首" : _results.Count + " 首";
            if (_query.Keywords.Length > 0)
            {
                text = "“" + _query.Keywords + "”  ·  " + text;
            }

            if (_loading)
            {
                text += "  ·  加载中…";
            }
            else if (error != null)
            {
                text += "  ·  加载失败，滚动到底部重试";
            }
            else if (!_hasMore && _results.Count > 0 && _pageCount > 1)
            {
                text += "  ·  已全部加载";
            }

            _pageInfo.text = text;
        }

        // ---------------------------------------------------------------- grid

        private static ScrollRect CreateGridScroll(RectTransform parent)
        {
            var go = new GameObject("Charts", typeof(RectTransform), typeof(ScrollRect));
            go.transform.SetParent(parent, false);
            LibraryUi.Stretch((RectTransform)go.transform);
            Image drag = go.AddComponent<Image>();
            drag.color = new Color32(0, 0, 0, 0);
            RectTransform viewport = LibraryUi.CreateRect("Viewport", go.transform);
            viewport.gameObject.AddComponent<RectMask2D>();
            LibraryUi.Stretch(viewport);
            RectTransform content = LibraryUi.CreateRect("Content", viewport);
            ScrollRect scroll = go.GetComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.12f;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 40f;
            return scroll;
        }

        private void BindTile(RectTransform root, int index)
        {
            SonolusLevelTile tile = _tiles[root];
            OpenSekaiChart chart = _results[index];
            _shown[tile] = chart;
            tile.Bind(OpenSekaiSiteClient.Address, chart.Title, Subtitle(chart), Badge(chart), Cover(chart), Screen.Covers,
                _installed.Contains(chart.Id));
        }

        private void Release(SonolusLevelTile tile)
        {
            _shown.Remove(tile);
            tile.Release();
        }

        internal static string Subtitle(OpenSekaiChart chart) =>
            (chart.Author.Length > 0 ? chart.Author : "未知谱师") + (chart.Cocreators.Count > 0 ? " 等" : string.Empty) + "  ·  " + chart.ZoneLabel;

        internal static string Badge(OpenSekaiChart chart) =>
            chart.Difficulty.ToUpperInvariant() + " " + (chart.PlayLevel > 0 ? chart.PlayLevel.ToString() : "?");

        internal static SonolusSrl Cover(OpenSekaiChart chart) => chart.CoverUrl != null ? new SonolusSrl(null, chart.CoverUrl) : null;

        private void PlayGridEnter()
        {
            int order = 0;
            for (int index = _grid.FirstActiveIndex; index < _grid.EndActiveIndex; index++)
            {
                RectTransform root = _grid.CellAt(index);
                if (root != null)
                {
                    _tiles[root].PlayEnter(Mathf.Min(order++, 18) * LibraryTheme.Motion.STAGGER);
                }
            }
        }

        private void OnTileClicked(SonolusLevelTile tile)
        {
            if (_shown.TryGetValue(tile, out OpenSekaiChart chart))
            {
                Screen.OpenOpenSekaiChart(_session, chart);
            }
        }

        private void RefreshInstalled()
        {
            _installed = _session.Installer.InstalledIds();
            foreach (KeyValuePair<SonolusLevelTile, OpenSekaiChart> shown in _shown)
            {
                shown.Key.SetInstalled(_installed.Contains(shown.Value.Id));
            }
        }

        private void OpenWebsite()
        {
            ServerChartDownloads.Open(_session.Entry.Address, _session.Entry.Name);
        }

        private static void Cancel(ref CancellationTokenSource source)
        {
            if (source == null)
            {
                return;
            }

            source.Cancel();
            source.Dispose();
            source = null;
        }

        /// <summary>A chip in the sort, zone and difficulty row; the current one is filled.</summary>
        private sealed class FilterChip
        {
            private readonly Image _background;
            private readonly TextMeshProUGUI _label;

            internal FilterChip(RectTransform parent, string label, Action onClick)
            {
                Button button = LibraryWidgets.PillButton("Filter-" + label, parent, label, () => onClick(), 120f, FILTER_HEIGHT,
                    LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, 19f, sound: UiCue.Select);
                _background = (Image)button.targetGraphic;
                _label = button.GetComponentInChildren<TextMeshProUGUI>();
                Root = (RectTransform)button.transform;
                Root.anchorMin = new Vector2(0f, 0.5f);
                Root.anchorMax = new Vector2(0f, 0.5f);
                Root.pivot = new Vector2(0f, 0.5f);
                SetLabel(label);
            }

            internal RectTransform Root { get; }

            internal void SetLabel(string label)
            {
                _label.text = label;
                Root.sizeDelta = new Vector2(Mathf.Ceil(_label.GetPreferredValues(label).x) + 40f, FILTER_HEIGHT);
            }

            internal void Set(bool current, Color32? tint = null)
            {
                _background.color = current ? tint ?? LibraryTheme.Colors.TextPrimary : LibraryTheme.Colors.Control;
                _label.color = current ? LibraryTheme.Colors.TextOnAccent : LibraryTheme.Colors.TextPrimary;
            }

            internal float Place(float x)
            {
                Root.anchoredPosition = new Vector2(x, 0f);
                return x + Root.sizeDelta.x + 10f;
            }
        }
    }

    /// <summary>opensekai.com opened from the server list: its client and what installs its charts.</summary>
    internal sealed class OpenSekaiSession
    {
        internal OpenSekaiSession(ServerEntry entry, OpenSekaiSiteClient client = null, OpenSekaiChartInstaller installer = null)
        {
            Entry = entry;
            Client = client ?? new OpenSekaiSiteClient();
            Installer = installer ?? OpenSekaiChartInstaller.CreateShared(Client);
        }

        internal ServerEntry Entry { get; }
        internal OpenSekaiSiteClient Client { get; }
        internal OpenSekaiChartInstaller Installer { get; }
    }
}
