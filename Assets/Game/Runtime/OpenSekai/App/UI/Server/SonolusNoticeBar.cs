using System;
using System.Collections.Generic;
using OpenSekai.Infrastructure.Sonolus;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The strip at the top of a server's home page: the first two lines of what the server says about itself
    /// (<c>/info</c>'s description, as the Sonolus app shows it on a server's home). Tapping it opens the 公告 page.
    /// Hidden while the card is unread, and for a server with neither a description nor posts.
    /// </summary>
    internal sealed class SonolusNoticeBar
    {
        internal const float HEIGHT = 116f;
        internal const int LINES = 2;
        internal const string NO_DESCRIPTION = "这个服务器没有写简介，点这里查看公告。";

        private readonly RectTransform _root;
        private readonly TextMeshProUGUI _text;

        internal SonolusNoticeBar(Transform content, Action open)
        {
            _root = ServerWidgets.ListItem(content, "Notice", HEIGHT);
            Image background = LibraryWidgets.Panel("Background", _root, LibraryTheme.Radius.ROW, LibraryTheme.Colors.Control);
            LibraryUi.Stretch(background.rectTransform);
            background.raycastTarget = true;
            LibraryWidgets.Outline(background, LibraryTheme.Radius.ROW);

            Image icon = LibraryWidgets.Icon(_root, LibraryIcon.Info, HomeTheme.Colors.Periwinkle, 30f);
            LibraryWidgets.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(30f, 30f));
            TextMeshProUGUI caption = LibraryWidgets.Label("Caption", _root, "公告", LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextPrimary,
                FontStyles.Bold);
            float captionWidth = Mathf.Ceil(caption.GetPreferredValues(caption.text).x) + 2f;
            LibraryWidgets.Place(caption.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(captionWidth, 44f));
            float ruleX = 70f + captionWidth + 18f;
            Image rule = LibraryUi.CreateImage("Rule", _root, HomeTheme.Colors.Periwinkle);
            rule.raycastTarget = false;
            LibraryWidgets.Place(rule.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(ruleX, 0f), new Vector2(2f, HEIGHT - 48f));
            float textLeft = ruleX + 2f + 20f;
            Image chevron = LibraryWidgets.Icon(_root, LibraryIcon.ChevronRight, LibraryTheme.Colors.TextMuted, 24f);
            LibraryWidgets.Place(chevron.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(24f, 24f));

            _text = ServerWidgets.ServerLabel("Text", _root, string.Empty, LibraryTheme.FontSize.BODY, LibraryTheme.Colors.TextPrimary);
            _text.textWrappingMode = TextWrappingModes.Normal;
            _text.overflowMode = TextOverflowModes.Ellipsis;
            _text.maxVisibleLines = LINES;
            _text.alignment = TextAlignmentOptions.MidlineLeft;
            LibraryWidgets.Inset(_text.rectTransform, textLeft, 14f, 72f, 14f);

            Button button = _root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = background;
            button.onClick.AddListener(() => open?.Invoke());
            _root.gameObject.SetActive(false);
        }

        internal RectTransform Root => _root;

        internal bool IsShown => _root.gameObject.activeSelf;

        /// <summary>The text on the strip, as laid out (at most <see cref="LINES"/> lines show).</summary>
        internal string Text => _text.text;

        /// <summary>Shows the server's card; null (unread or unreadable) hides the strip.</summary>
        internal void Set(SonolusServerInfo info, SonolusServerAddress address)
        {
            string text = info == null ? null : TextOf(SonolusText.Localize(info.Description, address));
            if (string.IsNullOrEmpty(text) && info != null && info.HasPosts)
            {
                text = NO_DESCRIPTION;
            }

            _text.text = text ?? string.Empty;
            _root.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _root.SetAsFirstSibling();
        }

        /// <summary>
        /// The description's first <see cref="LINES"/> lines, blank ones dropped. The rest is left out rather than cut
        /// with an ellipsis: a line shown whole is not unfinished, and the chevron already says there is more. Only a line
        /// too long for the strip ends in an ellipsis.
        /// </summary>
        internal static string TextOf(string description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                return null;
            }

            var lines = new List<string>();
            foreach (string line in description.Replace("\r", string.Empty).Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0)
                {
                    lines.Add(trimmed);
                    if (lines.Count == LINES) break;
                }
            }

            return lines.Count == 0 ? null : string.Join("\n", lines);
        }
    }
}
