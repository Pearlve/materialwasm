using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A readable value that reports changes: a signal or a computed value.</summary>
public interface IReadSignal<T>
{
    T Value { get; }

    IDisposable Subscribe(Action<T> handler);
}

/// <summary>A value that tells its subscribers when it changes.</summary>
public sealed class Signal<T> : ReactiveNode, IReadSignal<T>
{
    private readonly List<Action<T>> _subscribers = new();
    private T _value;

    public Signal(T value) => _value = value;

    public T Value
    {
        get
        {
            Dependency.Track(this);
            return _value;
        }
        set => Set(value);
    }

    public void Set(T value)
    {
        if (Equals(_value, value)) return;

        _value = value;
        NotifyObservers();
        foreach (var subscriber in _subscribers.ToArray()) subscriber(_value);
    }

    /// <summary>Changes the value from the current one, such as a counter.</summary>
    public void Update(Func<T, T> update) => Set(update(_value));

    /// <summary>Calls the handler now and after every change. Dispose to stop.</summary>
    public IDisposable Subscribe(Action<T> handler)
    {
        _subscribers.Add(handler);
        handler(_value);
        return new Subscription(() => _subscribers.Remove(handler));
    }
}

/// <summary>A value computed from signals. It recomputes when a dependency changes.</summary>
public sealed class Computed<T> : ReactiveNode, IReadSignal<T>, IDisposable
{
    private readonly Func<T> _compute;
    private readonly List<Action<T>> _subscribers = new();

    private T _cache = default!;
    private bool _dirty = true;
    private bool _running;
    private bool _disposed;

    public Computed(Func<T> compute) => _compute = compute;

    public T Value
    {
        get
        {
            if (_disposed) throw new ObjectDisposedException(nameof(Computed<T>));
            if (_dirty && !_running) Recompute();
            Dependency.Track(this);
            return _cache;
        }
    }

    /// <summary>
    /// Drops the signals this value reads, so they no longer watch it and it no
    /// longer runs. Use it when the part of the page that owned the value goes.
    /// A disposed value cannot be read again.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        ClearDependencies();
        _subscribers.Clear();
    }

    /// <summary>Calls the handler now and after every change. Dispose to stop.</summary>
    public IDisposable Subscribe(Action<T> handler)
    {
        _subscribers.Add(handler);
        handler(Value);
        return new Subscription(() => _subscribers.Remove(handler));
    }

    internal override void Invalidate()
    {
        if (_disposed || _dirty) return;

        _dirty = true;
        NotifyObservers();
        if (_subscribers.Count > 0) Recompute();
    }

    private void Recompute()
    {
        ClearDependencies();

        var previous = Dependency.Current;
        Dependency.Current = this;
        _running = true;
        try
        {
            _cache = _compute();
        }
        finally
        {
            _running = false;
            Dependency.Current = previous;
        }

        _dirty = false;
        foreach (var subscriber in _subscribers.ToArray()) subscriber(_cache);
    }
}

/// <summary>A node in the reactive graph: a signal or a computed value.</summary>
public abstract class ReactiveNode
{
    private readonly List<ReactiveNode> _observers = new();
    private readonly List<ReactiveNode> _dependencies = new();

    internal void Observe(ReactiveNode observer)
    {
        if (!_observers.Contains(observer)) _observers.Add(observer);
    }

    internal void Forget(ReactiveNode observer) => _observers.Remove(observer);

    /// <summary>How many other nodes watch this one. A test uses it to see a drop.</summary>
    internal int ObserverCount => _observers.Count;

    internal void Remember(ReactiveNode source)
    {
        if (!_dependencies.Contains(source)) _dependencies.Add(source);
    }

    internal void ClearDependencies()
    {
        foreach (var dependency in _dependencies) dependency.Forget(this);
        _dependencies.Clear();
    }

    internal virtual void Invalidate() => NotifyObservers();

    private protected void NotifyObservers()
    {
        foreach (var observer in _observers.ToArray()) observer.Invalidate();
    }
}

/// <summary>Keeps the computed value that is reading signals right now.</summary>
internal static class Dependency
{
    internal static ReactiveNode? Current;

    internal static void Track(ReactiveNode source)
    {
        var current = Current;
        if (current is null || ReferenceEquals(current, source)) return;

        source.Observe(current);
        current.Remember(source);
    }
}

public sealed class Subscription : IDisposable
{
    private Action? _stop;

    /// <summary>Makes a subscription that runs this call when it is disposed.</summary>
    public Subscription(Action stop) => _stop = stop;

    public void Dispose()
    {
        var stop = _stop;
        _stop = null;
        stop?.Invoke();
    }
}
