using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameFramework.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameFramework.Framework.Runtime
{
    // A small composition example. Application screens can replace this runner.
    public class StandardRunner : FrameworkRunner
    {
        private WindowStack windows;
        private LocalScenes scenes;
        private IFrameworkAudio audioService;
        private SettingsService settings;
        private ActionRouter input;
        private Localization strings;
        private ISceneHandle sample;
        private Font font;
        private bool busy;
        private Text status;
        private readonly Color ink = new Color32(231,239,250,255);
        private readonly Color accent = new Color32(111,229,195,255);

        protected override async UniTask Open(CancellationToken token)
        {
            // 示例 Runner 尚未走项目入口，场景服务由它自己持有，释放仍交给应用作用域。
            scenes = new LocalScenes();
            App.Scope.RegisterCleanup(scenes.DisposeAsync);
            var canvas = new GameObject("Desktop", typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform,false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,800);
            scaler.matchWidthOrHeight = 1;
            var events = new GameObject("Events",typeof(EventSystem),typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform,false);
            windows = new WindowStack(canvas.GetComponent<Canvas>(),App.Scope.Resources);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var map = new InputActionMap("Framework");
            var pause = map.AddAction("Menu",InputActionType.Button,"<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");
            map.AddAction("Back",InputActionType.Button,"<Gamepad>/buttonEast");
            input = App.Scope.Track(new ActionRouter(map));
            var catalog = await new ConfigStore(App.Assets,App.Json).ReadAsync<Catalog>(options.catalogAddress,
                data => data.entries != null && data.entries.Length > 0,token);
            strings = new Localization(catalog);
            // 示例 Runner 尚未走项目入口，音频服务由它直接创建并交给应用作用域释放。
            var audio = new FrameworkAudioService();
            audioService = audio;
            App.Scope.RegisterCleanup(audio.DisposeAsync);
            var defaults = PCSettings.Defaults();
            defaults.language = options.initialLanguage;
            settings = App.Scope.Track(new SettingsService(App.Storage,App.Json,App.Real,defaults,Display));
            settings.Reverted += () => Back().Forget();
            Home();
        }

        protected override async UniTask Smoke(CancellationToken token)
        {
            try
            {
                await Enter();
                Pause();
                input.Dispatch("Menu");
                if (App.Game.Clock.Paused)
                {
                    throw new InvalidOperationException("Sample flow failed");
                }
                await Leave();
                if (windows.Count != 1)
                {
                    throw new InvalidOperationException("Navigation leak");
                }
                await ShutdownAsync();
                Debug.Log("Framework smoke passed");
                Application.Quit();
            }
            catch (Exception e) { Debug.LogException(e); Application.Quit(1); }
        }

        private void Display(PCSettings config)
        {
            strings.Language.Value = config.language;
            audioService.Volume = config.volume;
            input.Rebind("Menu",0,config.pauseKey);
            if (Screen.width != config.width || Screen.height != config.height || Screen.fullScreenMode != config.mode)
            {
                Screen.SetResolution(config.width,config.height,config.mode);
            }
        }

        private Transform Page(string title)
        {
            var panel = WindowStack.Fill(title,transform);
            panel.gameObject.AddComponent<Image>().color = new Color32(15,25,38,255);
            var body = WindowStack.Fill("Column",panel);
            body.anchorMin = body.anchorMax = new Vector2(.5f,.5f);
            body.sizeDelta = new Vector2(470,720);
            var layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 10;
            Label(body,"STUDIO     /     PC",17,accent,32);
            Label(body,strings.Text(title),42,ink,84);
            return body;
        }

        private Text Label(Transform parent,string text,int size,Color color,float height)
        {
            var rect = WindowStack.Fill("Label",parent);
            var label = rect.gameObject.AddComponent<Text>();
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            label.font = strings.Font ?? font;
            label.text = text;
            label.color = color;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private Text ButtonRow(Transform parent,string key,Action clicked)
        {
            var rect = WindowStack.Fill(key,parent);
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            var tint = button.colors;
            tint.normalColor = new Color32(32,51,73,255);
            tint.selectedColor = tint.highlightedColor = new Color32(31,109,104,255);
            tint.pressedColor = new Color32(25,77,73,255);
            button.colors = tint;
            button.onClick.AddListener(() => { if (!busy)
            {
                clicked();
            } });
            return Label(rect,strings.Text(key),22,ink,56);
        }

        private void Present(Transform body,Action back)
        {
            var scope = windows.Open(body.parent.gameObject);
            scope.Track(input.Push(action =>
            {
                if (!busy && (action == "Back" || action == "Menu"))
                {
                    back?.Invoke();
                }
                return true;
            }));
        }

        private void Home()
        {
            var page = Page("home");
            ButtonRow(page,"start",() => Enter().Forget());
            ButtonRow(page,"options",Options);
            ButtonRow(page,"quit",() => Exit().Forget());
            status = Label(page,"",17,accent,44);
            Present(page,null);
        }

        private async UniTask Enter()
        {
            if (busy)
            {
                return;
            }
            busy = true;
            try
            {
                status.text = strings.Text("loading");
                sample = await scenes.LoadAsync(options.sampleScene,LoadSceneMode.Additive);
                if (App.Scope.Resources.IsDisposed) { await sample.UnloadAsync(); return; }
                var page = Page("sample");
                ButtonRow(page,"pause",Pause);
                ButtonRow(page,"home",() => Leave().Forget());
                status.text = "";
                status = Label(page,"",19,accent,48);
                Present(page,Pause);
            }
            catch (Exception e) { status.text = e.Message; throw; }
            finally { busy = false; }
        }

        private async UniTask Leave()
        {
            if (busy)
            {
                return;
            }
            busy = true;
            try
            {
                await sample.UnloadAsync();
                sample = null;
                await windows.CloseAsync();
                await RebuildHome();
            }
            finally { busy = false; }
        }

        private void Pause()
        {
            App.Game.Clock.Paused = true;
            var page = Page("pause");
            void Resume() { App.Game.Clock.Paused = false; windows.CloseAsync().Forget(); }
            ButtonRow(page,"resume",Resume);
            Present(page,Resume);
        }

        private void Options()
        {
            var page = Page("options");
            var draft = settings.Current;
            Text volume = null, mode = null, size = null, language = null, key = null;
            void Refresh()
            {
                volume.text = strings.Text("volume") + "   " + Mathf.RoundToInt(draft.volume * 100) + "%";
                mode.text = draft.mode.ToString();
                size.text = draft.width + " × " + draft.height;
                language.text = strings.Text("language") + "   " + draft.language.ToUpperInvariant();
                key.text = strings.Text("pause") + "   " + draft.pauseKey.Substring(draft.pauseKey.LastIndexOf('/')+1);
            }
            volume = ButtonRow(page,"volume",() => { draft.volume = draft.volume >= 1 ? 0 : Mathf.Min(1,draft.volume+.1f); Refresh(); });
            mode = ButtonRow(page,"mode",() => { draft.mode = draft.mode == FullScreenMode.Windowed ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed; Refresh(); });
            size = ButtonRow(page,"resolution",() => { draft.width = draft.width == 1280 ? 1920 : 1280; draft.height = draft.width == 1280 ? 720 : 1080; Refresh(); });
            language = ButtonRow(page,"language",() => { draft.language = draft.language == "en" ? "es" : "en"; Refresh(); });
            key = ButtonRow(page,"pause",() => { draft.pauseKey = draft.pauseKey == "<Keyboard>/escape" ? "<Keyboard>/p" : "<Keyboard>/escape"; Refresh(); });
            ButtonRow(page,"defaults",() => { draft = PCSettings.Defaults(); Refresh(); });
            ButtonRow(page,"apply",() =>
            {
                if (settings.Pending) { Commit().Forget(); return; }
                settings.Preview(draft);
                if (settings.Pending)
                {
                    status.text = strings.Text("confirm");
                }
                else
                {
                    Commit().Forget();
                }
            });
            ButtonRow(page,"back",() => Back().Forget());
            status = Label(page,"",16,accent,35);
            Refresh();
            Present(page,() => Back().Forget());
        }

        private async UniTask Commit()
        {
            settings.Apply();
            await windows.CloseAsync();
            await RebuildHome();
        }

        private async UniTask Back()
        {
            settings.Cancel();
            await windows.CloseAsync();
            await RebuildHome();
        }

        private async UniTask RebuildHome()
        {
            await windows.CloseAsync();
            Home();
        }

        private async UniTask Exit()
        {
            busy = true;
            await ShutdownAsync();
            Application.Quit();
        }
    }
}
