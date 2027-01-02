using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace MaterialWasm;

/// <summary>
/// Runs the rest of an awaited method on the page thread. In a threaded build
/// an await can continue on a pool thread, where the page has no DOM. This
/// context posts that work to the main thread, so a page update lands on the
/// page.
/// </summary>
internal sealed class MainThreadSynchronizationContext : SynchronizationContext
{
    private static readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> Queue = new();
    private static int _scheduled;
    private static int _mainThreadId;
    private static MainThreadSynchronizationContext? _instance = null;

    private MainThreadSynchronizationContext()
    {
        _mainThreadId = Environment.CurrentManagedThreadId;
    }

    // A threaded page needs this context. A single-thread page already runs
    // its work on the main thread, and a desktop host has no page.
    public static void UseWhenThreaded()
    {
#if NET11_0_OR_GREATER
        if (OperatingSystem.IsBrowser() && RuntimeFeature.IsMultithreadingSupported)
        {
            var context = new MainThreadSynchronizationContext();
            _instance = context;
            SetSynchronizationContext(context);
        }
#endif
    }

    /// <summary>True when the caller is the thread that owns the page.</summary>
    public static bool IsMainThread =>
        _mainThreadId == 0 || Environment.CurrentManagedThreadId == _mainThreadId;

    /// <summary>
    /// Runs one page call on the page thread and waits for its result. A call
    /// that already comes from the page thread runs at once. A library wait
    /// that resumes on a pool thread, such as the body read of HttpClient,
    /// still reaches the page.
    /// </summary>
    public static T RunOnMain<T>(Func<T> action)
    {
        if (IsMainThread) return action();

        var context = _instance;
        if (context is null) return action();

        T result = default!;
        Exception? error = null;
        context.Send(_ =>
        {
            try { result = action(); }
            catch (Exception ex) { error = ex; }
        }, null);

        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
        return result;
    }

    /// <summary>Runs one page call on the page thread and waits for it to end.</summary>
    public static void RunOnMain(Action action)
    {
        if (IsMainThread)
        {
            action();
            return;
        }

        var context = _instance;
        if (context is null)
        {
            action();
            return;
        }

        Exception? error = null;
        context.Send(_ =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        }, null);

        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    public override void Post(SendOrPostCallback d, object? state)
    {
        Queue.Enqueue((d, state));
        if (Interlocked.CompareExchange(ref _scheduled, 1, 0) != 0) return;
#if NET11_0_OR_GREATER
        unsafe { DomBackend.PostToMainThread(&Drain); }
#else
        DrainQueue();
#endif
    }

    public override void Send(SendOrPostCallback d, object? state)
    {
        if (IsMainThread)
        {
            d(state);
            return;
        }

        using var done = new ManualResetEventSlim();
        Exception? error = null;
        Post(_ =>
        {
            try { d(state); }
            catch (Exception ex) { error = ex; }
            finally { done.Set(); }
        }, null);
        done.Wait();
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    [UnmanagedCallersOnly]
    private static void Drain(int id) => DrainQueue();

    private static void DrainQueue()
    {
        while (true)
        {
            while (Queue.TryDequeue(out var work))
            {
                work.Callback(work.State);
            }

            Volatile.Write(ref _scheduled, 0);
            if (Queue.IsEmpty) return;
            if (Interlocked.CompareExchange(ref _scheduled, 1, 0) != 0) return;
        }
    }
}
