using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using GGFramework.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GGFramework.GGRendering.Effects
{
    /// <summary>A prefab plus the resource reference that keeps it available for pooling.</summary>
    public sealed class EffectPrefabLease : IDisposable
    {
        private IDisposable resource;
        public GameObject Prefab { get; }

        public EffectPrefabLease(GameObject prefab, IDisposable resource = null)
        {
            Prefab = prefab ? prefab : throw new ArgumentNullException(nameof(prefab));
            this.resource = resource;
        }

        public void Dispose()
        {
            var reference = resource;
            resource = null;
            reference?.Dispose();
        }
    }

    /// <summary>Controls one playback. A stopped handle cannot stop a later reuse of its instance.</summary>
    public sealed class EffectPlayback
    {
        private EffectPlayer player;
        public GameObject Instance { get; private set; }
        public bool IsPlaying => player && Instance;

        internal EffectPlayback(EffectPlayer player, GameObject instance)
        {
            this.player = player;
            Instance = instance;
        }

        public void Stop()
        {
            if (player) player.Stop(this);
        }

        internal GameObject Detach()
        {
            var instance = Instance;
            player = null;
            Instance = null;
            return instance;
        }
    }

    /// <summary>Scene-owned, main-thread player for asynchronously loaded ParticleSystem prefabs.</summary>
    public sealed class EffectPlayer : MonoBehaviour
    {
        private sealed class Slot
        {
            public Task Loading;
            public EffectPrefabLease Lease;
            public Pool<GameObject> Pool;
            public bool Closed;
        }

        private readonly Dictionary<string, Slot> slots = new(StringComparer.Ordinal);
        private readonly List<(EffectPlayback Playback, Slot Slot, double Expiry)> active = new();
        private Func<string, Task<EffectPrefabLease>> load;
        private Transform storage;
        private int maxIdle;
        private bool closing;
        private bool destroyed;

        public int ActiveCount => active.Count;

        public int CountIdle(string key) =>
            slots.TryGetValue(key, out var slot) ? slot.Pool?.CountInactive ?? 0 : 0;

        public void Initialize(Func<string, Task<EffectPrefabLease>> loadPrefab, int maxIdlePerPrefab = 4)
        {
            if (destroyed) throw new ObjectDisposedException(nameof(EffectPlayer));
            if (load != null) throw new InvalidOperationException("The effect player is already initialized.");
            if (maxIdlePerPrefab < 0) throw new ArgumentOutOfRangeException(nameof(maxIdlePerPrefab));
            load = loadPrefab ?? throw new ArgumentNullException(nameof(loadPrefab));
            maxIdle = maxIdlePerPrefab;
            var container = new GameObject("Inactive effect instances");
            container.SetActive(false);
            container.transform.SetParent(transform, false);
            storage = container.transform;
        }

        public async Task<EffectPlayback> PlayAsync(string key, Vector3 position, Quaternion rotation,
            float duration, CancellationToken cancellation = default)
        {
            if (destroyed || closing) throw new ObjectDisposedException(nameof(EffectPlayer));
            if (load == null) throw new InvalidOperationException("Initialize the effect player before playing.");
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("An effect key is required.", nameof(key));
            if (duration <= 0 || float.IsNaN(duration) || float.IsInfinity(duration))
                throw new ArgumentOutOfRangeException(nameof(duration));
            cancellation.ThrowIfCancellationRequested();

            if (!slots.TryGetValue(key, out var slot))
            {
                slot = new Slot();
                slots.Add(key, slot);
                slot.Loading = LoadSlot(key, slot);
            }
            await slot.Loading;
            cancellation.ThrowIfCancellationRequested();
            if (slot.Closed || destroyed) throw new OperationCanceledException("The effect scope was cleared.");

            var instance = slot.Pool.Get();
            if (!instance) instance = CreateInstance(slot.Lease.Prefab);
            instance.transform.SetParent(transform, false);
            instance.transform.SetPositionAndRotation(position, rotation);
            var playback = new EffectPlayback(this, instance);
            active.Add((playback, slot, Time.unscaledTimeAsDouble + duration));
            instance.SetActive(true);
            foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>())
                particle.Play(false);
            return playback;
        }

        private async Task LoadSlot(string key, Slot slot)
        {
            try
            {
                var lease = await load(key);
                if (lease == null) throw new InvalidOperationException("The effect provider returned no lease for " + key);
                if (slot.Closed || destroyed)
                {
                    lease.Dispose();
                    throw new OperationCanceledException("The effect scope was cleared.");
                }
                slot.Lease = lease;
                slot.Pool = new Pool<GameObject>(() => CreateInstance(lease.Prefab), maxSize: maxIdle);
            }
            catch
            {
                if (slots.TryGetValue(key, out var current) && ReferenceEquals(slot, current))
                    slots.Remove(key);
                throw;
            }
        }

        private GameObject CreateInstance(GameObject prefab)
        {
            var instance = Instantiate(prefab, storage, false);
            instance.SetActive(false);
            return instance;
        }

        internal void Stop(EffectPlayback playback)
        {
            int index = active.FindIndex(entry => ReferenceEquals(entry.Playback, playback));
            if (index >= 0) Return(index);
        }

        private void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (!active[i].Playback.Instance || now >= active[i].Expiry)
                    Return(i);
            }
        }

        private void Return(int index)
        {
            var (playback, slot, _) = active[index];
            active.RemoveAt(index);
            var instance = playback.Detach();
            if (!instance) return;
            bool pooled = false;
            try
            {
                foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>(true))
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                instance.SetActive(false);
                if (slot.Closed || slot.Pool.CountInactive >= maxIdle) return;
                instance.transform.SetParent(storage, false);
                slot.Pool.Release(instance);
                pooled = true;
            }
            finally
            {
                if (!pooled) DestroyInstance(instance);
            }
        }

        /// <summary>Stops all playbacks and releases loaded or pending effect pools.</summary>
        /// <exception cref="AggregateException">One or more releases failed. All slots have been drained.</exception>
        public void Clear()
        {
            if (closing) return;
            List<Exception> failures = null;
            void Attempt(Action release)
            {
                try { release(); }
                catch (Exception error) { (failures ??= new List<Exception>()).Add(error); }
            }

            closing = true;
            try
            {
                var ownedSlots = new List<Slot>(slots.Values);
                slots.Clear();
                foreach (var slot in ownedSlots) slot.Closed = true;
                while (active.Count > 0)
                    Attempt(() => Return(active.Count - 1));

                foreach (var slot in ownedSlots)
                {
                    while (slot.Pool?.CountInactive > 0)
                    {
                        var instance = slot.Pool.Get();
                        Attempt(() => DestroyInstance(instance));
                    }
                    if (slot.Lease != null) Attempt(slot.Lease.Dispose);
                }
            }
            finally
            {
                closing = false;
            }
            if (failures != null) throw new AggregateException("Effect cleanup failed.", failures);
        }

        private static void DestroyInstance(GameObject instance)
        {
            if (!instance) return;
            if (Application.isPlaying) Object.Destroy(instance);
            else Object.DestroyImmediate(instance);
        }

        private void OnDestroy()
        {
            destroyed = true;
            try { Clear(); }
            catch (AggregateException error) { Debug.LogException(error, this); }
        }
    }
}
