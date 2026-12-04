using System;
using System.Collections;
using System.Collections.Generic;

namespace Iara.AR
{
    public interface IArProviderOperations
    {
        IEnumerator Initialize();
        IEnumerator CheckAvailability();
        IEnumerator RequestPermission();
        void Start();
        void Shutdown();
    }

    // One worker serializes the process-wide provider. Scene requests never own its coroutine.
    public sealed class ArLifecycleCoordinator
    {
        public sealed class Request
        {
            internal Func<bool> CanStart;
            internal Action Enable, Disable;
            internal Action<string> Report;
            internal bool Cancelled, Enabled;
            public bool Completed { get; internal set; }
            public Exception CleanupError { get; internal set; }
            public long Revision { get; internal set; }
            public void Release()
            {
                Cancelled = true;
                if (!Enabled) return;
                Enabled = false;
                Disable();
            }
        }

        private readonly IArProviderOperations provider;
        private Request pending, active;
        private bool workerRunning;
        public long Revision { get; private set; }
        public ArLifecycleCoordinator(IArProviderOperations operations)
        { provider = operations ?? throw new ArgumentNullException(nameof(operations)); }
        public Request Acquire(Func<bool> canStart, Action enable, Action disable, Action<string> report)
        {
            if (canStart == null || enable == null || disable == null || report == null)
                throw new ArgumentNullException("Lifecycle callbacks are required.");
            if (pending != null) { pending.Release(); pending.Completed = true; }
            active?.Release();
            return pending = new Request { Revision = ++Revision, CanStart = canStart, Enable = enable, Disable = disable, Report = report };
        }
        private bool Current(Request request) => !request.Cancelled && request.Revision == Revision;
        public IEnumerator Run()
        {
            if (workerRunning) throw new InvalidOperationException("Only one lifecycle worker is allowed.");
            workerRunning = true;
            try
            {
                yield return null; // Finish scene Start/graphics initialization before manual XR startup.
                while (true)
                {
                    var request = pending;
                    if (request != null && !Current(request)) { request.Completed = true; pending = null; }
                    if (pending == null || !request.CanStart()) { yield return null; continue; }
                    pending = null; active = request;
                    Exception failure = null;
                    request.Report("Starting local ARCore provider...");
                    yield return Execute(provider.Initialize, exception => failure = exception);
                    if (failure == null && Current(request) && request.CanStart())
                        yield return Execute(provider.CheckAvailability, exception => failure = exception);
                    // Drain operations already started, even after Release/scene unload.
                    if (failure == null && Current(request) && request.CanStart())
                        yield return Execute(provider.RequestPermission, exception => failure = exception);
                    if (failure == null && Current(request) && request.CanStart())
                    {
                        try
                        {
                            provider.Start(); request.Enabled = true; request.Enable();
                            if (Current(request)) request.Report("");
                        }
                        catch (Exception exception) { failure = exception; }
                        while (failure == null && Current(request)) yield return null;
                    }
                    var wasCurrent = Current(request);
                    try { request.Release(); }
                    catch (Exception exception) { request.CleanupError = exception; failure = failure ?? exception; }
                    try { provider.Shutdown(); }
                    catch (Exception exception) { request.CleanupError = request.CleanupError ?? exception; failure = failure ?? exception; }
                    request.Completed = true; active = null;
                    if (failure != null && wasCurrent && request.Revision == Revision) request.Report("AR unavailable: " + failure.Message);
                }
            }
            finally { workerRunning = false; }
        }
        private static IEnumerator Execute(Func<IEnumerator> operation, Action<Exception> fail)
        {
            var stack = new Stack<IEnumerator>();
            try { stack.Push(operation() ?? throw new InvalidOperationException("Missing provider operation.")); }
            catch (Exception exception) { fail(exception); }
            while (stack.Count > 0)
            {
                object value = null; bool moved = false; Exception error = null;
                try { moved = stack.Peek().MoveNext(); if (moved) value = stack.Peek().Current; }
                catch (Exception exception) { error = exception; }
                if (error != null) { fail(error); yield break; }
                if (!moved) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
                if (value is IEnumerator nested) stack.Push(nested);
                else yield return value;
            }
        }
    }
}
