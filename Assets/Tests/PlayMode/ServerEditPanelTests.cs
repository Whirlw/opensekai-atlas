using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.App.Server;
using OpenSekai.App.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>
    /// 编辑 on a server's ⋯ card opens the 添加服务器 card on that server and saves into it.
    /// The addresses used need no network: an unchanged one and opensekai.com.
    /// </summary>
    public sealed class ServerEditPanelTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "server-edit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        private static Button ButtonIn(Transform root, string name) =>
            root.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        private static TMP_InputField FieldIn(Transform root, string name) =>
            root.GetComponentsInChildren<TMP_InputField>(true).Single(field => field.name == name);

        [UnityTest]
        public IEnumerator EditOpensTheAddCardOnTheServerAndSavesIntoIt()
        {
            var screen = ServerScreen.Create();
            var registry = new ServerRegistry(_root);
            screen.Registry = registry;
            ServerEntry entry = registry.TryAdd(ServerKind.Sonolus, "Coconut", "https://coconut.sonolus.com/next-sekai", out string error);
            Assert.That(entry, Is.Not.Null, error);
            var add = new ServerAddPanel(screen, null);
            var actions = new ServerActionsPanel(screen, add.OpenEdit);
            try
            {
                screen.SetPresented(true, false);
                // The screen's own server list has these cards too; this test's are the last made.
                Transform addRoot = screen.ModalLayer.Cast<Transform>().Last(child => child.name == "AddServer");
                Transform actionsRoot = screen.ModalLayer.Cast<Transform>().Last(child => child.name == "ServerActions");

                actions.Open(entry);
                yield return null;
                Assert.That(actions.IsOpen, Is.True);
                Assert.That(ButtonIn(actionsRoot, "Edit").gameObject.activeSelf, Is.True);
                ButtonIn(actionsRoot, "Edit").onClick.Invoke();
                yield return null;

                Assert.That(add.IsOpen, Is.True);
                Assert.That(add.Editing, Is.SameAs(entry));
                var texts = addRoot.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text).ToList();
                Assert.That(texts, Is.SupersetOf(new[] { "编辑服务器", "保存" }));
                Assert.That(FieldIn(addRoot, "Address").text, Is.EqualTo(entry.Address));
                Assert.That(FieldIn(addRoot, "Name").text, Is.EqualTo("Coconut"));

                // The same address: only the name changes, without asking the server.
                FieldIn(addRoot, "Name").text = "椰子";
                ButtonIn(addRoot, "Confirm").onClick.Invoke();
                Assert.That(add.IsOpen, Is.False);
                Assert.That(entry.Name, Is.EqualTo("椰子"));
                Assert.That(entry.Kind, Is.EqualTo(ServerKind.Sonolus));

                // A new address is sorted again: opensekai.com is a website.
                actions.Open(entry);
                ButtonIn(actionsRoot, "Edit").onClick.Invoke();
                FieldIn(addRoot, "Address").text = "opensekai.com/next/";
                ButtonIn(addRoot, "Confirm").onClick.Invoke();
                Assert.That(add.IsOpen, Is.False);
                Assert.That(entry.Kind, Is.EqualTo(ServerKind.WebView));
                Assert.That(entry.Address, Is.EqualTo("https://opensekai.com/next/"));
                Assert.That(new ServerRegistry(_root).Servers.Single().Name, Is.EqualTo("椰子"));

                add.Open();
                yield return null;
                Assert.That(add.Editing, Is.Null);
                Assert.That(addRoot.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text), Does.Contain("添加服务器"));
                Assert.That(FieldIn(addRoot, "Address").text, Is.Empty);
            }
            finally
            {
                add.Dispose();
                actions.Dispose();
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator AListChangedWhileItsCardsAreBuiltStartsOverInsteadOfAddingASecondSet()
        {
            var screen = ServerScreen.Create();
            var registry = new ServerRegistry(_root);
            screen.Registry = registry;
            for (int i = 0; i < 4; i++)
            {
                Assert.That(registry.TryAdd(ServerKind.Sonolus, "S" + i, "https://s" + i + ".example", out string error), Is.Not.Null, error);
            }

            var list = new ServerListPage(screen);
            try
            {
                screen.SetPresented(true, false);
                IEnumerator<object> build = list.Build().GetEnumerator();
                // Past the page's own steps and into its cards, with the cascade running over them.
                for (int i = 0; i < 6; i++) Assert.That(build.MoveNext(), Is.True);
                list.PlayEnter();

                Assert.That(registry.TryAdd(ServerKind.Sonolus, "S4", "https://s4.example", out string added), Is.Not.Null, added);
                while (build.MoveNext()) { }
                for (int i = 0; i < 10; i++) yield return null;

                string[] cards = list.Root.GetComponentsInChildren<RectTransform>(true)
                    .Where(rect => rect.name.StartsWith("Server-", StringComparison.Ordinal))
                    .Select(rect => rect.name).ToArray();
                Assert.That(cards, Is.EquivalentTo(registry.Servers.Select(server => "Server-" + server.Id)), "one card a server, no leftovers");
            }
            finally
            {
                list.Dispose();
                UnityEngine.Object.Destroy(screen.gameObject);
            }
        }
    }
}
