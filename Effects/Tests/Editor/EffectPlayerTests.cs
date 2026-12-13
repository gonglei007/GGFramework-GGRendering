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
            public Exception Failure;
            public void Dispose()
            {
                Releases++;
                if (Failure != null) throw Failure;
            }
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

        [Test]
        public void ClearReportsEveryFailureAfterDrainingAllSlotsAndAllowsReuse()
        {
            var first = new Reference { Failure = new InvalidOperationException("first") };
            var second = new Reference { Failure = new InvalidOperationException("second") };
            var healthy = new Reference();
            var next = new Reference();
            var leases = new System.Collections.Generic.Queue<Reference>(new[] { first, second, healthy, next });
            player.Initialize(_ => Task.FromResult(new EffectPrefabLease(prefab, leases.Dequeue())));
            var active = Play().Result;
            var playing = active.Instance;
            var stopped = player.PlayAsync("spark", Vector3.zero, Quaternion.identity, 2).Result;
            var idle = stopped.Instance;
            stopped.Stop();
            var last = player.PlayAsync("dust", Vector3.zero, Quaternion.identity, 2).Result;

            var error = Assert.Throws<AggregateException>(player.Clear);
            CollectionAssert.AreEquivalent(new[] { first.Failure, second.Failure }, error.InnerExceptions);
            Assert.That(playing == null && idle == null, Is.True);
            Assert.That(active.IsPlaying || last.IsPlaying, Is.False);
            Assert.That(player.ActiveCount, Is.Zero);
            Assert.That(player.CountIdle("spark"), Is.Zero);
            player.Clear();
            var replacement = Play().Result;
            active.Stop();
            Assert.That(replacement.IsPlaying, Is.True);
            player.Clear();
            foreach (var lease in new[] { first, second, healthy, next })
                Assert.That(lease.Releases, Is.EqualTo(1));
        }

        [Test]
        public void DestroyLogsCleanupFailureAndReleasesRemainingLeases()
        {
            var broken = new Reference { Failure = new InvalidOperationException("broken lease") };
            var healthy = new Reference();
            player.Initialize(key => Task.FromResult(new EffectPrefabLease(prefab, key == "hit" ? broken : healthy)));
            Play().GetAwaiter().GetResult();
            player.PlayAsync("dust", Vector3.zero, Quaternion.identity, 2).GetAwaiter().GetResult();
            // Unity uses the innermost exception as the log message and the aggregate as its trace.
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken lease");
            // Ordinary MonoBehaviours do not receive automatic destruction callbacks in Edit Mode.
            typeof(EffectPlayer).GetMethod("OnDestroy",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(player, null);
            Assert.That(broken.Releases, Is.EqualTo(1));
            Assert.That(healthy.Releases, Is.EqualTo(1));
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
