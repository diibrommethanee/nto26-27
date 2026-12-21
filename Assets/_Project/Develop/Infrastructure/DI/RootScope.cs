using System;
using System.Collections.Generic;
using _Project.Develop.Data.Settings;
using _Project.Develop.Gameplay.Audio;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Infrastructure.EntryPoints;
using _Project.Develop.Infrastructure.Settings;
using _Project.Develop.UI;
using MessagePipe;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace _Project.Develop.Infrastructure.DI
{
    public class RootScope : LifetimeScope
    {
        [SerializeField] private GameSettingsDefaults gameSettingsDefaults;
        private readonly HashSet<PauseMenuView> _injectedPauseMenus = new();
        private IObjectResolver _resolver;

        protected override void Awake()
        {
            DontDestroyOnLoad(gameObject);

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            base.Awake();

            var bootstrap = SceneManager.GetSceneByName("Bootstrap");
            ActivatePauseMenu(bootstrap);
        }

        protected override void Configure(IContainerBuilder builder)
        {
            if (gameSettingsDefaults == null)
                throw new InvalidOperationException("Assign GameSettingsDefaults to the RootScope prefab.");

            builder.RegisterMessagePipe();
            builder.RegisterInstance(gameSettingsDefaults);
            builder.Register<GameSettingsService>(Lifetime.Singleton).As<IGameSettings>();
            builder.RegisterBuildCallback(container => _resolver = container);
            builder.RegisterEntryPoint<BootstrapEntryPoint>();
            builder.RegisterEntryPoint<GamepadPointer>();
            
            builder.RegisterComponentInHierarchy<AudioService>()
                .As<IAudioService>();
        }

        protected override void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            base.OnDestroy();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            ActivatePauseMenu(scene);
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene.name == "Bootstrap")
                _injectedPauseMenus.Clear();
        }
        
        private void ActivatePauseMenu(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.name != "Bootstrap")
                return;

            foreach (var view in UnityEngine.Object.FindObjectsByType<PauseMenuView>(FindObjectsInactive.Include))
            {
                var viewScene = view.gameObject.scene;
                if (viewScene.name != scene.name && viewScene.name != "DontDestroyOnLoad")
                    continue;

                if (_resolver != null && _injectedPauseMenus.Add(view))
                    _resolver.InjectGameObject(view.gameObject);

                view.gameObject.SetActive(true);
            }
        }
    }
}
