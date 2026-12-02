using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenSekai.App.Server;
using OpenSekai.Infrastructure.Sonolus;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// 添加服务器: type or paste the address (a Sonolus share link or <c>sonolus://</c> link works
    /// too), optionally name it. The type is not chosen: <see cref="ServerAddressClassifier"/> sorts
    /// the address, and an address that could be either is asked for its Sonolus card; one that
    /// answers is a Sonolus server named after its title, any other answer makes it a website.
    /// </summary>
    internal sealed class ServerAddPanel : IDisposable
    {
        private const float WIDTH = 980f;
        private const float HEIGHT = 564f;
        private const float FIELD_HEIGHT = 72f;

        private const string HINT = "网站或 Sonolus 服务器地址均可，也可粘贴谱面分享链接、sonolus:// 链接";

        private readonly ServerScreen _screen;
        private readonly Action<ServerEntry> _added;
        private readonly LibraryModal _modal;
        private readonly TMP_InputField _address;
        private readonly TMP_InputField _name;
        private readonly TextMeshProUGUI _hint;
        private readonly TextMeshProUGUI _error;
        private readonly Button _confirm;
        private CancellationTokenSource _probe;

        internal ServerAddPanel(ServerScreen screen, Action<ServerEntry> added)
        {
            _screen = screen;
            _added = added;
            RectTransform root = LibraryUi.CreateRect("AddServer", screen.ModalLayer);
            LibraryUi.Stretch(root);
            _modal = new LibraryModal(root, new Vector2(WIDTH, HEIGHT), "添加服务器", Close, withSubtitle: true);
            _modal.Subtitle.text = "自动识别 Sonolus 服务器或网站";
            RectTransform body = _modal.Body;

            float top = 8f;
            Caption(body, "地址", top);
            top += 38f;
            _address = LibraryWidgets.TextField("Address", body, FIELD_HEIGHT, "请输入服务器地址", LibraryIcon.Globe);
            _address.characterLimit = 2048;
            _address.contentType = TMP_InputField.ContentType.Standard;
            LibraryWidgets.TopStrip((RectTransform)_address.transform, 0f, 0f, top, FIELD_HEIGHT);
            _address.onValueChanged.AddListener(_ => _error.text = string.Empty);
            top += FIELD_HEIGHT + 8f;
            _hint = LibraryWidgets.Label("Hint", body, HINT, LibraryTheme.FontSize.CAPTION, LibraryTheme.Colors.TextMuted);
            LibraryWidgets.TopStrip(_hint.rectTransform, 8f, 0f, top, 28f);
            top += 28f + 22f;

            Caption(body, "名称（可选）", top);
            top += 38f;
            _name = LibraryWidgets.TextField("Name", body, FIELD_HEIGHT, "留空则使用服务器名称");
            _name.characterLimit = 40;
            LibraryWidgets.TopStrip((RectTransform)_name.transform, 0f, 0f, top, FIELD_HEIGHT);

            _error = LibraryWidgets.Label("Error", body, string.Empty, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.Danger);
            LibraryWidgets.BottomStrip(_error.rectTransform, 0f, 0f, LibraryTheme.Layout.MODAL_BUTTON_HEIGHT + 14f, 30f);

            float button = LibraryTheme.Layout.MODAL_BUTTON_HEIGHT;
            Button cancel = LibraryWidgets.PillButton("Cancel", body, "取消", Close, 200f, button,
                LibraryTheme.Colors.Control, LibraryTheme.Colors.TextPrimary, sound: UiCue.Close);
            LibraryWidgets.Outline((Image)cancel.targetGraphic, button * 0.5f);
            LibraryWidgets.Place((RectTransform)cancel.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-236f, 0f), new Vector2(200f, button));
            _confirm = LibraryWidgets.PillButton("Confirm", body, "添加", Confirm, 220f, button,
                LibraryTheme.Colors.TextPrimary, LibraryTheme.Colors.TextOnAccent, LibraryTheme.FontSize.BODY, FontStyles.Bold, UiCue.None);
            LibraryWidgets.Place((RectTransform)_confirm.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(220f, button));

            root.gameObject.SetActive(false);
        }

        internal bool IsOpen => _modal.IsOpen;

        internal void Open()
        {
            CancelProbe();
            _address.SetTextWithoutNotify(string.Empty);
            _name.SetTextWithoutNotify(string.Empty);
            _error.text = string.Empty;
            SetBusy(false);
            _modal.Open();
        }

        internal void Close()
        {
            CancelProbe();
            SetBusy(false);
            _modal.Close();
        }

        public void Dispose()
        {
            CancelProbe();
            _modal.Dispose();
        }

        private void Confirm()
        {
            if (_probe != null)
            {
                return;
            }

            string name = _name.text;
            ServerAddressClassifier.Classification address = ServerAddressClassifier.Classify(_address.text);
            switch (address.Guess)
            {
                case ServerAddressGuess.Invalid:
                    Fail(address.Error);
                    return;
                case ServerAddressGuess.Web:
                    Add(ServerKind.WebView, name, address.Web);
                    return;
                default:
                    _probe = new CancellationTokenSource();
                    ProbeAsync(address, name, _probe.Token).Forget();
                    return;
            }
        }

        private async UniTaskVoid ProbeAsync(ServerAddressClassifier.Classification address, string name, CancellationToken cancellationToken)
        {
            SetBusy(true);
            UiSound.Play(UiCue.Press);
            try
            {
                SonolusServerInfo info = await new SonolusClient(address.Sonolus).GetServerInfoAsync(cancellationToken);
                CancelProbe();
                SetBusy(false);
                if (!info.HasLevels)
                {
                    Fail("这是 Sonolus 服务器，但没有提供谱面。");
                    return;
                }

                Add(ServerKind.Sonolus, string.IsNullOrWhiteSpace(name) ? info.Title : name, address.Sonolus.BaseUrl);
            }
            catch (OperationCanceledException)
            {
                // Closed while connecting.
            }
            catch (SonolusException exception)
            {
                CancelProbe();
                SetBusy(false);
                // It answered, but not as a Sonolus server: a website.
                if (address.Guess == ServerAddressGuess.SonolusOrWeb && ServerAddressClassifier.MeansWebsite(exception))
                {
                    Add(ServerKind.WebView, name, address.Web);
                    return;
                }

                Fail(exception.Message);
            }
        }

        private void Add(ServerKind kind, string name, string address)
        {
            ServerEntry entry = _screen.Registry.TryAdd(kind, name, address, out string error);
            if (entry == null)
            {
                Fail(error);
                return;
            }

            UiSound.Play(UiCue.Success);
            _modal.Close();
            _added?.Invoke(entry);
        }

        private void Fail(string message)
        {
            _error.text = message ?? "无法添加该服务器。";
            UiSound.Play(UiCue.Error);
        }

        private void SetBusy(bool busy)
        {
            _confirm.interactable = !busy;
            _confirm.GetComponentInChildren<TextMeshProUGUI>().text = busy ? "正在连接…" : "添加";
            ((Image)_confirm.targetGraphic).color = busy ? LibraryTheme.Colors.ControlActive : LibraryTheme.Colors.TextPrimary;
        }

        private void CancelProbe()
        {
            if (_probe == null)
            {
                return;
            }

            _probe.Cancel();
            _probe.Dispose();
            _probe = null;
        }

        private static void Caption(RectTransform body, string text, float top)
        {
            TextMeshProUGUI caption = LibraryWidgets.Label("Caption-" + text, body, text, LibraryTheme.FontSize.CAPTION,
                LibraryTheme.Colors.TextMuted, FontStyles.Bold);
            LibraryWidgets.TopStrip(caption.rectTransform, 8f, 0f, top, 30f);
        }
    }
}
