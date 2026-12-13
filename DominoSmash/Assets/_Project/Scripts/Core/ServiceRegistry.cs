using System;
using System.Collections.Generic;

namespace DominoSmash.Core
{
    /// <summary>
    /// Explicit service container populated by the composition root (GameApp).
    /// Systems receive their dependencies through constructors or Init methods; the registry is
    /// only consulted at composition time, never from gameplay hot paths.
    /// </summary>
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            _services[typeof(T)] = service;
        }

        public T Get<T>() where T : class
        {
            if (_services.TryGetValue(typeof(T), out object service)) return (T)service;
            throw new InvalidOperationException("Service not registered: " + typeof(T).Name);
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out object found))
            {
                service = (T)found;
                return true;
            }

            service = null;
            return false;
        }

        public void DisposeAll()
        {
            foreach (object service in _services.Values)
            {
                if (service is IDisposable disposable)
                {
                    try
                    {
                        disposable.Dispose();
                    }
                    catch (Exception e)
                    {
                        Log.Exception("Services", e);
                    }
                }
            }

            _services.Clear();
        }
    }
}
