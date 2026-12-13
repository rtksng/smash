using System;
using System.Collections.Generic;

namespace DominoSmash.Core
{
    /// <summary>
    /// Small explicit state machine keyed by an enum. States are configured with enter/tick/exit callbacks,
    /// transitions are logged, and re-entrant transitions requested during Enter/Exit are queued.
    /// </summary>
    public sealed class StateMachine<TState> where TState : struct, Enum
    {
        private sealed class StateCallbacks
        {
            public Action Enter;
            public Action<float> Tick;
            public Action Exit;
        }

        private readonly Dictionary<TState, StateCallbacks> _states = new Dictionary<TState, StateCallbacks>();
        private readonly string _name;
        private bool _transitioning;
        private bool _hasPending;
        private TState _pending;

        public StateMachine(string name, TState initial)
        {
            _name = name;
            Current = initial;
        }

        public TState Current { get; private set; }
        public TState Previous { get; private set; }
        public float TimeInState { get; private set; }

        public event Action<TState, TState> Changed;

        public StateMachine<TState> Configure(TState state, Action enter = null, Action<float> tick = null, Action exit = null)
        {
            _states[state] = new StateCallbacks { Enter = enter, Tick = tick, Exit = exit };
            return this;
        }

        public bool Is(TState state)
        {
            return EqualityComparer<TState>.Default.Equals(Current, state);
        }

        public void Go(TState next)
        {
            if (_transitioning)
            {
                _pending = next;
                _hasPending = true;
                return;
            }

            _transitioning = true;
            TState from = Current;
            if (_states.TryGetValue(from, out StateCallbacks fromCallbacks)) fromCallbacks.Exit?.Invoke();

            Previous = from;
            Current = next;
            TimeInState = 0f;
            Log.Verbose(_name, from + " -> " + next);
            if (_states.TryGetValue(next, out StateCallbacks toCallbacks)) toCallbacks.Enter?.Invoke();
            _transitioning = false;
            Changed?.Invoke(from, next);

            if (_hasPending)
            {
                _hasPending = false;
                Go(_pending);
            }
        }

        public void Tick(float deltaTime)
        {
            TimeInState += deltaTime;
            if (_states.TryGetValue(Current, out StateCallbacks callbacks)) callbacks.Tick?.Invoke(deltaTime);
        }
    }
}
