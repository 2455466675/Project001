using System;
using System.IO;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Framework.Tests
{
    public sealed class FrameworkFeatureTests
    {
        private sealed class TestLogger : IFrameworkLogger
        {
            public void Info(string message) { }

            public void Warning(string message) { }

            public void Error(string message) { }

            public void Exception(Exception exception, string message = null) { }
        }

        private static PCSettings Defaults() => new PCSettings
        {
            width = 1280,
            height = 720,
            mode = FullScreenMode.Windowed,
            volume = 1,
            language = "en",
            pauseKey = "<Keyboard>/escape",
        };

        private LocalFileStorage files;
        private string directory;
        private Scheduler scheduler;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "Framework.Features." + Guid.NewGuid().ToString("N"));
            files = new LocalFileStorage(directory);
            scheduler = new Scheduler(new TestLogger());
        }

        [TearDown]
        public void TearDown()
        {
            scheduler.Dispose();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void SettingsPreview_RollsBackAfterConfirmationWindow()
        {
            PCSettings initial = Defaults();
            PCSettings displayed = null;
            var settings = new SettingsService(files, new UnityJson(), scheduler, initial, value => displayed = value);
            bool reverted = false;
            settings.Reverted += () => reverted = true;
            PCSettings draft = initial.Copy();
            draft.width = 1920;
            draft.height = 1080;

            settings.Preview(draft);
            Assert.That(displayed.width, Is.EqualTo(1920));
            Assert.That(settings.Pending, Is.True);
            scheduler.Tick(15f);

            Assert.That(displayed.width, Is.EqualTo(initial.width));
            Assert.That(settings.Current.width, Is.EqualTo(initial.width));
            Assert.That(settings.Pending, Is.False);
            Assert.That(reverted, Is.True);
            settings.Dispose();
        }

        [Test]
        public void SettingsApply_PersistsAcceptedValues()
        {
            PCSettings initial = Defaults();
            var settings = new SettingsService(files, new UnityJson(), scheduler, initial, _ => { });
            PCSettings draft = initial.Copy();
            draft.volume = 0.35f;
            settings.Preview(draft);
            settings.Apply();

            var reloaded = new SettingsService(files, new UnityJson(), scheduler, initial, _ => { });

            Assert.That(reloaded.Current.volume, Is.EqualTo(0.35f).Within(0.001f));
            settings.Dispose();
            reloaded.Dispose();
        }

        [Test]
        public void ActionRouter_DispatchesTopContextFirstAndRejectsBindingConflicts()
        {
            var map = new InputActionMap("test");
            map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            map.AddAction("Menu", InputActionType.Button, "<Keyboard>/escape");
            var router = new ActionRouter(map);
            string received = null;
            var low = router.Push(action => { received = "low:" + action; return true; });
            var high = router.Push(action => { received = "high:" + action; return true; });
            try
            {
                Assert.That(router.Dispatch("Menu"), Is.True);
                Assert.That(received, Is.EqualTo("high:Menu"));
                Assert.That(router.Rebind("Menu", 0, "<Keyboard>/space"), Is.False);
                Assert.That(router.Rebind("Menu", 0, "<Keyboard>/m"), Is.True);
                Assert.That(map.FindAction("Menu").bindings[0].effectivePath, Is.EqualTo("<Keyboard>/m"));
            }
            finally
            {
                high.Dispose();
                low.Dispose();
                router.Dispose();
            }
        }
    }
}
