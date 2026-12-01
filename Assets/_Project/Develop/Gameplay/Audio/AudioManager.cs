using System.Collections.Generic;
using UnityEngine;

namespace _Project.Develop.Gameplay.Audio
{
    public class AudioManager : MonoBehaviour
    {
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource musicSource;

        private readonly HashSet<AudioClip> _playedThisFrame = new();
        private int _soundFrame = -1;

        public void PlaySFX(AudioClip clip)
        {
            if (clip == null)
                return;

            if (_soundFrame != Time.frameCount)
            {
                _soundFrame = Time.frameCount;
                _playedThisFrame.Clear();
            }

            if (_playedThisFrame.Add(clip))
                sfxSource.PlayOneShot(clip);
        }

        public void PlaySFXAt(AudioClip clip, Vector3 position)
        {
            if (clip == null)
                return;

            AudioSource.PlayClipAtPoint(clip, position);
        }

        public void PlayMusic(AudioClip clip)
        {
            if (clip == null)
                return;

            musicSource.clip = clip;
            musicSource.loop = true;
            musicSource.Play();
        }

        public void StopMusic()
        {
            musicSource.Stop();
        }
    }
}