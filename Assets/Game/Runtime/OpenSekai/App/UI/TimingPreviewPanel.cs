using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenSekai.Shared.Live.Simulation;
using Sekai;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// 详细设置 of the settings card's 判定 page: note speed, where notes appear and the three timing
    /// offsets, tried out on a lane that plays beside them (<see cref="TimingPreviewLane"/>). Taps on the
    /// lane show their error, and their average can be moved into the judge offset. Nothing is saved
    /// until 确定; 取消, the close button and the back key leave the settings as they were.
    /// </summary>
    internal sealed class TimingPreviewPanel : IDisposable
    {
        private const float CARD_WIDTH = 1360f;
        private const float CARD_HEIGHT = 840f;
        private const float PREVIEW_WIDTH = 400f;
        private const float COLUMN_GAP = 32f;
        private const float FOOTER_HEIGHT = 64f;
        private const float APPLY_WIDTH = 196f;

        private const float MIN_SPEED = 0.5f;
        private const float MAX_SPEED = 12f;
        private const float MAX_HIDDEN = 80f;

        private static readonly float[] _speedSteps = { 0.01f, 0.1f, 1f };
        private static readonly float[] _coarseSteps = { 1f, 10f };

        private LibraryModal _modal;
        private readonly LibrarySettingRows _rows = new LibrarySettingRows();
        private TimingPreviewLane _lane;
        private readonly TapCalibration _taps = new TapCalibration();
        private readonly Action _saved;
        private TextMeshProUGUI _measure;
        private Button _apply;
        private Image _applyFill;
        private TextMeshProUGUI _applyLabel;

        private LiveSettingData _settings;
        private PreviewNoteLook _look;
        private PreviewLaneLook _laneLook;
        private CancellationTokenSource _lookLoad;
        private bool _listenerWasPaused;
        private Color32 _accent = LibraryTheme.Colors.DefaultAccent;

        private float _speed;
        private float _hidden;
        private float _audio;
        private float _visual;
        private float _judge;

        /// <param name="root">Full-screen rect the panel owns; kept active, the card hides by its own canvas.</param>
        /// <param name="saved">Called after 确定 stored the settings.</param>
        /// <param name="stepwise">Leave the build to the owner, a piece a frame (<see cref="Steps"/>).</param>
        internal TimingPreviewPanel(RectTransform root, Action saved, bool stepwise = false)
        {
            _saved = saved;
            Steps = Build(root);
            if (!stepwise) LibraryUi.RunSteps(Steps);
        }

        /// <summary>The build, a piece per step; the panel opens once it has run to the end.</summary>
        internal IEnumerator<object> Steps { get; }

        internal bool IsOpen => _modal != null && _modal.IsOpen;

        internal void SetAccent(Color32 accent)
        {
            _accent = accent;
            _rows.SetAccent(accent);
            _lane?.SetAccent(accent);
            RefreshMeasure();
        }

        private IEnumerator<object> Build(RectTransform root)
        {
            // Awake: reopening switches the card's canvas on instead of rebuilding every graphic and the scroll view.
            // It is hidden from the start, so a half-built card is never seen.
            _modal = new LibraryModal(root, new Vector2(CARD_WIDTH, CARD_HEIGHT), "预览调整", Cancel, scrimCloses: false, stayAwake: true);
            RectTransform body = _modal.Body;
            yield return null;

            RectTransform preview = LibraryUi.CreateRect("Preview", body);
            preview.anchorMin = new Vector2(1f, 0f);
            preview.anchorMax = new Vector2(1f, 1f);
            preview.pivot = new Vector2(1f, 0.5f);
            preview.anchoredPosition = Vector2.zero;
            preview.sizeDelta = new Vector2(PREVIEW_WIDTH, 0f);
            _lane = TimingPreviewLane.Create(preview);
            _lane.SetAccent(_accent);
            _lane.Tapped += OnTapped;
            yield return null;

            _lane.Prepare();
            yield return null;

            RectTransform controls = LibraryUi.CreateRect("Controls", body);
            LibraryWidgets.Inset(controls, 0f, FOOTER_HEIGHT + 16f, PREVIEW_WIDTH + COLUMN_GAP, 0f);
            RectTransform content = LibrarySettingsPanel.ScrollBody(controls, out _);
            float top = BuildNoteRows(content);
            yield return null;

            BuildTimingRows(content, top);
            yield return null;

            BuildFooter(body);
            RefreshMeasure();
            _modal.Close();
        }

        /// <summary>
        /// Opens on <paramref name="settings"/>'s values, the click track at <paramref name="musicVolume"/> and the
        /// hit sounds at <paramref name="hitVolume"/>.
        /// </summary>
        internal void Open(LiveSettingData settings, float musicVolume, float hitVolume)
        {
            LibraryUi.RunSteps(Steps);
            _settings = settings;
            _speed = Mathf.Clamp(settings.NoteSpeed, MIN_SPEED, MAX_SPEED);
            _hidden = Mathf.Clamp(Mathf.Round((1f - settings.NoteShowRate) * 100f), 0f, MAX_HIDDEN);
            _audio = TimingCompensation.ClampAudioLatency(settings.AudioLatencyMs);
            _visual = TimingCompensation.ClampVisualLatency(settings.VisualLatencyMs);
            _judge = TimingCompensation.ClampJudgeOffset(settings.JudgeOffsetMs);
            _taps.Clear();
            Configure();
            _rows.Refresh();
            RefreshMeasure();

            // Menu music and song previews would play over the clicks; they carry on when the panel closes.
            _listenerWasPaused = AudioListener.pause;
            AudioListener.pause = true;
            _modal.Open();
            _lane.Play(musicVolume, hitVolume);
            _lookLoad?.Cancel();
            _lookLoad = new CancellationTokenSource();
            LoadLookAsync(_lookLoad).Forget();
        }

        /// <summary>Leaves without saving.</summary>
        internal void Cancel()
        {
            if (!IsOpen) return;
            Close();
        }

        public void Dispose()
        {
            if (IsOpen) Close();
            if (_lane != null) _lane.Tapped -= OnTapped;
            _rows.Dispose();
            _modal?.Dispose();
        }

        private void Close()
        {
            _lookLoad?.Cancel();
            _lookLoad?.Dispose();
            _lookLoad = null;
            _lane.SetLook(null);
            _look?.Dispose();
            _look = null;
            _lane.SetLaneLook(null);
            _laneLook?.Dispose();
            _laneLook = null;
            _lane.Stop();
            AudioListener.pause = _listenerWasPaused;
            _modal.Close();
        }

        /// <summary>The packs may have changed since the last time: read their tap note each time the panel opens.</summary>
        private async UniTaskVoid LoadLookAsync(CancellationTokenSource load)
        {
            PreviewNoteLook look = null;
            PreviewLaneLook laneLook = null;
            try
            {
                // Not in the tap's frame: finding the note can load its asset bundle and read its texture back.
                await UniTask.Yield(PlayerLoopTiming.Update, load.Token);
                look = await PreviewNoteLook.LoadAsync(load.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e) when (e is System.IO.IOException or InvalidOperationException or UnityException)
            {
                Debug.LogWarning("[TimingPreview] " + e.Message);
                look = PreviewNoteLook.Builtin(1);
            }

            try
            {
                if (!load.IsCancellationRequested)
                {
                    laneLook = await PreviewLaneLook.LoadAsync(_settings.LaneTransparent, _settings.GetJudgeLineAlpha(), load.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e) when (e is System.IO.IOException or InvalidOperationException or UnityException)
            {
                // The lane falls back to the preview's own drawing.
                Debug.LogWarning("[TimingPreview] " + e.Message);
            }

            if (load.IsCancellationRequested || _lookLoad != load)
            {
                look?.Dispose();
                laneLook?.Dispose();
                load.Dispose();
                return;
            }

            _look = look;
            _lane.SetLook(look);
            _laneLook = laneLook;
            _lane.SetLaneLook(laneLook);
        }

        private void Confirm()
        {
            if (_settings != null)
            {
                _settings.NoteSpeed = _speed;
                _settings.NoteShowRate = 1f - _hidden / 100f;
                _settings.AudioLatencyMs = _audio;
                _settings.VisualLatencyMs = _visual;
                _settings.JudgeOffsetMs = _judge;
                _saved?.Invoke();
            }
            Close();
        }

        /// <returns>Where the next section starts.</returns>
        private float BuildNoteRows(RectTransform content)
        {
            LibrarySettingRows.Section notes = _rows.AddSection(content, "音符", 2, 0f, 0f, 0f);
            _rows.AddStepGrid(notes, "音符流速", () => _speed, value => { _speed = value; Configure(); },
                MIN_SPEED, MAX_SPEED, _speedSteps, value => value.ToString("0.00", CultureInfo.InvariantCulture));
            _rows.AddStepGrid(notes, "音符出现位置", () => _hidden, value => { _hidden = value; Configure(); },
                0f, MAX_HIDDEN, _coarseSteps, value => Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture));

            return LibrarySettingRows.SectionHeight(2) + LibraryTheme.Layout.SECTION_GAP;
        }

        private void BuildTimingRows(RectTransform content, float top)
        {
            LibrarySettingRows.Section timing = _rows.AddSection(content, "时机", 4, 0f, 0f, top);
            _rows.AddStepGrid(timing, "音频延迟", () => _audio, value => { _audio = value; TimingChanged(); },
                TimingCompensation.MIN_AUDIO_LATENCY_MS, TimingCompensation.MAX_AUDIO_LATENCY_MS, _coarseSteps, Milliseconds);
            _rows.AddStepGrid(timing, "画面延迟", () => _visual, value => { _visual = value; TimingChanged(); },
                TimingCompensation.MIN_VISUAL_LATENCY_MS, TimingCompensation.MAX_VISUAL_LATENCY_MS, _coarseSteps, Milliseconds);
            _rows.AddStepGrid(timing, "判定延迟", () => _judge, value => { _judge = value; TimingChanged(); },
                TimingCompensation.MIN_JUDGE_OFFSET_MS, TimingCompensation.MAX_JUDGE_OFFSET_MS, _coarseSteps, Milliseconds);
            BuildMeasureRow(timing);

            top += LibrarySettingRows.SectionHeight(4) + 10f;
            TextMeshProUGUI hint = LibraryWidgets.Label("Hint", content,
                "跟着节拍点击右侧轨道。负数为点早，正数为点晚；出现位置越大，音符越晚出现。",
                LibraryTheme.FontSize.CAPTION, LibraryTheme.Colors.TextMuted);
            hint.textWrappingMode = TextWrappingModes.Normal;
            hint.overflowMode = TextOverflowModes.Overflow;
            LibraryWidgets.TopStrip(hint.rectTransform, 8f, 8f, top, 32f);
            content.sizeDelta = new Vector2(0f, top + 40f);
        }

        private void BuildMeasureRow(LibrarySettingRows.Section section)
        {
            RectTransform row = section.AddRow("点击误差", out TextMeshProUGUI label);
            label.rectTransform.offsetMax = new Vector2(-560f, 0f);
            _apply = LibraryWidgets.PillButton("Apply", row, "修正判定延迟", ApplySuggestion, APPLY_WIDTH, 52f,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary);
            _applyFill = (Image)_apply.targetGraphic;
            _applyLabel = _apply.GetComponentInChildren<TextMeshProUGUI>();
            Vector2 right = new Vector2(1f, 0.5f);
            LibraryWidgets.Place((RectTransform)_apply.transform, right, right, new Vector2(-14f, 0f), new Vector2(APPLY_WIDTH, 52f));

            _measure = LibraryWidgets.Label("Measure", row, string.Empty, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextSecondary,
                alignment: TextAlignmentOptions.Right);
            LibraryWidgets.Place(_measure.rectTransform, right, right, new Vector2(-14f - APPLY_WIDTH - 16f, 0f),
                new Vector2(360f, LibraryTheme.Layout.SETTING_ROW_HEIGHT));
        }

        private void BuildFooter(RectTransform body)
        {
            RectTransform footer = LibraryUi.CreateRect("Footer", body);
            LibraryWidgets.BottomStrip(footer, 0f, PREVIEW_WIDTH + COLUMN_GAP, 0f, FOOTER_HEIGHT);
            Button cancel = LibraryWidgets.PillButton("Cancel", footer, "取消", Cancel, 220f, FOOTER_HEIGHT,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, sound: UiCue.Cancel);
            LibraryWidgets.Outline((Image)cancel.targetGraphic, FOOTER_HEIGHT * 0.5f);
            Button confirm = LibraryWidgets.PillButton("Confirm", footer, "确定", Confirm, 220f, FOOTER_HEIGHT,
                LibraryTheme.Colors.TextPrimary, LibraryTheme.Colors.Surface, style: FontStyles.Bold, sound: UiCue.Success);
            Vector2 center = new Vector2(0.5f, 0.5f);
            LibraryWidgets.Place((RectTransform)cancel.transform, center, center, new Vector2(-122f, 0f), new Vector2(220f, FOOTER_HEIGHT));
            LibraryWidgets.Place((RectTransform)confirm.transform, center, center, new Vector2(122f, 0f), new Vector2(220f, FOOTER_HEIGHT));
        }

        private void Configure() =>
            _lane.Configure(_speed, 1f - _hidden / 100f, new TimingCompensation(_audio, _visual, _judge));

        /// <summary>Taps made with other offsets say nothing about these.</summary>
        private void TimingChanged()
        {
            Configure();
            _taps.Clear();
            RefreshMeasure();
        }

        private void OnTapped(double errorMs)
        {
            _taps.Add(errorMs);
            RefreshMeasure();
        }

        private void ApplySuggestion()
        {
            if (!_taps.CanSuggest) return;
            _judge = _taps.SuggestJudgeOffset(_judge);
            TimingChanged();
            _rows.Refresh(true);
        }

        private void RefreshMeasure()
        {
            if (_measure == null) return;
            int count = _taps.Count;
            if (count == 0)
            {
                _measure.text = "尚未点击";
            }
            else
            {
                string mean = _taps.MeanMs.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
                _measure.text = count < TapCalibration.MIN_SAMPLES
                    ? "平均 " + mean + " ms · 再点 " + (TapCalibration.MIN_SAMPLES - count) + " 次"
                    : "平均 " + mean + " ms · ±" + _taps.SpreadMs.ToString("0.0", CultureInfo.InvariantCulture) + " · " + count + " 次";
            }

            bool ready = _taps.CanSuggest;
            _apply.interactable = ready;
            _applyFill.color = ready ? _accent : (Color32)LibraryTheme.Colors.Control;
            _applyLabel.color = ready ? LibraryTheme.Colors.TextOnAccent : LibraryTheme.Colors.TextMuted;
        }

        private static string Milliseconds(float value) =>
            Mathf.RoundToInt(value).ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms";
    }
}
