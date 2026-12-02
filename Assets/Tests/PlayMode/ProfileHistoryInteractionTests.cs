using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.App.Library;
using OpenSekai.App.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OpenSekai.Tests.PlayMode
{
    public sealed class ProfileHistoryInteractionTests
    {
        [UnityTest]
        public IEnumerator PrebuiltProfileIconButtonLabelsStayVisibleOnPresentation()
        {
            string root = Path.Combine(Path.GetTempPath(), "OpenSekai-ProfileLabels-" + Guid.NewGuid().ToString("N"));
            var screen = ProfileScreen.Create(null, deferBuild: true);
            try
            {
                screen.Store = new PlayerProfileStore(root);
                screen.FinishBuild();
                screen.SetPresented(true, false);
                yield return null;
                Canvas.ForceUpdateCanvases();

                void AssertVisibleLabel(Button button, string caption)
                {
                    var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
                    Assert.That(label.text, Is.EqualTo(caption), button.name);
                    Assert.That(label.isActiveAndEnabled, Is.True, button.name);
                    Assert.That(label.rectTransform.rect.width, Is.GreaterThan(4f), button.name);
                    Assert.That(label.textInfo.characterInfo.Take(label.textInfo.characterCount)
                        .Count(character => character.isVisible), Is.EqualTo(caption.Length), button.name);
                }

                var page = screen.transform.Find("ProfileCanvas/ProfilePage");
                Button Find(string name) => page.GetComponentsInChildren<Button>(true)
                    .Single(button => button.name == name);
                AssertVisibleLabel(Find("Import"), "导入备份");
                AssertVisibleLabel(Find("Export"), "导出备份");
                AssertVisibleLabel(Find("Edit"), "编辑资料");

                Find("Edit").onClick.Invoke();
                yield return null;
                Canvas.ForceUpdateCanvases();
                var editor = screen.ModalLayer.Find("ProfileEdit");
                AssertVisibleLabel(editor.GetComponentsInChildren<Button>(true)
                    .Single(button => button.name == "Save"), "保存");
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [UnityTest]
        public IEnumerator RefreshButtonsRebuildOnlyTheRewardsOnTheirOwnPage()
        {
            string root = Path.Combine(Path.GetTempPath(), "OpenSekai-DebugUI-" + Guid.NewGuid().ToString("N"));
            var store = new PlayerProfileStore(root);
            var screen = ProfileScreen.Create(null);
            try
            {
                store.RedeemDebugCode("DEBUG-RANK-" + 3);
                store.RedeemDebugCode("DEBUG-MEDAL-" + "PRISM-01");
                store.WearMedal(1, Medal.AchievementKey("PRISM-01"));
                screen.Store = store;
                screen.SetPresented(true, false);
                yield return null;
                Button Refresh(string panel) => screen.ModalLayer.Find(panel).GetComponentsInChildren<Button>()
                    .Single(button => button.name == "Refresh");
                screen.OpenBadges();
                Assert.That(screen.BadgeGallery.CurrentTier, Is.EqualTo(2));
                Refresh("RankingBadges").onClick.Invoke();
                Assert.That(screen.BadgeGallery.CurrentTier, Is.Zero);
                Assert.That(screen.Snapshot.WornMedals[1], Is.Not.Null);
                screen.TryHandleBack();
                screen.OpenMedals(1);
                Refresh("MedalPicker").onClick.Invoke();
                Assert.That(screen.IsMedalPickerOpen, Is.True);
                Assert.That(screen.Medals, Is.Empty);
                Assert.That(screen.Snapshot.WornMedals[1], Is.Null);
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [UnityTest]
        public IEnumerator ThePickerOpensInStepsAndOnlyATapWears()
        {
            string root = Path.Combine(Path.GetTempPath(), "OpenSekai-MedalSteps-" + Guid.NewGuid().ToString("N"));
            var store = new PlayerProfileStore(root);
            var screen = ProfileScreen.Create(null);
            try
            {
                foreach (AchievementGoal goal in AchievementGoals.All.Where(goal => goal.GivesMedal).Take(30))
                    Assert.That(store.RedeemDebugCode("DEBUG-MEDAL-" + goal.Id), Is.Not.Null, goal.Id);
                screen.Store = store;
                screen.SetPresented(true, false);
                yield return null;

                screen.OpenMedals(0);
                RectTransform content = screen.ModalLayer.Find("MedalPicker").GetComponentInChildren<ScrollRect>(true).content;
                int Shown() => content.Cast<Transform>().Count(tile => tile.gameObject.activeSelf);
                yield return null;
                int first = Shown();
                for (int frame = 0; frame < 30; frame++) yield return null;
                int all = Shown();
                Assert.That(all, Is.GreaterThanOrEqualTo(8), "a screenful of tiles");
                Assert.That(first, Is.LessThan(all), "the opening draws a few plates a frame, not the screenful at once");

                // Held: the reward shows and the release that follows is no click, as the input module decides it.
                LibraryLongPress Hold(int place) => content.Find("Medal" + place).GetComponentInChildren<LibraryLongPress>();
                void Release(LibraryLongPress hold, PointerEventData data)
                {
                    hold.OnPointerUp(data);
                    if (data.eligibleForClick) ExecuteEvents.Execute(hold.gameObject, data, ExecuteEvents.pointerClickHandler);
                }

                var pointer = new PointerEventData(EventSystem.current) { eligibleForClick = true, button = PointerEventData.InputButton.Left };
                LibraryLongPress held = Hold(2);
                held.OnPointerDown(pointer);
                yield return new WaitForSecondsRealtime(LibraryLongPress.HOLD_SECONDS + 0.15f);
                Assert.That(screen.IsMedalRewardOpen, Is.True, "the held medal's reward");
                Release(held, pointer);
                Assert.That(store.Read().WornMedals[0], Is.Null, "a long press wears nothing");
                screen.TryHandleBack();

                var tap = new PointerEventData(EventSystem.current) { eligibleForClick = true, button = PointerEventData.InputButton.Left };
                Hold(2).OnPointerDown(tap);
                Release(Hold(2), tap);
                Assert.That(store.Read().WornMedals[0], Is.Not.Null, "a tap on the same tile wears its medal");

                // Gone while it still opens in steps: the steps stop without touching the destroyed tiles.
                screen.OpenMedals(1);
                yield return null;
                UnityEngine.Object.Destroy(screen.gameObject);
                screen = null;
                for (int frame = 0; frame < 5; frame++) yield return null;
            }
            finally
            {
                if (screen != null) UnityEngine.Object.Destroy(screen.gameObject);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [UnityTest]
        public IEnumerator DeletionsConfirmTwiceAndClearingAsksForABackup()
        {
            string root = Path.Combine(Path.GetTempPath(), "OpenSekai-HistoryUI-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var screen = ProfileScreen.Create(null);
            try
            {
                File.WriteAllLines(Path.Combine(root, "PlayHistory.jsonl"), new[] {
                    "{\"schemaVersion\":2,\"recordId\":\"a\",\"playedAtUtc\":\"2026-11-21\"}",
                    "{\"schemaVersion\":2,\"recordId\":\"b\",\"playedAtUtc\":\"2026-11-22\"}"
                });
                var store = new PlayerProfileStore(root);
                screen.Store = store;
                screen.SetPresented(true, false);
                screen.ShowTab(ProfileTab.History);
                Canvas.ForceUpdateCanvases();
                yield return null;
                Button ButtonNamed(string name) => screen.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
                var clear = ButtonNamed("ClearHistory");
                Transform card = screen.ModalLayer.Find(ProfileDeletePanel.ROOT_NAME);
                Button CardButton(string name) => card.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
                var delete = CardButton("Delete");
                var export = CardButton("Export");
                Assert.That(clear.interactable, Is.True);
                clear.onClick.Invoke();
                Assert.That(card.gameObject.activeSelf, Is.True, "Without a backup, clearing explains what it needs.");
                Assert.That(export.gameObject.activeSelf, Is.True);
                Assert.That(delete.gameObject.activeSelf, Is.False);
                Assert.That(screen.TryHandleBack(), Is.True);
                Assert.That(card.gameObject.activeSelf, Is.False);
                ProfileHistoryHold FirstRow() => screen.GetComponentsInChildren<ProfileHistoryHold>()
                    .OrderByDescending(row => ((RectTransform)row.transform).anchoredPosition.y).First();
                var pointer = new PointerEventData(EventSystem.current) { eligibleForClick = true };
                var row = FirstRow();
                row.OnPointerDown(pointer);
                row.OnPointerUp(pointer);
                row.OnPointerDown(pointer);
                pointer.dragging = true;
                yield return new WaitForSecondsRealtime(0.85f);
                Assert.That(screen.HistoryCount, Is.EqualTo(2));
                pointer.dragging = false;
                row.OnPointerDown(pointer);
                screen.ShowTab(ProfileTab.Best30);
                screen.ShowTab(ProfileTab.History);
                yield return new WaitForSecondsRealtime(0.85f);
                Assert.That(screen.HistoryCount, Is.EqualTo(2), "A recycled row must cancel the old press.");
                FirstRow().OnPointerDown(pointer);
                yield return new WaitForSecondsRealtime(0.85f);
                Assert.That(card.gameObject.activeSelf, Is.True, "A long press asks before deleting.");
                Assert.That(delete.gameObject.activeSelf, Is.True);
                Assert.That(export.gameObject.activeSelf, Is.False);
                delete.onClick.Invoke();
                Assert.That(screen.HistoryCount, Is.EqualTo(2), "The first tap only arms the row.");
                delete.onClick.Invoke();
                Assert.That(card.gameObject.activeSelf, Is.False);
                Assert.That(screen.HistoryCount, Is.EqualTo(1));
                Assert.That(screen.HistoryAt(0).RecordId, Is.EqualTo("a"));
                store.ExportBackup(Path.Combine(root, "player.zip"));
                screen.Reload();
                clear.onClick.Invoke();
                Assert.That(delete.gameObject.activeSelf, Is.True);
                Assert.That(export.gameObject.activeSelf, Is.False);
                delete.onClick.Invoke();
                Assert.That(screen.TryHandleBack(), Is.True);
                Assert.That(screen.HistoryCount, Is.EqualTo(1));
                clear.onClick.Invoke();
                delete.onClick.Invoke();
                Assert.That(screen.HistoryCount, Is.EqualTo(1), "Reopening the card disarms the row.");
                store.History.Submit(new CustomMusicScorePlayHistoryRecord { SchemaVersion = 2, RecordId = "new" }, null, out _);
                Assert.That(screen.HistoryCount, Is.EqualTo(2));
                Assert.That(screen.TryHandleBack(), Is.False, "Writing a new score dismisses the old clear confirmation.");
                clear.onClick.Invoke();
                Assert.That(export.gameObject.activeSelf, Is.True, "The new score is not in the backup yet.");
                screen.TryHandleBack();
                store.ExportBackup(Path.Combine(root, "player.zip"));
                screen.Reload();
                clear.onClick.Invoke();
                delete.onClick.Invoke();
                delete.onClick.Invoke();
                Assert.That(screen.HistoryCount, Is.Zero);
                Assert.That(clear.gameObject.activeSelf, Is.False);
            }
            finally
            {
                UnityEngine.Object.Destroy(screen.gameObject);
                Directory.Delete(root, true);
            }
        }
    }
}
