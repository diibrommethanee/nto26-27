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
        private readonly HashSet<AudioSettingsChannel> _injectedAudioChannels = new();
        private readonly HashSet<PauseMenuView> _injectedPauseMenus = new();
        private readonly HashSet<UIButtonSound> _injectedButtonSounds = new();
        private IObjectResolver _resolver;

        protected override void Awake()
        {
            DontDestroyOnLoad(gameObject);

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            base.Awake();

            InjectRootAudioChannels();

            var bootstrap = SceneManager.GetSceneByName("Bootstrap");
            ActivatePauseMenu(bootstrap);
            InjectAudioChannels(bootstrap);
            InjectButtonSounds();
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
            
            builder.RegisterComponentInHierarchy<AudioManager>();

            builder.Register<AudioService>(Lifetime.Singleton)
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
            InjectAudioChannels(scene);
            InjectButtonSounds();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            _injectedAudioChannels.RemoveWhere(channel =>
                channel == null || channel.gameObject.scene == scene);

            if (scene.name == "Bootstrap")
                _injectedPauseMenus.Clear();
            
            _injectedButtonSounds.RemoveWhere(button =>
                button == null || button.gameObject.scene == scene);
        }
        
        private void InjectButtonSounds()
        {
            if (_resolver == null)
            {
                return;
            }

            var buttonSounds = FindObjectsByType<UIButtonSound>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            

            foreach (var buttonSound in buttonSounds)
            {
                if (!_injectedButtonSounds.Add(buttonSound))
                    continue;

                _resolver.Inject(buttonSound);
            }
        }

        private void InjectAudioChannels(Scene scene)
        {
            if (_resolver == null || !scene.IsValid() || !scene.isLoaded)
                return;

            foreach (var root in scene.GetRootGameObjects())
            foreach (var channel in root.GetComponentsInChildren<AudioSettingsChannel>(true))
            {
                if (_injectedAudioChannels.Add(channel))
                    _resolver.Inject(channel);
            }
        }
        
        private void InjectRootAudioChannels()
        {
            if (_resolver == null)
                return;

            foreach (var channel in GetComponentsInChildren<AudioSettingsChannel>(true))
            {
                if (_injectedAudioChannels.Add(channel))
                    _resolver.Inject(channel);
            }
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