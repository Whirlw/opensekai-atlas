using OpenSekai.Shared.Playback;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The result page's two pages, 总评 and 延迟统计, in the area right of the jacket. A sideways
    /// swipe anywhere on the page, or the tabs beside 重试, turns between them; the jacket column and
    /// the actions stay put. The pages do not slide a full width: the one leaving drifts a little and
    /// fades as the one arriving drifts in, so the award glow is never cut off at the column's edge.
    /// </summary>
    internal sealed partial class ResultPage : IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal const int SUMMARY_PAGE = 0;
        internal const int TIMING_PAGE = 1;
        private const int PAGE_COUNT = 2;
        private const int NO_POINTER = int.MinValue;
        private const float PAGE_DRIFT = 120f;
        private const float RUBBER = 0.25f;

        private static readonly string[] _pageNames = { "总评", "延迟统计" };

        private RectTransform _summaryPage;
        private CanvasGroup _summaryGroup;
        private CanvasGroup _timingGroup;
        private Vector2 _summaryHome;
        private Vector2 _timingHome;
        private ResultTimingView _timing;
        private HomePageTabs _pageTabs;
        private HomePageMotion _pageMotion;
        private bool _paged;
        private int _page;
        private float _pageProgress = -1f;
        private int _swipePointer = NO_POINTER;
        private bool _swiping;
        private float _swipeStartX;
        private float _swipeOrigin;
        private float _swipeLastX;
        private float _swipeLastTime;
        private float _swipeVelocity;

        /// <summary>The page in view, or the one a turn is heading to.</summary>
        internal int Page => _page;

        /// <summary>Whether the run has sampled hit offsets to show.</summary>
        internal bool HasTimingPage => _paged;

        internal ResultTimingView Timing => _timing;

        /// <summary>Turns to <paramref name="page"/>; without animation the page is there at once, its bars grown.</summary>
        internal void ShowPage(int page, bool animate)
        {
            page = _paged ? Mathf.Clamp(page, 0, PAGE_COUNT - 1) : SUMMARY_PAGE;
            if (page != SUMMARY_PAGE) Skip();
            if (!animate)
            {
                _pageMotion.Stop();
                _page = page;
                ApplyPage(page);
                if (page == TIMING_PAGE) _timing.Settle();
                return;
            }

            if (page != _page) UiSound.Play(UiCue.Select);
            _page = page;
            _pageMotion.Run(_pageProgress, page, ApplyPage, null);
        }

        private void BuildPager(RectTransform results, RectTransform actions)
        {
            _summaryGroup = _summaryPage.gameObject.AddComponent<CanvasGroup>();
            RectTransform timing = LibraryUi.CreateRect("Timing", results);
            LibraryWidgets.Inset(timing, 0f, BUTTON_HEIGHT + GAP, 0f, 0f);
            _timingGroup = timing.gameObject.AddComponent<CanvasGroup>();
            _timing = new ResultTimingView(timing);
            // Both are stretched, so where they rest is not zero; the drift is added to it.
            _summaryHome = _summaryPage.anchoredPosition;
            _timingHome = timing.anchoredPosition;

            _pageTabs = new HomePageTabs(actions, _pageNames, page => ShowPage(page, true), 150f, 56f, 22f);
            Vector2 left = new Vector2(0f, 0.5f);
            LibraryWidgets.Place(_pageTabs.Root, left, left, Vector2.zero, _pageTabs.Root.sizeDelta);
        }

        /// <summary>A new run starts on 总评, with the timing page bound and its bars down.</summary>
        private void BindPages(PlayResult result)
        {
            _paged = result.HasScore && !result.IsAuto && result.Timing?.IsEmpty == false;
            _pageTabs.Root.gameObject.SetActive(_paged);
            _timing.Bind(result);
            EndSwipe();
            _pageMotion.Stop();
            _page = SUMMARY_PAGE;
            ApplyPage(SUMMARY_PAGE);
        }

        /// <param name="progress">0 on 总评, 1 on 延迟统计, in between mid-turn.</param>
        private void ApplyPage(float progress)
        {
            if (progress == _pageProgress) return;
            _pageProgress = progress;
            float shown = Mathf.Clamp01(progress);
            _summaryPage.anchoredPosition = _summaryHome + new Vector2(-PAGE_DRIFT * progress, 0f);
            _summaryGroup.alpha = Mathf.Clamp01(1f - shown * 1.6f);
            _summaryGroup.blocksRaycasts = shown < 0.5f;
            _summaryPage.gameObject.SetActive(shown < 1f);

            RectTransform timing = _timing.Root;
            timing.gameObject.SetActive(shown > 0f);
            timing.anchoredPosition = _timingHome + new Vector2(PAGE_DRIFT * (1f - progress), 0f);
            _timingGroup.alpha = Mathf.Clamp01((shown - 0.375f) * 1.6f);
            _pageTabs.Apply(progress);
            if (shown > 0.4f) _timing.Reveal();
        }

        // ---------------------------------------------------------------- swiping

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!_paged || _swipePointer != NO_POINTER) return;
            _swipePointer = eventData.pointerId;
            _swiping = false;
            _swipeStartX = Local(eventData.pressPosition, eventData).x;
            _swipeLastX = Local(eventData.position, eventData).x;
            _swipeLastTime = Time.unscaledTime;
            _swipeVelocity = 0f;
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _swipePointer) return;
            Vector2 position = Local(eventData.position, eventData);
            float dx = position.x - _swipeStartX;
            if (!_swiping)
            {
                float dy = position.y - Local(eventData.pressPosition, eventData).y;
                if (Mathf.Abs(dx) < HomeTheme.Motion.SWIPE_SLOP || Mathf.Abs(dx) < Mathf.Abs(dy)) return;

                // From here the finger has the pages: an opening still running ends, a turn in flight stops where it is.
                _swiping = true;
                Skip();
                _pageMotion.Stop();
                _swipeOrigin = _pageProgress;
                _swipeStartX = position.x;
                dx = 0f;
            }

            float width = Mathf.Max(1f, ((RectTransform)_summaryPage.parent).rect.width);
            ApplyPage(Rubber(_swipeOrigin - dx / width));
            float now = Time.unscaledTime;
            float elapsed = now - _swipeLastTime;
            if (elapsed > 0.0001f) _swipeVelocity = Mathf.Lerp(_swipeVelocity, (position.x - _swipeLastX) / elapsed, 0.6f);
            _swipeLastX = position.x;
            _swipeLastTime = now;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _swipePointer) return;
            bool swiping = _swiping;
            EndSwipe();
            if (!swiping) return;

            // A finger that stopped before lifting is not a flick.
            float velocity = Time.unscaledTime - _swipeLastTime > 0.1f ? 0f : _swipeVelocity;
            int from = Mathf.Clamp(Mathf.RoundToInt(_swipeOrigin), 0, PAGE_COUNT - 1);
            float moved = _pageProgress - from;
            bool far = Mathf.Abs(moved) > HomeTheme.Motion.PAGE_TURN_DISTANCE;
            bool flicked = Mathf.Abs(velocity) > HomeTheme.Motion.PAGE_FLICK_SPEED && Mathf.Sign(-velocity) == Mathf.Sign(moved);
            int target = far || flicked ? Mathf.Clamp(from + (moved > 0f ? 1 : -1), 0, PAGE_COUNT - 1) : from;
            ShowPage(target, true);
        }

        private void EndSwipe()
        {
            _swipePointer = NO_POINTER;
            _swiping = false;
        }

        private static float Rubber(float progress)
        {
            float last = PAGE_COUNT - 1;
            if (progress < 0f) return progress * RUBBER;
            if (progress > last) return last + (progress - last) * RUBBER;
            return progress;
        }

        private Vector2 Local(Vector2 screen, PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, eventData.pressEventCamera,
                out Vector2 local);
            return local;
        }
    }
}
