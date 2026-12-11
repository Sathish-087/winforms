// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace System.Windows.Forms;

internal sealed class WeakEventHandler<TTarget> where TTarget : class
{
    private readonly WeakReference<TTarget> _target;
    private readonly Action<TTarget> _callback;
    private Component? _source;
    private SubscriptionRegistry<TTarget>? _registry;
    private bool _handlingSourceDisposed;

    private static readonly ConditionalWeakTable<Component, SubscriptionRegistry<TTarget>> s_registries = [];

    public WeakEventHandler(TTarget target, Action<TTarget> callback)
    {
        _target = new WeakReference<TTarget>(target);
        _callback = callback;
    }

    public void Subscribe(Component source)
    {
        Unsubscribe();

        SubscriptionRegistry<TTarget> registry = s_registries.GetValue(source, static source => new SubscriptionRegistry<TTarget>());
        _registry = registry;
        _source = source;
        registry.Subscribe(this);
        source.Disposed += OnSourceDisposed;
    }

    public void Unsubscribe()
    {
        if (_source is not null)
        {
            if (!_handlingSourceDisposed)
            {
                _source.Disposed -= OnSourceDisposed;
            }

            _registry?.Unsubscribe(this);
            _source = null;
            _registry = null;
        }
    }

    private void UnsubscribeDeadEntry()
    {
        if (_source is { } source)
        {
            source.Disposed -= OnSourceDisposed;
            _source = null;
        }

        _registry = null;
    }

    private void OnSourceDisposed(object? sender, EventArgs e)
    {
        _handlingSourceDisposed = true;
        _registry?.PrepareForSourceDisposed();

        try
        {
            if (_target.TryGetTarget(out TTarget? target))
            {
                _callback(target);
            }

            if (_registry is { } registry)
            {
                registry.Unsubscribe(this);
                _registry = null;
            }

            _source = null;
        }
        finally
        {
            _handlingSourceDisposed = false;
        }
    }

    private sealed class SubscriptionRegistry<T> where T : class
    {
        private readonly List<WeakEventHandler<T>> _subscriptions = [];
        private readonly System.Threading.Lock _lock = new();
        private int _pruneIndex;

        internal void Subscribe(WeakEventHandler<T> subscription)
        {
            lock (_lock)
            {
                PruneIncrementally();
                _subscriptions.Add(subscription);
            }
        }

        internal void PrepareForSourceDisposed()
        {
            lock (_lock)
            {
                _subscriptions.Clear();
                _pruneIndex = 0;
            }
        }

        internal void Unsubscribe(WeakEventHandler<T> subscription)
        {
            lock (_lock)
            {
                _subscriptions.Remove(subscription);

                if (_subscriptions.Count == 0)
                {
                    _pruneIndex = 0;
                }
            }
        }

        private void PruneIncrementally()
        {
            const int batchSize = 16;

            lock (_lock)
            {
                for (int checkedCount = 0; checkedCount < batchSize && _subscriptions.Count > 0; checkedCount++)
                {
                    if (_pruneIndex >= _subscriptions.Count)
                    {
                        _pruneIndex = 0;
                    }

                    WeakEventHandler<T> subscription = _subscriptions[_pruneIndex];
                    if (!subscription._target.TryGetTarget(out _))
                    {
                        _subscriptions.RemoveAt(_pruneIndex);
                        subscription.UnsubscribeDeadEntry();
                    }
                    else
                    {
                        _pruneIndex++;
                    }
                }
            }
        }

        internal SubscriptionRegistry()
        {
        }
    }
}
