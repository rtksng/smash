using System;
using System.Collections.Generic;

namespace DominoSmash.Core
{
    /// <summary>
    /// Typed publish/subscribe bus for decoupled communication between systems.
    /// Events are structs, so publishing allocates nothing. Handlers may unsubscribe while an event is dispatched.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, IHandlerList> _lists = new Dictionary<Type, IHandlerList>();

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            HandlerList<T> list = GetList<T>(true);
            list.Add(handler);
            return new Subscription<T>(list, handler);
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            HandlerList<T> list = GetList<T>(false);
            list?.Remove(handler);
        }

        public void Publish<T>(T evt) where T : struct
        {
            HandlerList<T> list = GetList<T>(false);
            list?.Invoke(evt);
        }

        public void Clear()
        {
            _lists.Clear();
        }

        private HandlerList<T> GetList<T>(bool create) where T : struct
        {
            if (_lists.TryGetValue(typeof(T), out IHandlerList existing))
            {
                return (HandlerList<T>)existing;
            }

            if (!create) return null;
            var list = new HandlerList<T>();
            _lists.Add(typeof(T), list);
            return list;
        }

        private interface IHandlerList
        {
        }

        private sealed class HandlerList<T> : IHandlerList where T : struct
        {
            private readonly List<Action<T>> _handlers = new List<Action<T>>(4);
            private Action<T>[] _snapshot = Array.Empty<Action<T>>();
            private bool _dirty;

            public void Add(Action<T> handler)
            {
                _handlers.Add(handler);
                _dirty = true;
            }

            public void Remove(Action<T> handler)
            {
                if (_handlers.Remove(handler)) _dirty = true;
            }

            public void Invoke(T evt)
            {
                if (_dirty)
                {
                    _snapshot = _handlers.ToArray();
                    _dirty = false;
                }

                Action<T>[] handlers = _snapshot;
                for (int i = 0; i < handlers.Length; i++)
                {
                    try
                    {
                        handlers[i](evt);
                    }
                    catch (Exception e)
                    {
                        Log.Exception("EventBus", e);
                    }
                }
            }
        }

        private sealed class Subscription<T> : IDisposable where T : struct
        {
            private HandlerList<T> _list;
            private Action<T> _handler;

            public Subscription(HandlerList<T> list, Action<T> handler)
            {
                _list = list;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_list == null) return;
                _list.Remove(_handler);
                _list = null;
                _handler = null;
            }
        }
    }

    /// <summary>Collects subscriptions so a component can release all of them at once.</summary>
    public sealed class SubscriptionBag : IDisposable
    {
        private readonly List<IDisposable> _items = new List<IDisposable>();

        public void Add(IDisposable subscription)
        {
            if (subscription != null) _items.Add(subscription);
        }

        public void Dispose()
        {
            for (int i = _items.Count - 1; i >= 0; i--) _items[i].Dispose();
            _items.Clear();
        }
    }
}
