using System;
using System.Collections.Generic;

namespace Game.Core.Events
{
    /// <summary>
    /// Marker for anything published on the <see cref="IEventBus"/>.
    /// Events are value types so that publishing them never allocates.
    /// </summary>
    public interface IGameEvent
    {
    }

    /// <summary>
    /// Decouples game systems: publishers never hold references to their listeners.
    /// </summary>
    public interface IEventBus
    {
        /// <summary>Registers a handler. Dispose the returned token to unsubscribe.</summary>
        IDisposable Subscribe<T>(Action<T> handler) where T : struct, IGameEvent;

        /// <summary>Delivers the event synchronously to every active handler of <typeparamref name="T"/>.</summary>
        void Publish<T>(T gameEvent) where T : struct, IGameEvent;

        /// <summary>Number of active handlers for <typeparamref name="T"/> (diagnostics and tests).</summary>
        int SubscriberCount<T>() where T : struct, IGameEvent;
    }

    /// <summary>
    /// Synchronous, single-threaded event bus.
    /// Semantics:
    /// - handlers run in subscription order;
    /// - a handler subscribed during a dispatch is first called on the next publish;
    /// - a handler unsubscribed during a dispatch is not called again, not even later in that same dispatch;
    /// - if a handler throws, the error goes to the optional error sink and the remaining handlers still run;
    ///   without a sink the exception propagates after all handlers have run.
    /// </summary>
    public sealed class EventBus : IEventBus
    {
        private readonly Dictionary<Type, object> _channels = new Dictionary<Type, object>();
        private readonly Action<Exception> _onHandlerException;

        /// <param name="onHandlerException">
        /// Optional sink for handler exceptions (e.g. the logger). When null, the first exception is rethrown.
        /// </param>
        public EventBus(Action<Exception> onHandlerException = null)
        {
            _onHandlerException = onHandlerException;
        }

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct, IGameEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            var channel = GetOrCreateChannel<T>();
            var subscription = new Subscription<T>(channel, handler);
            channel.Add(subscription);
            return subscription;
        }

        public void Publish<T>(T gameEvent) where T : struct, IGameEvent
        {
            if (_channels.TryGetValue(typeof(T), out var channel))
            {
                ((Channel<T>)channel).Dispatch(gameEvent, _onHandlerException);
            }
        }

        public int SubscriberCount<T>() where T : struct, IGameEvent
        {
            return _channels.TryGetValue(typeof(T), out var channel) ? ((Channel<T>)channel).Count : 0;
        }

        private Channel<T> GetOrCreateChannel<T>() where T : struct, IGameEvent
        {
            if (!_channels.TryGetValue(typeof(T), out var channel))
            {
                channel = new Channel<T>();
                _channels.Add(typeof(T), channel);
            }

            return (Channel<T>)channel;
        }

        private sealed class Channel<T>
        {
            private readonly List<Subscription<T>> _subscriptions = new List<Subscription<T>>();

            // Cached copy used during dispatch, so handlers may (un)subscribe while we iterate.
            private Subscription<T>[] _snapshot = Array.Empty<Subscription<T>>();
            private bool _snapshotDirty;

            public int Count => _subscriptions.Count;

            public void Add(Subscription<T> subscription)
            {
                _subscriptions.Add(subscription);
                _snapshotDirty = true;
            }

            public void Remove(Subscription<T> subscription)
            {
                if (_subscriptions.Remove(subscription))
                {
                    _snapshotDirty = true;
                }
            }

            public void Dispatch(T gameEvent, Action<Exception> onHandlerException)
            {
                if (_snapshotDirty)
                {
                    _snapshot = _subscriptions.ToArray();
                    _snapshotDirty = false;
                }

                Exception firstError = null;
                var snapshot = _snapshot;
                for (var i = 0; i < snapshot.Length; i++)
                {
                    var subscription = snapshot[i];
                    if (!subscription.IsActive)
                    {
                        continue;
                    }

                    try
                    {
                        subscription.Handler(gameEvent);
                    }
                    catch (Exception exception)
                    {
                        if (onHandlerException != null)
                        {
                            onHandlerException(exception);
                        }
                        else if (firstError == null)
                        {
                            firstError = exception;
                        }
                    }
                }

                if (firstError != null)
                {
                    // Rethrow preserving the original stack trace.
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(firstError).Throw();
                }
            }
        }

        private sealed class Subscription<T> : IDisposable
        {
            private readonly Channel<T> _channel;

            public Subscription(Channel<T> channel, Action<T> handler)
            {
                _channel = channel;
                Handler = handler;
                IsActive = true;
            }

            public Action<T> Handler { get; }

            public bool IsActive { get; private set; }

            public void Dispose()
            {
                if (!IsActive)
                {
                    return;
                }

                IsActive = false;
                _channel.Remove(this);
            }
        }
    }
}
