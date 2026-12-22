using System.Collections.Generic;
using UnityEngine;

namespace RiftSurvivors.UI
{
    /// <summary>
    /// Single authority for mutually exclusive modals (offer, shop, pause, game over, victory)
    /// and cursor lock. Screens register once; opening pushes them on the stack, and
    /// <see cref="ResetAll"/> guarantees no stale modal or unlocked cursor survives a
    /// quit-to-menu, game over or stage change.
    /// </summary>
    public sealed class UiScreenStack
    {
        readonly Dictionary<string, GameObject> _screens = new Dictionary<string, GameObject>();
        readonly Dictionary<string, bool> _modal = new Dictionary<string, bool>();
        readonly List<string> _stack = new List<string>();

        CursorLockMode _savedLock;
        bool _savedVisible;
        bool _savedValid;

        /// <summary>True while at least one modal is open.</summary>
        public bool AnyOpen => _stack.Count > 0;

        /// <summary>Id of the modal on top, or null.</summary>
        public string Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        /// <summary>Registers a screen root and hides it until opened. Non-modal overlays keep the cursor as-is.</summary>
        public void Register(string id, GameObject root, bool modal = true)
        {
            if (string.IsNullOrEmpty(id) || root == null) return;
            _screens[id] = root;
            _modal[id] = modal;
            root.SetActive(false);
        }

        public bool IsOpen(string id) => id != null && _stack.Contains(id);

        /// <summary>Shows a screen and puts it on top of the stack.</summary>
        public void Open(string id)
        {
            if (id == null || !_screens.TryGetValue(id, out GameObject root) || root == null) return;
            _stack.Remove(id);
            _stack.Add(id);
            root.SetActive(true);
            ApplyCursor();
        }

        /// <summary>Hides a screen wherever it sits in the stack.</summary>
        public void Close(string id)
        {
            if (id != null && _screens.TryGetValue(id, out GameObject root) && root != null)
                root.SetActive(false);
            _stack.Remove(id);
            ApplyCursor();
        }

        public void CloseTop()
        {
            if (_stack.Count == 0) return;
            Close(_stack[_stack.Count - 1]);
        }

        /// <summary>Hides every screen except the ones named, keeping only those on the stack.</summary>
        public void CloseAllExcept(params string[] keep)
        {
            for (int i = _stack.Count - 1; i >= 0; i--)
            {
                string id = _stack[i];
                bool kept = keep != null && System.Array.IndexOf(keep, id) >= 0;
                if (!kept) Close(id);
            }
        }

        /// <summary>Hides everything, clears the stack and restores the cursor exactly once.</summary>
        public void ResetAll()
        {
            foreach (KeyValuePair<string, GameObject> pair in _screens)
            {
                if (pair.Value != null) pair.Value.SetActive(false);
            }
            _stack.Clear();
            ApplyCursor();
        }

        void ApplyCursor()
        {
            bool open = false;
            for (int i = 0; i < _stack.Count && !open; i++)
            {
                open = !_modal.TryGetValue(_stack[i], out bool modal) || modal;
            }

            if (open)
            {
                if (!_savedValid)
                {
                    _savedLock = Cursor.lockState;
                    _savedVisible = Cursor.visible;
                    _savedValid = true;
                }
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            else if (_savedValid)
            {
                Cursor.visible = _savedVisible;
                Cursor.lockState = _savedLock;
                _savedValid = false;
            }
        }
    }
}
