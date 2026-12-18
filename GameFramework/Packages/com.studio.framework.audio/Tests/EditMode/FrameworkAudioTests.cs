using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using GameFramework.Framework.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Framework.Tests
{
    public sealed class FrameworkAudioTests
    {
        [TestCase(0)]
        [TestCase(-1)]
        public void FrameworkAudioModule_WithInvalidVoiceCount_Throws(int effectVoices)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameworkAudioModule(effectVoices));
        }

        [Test]
        public void FrameworkAudioModule_ResolvesFrameworkAudioService()
        {
            FrameworkServicePlan plan = new FrameworkCompositionBuilder()
                .AddModule(new FrameworkAudioModule())
                .Build();
            FrameworkScope scope = new FrameworkScope("project", plan);
            try
            {
                scope.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(((IProjectServices)scope).Resolve<IFrameworkAudio>(), Is.TypeOf<FrameworkAudioService>());
            }
            finally
            {
                scope.DisposeAsync().GetAwaiter().GetResult();
            }
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void FrameworkAudioService_WithInvalidVoiceCount_Throws(int effectVoices)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameworkAudioService(effectVoices));
        }

        [Test]
        public void FrameworkAudioService_WithInvalidVolume_Throws()
        {
            FrameworkAudioService service = new FrameworkAudioService();
            try
            {
                IFrameworkAudio audio = service;
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.Volume = -0.1f);
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.Volume = 1.1f);
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.Volume = float.NaN);
            }
            finally
            {
                service.DisposeAsync().GetAwaiter().GetResult();
            }
        }

        [Test]
        public void FrameworkAudioService_PlayEffectWithNullClip_Throws()
        {
            FrameworkAudioService service = new FrameworkAudioService();
            try
            {
                IFrameworkAudio audio = service;
                Assert.Throws<ArgumentNullException>(() => audio.PlayEffect(null));
            }
            finally
            {
                service.DisposeAsync().GetAwaiter().GetResult();
            }
        }

        [Test]
        public void FrameworkAudioService_InvalidPlaybackArguments_Throw()
        {
            FrameworkAudioService service = new FrameworkAudioService();
            AudioClip clip = AudioClip.Create("audio-test", 1, 1, 44100, false);
            try
            {
                IFrameworkAudio audio = service;
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.PlayEffect(clip, 1.1f));
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.PlayMusic(clip, -1f));
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.PlayMusic(clip, float.PositiveInfinity));
                Assert.Throws<ArgumentOutOfRangeException>(() => audio.StopMusic(-1f));
            }
            finally
            {
                service.DisposeAsync().GetAwaiter().GetResult();
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void FrameworkAudioService_AfterDispose_RejectsCommandsAndAllowsRepeatedDispose()
        {
            FrameworkAudioService service = new FrameworkAudioService();
            IFrameworkAudio audio = service;
            service.DisposeAsync().GetAwaiter().GetResult();
            Assert.DoesNotThrow(() => service.DisposeAsync().GetAwaiter().GetResult());
            Assert.Throws<ObjectDisposedException>(() => audio.StopMusic());
        }
    }
}
