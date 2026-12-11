using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GGFramework.GGRendering.Effects.Tests
{
    public sealed class EffectPlayerTests
    {
        private sealed class Reference : IDisposable
        {
            public int Releases;
            public void Dispose() => Releases++;
        }

        private GameObject prefab;
        private EffectPlayer player;

        [SetUp]
        public void SetUp()
        {
            prefab = new GameObject("Effect template", typeof(ParticleSystem));
            prefab.SetActive(false);
            player = new GameObject("Effect scope").AddComponent<EffectPlayer>();
        }

        [TearDown]
        public void TearDown()
        {
            if (player) Object.DestroyImmediate(player.gameObject);
            Object.DestroyImmediate(prefab);
        }

        [UnityTest]
        public IEnumerator DeduplicatesLoadAndReusesStoppedInstance()
        {
            var reference = new Reference();
            var load = new TaskCompletionSource<EffectPrefabLease>();
            int loads = 0;
            player.Initialize(_ => { loads++; return load.Task; }, maxIdlePerPrefab: 1);

            var first = Play();
            var second = Play();
            Assert.That(loads, Is.EqualTo(1));
            Assert.That(first.IsCompleted || second.IsCompleted, Is.False);
            load.SetResult(new EffectPrefabLease(prefab, reference));
            yield return Completed(first);
            yield return Completed(second);

            var stopped = first.Result;
            var instance = stopped.Instance;
            stopped.Stop();
            Assert.That(instance.activeSelf, Is.False);
            Assert.That(player.CountIdle("hit"), Is.EqualTo(1));
            var replay = Play();
            yield return Completed(replay);
            Assert.That(replay.Result.Instance, Is.SameAs(instance));
            stopped.Stop();
            Assert.That(replay.Result.IsPlaying, Is.True);

            second.Result.Stop();
            replay.Result.Stop();
            Assert.That(instance == null, Is.True, "Idle capacity destroys the overflow clone.");
            player.Clear();
            player.Clear();
            Assert.That(player.ActiveCount, Is.Zero);
            Assert.That(player.CountIdle("hit"), Is.Zero);
            Assert.That(reference.Releases, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ClearingDuringLoadDisposesLateLeaseAndDoesNotAffectReplacement()
        {
            var firstLoad = new TaskCompletionSource<EffectPrefabLease>();
            var replacementReference = new Reference();
            int loads = 0;
            player.Initialize(_ => ++loads == 1 ? firstLoad.Task :
                Task.FromResult(new EffectPrefabLease(prefab, replacementReference)));
            var first = Play();
            player.Clear();
            var replacement = Play();
            yield return Completed(replacement);

            var lateReference = new Reference();
            firstLoad.SetResult(new EffectPrefabLease(prefab, lateReference));
            yield return Completed(first);
            Assert.That(first.IsCanceled, Is.True);
            Assert.That(lateReference.Releases, Is.EqualTo(1));
            Assert.That(player.ActiveCount, Is.EqualTo(1));
            Assert.That(replacement.Result.IsPlaying, Is.True);
            player.Clear();
            Assert.That(replacement.Result.IsPlaying, Is.False);
            Assert.That(replacementReference.Releases, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CancellationDuringLoadDoesNotStopAnotherCaller()
        {
            var load = new TaskCompletionSource<EffectPrefabLease>();
            player.Initialize(_ => load.Task);
            using var cancel = new CancellationTokenSource();
            var canceled = player.PlayAsync("hit", Vector3.zero, Quaternion.identity, 1, cancel.Token);
            var active = Play();
            cancel.Cancel();
            load.SetResult(new EffectPrefabLease(prefab));
            yield return Completed(canceled);
            yield return Completed(active);
            Assert.That(canceled.IsCanceled, Is.True);
            Assert.That(player.ActiveCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FailedLoadCanBeRetried()
        {
            int loads = 0;
            player.Initialize(_ => ++loads == 1
                ? Task.FromException<EffectPrefabLease>(new InvalidOperationException("missing"))
                : Task.FromResult(new EffectPrefabLease(prefab)));
            var missing = Play();
            yield return Completed(missing);
            Assert.That(missing.Exception?.InnerException?.Message, Is.EqualTo("missing"));
            var retry = Play();
            yield return Completed(retry);
            Assert.That(retry.Result.IsPlaying, Is.True);
        }

        private Task<EffectPlayback> Play() => player.PlayAsync("hit", Vector3.one, Quaternion.identity, 2);

        private static IEnumerator Completed(Task task)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (!task.IsCompleted && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(task.IsCompleted, Is.True, "The effect load did not finish.");
        }
    }
}
