using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace GameFramework.Framework.Runtime
{
    public sealed class ActionRouter : IDisposable
    {
        private readonly List<Func<string,bool>> handlers = new List<Func<string,bool>>();
        private readonly InputActionMap map;

        public string LastDevice { get; private set; }
        public event Action<string> DeviceChanged;

        public ActionRouter(InputActionMap map)
        {
            this.map = map ?? throw new ArgumentNullException(nameof(map));
            map.actionTriggered += OnAction;
            map.Enable();
        }

        public void Dispose()
        {
            map.actionTriggered -= OnAction;
            map.Disable();
            handlers.Clear();
            map.Dispose();
        }

        public IDisposable Push(Func<string,bool> callback)
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
            Func<string,bool> item = action => callback(action);
            handlers.Add(item);
            return new Subscription(() => handlers.Remove(item));
        }

        public bool Dispatch(string action)
        {
            var stack = handlers.ToArray();
            for (int i = stack.Length - 1; i >= 0; --i)
            {
                if (stack[i](action))
                {
                    return true;
                }
            }
            return false;
        }

        public bool Rebind(string action, int index, string path)
        {
            var target = map.FindAction(action, true);
            if (string.IsNullOrWhiteSpace(path) || index < 0 || index >= target.bindings.Count)
            {
                return false;
            }
            foreach (var other in map.actions)
            {
                for (int i = 0; i < other.bindings.Count; i++)
                {
                    if ((other != target || i != index) && string.Equals(path, other.bindings[i].effectivePath, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }
            target.ApplyBindingOverride(index, path);
            return true;
        }

        public string Export() => map.SaveBindingOverridesAsJson();

        public void Restore(string json) => map.LoadBindingOverridesFromJson(json);

        private void OnAction(InputAction.CallbackContext context)
        {
            if (!context.performed)
            {
                return;
            }
            string device = context.control.device.layout;
            if (LastDevice != device)
            {
                LastDevice = device;
                DeviceChanged?.Invoke(device);
            }
            Dispatch(context.action.name);
        }
    }
}
