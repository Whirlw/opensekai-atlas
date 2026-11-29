using System;
using System.IO;
using OpenSekai.Shared.Diagnostics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    internal sealed class LocalLogPanel : IDisposable
    {
        private readonly LibraryModal _modal;
        private readonly Action _refreshSystem;
        private readonly Action _refreshPlay;
        private Button _pendingClear;
        private const string Hint = "旧版追踪和延迟采样缺少局标识，每个文件按一局计入。";
        private static readonly Vector2 Right = new Vector2(1f, 0.5f);

        internal LocalLogPanel(RectTransform parent, LibrarySettingRows rows)
        {
            RectTransform root = LibraryUi.CreateRect("LocalLogs", parent);
            LibraryUi.Stretch(root);
            _modal = new LibraryModal(root, new Vector2(960f, 568f), "日志", Close, withSubtitle: true);
            _modal.AddRefreshButton(Refresh);
            var content = LibrarySettingsPanel.ScrollBody(_modal.Body, out _);
            content.sizeDelta = new Vector2(0f, LibrarySettingRows.SectionHeight(2) * 2f + 24f);
            _refreshSystem = AddGroup(content, rows, "系统日志", "保留行数", 0f, LocalLogs.MaxLines,
                () => LocalLogs.LineLimit, LocalLogs.SetLineLimit, () => LocalLogs.SystemBytes, LocalLogs.ClearSystem);
            _refreshPlay = AddGroup(content, rows, "游玩测试日志", "保留局数", LibrarySettingRows.SectionHeight(2) + 24f,
                LocalLogs.MaxRounds, () => LocalLogs.RoundLimit, LocalLogs.SetRoundLimit, () => LocalLogs.PlayBytes, LocalLogs.ClearPlay);
            Close();
        }

        internal bool IsOpen => _modal.IsOpen;

        internal void Open()
        {
            _modal.Open();
            Refresh();
        }

        internal void Close()
        {
            _pendingClear = null;
            _modal.Close();
        }

        public void Dispose() => _modal.Dispose();

        private Action AddGroup(RectTransform content, LibrarySettingRows rows, string title, string limitTitle, float top, int maximum,
            Func<int> getLimit, Action<int> setLimit, Func<long> bytes, Action clear)
        {
            var section = rows.AddSection(content, title, 2, 0f, 0f, top);
            var row = section.AddRow(limitTitle, out _);
            var field = LibraryWidgets.TextField("Limit", row, 50f, $"1–{maximum}");
            field.contentType = TMP_InputField.ContentType.IntegerNumber;
            field.characterLimit = 9;
            LibraryWidgets.Place((RectTransform)field.transform, Right, Right, new Vector2(-16f, 0f), new Vector2(180f, 50f));
            var usage = section.AddRow("占用空间", out _);
            var size = LibraryWidgets.Label("Size", usage, "", 22f, LibraryTheme.Colors.TextSecondary,
                alignment: TextAlignmentOptions.Right);
            LibraryWidgets.Place(size.rectTransform, Right, Right, new Vector2(-194f, 0f), new Vector2(240f, 50f));
            var button = LibraryWidgets.PillButton("Clear", usage, "清空", null, 160f, 50f,
                LibraryTheme.Colors.ControlActive, LibraryTheme.Colors.TextPrimary);
            LibraryWidgets.Place((RectTransform)button.transform, Right, Right, new Vector2(-16f, 0f), new Vector2(160f, 50f));
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);

            field.onEndEdit.AddListener(text =>
            {
                if (!int.TryParse(text, out int value) || value < 1 || value > maximum)
                {
                    Refresh();
                    _modal.Subtitle.text = $"请输入 1 到 {maximum} 之间的整数。";
                    return;
                }
                if (value != getLimit()) Apply(() => setLimit(value));
                else Refresh();
            });
            button.onClick.AddListener(() =>
            {
                if (_pendingClear == button)
                {
                    Apply(clear);
                    return;
                }
                Refresh();
                _pendingClear = button;
                label.text = "确认清空";
                _modal.Subtitle.text = $"再次点击将删除全部{title}。";
            });
            return () =>
            {
                field.SetTextWithoutNotify(getLimit().ToString());
                label.text = "清空";
                try
                {
                    long n = bytes();
                    size.text = n < 1024 ? $"{n} B" : n < 1048576 ? $"{n / 1024d:0.#} KiB" : $"{n / 1048576d:0.##} MiB";
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    size.text = "读取失败";
                }
            };
        }

        private void Apply(Action change)
        {
            try
            {
                change();
                Refresh();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Refresh();
                _modal.Subtitle.text = "无法更新日志，请刷新后重试。";
            }
        }

        private void Refresh()
        {
            _pendingClear = null;
            _modal.Subtitle.text = Hint;
            _refreshSystem();
            _refreshPlay();
        }
    }
}
