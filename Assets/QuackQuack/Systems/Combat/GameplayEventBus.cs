using System;
using QuackQuack.Core.Combat;

namespace QuackQuack.Systems.Combat
{
    // Events describe accepted changes. Subscribers receive values, never mutable rule state.
    public sealed class GameplayEventBus
    {
        public event Action<CombatEvent> Combat;
        public event Action<PresentationEvent> Presentation;
        private int guards;
        public void Publish(CombatEvent value) { CheckPublication(); Combat?.Invoke(value); }
        public void Publish(PresentationEvent value) { CheckPublication(); Presentation?.Invoke(value); }
        public IDisposable PreventPublication() { guards++; return new Guard(this); }
        private void CheckPublication() { if(guards!=0) throw new InvalidOperationException("Snapshot callbacks cannot publish gameplay events."); }
        private sealed class Guard : IDisposable
        {
            private GameplayEventBus owner;
            public Guard(GameplayEventBus owner) { this.owner=owner; }
            public void Dispose() { if(owner==null)return; owner.guards--; owner=null; }
        }
        public void Clear() { Combat = null; Presentation = null; }
    }
}
