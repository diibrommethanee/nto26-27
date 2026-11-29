using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace _Project.Develop.Infrastructure.EntryPoints
{
    public sealed class BootstrapEntryPoint : IStartable, System.IDisposable
    {
        private bool _loadingGame;

        public void Start()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            LoadGameForBootstrap();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            if (scene.name == "Bootstrap")
                LoadGameForBootstrap();
        }

        private void LoadGameForBootstrap()
        {
            if (_loadingGame || SceneManager.GetSceneByName("Game").isLoaded
                || SceneManager.GetActiveScene().name != "Bootstrap")
                return;

            Time.timeScale = 0f;
            var loading = SceneManager.LoadSceneAsync("Game");
            if (loading == null)
            {
                Debug.LogError("Could not preload the Game scene. Make sure it is included in Build Settings.");
                return;
            }

            _loadingGame = true;
            loading.completed += _ => _loadingGame = false;
        }

        public void Dispose() => SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}
