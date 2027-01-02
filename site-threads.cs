using System;
using System.Threading;
using MaterialWasm;

namespace MaterialThreads;

/// <summary>
/// A small background worker for the demo sites. It proves that the threaded
/// Release module starts a real worker thread and reports its result from the
/// main thread.
/// </summary>
internal static class BackgroundWork
{
    private static int _count;
    private static int _workerThreadId;
    private static int _done;
    private static string _error = string.Empty;

    public static void Start(string site)
    {
        var thread = new Thread(() =>
        {
            try
            {
                for (var i = 0; i < 100000; i++) Interlocked.Increment(ref _count);
                Volatile.Write(ref _workerThreadId, Environment.CurrentManagedThreadId);
                Volatile.Write(ref _done, 1);
            }
            catch (Exception ex)
            {
                _error = ex.GetType().Name + ": " + ex.Message;
                Volatile.Write(ref _done, 2);
            }
        });
        thread.IsBackground = true;

        try
        {
            thread.Start();
        }
        catch (Exception ex)
        {
            _error = ex.GetType().Name + ": " + ex.Message;
            Volatile.Write(ref _done, 2);
        }

        Dom.After(700, () =>
        {
            var done = Volatile.Read(ref _done);
            var count = Volatile.Read(ref _count);
            var worker = Volatile.Read(ref _workerThreadId);
            var main = Environment.CurrentManagedThreadId;
            var ok = done == 1 && count == 100000 && worker != main;
            Aot.Log($"[{site}] threads {(ok ? "ok" : "failed")}: count={count} done={done} worker={worker} main={main}"
                + (_error.Length == 0 ? string.Empty : " error=" + _error));
        });
    }
}
