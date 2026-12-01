using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace _Project.Develop.UI
{
    public class SplashScreen : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject mainMenu;
        [SerializeField] private List<CanvasGroup> elements = new();

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.5f;
        [SerializeField, Min(0f)] private float displayDuration = 1.5f;

        private void Awake()
        {
            if (mainMenu == null)
                throw new InvalidOperationException(
                    $"MainMenu is not assigned on {name}.");

            DontDestroyOnLoad(transform.root.gameObject);

            mainMenu.SetActive(false);

            for (int i = 0; i < elements.Count; i++)
            {
                if (elements[i] == null)
                    throw new InvalidOperationException(
                        $"Element at index {i} is not assigned on {name}.");

                elements[i].alpha = 0f;
                elements[i].interactable = false;
                elements[i].blocksRaycasts = false;
            }
        }

        private void Start()
        {
            if (elements.Count == 0)
            {
                FinishSplashScreen();
                return;
            }

            var sequence = Sequence.Create(useUnscaledTime: true);

            foreach (var element in elements)
            {
                sequence.Chain(
                    Tween.Alpha(element, 1f, fadeDuration, Ease.OutQuad));

                sequence.ChainDelay(displayDuration);

                sequence.Chain(
                    Tween.Alpha(element, 0f, fadeDuration, Ease.InQuad));
            }

            sequence.ChainCallback(FinishSplashScreen);
        }

        private void FinishSplashScreen()
        {
            mainMenu.SetActive(true);
            gameObject.SetActive(false);
        }
    }
}