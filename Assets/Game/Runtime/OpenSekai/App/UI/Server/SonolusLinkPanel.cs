using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// A link in a server's announcement, shown whole before anything happens to it: 复制链接, or 在浏览器打开 in the
    /// system browser. The link is the server's text, so the full address is on screen when the player decides; the
    /// game never opens one on a tap alone. Built the first time a link is tapped.
    /// </summary>
    internal sealed class SonolusLinkPanel : IDisposable
    {
        private const float CARD_WIDTH = 860f;
        private const float URL_HEIGHT = 112f;
        private const float OPEN_WIDTH = 260f;
        private const float COPY_WIDTH = 220f;

        private readonly ServerScreen _screen;
        private readonly RectTransform _root;
        private readonly LibraryModal _modal;
        private readonly TextMeshProUGUI _url;
        private string _link;

        internal SonolusLinkPanel(ServerScreen screen)
        {
            _screen = screen;
            _root = LibraryUi.CreateRect("Link", screen.ModalLayer);
            LibraryUi.Stretch(_root);
            float button = LibraryTheme.Layout.MODAL_BUTTON_HEIGHT;
            float height = LibraryTheme.Layout.MODAL_HEADER_HEIGHT + URL_HEIGHT + LibraryTheme.Spacing.L + button + LibraryTheme.Layout.MODAL_PADDING;
            _modal = new LibraryModal(_root, new Vector2(CARD_WIDTH, height), "外部链接", Close, withSubtitle: true);
            _modal.Subtitle.text = "来自服务器公告，打开后将离开游戏";
            RectTransform body = _modal.Body;

            _url = LibraryWidgets.Label("Url", body, string.Empty, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextPrimary,
                FontStyles.Normal, TextAlignmentOptions.TopLeft);
            _url.richText = false;
            _url.textWrappingMode = TextWrappingModes.Normal;
            _url.overflowMode = TextOverflowModes.Ellipsis;
            LibraryWidgets.TopStrip(_url.rectTransform, 0f, 0f, 0f, URL_HEIGHT);

            Button open = ServerWidgets.LabelledButton(body, "Open", "在浏览器打开", LibraryIcon.Browser, Open, OPEN_WIDTH, button,
                LibraryTheme.Colors.TextPrimary, LibraryTheme.Colors.TextOnAccent, UiCue.Forward);
            LibraryWidgets.Place((RectTransform)open.transform, Vector2.right, Vector2.right, Vector2.zero, new Vector2(OPEN_WIDTH, button));
            Button copy = ServerWidgets.LabelledButton(body, "Copy", "复制链接", LibraryIcon.Export, Copy, COPY_WIDTH, button,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, UiCue.Success);
            LibraryWidgets.Outline((Image)copy.targetGraphic, button * 0.5f);
            LibraryWidgets.Place((RectTransform)copy.transform, Vector2.right, Vector2.right,
                new Vector2(-(OPEN_WIDTH + LibraryTheme.Spacing.M), 0f), new Vector2(COPY_WIDTH, button));
            _root.gameObject.SetActive(false);
        }

        internal bool IsOpen => _modal.IsOpen;

        internal string Link => _link;

        internal void Show(string link)
        {
            _link = link;
            _url.text = link;
            _modal.Open();
        }

        internal void Close()
        {
            _link = null;
            if (_root != null) _modal.Close();
        }

        public void Dispose()
        {
            _modal.Dispose();
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }

        private void Copy()
        {
            if (string.IsNullOrEmpty(_link)) return;
            ClipboardImport.Copy(_link);
            _screen.ShowToast("已复制链接");
            Close();
        }

        private void Open()
        {
            if (string.IsNullOrEmpty(_link)) return;
            Application.OpenURL(_link);
            Close();
        }
    }
}
