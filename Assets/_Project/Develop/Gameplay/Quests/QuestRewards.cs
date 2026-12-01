using UnityEngine;
using _Project.Develop.Gameplay.Npc;
using _Project.Develop.Data.Questing.Rewards;

namespace _Project.Develop.Gameplay.Quests
{
    [System.Serializable]
    public class CarriageRegion
    {
        public UnlockTarget target;
        public UnityEngine.SpriteRenderer exterior;
        [System.NonSerialized] public SpriteRenderer veil;
        [System.NonSerialized] public float density;
    }

    public class Progression : _Project.Develop.Data.ISavable, _Project.Develop.Data.IAfterRestore, System.IDisposable
    {
        private readonly System.Action<UnlockTarget> _opened;
        private readonly CarriageRegion[] _regions;
        private Material _mist;
        private Sprite _quad;

        public Progression(System.Action<UnlockTarget> opened, CarriageRegion[] regions)
        {
            _opened = opened;
            _regions = regions;
            if (regions.Length == 0) return;
            _mist = new Material(Resources.Load<Shader>("CarriageVeil"));
            var white = Texture2D.whiteTexture;
            _quad = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                Vector2.one * .5f, white.width, 0, SpriteMeshType.FullRect);
            foreach (var region in regions)
            {
                var source = region.exterior;
                var veil = new GameObject("Locked carriage mist", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                veil.gameObject.layer = source.gameObject.layer;
                veil.transform.SetParent(source.transform, false);
                veil.transform.localPosition = source.localBounds.center;
                var size = source.localBounds.size;
                veil.transform.localScale = new Vector3(size.x, size.y, 1f);
                veil.sprite = _quad;
                veil.sharedMaterial = _mist;
                veil.sortingLayerName = "Foreground";
                veil.sortingOrder = 30000;
                region.veil = veil;
            }
        }

        public bool Accessible(float from, float to)
        {
            foreach (var region in _regions)
            {
                if (IsOpen(region.target)) continue;
                var bounds = region.exterior.bounds;
                if (UnityEngine.Mathf.Max(from, to) > bounds.min.x + .1f &&
                    UnityEngine.Mathf.Min(from, to) < bounds.max.x - .1f) return false;
            }
            return true;
        }

        public void UpdateCarriages(float step)
        {
            foreach (var region in _regions)
            {
                region.density = Mathf.Lerp(region.density, IsOpen(region.target) ? 0f : 1f, step);
                region.veil.enabled = region.density > .002f;
                region.veil.color = new Color(1f, 1f, 1f, region.density);
            }
        }
        public void Dispose()
        {
            foreach (var region in _regions)
                if (region.veil) Object.Destroy(region.veil.gameObject);
            if (_mist) Object.Destroy(_mist);
            if (_quad) Object.Destroy(_quad);
        }

        [_Project.Develop.Data.Save] private System.Collections.Generic.HashSet<UnlockTarget> Opened { get; set; } = new() { UnlockTarget.Restaurant };
        public event System.Action Restored;
        public void AfterRestore() { UpdateCarriages(1f); Restored?.Invoke(); }
        public bool IsOpen(UnlockTarget target) => SkipTutorial || Opened.Contains(target);
        public bool SkipTutorial { get; set; }
        public void Unlock(UnlockTarget target)
        {
            if (!SkipTutorial && Opened.Add(target)) _opened(target);
        }
    }

    public class QuestRewards
    {
        public event System.Action<FihReaction> FihTriggered;
        private readonly NpcStates _states;

        private readonly Progression _progression;
        public QuestRewards(NpcStates states, Progression progression)
        {
            _states = states;
            _progression = progression;
        }

        internal void Apply(QuestReward reward)
        {
            foreach (var target in reward.unlocks) _progression.Unlock(target);
            if (reward.dialogueNpc != null && reward.dialogue != null)
                _states[reward.dialogueNpc].Dialogue = reward.dialogue;

            if (reward.moodNpc != null && reward.moodIncrease > 0)
                _states[reward.moodNpc].Mood += reward.moodIncrease;
            if (reward.fihReaction != FihReaction.None)
                FihTriggered?.Invoke(reward.fihReaction);
        }
    }
}
