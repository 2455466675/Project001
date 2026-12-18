using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFramework.Framework.Runtime
{
    public enum UILayer { Background, Normal, Overlay, Popup, Tooltip, Loading, System }

    public sealed class WindowStack
    {
        private sealed class Frame
        {
            public GameObject Panel, Focus;
            public ILifetimeScope Lifetime;
            public CanvasGroup Group;
        }

        public static RectTransform Fill(string name, Transform parent)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private readonly ILifetimeScope owner;
        private readonly Stack<Frame> windows = new Stack<Frame>();
        private readonly RectTransform[] layers = new RectTransform[7];

        public int Count => windows.Count;

        public WindowStack(Canvas root, ILifetimeScope owner)
        {
            this.owner = owner;
            foreach (UILayer layer in Enum.GetValues(typeof(UILayer)))
            {
                layers[(int)layer] = Fill(layer.ToString(), root.transform);
            }
        }

        public ILifetimeScope Open(GameObject panel, UILayer layer = UILayer.Normal, bool modal = false)
        {
            var events = EventSystem.current;
            if (windows.Count > 0)
            {
                var prev = windows.Peek();
                prev.Focus = events ? events.currentSelectedGameObject : null;
                prev.Group.interactable = prev.Group.blocksRaycasts = false;
                if (!modal)
                {
                    prev.Panel.SetActive(false);
                }
            }
            var scope = owner.CreateChild(panel.name);
            var group = panel.GetComponent<CanvasGroup>() ?? panel.AddComponent<CanvasGroup>();
            panel.transform.SetParent(layers[(int)layer],false);
            panel.SetActive(true);
            windows.Push(new Frame { Panel = panel, Group = group, Lifetime = scope });
            scope.Register(() => { if (panel)
            {
                UnityEngine.Object.Destroy(panel);
            } return UniTask.CompletedTask; });
            var first = panel.GetComponentInChildren<Selectable>();
            if (events)
            {
                events.SetSelectedGameObject(first ? first.gameObject : null);
            }
            return scope;
        }

        public async UniTask CloseAsync()
        {
            if (windows.Count == 0)
            {
                return;
            }
            var frame = windows.Pop();
            frame.Panel.SetActive(false);
            if (windows.Count > 0)
            {
                var prev = windows.Peek();
                prev.Panel.SetActive(true);
                prev.Group.interactable = prev.Group.blocksRaycasts = true;
                if (EventSystem.current)
                {
                    EventSystem.current.SetSelectedGameObject(prev.Focus);
                }
            }
            await frame.Lifetime.DisposeAsync();
        }
    }
}
