using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenSekai.Infrastructure.OpenSekaiSite;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.Shared.Packages;
using OpenSekai.Infrastructure.Sonolus;
using OpenSekai.Shared.Diagnostics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// One opensekai.com chart, in the Sonolus level page's layout: cover and actions on the
    /// left; level, zone, title, credits, tags and the uploader's description on the right.
    /// 下载 puts the site's package into the library (游玩 downloads first when it is not there);
    /// 试听 plays the song from the uploader's preview point, skipping the silence ahead of the
    /// song as the site's own player does. Comments and ratings stay on the
    /// site, one tap away.
    /// </summary>
    internal sealed class OpenSekaiChartPage : ServerPage
    {
        private const float COVER = 440f;
        private const float COLUMN_GAP = 56f;
        private const float PLAY_HEIGHT = LibraryTheme.Layout.PRIMARY_BUTTON_HEIGHT;
        private const float SMALL_HEIGHT = 72f;
        private const float TAG_GAP = 10f;
        private const float TAG_ROW_GAP = 10f;
        private const int MAX_TAG_ROWS = 2;
        private const float TAGS_TOP = 300f;

        private readonly OpenSekaiSession _session;
        private readonly Func<long, CancellationToken, UniTask<OpenSekaiChartDetail>> _getDetail;
        private OpenSekaiChart _chart;
        private OpenSekaiChartDetail _detail;

        private readonly Image _cover;
        // The right column is built in Steps, a frame after the rest when the page is opened stepwise.
        private RectTransform _chips;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _subtitle;
        private TextMeshProUGUI _charter;
        private TextMeshProUGUI _music;
        private RectTransform _tags;
        private RectTransform _panel;
        private RectTransform _content;
        private readonly Button _play;
        private readonly Button _download;
        private readonly Button _preview;
        private readonly Image _progressTrack;
        private readonly Image _progressFill;
        private readonly TextMeshProUGUI _state;
        private ServerStatusView _status;
        private readonly List<(RectTransform Chip, float Width)> _tagChips = new List<(RectTransform, float)>();
        private float _flowedWidth = -1f;

        private bool _presented;
        private bool _autoPreview;
        private string _detailError;
        private CancellationTokenSource _detailLoad;
        private CancellationTokenSource _coverLoad;
        private CancellationTokenSource _install;
        private bool _playWhenInstalled;
        private bool _updating;
        private bool _outdated;
        private CancellationTokenSource _versionCheck;
        private Color32 _accent = LibraryTheme.Colors.DefaultAccent;

        /// <param name="stepwise">
        /// Leaves the right column to <see cref="Steps"/>: the page opens with its bar and left column, and the
        /// caller runs a step a frame while it slides in (the whole page took 21–24 ms of a phone's tap frame).
        /// </param>
        internal OpenSekaiChartPage(ServerScreen screen, OpenSekaiSession session, OpenSekaiChart chart,
            Func<long, CancellationToken, UniTask<OpenSekaiChartDetail>> getDetail = null, bool stepwise = false)
            : base(screen, "OpenSekaiChart")
        {
            _session = session;
            _getDetail = getDetail ?? session.Client.GetChartAsync;
            _chart = chart;
            RectTransform bar = ServerWidgets.TopBar(Root, "谱面详情", screen.Back, screen.OpenSettings, out _, out TextMeshProUGUI subtitle, out float rightInset);
            subtitle.text = session.Entry.Name;
            float height = LibraryTheme.Layout.CONTROL_HEIGHT;
            Vector2 right = new Vector2(1f, 0.5f);
            Button refresh = ServerWidgets.IconButton(bar, "Refresh", LibraryIcon.Refresh, LoadDetail);
            LibraryWidgets.Place((RectTransform)refresh.transform, right, right, new Vector2(-rightInset, 0f), new Vector2(height, height));
            const float WEB_WIDTH = 230f;
            Button web = ServerWidgets.LabelledButton(bar, "Web", "评论 · 网页", LibraryIcon.Browser, OpenWebPage, WEB_WIDTH, height,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, UiCue.Forward);
            LibraryWidgets.Outline((Image)web.targetGraphic, height * 0.5f);
            LibraryWidgets.Place((RectTransform)web.transform, right, right, new Vector2(-(rightInset + height + 16f), 0f), new Vector2(WEB_WIDTH, height));
            web.gameObject.SetActive(ServerChartDownloads.IsAvailable);
            float copyInset = rightInset + height + 16f + (ServerChartDownloads.IsAvailable ? WEB_WIDTH + 16f : 0f);
            ServerWidgets.CopyLinkButton(bar, screen, () => _chart.PageUrl, copyInset);

            float margin = LibraryTheme.Spacing.PAGE_MARGIN;
            RectTransform main = LibraryUi.CreateRect("Main", Root);
            LibraryWidgets.Inset(main, margin, margin - 16f, margin, LibraryTheme.Layout.TOP_BAR_HEIGHT + 8f);

            // ------------------------------------------------ left: cover and actions
            RectTransform left = LibraryUi.CreateRect("Left", main);
            left.anchorMin = new Vector2(0f, 0f);
            left.anchorMax = new Vector2(0f, 1f);
            left.pivot = new Vector2(0f, 1f);
            left.offsetMin = Vector2.zero;
            left.offsetMax = new Vector2(COVER, 0f);

            RectTransform coverFrame = LibraryUi.CreateRect("Cover", left);
            LibraryWidgets.Place(coverFrame, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(COVER, COVER));
            LibraryWidgets.Shadow(coverFrame, LibraryTheme.Radius.PANEL, LibraryTheme.CoverShadow.BLUR, LibraryTheme.CoverShadow.DROP, LibraryTheme.CoverShadow.OPACITY);
            Image frame = LibraryWidgets.Panel("Frame", coverFrame, LibraryTheme.Radius.PANEL, LibraryTheme.Colors.CoverPlaceholder);
            LibraryUi.Stretch(frame.rectTransform);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            LibraryWidgets.Icon(frame.transform, LibraryIcon.Wave, LibraryTheme.Colors.SurfaceSelected, 120f);
            _cover = LibraryUi.CreateImage("Jacket", frame.transform, Color.white);
            _cover.raycastTarget = false;
            _cover.enabled = false;
            LibraryUi.Stretch(_cover.rectTransform);

            float y = COVER + 32f;
            _play = ServerWidgets.LabelledButton(left, "Play", "游玩", LibraryIcon.Play, Play, COVER, PLAY_HEIGHT,
                LibraryTheme.Colors.DefaultAccent, LibraryTheme.Colors.TextOnAccent, UiCue.None, 26f);
            LibraryWidgets.Place((RectTransform)_play.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -y), new Vector2(COVER, PLAY_HEIGHT));
            y += PLAY_HEIGHT + 16f;
            float half = (COVER - 16f) * 0.5f;
            _download = ServerWidgets.LabelledButton(left, "Download", "下载", LibraryIcon.Download, Download, half, SMALL_HEIGHT,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, UiCue.None);
            LibraryWidgets.Outline((Image)_download.targetGraphic, SMALL_HEIGHT * 0.5f);
            LibraryWidgets.Place((RectTransform)_download.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -y), new Vector2(half, SMALL_HEIGHT));
            _preview = ServerWidgets.LabelledButton(left, "Preview", "试听", LibraryIcon.Wave, TogglePreview, half, SMALL_HEIGHT,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, UiCue.None);
            LibraryWidgets.Outline((Image)_preview.targetGraphic, SMALL_HEIGHT * 0.5f);
            LibraryWidgets.Place((RectTransform)_preview.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(half + 16f, -y), new Vector2(half, SMALL_HEIGHT));
            y += SMALL_HEIGHT + 22f;

            _progressTrack = LibraryWidgets.Panel("Progress", left, 3f, LibraryTheme.Colors.Overlay(31));
            LibraryWidgets.Place(_progressTrack.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -y), new Vector2(COVER, 6f));
            _progressFill = LibraryWidgets.Panel("Fill", _progressTrack.transform, 3f, LibraryTheme.Colors.DefaultAccent);
            _progressFill.rectTransform.anchorMin = Vector2.zero;
            _progressFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _progressFill.rectTransform.offsetMin = Vector2.zero;
            _progressFill.rectTransform.offsetMax = Vector2.zero;
            _progressTrack.gameObject.SetActive(false);
            _state = LibraryWidgets.Label("State", left, string.Empty, LibraryTheme.FontSize.CAPTION, LibraryTheme.Colors.TextMuted);
            _state.textWrappingMode = TextWrappingModes.Normal;
            _state.overflowMode = TextOverflowModes.Ellipsis;
            _state.maxVisibleLines = 2;
            LibraryWidgets.Place(_state.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -(y + 16f)), new Vector2(COVER, 56f));
            screen.Preview.StateChanged += OnPreviewState;

            Steps = BuildDetails(main, chart);
            if (!stepwise) LibraryUi.RunSteps(Steps);
        }

        internal IEnumerator<object> Steps { get; }

        // ---------------------------------------------------------------- right: info, tags, description

        private IEnumerator<object> BuildDetails(RectTransform main, OpenSekaiChart chart)
        {
            RectTransform info;
            using (FrameSpans.Measure("OpenSekaiChart:info")) info = BuildInfo(main);
            yield return null;

            using (FrameSpans.Measure("OpenSekaiChart:panel"))
            {
                Image panel = LibraryWidgets.Panel("Panel", info, LibraryTheme.Radius.PANEL, LibraryTheme.Colors.CardGlass);
                _panel = panel.rectTransform;
                LibraryWidgets.Outline(panel, LibraryTheme.Radius.PANEL);
                RectTransform inner = LibraryUi.CreateRect("Inner", panel.transform);
                LibraryWidgets.Inset(inner, 32f, 12f, 20f, 12f);
                _content = ServerWidgets.VerticalList(inner, out _, 14f, new RectOffset(0, 12, 16, 24));
                _status = new ServerStatusView(inner);
                _status.SetPresented(_presented);
            }

            yield return null;
            using (FrameSpans.Measure("os.chart.show")) ShowChart(chart);
            LoadDetail();
            LoadCover();
        }

        private RectTransform BuildInfo(RectTransform main)
        {
            RectTransform info = LibraryUi.CreateRect("Right", main);
            LibraryWidgets.Inset(info, COVER + COLUMN_GAP, 0f, 0f, 0f);

            _chips = LibraryUi.CreateRect("Chips", info);
            LibraryWidgets.TopStrip(_chips, 0f, 0f, 0f, 40f);

            _title = LibraryUi.CreateText("Title", info, string.Empty, LibraryTheme.FontSize.DETAIL_TITLE, FontStyles.Bold, TextAlignmentOptions.TopLeft);
            _title.color = LibraryTheme.Colors.TextPrimary;
            _title.textWrappingMode = TextWrappingModes.Normal;
            _title.overflowMode = TextOverflowModes.Ellipsis;
            _title.maxVisibleLines = 2;
            LibraryWidgets.TopStrip(_title.rectTransform, 0f, 0f, 54f, 120f);
            _subtitle = LibraryWidgets.Label("Subtitle", info, string.Empty, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextMuted);
            LibraryWidgets.TopStrip(_subtitle.rectTransform, 0f, 0f, 176f, 34f);

            _charter = CreditLine(info, "谱师", 218f);
            _music = CreditLine(info, "音乐", 256f);

            _tags = LibraryUi.CreateRect("Tags", info);
            _tags.gameObject.AddComponent<RectMask2D>();
            info.gameObject.AddComponent<ResizeWatch>().Changed = () =>
            {
                if (!Mathf.Approximately(_tags.rect.width, _flowedWidth))
                {
                    FlowTags();
                }
            };

            return info;
        }

        // ---------------------------------------------------------------- tools (tests, screenshots)

        internal bool HasDetail => _detail != null;

        internal OpenSekaiChart Chart => _chart;

        internal Sprite Cover => _cover.sprite;

        internal bool IsOutdated => _outdated;

        internal bool IsCheckingVersion => _versionCheck != null;

        internal override void OnShown()
        {
            _presented = true;
            _status?.SetPresented(true);
            UpdateActions();
            _autoPreview = true;
            TryAutoPreview();
        }

        internal override void OnHidden()
        {
            _presented = false;
            _autoPreview = false;
            _status?.SetPresented(false);
            Screen.Preview.Stop();
        }

        protected override void OnDispose()
        {
            Screen.Preview.StateChanged -= OnPreviewState;
            Cancel(ref _detailLoad);
            Cancel(ref _coverLoad);
            Cancel(ref _install);
            Cancel(ref _versionCheck);
            _status?.Dispose();
        }

        // ---------------------------------------------------------------- chart

        private void ShowChart(OpenSekaiChart chart)
        {
            _chart = chart;
            _title.text = chart.Title;
            string original = _detail?.OriginalTitle;
            string[] alternatives = { chart.TranslatedTitle, original };
            var shown = new List<string>();
            foreach (string alternative in alternatives)
            {
                if (!string.IsNullOrWhiteSpace(alternative) && alternative != chart.Title && !shown.Contains(alternative))
                {
                    shown.Add(alternative);
                }
            }

            _subtitle.text = string.Join("  ·  ", shown);
            // The uploader's account, then the name credited in the upload form when it differs.
            string charter = chart.Author;
            string credited = _detail?.Charter;
            if (!string.IsNullOrWhiteSpace(credited) && credited != chart.Author)
            {
                charter = string.IsNullOrWhiteSpace(charter) ? credited : charter + "  ·  署名 " + credited;
            }

            if (chart.Cocreators.Count > 0)
            {
                charter += "（合作：" + string.Join("、", chart.Cocreators) + "）";
            }

            _charter.text = string.IsNullOrWhiteSpace(charter) ? "—" : charter;
            _music.text = MusicCredits();
            BuildChips();
            BuildTags();
            UpdateActions();
        }

        private string MusicCredits()
        {
            if (_detail == null)
            {
                return "—";
            }

            var parts = new List<string>();
            AddCredit(parts, "作曲", _detail.Composer);
            AddCredit(parts, "作词", _detail.Lyricist);
            AddCredit(parts, "编曲", _detail.Arranger);
            AddCredit(parts, "演唱", _detail.Singer);
            return parts.Count > 0 ? string.Join("   ", parts) : "—";
        }

        private static void AddCredit(List<string> parts, string role, string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                parts.Add(role + " " + name);
            }
        }

        private void BuildChips()
        {
            Clear(_chips);
            float x = 0f;
            string level = "LV " + (_chart.PlayLevel > 0 ? _chart.PlayLevel.ToString(CultureInfo.InvariantCulture) : "?");
            x = PlaceChip(ServerWidgets.Chip(_chips, level, null, LibraryTheme.Colors.Hairline, _accent, out float w0, 40f, 22f, true), x, w0);
            x = PlaceChip(ServerWidgets.Chip(_chips, _chart.Difficulty.ToUpperInvariant(), null, LibraryTheme.Colors.Hairline,
                LibraryTheme.Colors.Difficulty(_chart.Difficulty), out float w1, 40f, 22f, true), x, w1);
            // 上架 is the site's Ranked zone; the others are listed as they are.
            string zone = _chart.IsRanked ? "Ranked · 上架" : _chart.ZoneLabel;
            PlaceChip(ServerWidgets.Chip(_chips, zone, _chart.IsRanked ? LibraryIcon.Trophy : (LibraryIcon?)null, LibraryTheme.Colors.Hairline,
                _chart.IsRanked ? LibraryTheme.Colors.TextPrimary : LibraryTheme.Colors.TextSecondary, out float w2), x, w2);
        }

        private float PlaceChip(RectTransform chip, float x, float width)
        {
            chip.anchorMin = new Vector2(0f, 0.5f);
            chip.anchorMax = new Vector2(0f, 0.5f);
            chip.pivot = new Vector2(0f, 0.5f);
            chip.anchoredPosition = new Vector2(x, 0f);
            return x + width + 10f;
        }

        private void BuildTags()
        {
            Clear(_tags);
            _tagChips.Clear();
            foreach (string tag in _chart.Tags)
            {
                RectTransform chip = ServerWidgets.Chip(_tags, "#" + tag, null, LibraryTheme.Colors.Control, LibraryTheme.Colors.TextSecondary, out float width);
                _tagChips.Add((chip, width));
            }

            FlowTags();
        }

        // Tags wrap across the strip's width like the Sonolus page's, and the panel moves down with them.
        private void FlowTags()
        {
            float limit = _tags.rect.width;
            _flowedWidth = limit;
            float x = 0f;
            int row = 0;
            foreach ((RectTransform chip, float natural) in _tagChips)
            {
                bool clamped = limit > 0f && natural > limit;
                float width = clamped ? limit : natural;
                chip.sizeDelta = new Vector2(width, chip.sizeDelta.y);
                chip.GetComponentInChildren<TextMeshProUGUI>().overflowMode = clamped ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
                if (x > 0f && limit > 0f && x + width > limit)
                {
                    row++;
                    x = 0f;
                }

                chip.anchorMin = new Vector2(0f, 1f);
                chip.anchorMax = new Vector2(0f, 1f);
                chip.pivot = new Vector2(0f, 1f);
                chip.anchoredPosition = new Vector2(x, -row * (ServerWidgets.CHIP_HEIGHT + TAG_ROW_GAP));
                x += width + TAG_GAP;
            }

            int rows = _tagChips.Count == 0 ? 0 : Mathf.Min(row + 1, MAX_TAG_ROWS);
            float height = rows == 0 ? 0f : rows * ServerWidgets.CHIP_HEIGHT + (rows - 1) * TAG_ROW_GAP;
            LibraryWidgets.TopStrip(_tags, 0f, 0f, TAGS_TOP, height);
            LibraryWidgets.Inset(_panel, 0f, 0f, 0f, TAGS_TOP + height + (rows == 0 ? 0f : 24f));
        }

        private static TextMeshProUGUI CreditLine(RectTransform parent, string caption, float top)
        {
            TextMeshProUGUI name = LibraryWidgets.Label("Caption-" + caption, parent, caption, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextMuted);
            LibraryWidgets.TopStrip(name.rectTransform, 0f, 0f, top, 34f);
            TextMeshProUGUI value = LibraryWidgets.Label("Credit-" + caption, parent, string.Empty, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextSecondary);
            LibraryWidgets.TopStrip(value.rectTransform, 92f, 0f, top, 34f);
            return value;
        }

        // ---------------------------------------------------------------- detail

        private void LoadDetail()
        {
            // The bar's refresh, pressed before the steps reach the detail, has nothing to show it in yet.
            if (_status == null) return;
            Cancel(ref _detailLoad);
            _detailLoad = new CancellationTokenSource();
            LoadDetailAsync(_detailLoad.Token).Forget();
        }

        private async UniTaskVoid LoadDetailAsync(CancellationToken cancellationToken)
        {
            if (_detail == null)
            {
                _detailError = null;
                _status.ShowLoading();
            }

            try
            {
                OpenSekaiChartDetail detail = await _getDetail(_chart.Id, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                // The description, credits and tags' glyphs a few a frame, before the labels and the tag flow measure them.
                await LibraryUi.AddGlyphsAsync(detail.ShownText, detail.Chart.Title, cancellationToken);
                _detailLoad.Dispose();
                _detailLoad = null;
                bool coverChanged = detail.Chart.CoverUrl != _chart.CoverUrl;
                _detail = detail;
                _status.Hide();
                using (FrameSpans.Measure("os.chart.detail"))
                {
                    ShowChart(detail.Chart);
                    ShowDescription();
                }

                TryAutoPreview();
                CheckVersion();
                if (coverChanged || !_cover.enabled)
                {
                    LoadCover();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (SonolusException exception)
            {
                _detailLoad?.Dispose();
                _detailLoad = null;
                if (_detail == null)
                {
                    _detailError = exception.Message;
                    _status.ShowError(exception.Message, LoadDetail);
                    UpdateActions();
                }
                else
                {
                    Screen.ShowToast(exception.Message);
                }
            }
        }

        private void ShowDescription()
        {
            Clear(_content);
            string description = _detail.Description;
            TextMeshProUGUI body = ServerWidgets.Paragraph(_content, "Description",
                string.IsNullOrWhiteSpace(description) ? "作者没有写简介。" : description,
                22f, string.IsNullOrWhiteSpace(description) ? LibraryTheme.Colors.TextMuted : LibraryTheme.Colors.TextSecondary);
            body.lineSpacing = 18f;
            body.richText = false;

            RectTransform divider = ServerWidgets.ListItem(_content, "Divider", 1f);
            Image line = LibraryUi.CreateImage("Line", divider, LibraryTheme.Colors.Hairline);
            line.raycastTarget = false;
            LibraryUi.Stretch(line.rectTransform);

            string rating = _chart.RatingAverage.HasValue && _chart.RatingCount > 0
                ? _chart.RatingAverage.Value.ToString("0.0", CultureInfo.InvariantCulture) + " / 5（" + _chart.RatingCount + " 人）"
                : "暂无评分";
            AddMeta("热度", _detail.Views + " 浏览  ·  " + _detail.Downloads + " 下载  ·  " + _chart.Likes + " 赞  ·  " + _detail.CommentsCount + " 评论");
            AddMeta("评分", rating);
            AddMeta("发布", _detail.PublishedAt);
            if (!string.IsNullOrWhiteSpace(_detail.UpdatedAt))
            {
                AddMeta("更新", _detail.UpdatedAt + (_detail.Revision > 1 ? "（第 " + _detail.Revision + " 版）" : string.Empty));
            }

            AddMeta("谱面 ID", _chart.Id.ToString(CultureInfo.InvariantCulture));
            AddMeta("来源", _chart.PageUrl);
        }

        private void AddMeta(string caption, string value)
        {
            RectTransform row = ServerWidgets.ListItem(_content, "Meta-" + caption, 32f);
            TextMeshProUGUI name = LibraryWidgets.Label("Caption", row, caption, LibraryTheme.FontSize.CAPTION, LibraryTheme.Colors.TextMuted);
            LibraryWidgets.Inset(name.rectTransform, 0f, 0f, 0f, 0f);
            TextMeshProUGUI text = LibraryWidgets.Label("Value", row, value, LibraryTheme.FontSize.CAPTION, LibraryTheme.Colors.TextSecondary);
            text.richText = false;
            LibraryWidgets.Inset(text.rectTransform, 120f, 0f, 0f, 0f);
        }

        private void LoadCover()
        {
            Cancel(ref _coverLoad);
            SonolusSrl cover = OpenSekaiBrowsePage.Cover(_chart);
            if (cover == null)
            {
                return;
            }

            _coverLoad = new CancellationTokenSource();
            LoadCoverAsync(cover, _coverLoad.Token).Forget();
        }

        private async UniTaskVoid LoadCoverAsync(SonolusSrl cover, CancellationToken cancellationToken)
        {
            // The list's small cover fills in at once; the sharper one replaces it.
            if (Screen.Covers.TryGetLoaded(OpenSekaiSiteClient.Address, cover, out JacketThumbnail small))
            {
                ApplyCover(small);
            }

            try
            {
                JacketThumbnail sharp = await Screen.Covers.LoadAsync(OpenSekaiSiteClient.Address, cover, true, cancellationToken);
                if (!cancellationToken.IsCancellationRequested)
                {
                    ApplyCover(sharp);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void ApplyCover(JacketThumbnail thumbnail)
        {
            if (thumbnail.Sprite == null)
            {
                return;
            }

            _cover.sprite = thumbnail.Sprite;
            _cover.enabled = true;
            _accent = thumbnail.Palette.Accent;
            Screen.SetPalette(thumbnail.Palette);
            BuildChips();
            UpdateActions();
        }

        // ---------------------------------------------------------------- download and play

        private SongPackageItem Installed => _session.Installer.FindInstalled(_chart.Id);

        // Whether the site's chart is newer than the library's copy: asked once the detail has arrived.
        private void CheckVersion()
        {
            Cancel(ref _versionCheck);
            SongPackageItem installed = Installed;
            if (installed == null || _detail == null || _install != null)
            {
                _outdated = false;
                UpdateActions();
                return;
            }

            _versionCheck = new CancellationTokenSource();
            CheckVersionAsync(installed, _detail, _versionCheck.Token).Forget();
        }

        private async UniTaskVoid CheckVersionAsync(SongPackageItem installed, OpenSekaiChartDetail detail, CancellationToken cancellationToken)
        {
            try
            {
                bool outdated = await _session.Installer.IsOutdatedAsync(installed, detail, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                _versionCheck.Dispose();
                _versionCheck = null;
                _outdated = outdated;
                UpdateActions();
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void UpdateActions()
        {
            bool installing = _install != null;
            bool installed = Installed != null;
            bool outdated = installed && _outdated;
            string playLabel = installing && _playWhenInstalled ? "下载后游玩…" : installed ? "游玩" : "下载并游玩";
            ServerWidgets.SetLabelledButton(_play, playLabel, LibraryIcon.Play, _accent, LibraryTheme.Colors.TextOnAccent);
            _play.interactable = !installing;

            if (installing)
            {
                ServerWidgets.SetLabelledButton(_download, "取消", LibraryIcon.Close, LibraryTheme.Colors.DangerSurface, LibraryTheme.Colors.Danger);
            }
            else if (outdated)
            {
                ServerWidgets.SetLabelledButton(_download, "更新", LibraryIcon.Refresh, LibraryTheme.Colors.Control, LibraryTheme.Colors.Warning);
            }
            else if (installed)
            {
                ServerWidgets.SetLabelledButton(_download, "已下载", LibraryIcon.Check, LibraryTheme.Colors.Control, LibraryTheme.Colors.Success);
            }
            else
            {
                ServerWidgets.SetLabelledButton(_download, "下载", LibraryIcon.Download, LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary);
            }

            _progressFill.color = _accent;
            OnPreviewState(Screen.Preview.IsPlaying);
            if (installing)
            {
                return;
            }

            _progressTrack.gameObject.SetActive(false);
            if (outdated)
            {
                SetState("网站上的谱面已更新" + (_detail?.Revision > 1 ? "（第 " + _detail.Revision + " 版）" : string.Empty)
                    + "。点「更新」替换曲库中的旧曲包。", LibraryTheme.Colors.Warning);
            }
            else if (installed)
            {
                SetState("曲包已加入曲库，可离线游玩。", LibraryTheme.Colors.TextMuted);
            }
            else if (_detailError != null)
            {
                SetState("没能读取谱面信息，仍可下载。", LibraryTheme.Colors.TextMuted);
            }
            else
            {
                SetState("「下载」将网站的曲包加入曲库。", LibraryTheme.Colors.TextMuted);
            }
        }

        private void SetState(string text, Color32 color)
        {
            _state.text = text ?? string.Empty;
            _state.color = color;
        }

        private void Play()
        {
            if (_install != null)
            {
                return;
            }

            SongPackageItem installed = Installed;
            if (installed != null)
            {
                UiSound.Play(UiCue.Start);
                Screen.RequestPlay(installed.Entry.RootDirectory, _chart.Title);
                return;
            }

            UiSound.Play(UiCue.Press);
            StartInstall(true);
        }

        private void Download()
        {
            if (_install != null)
            {
                UiSound.Play(UiCue.Cancel);
                Cancel(ref _install);
                _playWhenInstalled = false;
                UpdateActions();
                SetState("已取消。", LibraryTheme.Colors.TextMuted);
                return;
            }

            SongPackageItem installed = Installed;
            if (installed != null && !_outdated)
            {
                UiSound.Play(UiCue.Blocked);
                Screen.ShowToast("曲包已在曲库中");
                return;
            }

            UiSound.Play(UiCue.Press);
            StartInstall(false, installed);
        }

        /// <param name="replacing">The library's older copy, which the download replaces; null to add the chart.</param>
        private void StartInstall(bool play, SongPackageItem replacing = null)
        {
            Cancel(ref _versionCheck);
            _playWhenInstalled = play;
            _updating = replacing != null;
            _install = new CancellationTokenSource();
            UpdateActions();
            _progressTrack.gameObject.SetActive(true);
            SetProgress(0f);
            InstallAsync(replacing, _install.Token).Forget();
        }

        private async UniTaskVoid InstallAsync(SongPackageItem replacing, CancellationToken cancellationToken)
        {
            int revision = _detail?.Revision ?? 0;
            try
            {
                SongPackage package = replacing == null
                    ? await _session.Installer.InstallAsync(_chart, revision, SetProgress, cancellationToken)
                    : await _session.Installer.UpdateAsync(_chart, revision, replacing, SetProgress, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                bool play = _playWhenInstalled;
                bool updated = _updating;
                _outdated = false;
                FinishInstall();
                Screen.RaiseLibraryChanged();
                if (play && Screen.IsPresented && Screen.Top == this)
                {
                    UiSound.Play(UiCue.Start);
                    Screen.RequestPlay(package.RootDirectory, _chart.Title);
                }
                else
                {
                    UiSound.Play(UiCue.Success);
                    Screen.ShowToast("「" + _chart.Title + (updated ? "」已更新到网站上的版本" : "」的曲包已加入曲库"));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (SonolusException exception)
            {
                Fail(exception.Message);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Fail((_updating ? "更新失败：" : "下载失败：") + exception.Message);
            }
        }

        private void FinishInstall()
        {
            _install?.Dispose();
            _install = null;
            _playWhenInstalled = false;
            _updating = false;
            UpdateActions();
        }

        private void Fail(string message)
        {
            FinishInstall();
            UiSound.Play(UiCue.Error);
            SetState(message, LibraryTheme.Colors.Danger);
        }

        private void SetProgress(float progress)
        {
            if (_install == null)
            {
                return;
            }

            // The length is unknown until the answer arrives (-1); the import after it reports nothing.
            if (progress < 0f)
            {
                SetState("正在下载曲包…", LibraryTheme.Colors.TextSecondary);
                return;
            }

            progress = Mathf.Clamp01(progress);
            _progressFill.rectTransform.anchorMax = new Vector2(progress, 1f);
            SetState(progress < 1f ? "正在下载曲包  " + Mathf.RoundToInt(progress * 100f) + "%" : "正在导入曲库…", LibraryTheme.Colors.TextSecondary);
        }

        // ---------------------------------------------------------------- preview

        private SonolusSrl PreviewAudio => _detail?.AudioUrl != null ? new SonolusSrl(null, _detail.AudioUrl) : null;

        /// <summary>The preview point past the song's leading filler; where a loop restarts is just past the filler.</summary>
        private void PlayPreview(SonolusPreviewPlayer preview, SonolusSrl audio) =>
            preview.Play(OpenSekaiSiteClient.Address, audio, (float)_detail.PreviewStartSeconds, (float)_detail.FillerSeconds);

        /// <summary>Starts the preview once each time the page is shown, as soon as the detail names the song.</summary>
        private void TryAutoPreview()
        {
            if (!_autoPreview || !_presented)
            {
                return;
            }

            SonolusPreviewPlayer preview = Screen.Preview;
            if (preview.IsPlaying || preview.IsLoading)
            {
                _autoPreview = false;
                return;
            }

            SonolusSrl audio = PreviewAudio;
            if (audio == null)
            {
                return;
            }

            _autoPreview = false;
            PlayPreview(preview, audio);
            ServerWidgets.SetLabelledButton(_preview, "加载试听…", LibraryIcon.Wave, LibraryTheme.Colors.ControlActive, LibraryTheme.Colors.TextPrimary);
        }

        private void TogglePreview()
        {
            _autoPreview = false;
            SonolusPreviewPlayer preview = Screen.Preview;
            if (preview.IsPlaying || preview.IsLoading)
            {
                UiSound.Play(UiCue.Press);
                preview.Stop();
                OnPreviewState(false);
                return;
            }

            SonolusSrl audio = PreviewAudio;
            if (audio == null)
            {
                UiSound.Play(UiCue.Blocked);
                Screen.ShowToast(_detail == null ? "正在读取谱面信息…" : "网站未提供可试听的音乐");
                return;
            }

            UiSound.Play(UiCue.Press);
            PlayPreview(preview, audio);
            ServerWidgets.SetLabelledButton(_preview, "加载试听…", LibraryIcon.Wave, LibraryTheme.Colors.ControlActive, LibraryTheme.Colors.TextPrimary);
        }

        private void OnPreviewState(bool playing)
        {
            if (playing)
            {
                ServerWidgets.SetLabelledButton(_preview, "停止试听", LibraryIcon.Close, LibraryTheme.Colors.ControlActive, _accent);
            }
            else if (!Screen.Preview.IsLoading)
            {
                ServerWidgets.SetLabelledButton(_preview, "试听", LibraryIcon.Wave, LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary);
            }
        }

        private void OpenWebPage()
        {
            Screen.Preview.Stop();
            ServerChartDownloads.Open(_chart.PageUrl, _chart.Title);
        }

        private static void Clear(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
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

        private sealed class ResizeWatch : MonoBehaviour
        {
            internal Action Changed;

            private void OnRectTransformDimensionsChange() => Changed?.Invoke();
        }
    }
}
