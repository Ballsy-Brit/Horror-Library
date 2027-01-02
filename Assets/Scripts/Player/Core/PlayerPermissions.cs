using System;
using System.Collections.Generic;

namespace MyGame.Player
{
    [Flags]
    public enum PlayerCapability
    {
        None = 0,
        Move = 1,
        Look = 2,
        Sprint = 4,
        Crouch = 8,
        Interact = 16,
        Equipment = 32,
        All = Move | Look | Sprint | Crouch | Interact | Equipment
    }

    /// <summary>
    /// Who is currently restricting what. Each system takes its own block and releases only that one,
    /// so dialogue ending can never unlock something a cutscene still needs.
    /// </summary>
    public class PlayerPermissions
    {
        private sealed class Handle : IDisposable
        {
            public PlayerCapability Blocked;
            public string Reason;
            public PlayerPermissions Owner;

            public void Dispose()
            {
                if (Owner == null) return;
                Owner.Remove(this);
                Owner = null;
            }
        }

        private readonly List<Handle> handles = new List<Handle>();
        private PlayerCapability blocked;

        public event Action Changed;

        public bool Can(PlayerCapability capability) => (blocked & capability) == 0;

        /// <summary>Blocks until the returned object is disposed.</summary>
        public IDisposable Block(PlayerCapability capabilities, string reason)
        {
            var handle = new Handle { Blocked = capabilities, Reason = reason, Owner = this };
            handles.Add(handle);
            Recalculate();
            return handle;
        }

        /// <summary>For debugging: every active block.</summary>
        public IEnumerable<string> Describe()
        {
            foreach (Handle h in handles) yield return $"{h.Reason}: {h.Blocked}";
        }

        private void Remove(Handle handle)
        {
            handles.Remove(handle);
            Recalculate();
        }

        private void Recalculate()
        {
            blocked = PlayerCapability.None;
            foreach (Handle h in handles) blocked |= h.Blocked;
            Changed?.Invoke();
        }
    }
}
