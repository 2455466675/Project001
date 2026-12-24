using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    public class FrameworkRunner : MonoBehaviour
    {
        public FrameworkOptions options;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly UniTaskCompletionSource initialized = new UniTaskCompletionSource();
        private UniTaskCompletionSource shutdown;
        private bool started;
        private bool ownsOptions;
#if !UNITY_EDITOR
        private bool quitReady;
        private bool quitHookRegistered;
#endif

        public FrameworkBootstrap App { get; private set; }
        public bool Ready { get; private set; }
        protected bool IsApplicationStopping { get; private set; }
        protected string Stage { get; set; }

        protected virtual void Start()
        {
#if !UNITY_EDITOR
            if (!quitHookRegistered)
            {
                Application.wantsToQuit += OnWantsToQuit;
                quitHookRegistered = true;
            }
#endif
            Boot().Forget();
        }

        protected virtual void Update()
        {
            if (Ready)
            {
                App.Tick(Time.deltaTime, Time.unscaledDeltaTime);
            }
        }

        protected virtual void FixedUpdate()
        {
            if (Ready)
            {
                App.TickFixed(Time.fixedDeltaTime);
            }
        }

        protected virtual void LateUpdate()
        {
            if (Ready)
            {
                App.TickLate();
            }
        }

        protected virtual void OnApplicationQuit()
        {
            IsApplicationStopping = true;
            ShutdownAsync().Forget();
        }

        protected virtual void OnDestroy()
        {
#if !UNITY_EDITOR
            if (quitHookRegistered)
            {
                Application.wantsToQuit -= OnWantsToQuit;
                quitHookRegistered = false;
            }
#endif
            if (shutdown == null)
            {
                IsApplicationStopping = true;
                ShutdownAsync().Forget();
            }
        }

#if !UNITY_EDITOR
        private bool OnWantsToQuit()
        {
            if (quitReady)
            {
                return true;
            }
            FinishQuitAsync().Forget();
            return false;
        }

        private async UniTaskVoid FinishQuitAsync()
        {
            IsApplicationStopping = true;
            try
            {
                await ShutdownAsync();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            quitReady = true;
            // 当前帧正处于 wantsToQuit 的否决栈中；让否决先返回，再在下一帧重新发起退出。
            await UniTask.Yield(PlayerLoopTiming.Update);
            Application.Quit();
        }
#endif

        private async UniTask Boot()
        {
            if (started || shutdown != null)
            {
                return;
            }
            started = true;
            DontDestroyOnLoad(gameObject);
            Stage = "创建宿主";
            Debug.Log("[Framework] [启动] " + GetType().Name);
            var token = lifetime.Token;
            try
            {
                if (!options)
                {
                    options = ScriptableObject.CreateInstance<FrameworkOptions>();
                    ownsOptions = true;
                }
                App = await Compose(token);

                Stage = "应用服务";
                await App.StartAsync(token);
                token.ThrowIfCancellationRequested();
                App.Logger.Info("[基础服务] 框架服务已就绪");

                Stage = "项目服务";
                await App.StartProjectAsync(token);
                token.ThrowIfCancellationRequested();
                App.Logger.Info("[基础服务] 项目服务已就绪");

                Stage = "内容准备";
                await App.PrepareContentAsync(token);
                token.ThrowIfCancellationRequested();
                App.Logger.Info("[基础服务] 内容阶段完成");

                Stage = "游戏流程";
                await Open(token);
                token.ThrowIfCancellationRequested();

                Ready = true;
                App.Logger.Info("[运行] Framework ready，开始帧驱动");

                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-frameworkSmoke") >= 0)
                {
                    Smoke(token).Forget();
                }
            }
            catch (Exception e)
            {
                bool cancelled = e is OperationCanceledException && token.IsCancellationRequested;
                if (cancelled)
                {
                    Debug.Log($"[Framework] [取消] {Stage}");
                }
                else
                {
                    Debug.LogException(new InvalidOperationException($"[Framework] [启动失败] {Stage}", e));
                }
                initialized.TrySetResult();
                await ShutdownAsync();
                if (!cancelled && Application.isBatchMode)
                {
                    Application.Quit(1);
                }
            }
            finally { initialized.TrySetResult(); }
        }

        private async UniTask StopCore()
        {
            Ready = false;
            var errors = new System.Collections.Generic.List<Exception>();
            try { lifetime.Cancel(); } catch (Exception e) { errors.Add(e); }
            if (started)
            {
                await initialized.Task;
            }
            if (App != null)
            {
                if (App.Scope.IsStarted)
                {
                    App.Logger.Info("[退出] 停止游戏流程，逆序释放服务");
                }
                try { await App.StopAsync(); } catch (Exception e) { errors.Add(e); }
            }
            lifetime.Dispose();
            if (ownsOptions && options)
            {
                Destroy(options);
            }
            if (errors.Count > 0)
            {
                shutdown.TrySetException(new AggregateException(errors));
            }
            else
            {
                if (started)
                {
                    Debug.Log("[Framework] [退出] 框架已停止");
                }
                shutdown.TrySetResult();
            }
        }

        public UniTask ShutdownAsync()
        {
            if (shutdown == null)
            {
                shutdown = new UniTaskCompletionSource();
                StopCore().Forget();
            }
            return shutdown.Task;
        }

        protected virtual UniTask<FrameworkBootstrap> Compose(CancellationToken token)
        {
            return UniTask.FromResult(new FrameworkBootstrap(options));
        }

        protected virtual UniTask Open(CancellationToken token)
        {
            if (App.CodeLoader == null)
            {
                App.Logger.Info("[游戏流程] 本地空流程已启动");
                return UniTask.CompletedTask;
            }

            return OpenFlowAsync(token);
        }

        private async UniTask OpenFlowAsync(CancellationToken token)
        {
            Stage = "加载代码入口";
            IGameFlowFactory factory = await App.CodeLoader.LoadAsync<IGameFlowFactory>(token);
            token.ThrowIfCancellationRequested();
            if (factory == null)
            {
                throw new InvalidOperationException("Code loader returned no game flow factory.");
            }
            Stage = "启动游戏流程";
            await App.StartFlowAsync(factory, token);
        }

        protected virtual async UniTask Smoke(CancellationToken token)
        {
            try
            {
                await ShutdownAsync();
                Debug.Log("Framework smoke passed");
                Application.Quit(0);
            }
            catch (Exception e) { Debug.LogException(e); Application.Quit(1); }
        }

    }
}
