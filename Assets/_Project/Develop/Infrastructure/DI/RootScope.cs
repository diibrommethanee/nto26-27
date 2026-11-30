using System;
using System.Collections.Generic;
using _Project.Develop.Data.Settings;
using _Project.Develop.Gameplay.Audio;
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
        private IObjectResolver _resolver;

        protected override void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            base.Awake();
            var bootstrap = SceneManager.GetSceneByName("Bootstrap");
            ActivatePauseMenu(bootstrap);
            InjectAudioChannels(bootstrap);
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
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene.name == "Bootstrap")
                _injectedAudioChannels.Clear();
        }

        private void InjectAudioChannels(Scene scene)
        {
            if (_resolver == null || !scene.IsValid() || !scene.isLoaded || scene.name != "Bootstrap")
                return;

            foreach (var root in scene.GetRootGameObjects())
            foreach (var channel in root.GetComponentsInChildren<AudioSettingsChannel>(true))
            {
                if (_injectedAudioChannels.Add(channel))
                    _resolver.InjectGameObject(channel.gameObject);
            }
        }

        private void ActivatePauseMenu(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.name != "Bootstrap")
                return;

            foreach (var root in scene.GetRootGameObjects())
            foreach (var view in root.GetComponentsInChildren<PauseMenuView>(true))
            {
                if (PauseMenuView.Instance != null && view != PauseMenuView.Instance)
                {
                    Destroy(view.gameObject);
                    continue;
                }

                view.gameObject.SetActive(true);

                if (_resolver != null && view == PauseMenuView.Instance && _injectedPauseMenus.Add(view))
                    _resolver.InjectGameObject(view.gameObject);
            }
        }
    }
}