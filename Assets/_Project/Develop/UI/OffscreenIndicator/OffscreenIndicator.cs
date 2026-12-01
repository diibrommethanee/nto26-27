using System;
using System.Collections.Generic;
using System.Linq;
using _Project.Develop.Data.Npc;
using _Project.Develop.Gameplay.Input;
using _Project.Develop.Gameplay.NPC;
using _Project.Develop.Gameplay.Quests;
using _Project.Develop.Data.Surfaces;
using _Project.Develop.Gameplay.Abilities.Hearing;
using _Project.Develop.Gameplay.Abilities.Scent;
using _Project.Develop.Gameplay.Evidence;
using _Project.Develop.Gameplay.Player;
using _Project.Develop.Gameplay.Player.Abilities;
using MessagePipe;
using UnityEngine;
using VContainer;

namespace _Project.Develop.UI
{
    public class OffscreenIndicator : MonoBehaviour
    {
        [SerializeField] private Transform subject;
        [SerializeField] private NpcData profile;

        private const float BadgeScale = 1.45f;
        private const float LaneSpacing = 68f;

        private class Marker
        {
            public Transform Subject;
            public Transform TrailEnd;
            public Behaviour Source;
            public HearingSource Hearing;
            public BedDayEndInteract Bed;
            public RectTransform Badge;
            public CanvasGroup Group;
            public float Scale;
            public float EdgeInset;
            public float Reveal;
            public float Height;
            public float Distance;
            public int Side;
            public bool Retiring;
            public bool FadingOut;
        }

        private readonly List<Marker> _markers = new();
        private readonly HashSet<NpcData> _targets = new();
        private readonly Dictionary<NpcData, Marker> _npcMarkers = new();
        private readonly Dictionary<Behaviour, Marker> _abilityMarkers = new();
        private EvidenceService _evidence;
        private IDisposable _skillSubscription;
        private SkillType? _activeSkill;
        private bool _abilityMarkersDirty;
        private RectTransform _canvasRect;
        private Camera _camera;
        private QuestService _quests;
        private IDisposable _zoomSubscription;
        private bool _zoomActive;
        private bool _targetsDirty = true;

        [Inject]
        private void Construct(InputController input, ISubscriber<ZoomModeChanged> zoom, QuestService quests,
            IBufferedSubscriber<SelectedSkillChanged> skills, EvidenceService evidence)
        {
            _quests = quests;
            _evidence = evidence;
            _skillSubscription = skills.Subscribe(change =>
            {
                SkillType? active = change.IsActive ? change.Skill : null;
                if (_activeSkill == active) return;
                _activeSkill = active;
                _abilityMarkersDirty = true;
            });
            _quests.ActiveTargetsChanged += InvalidateTargets;
            _zoomActive = input.IsZoomMode;
            _zoomSubscription = zoom.Subscribe(change => _zoomActive = change.IsActive);
        }

        private void InvalidateTargets() => _targetsDirty = true;

        private void OnDestroy()
        {
            _zoomSubscription?.Dispose();
            _skillSubscription?.Dispose();
            _quests.ActiveTargetsChanged -= InvalidateTargets;
        }

        private void Awake()
        {
            _canvasRect = (RectTransform)transform;
            _camera = GetComponent<Canvas>().worldCamera;
            _markers.Add(CreateMarker(subject, profile.surfaceStyle, BadgeScale, 20f));
        }

        private void Start()
        {
            foreach (var bed in FindObjectsByType<BedDayEndInteract>(FindObjectsInactive.Include))
            {
                if (bed.gameObject.scene != gameObject.scene)
                    continue;

                var marker = CreateMarker(bed.transform, profile.surfaceStyle, 1.2f, 22f);
                marker.Bed = bed;
                _markers.Add(marker);
            }
        }

        private Marker CreateMarker(Transform target, SurfaceStyle style, float scale, float edgeInset)
        {
            var badge = new GameObject("Edge indicator", typeof(RectTransform), typeof(CanvasGroup),
                typeof(IndicatorBrooch)).GetComponent<RectTransform>();
            badge.SetParent(transform, false);
            badge.sizeDelta = new Vector2(106f, 60f);
            badge.GetComponent<IndicatorBrooch>().Build(style);
            var group = badge.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            return new Marker { Subject = target, Badge = badge, Group = group, Scale = scale, EdgeInset = edgeInset };
        }

        private void RefreshTargets()
        {
            _targetsDirty = false;
            _targets.Clear();
            foreach (var quest in _quests.ActiveQuests)
                if (quest.CurrentStep?.Data is { UsesObjectTarget: true, target: NpcData npc })
                    _targets.Add(npc);

            foreach (var npc in FindObjectsByType<NpcInteract>(FindObjectsInactive.Include))
            {
                if (npc.gameObject.scene != gameObject.scene || !_targets.Contains(npc.Data) ||
                    _npcMarkers.ContainsKey(npc.Data))
                    continue;

                var marker = CreateMarker(npc.transform, npc.Data.surfaceStyle, 1.2f, 22f);
                _npcMarkers.Add(npc.Data, marker);
                _markers.Add(marker);
            }

            foreach (var pair in _npcMarkers)
            {
                if (_targets.Contains(pair.Key)) continue;
                pair.Value.Retiring = true;
            }
            foreach (var npc in _npcMarkers.Keys.Where(npc => !_targets.Contains(npc)).ToArray())
                _npcMarkers.Remove(npc);
        }

        private void RefreshAbilityMarkers()
        {
            _abilityMarkersDirty = false;
            foreach (var marker in _abilityMarkers.Values)
                marker.Retiring = true;

            if (_activeSkill == SkillType.Hearing)
            {
                foreach (var source in FindObjectsByType<HearingSource>(FindObjectsInactive.Include))
                {
                    if (source.gameObject.scene != gameObject.scene) continue;
                    var marker = GetAbilityMarker(source, source.transform, source.indicatorStyle ?? profile.surfaceStyle);
                    marker.Hearing = source;
                }
            }
            else if (_activeSkill == SkillType.Smell)
            {
                foreach (var trail in FindObjectsByType<ScentTrail>(FindObjectsInactive.Include))
                {
                    if (trail.gameObject.scene != gameObject.scene || !trail.StartPoint || !trail.EndPoint) continue;
                    var marker = GetAbilityMarker(trail, trail.StartPoint, trail.IndicatorStyle ?? profile.surfaceStyle);
                    marker.TrailEnd = trail.EndPoint;
                }
            }
        }

        private Marker GetAbilityMarker(Behaviour source, Transform target, SurfaceStyle style)
        {
            if (!_abilityMarkers.TryGetValue(source, out var marker))
            {
                marker = CreateMarker(target, style, 1.06f, 24f);
                marker.Source = source;
                _abilityMarkers.Add(source, marker);
                _markers.Add(marker);
            }
            marker.Retiring = false;
            return marker;
        }

        private float GetViewportX(Marker marker)
        {
            if (!marker.Subject || (marker.Source != null && !marker.Source.isActiveAndEnabled) ||
                (marker.Bed != null && !marker.Bed.IsAvailable) ||
                (marker.Hearing != null && _evidence.HasClue(marker.Hearing.clue)))
                return 0.5f;

            float x = _camera.WorldToViewportPoint(marker.Subject.position).x;
            if (!marker.TrailEnd) return x;

            float endX = _camera.WorldToViewportPoint(marker.TrailEnd.position).x;
            if (x < 0f && endX < 0f) return Mathf.Max(x, endX);
            if (x > 1f && endX > 1f) return Mathf.Min(x, endX);
            return 0.5f;
        }

        private void LateUpdate()
        {
            if (_targetsDirty) RefreshTargets();
            if (_abilityMarkersDirty) RefreshAbilityMarkers();

            float dt = Time.unscaledDeltaTime;
            int leftCount = 0;
            int rightCount = 0;
            for (int i = _markers.Count - 1; i >= 0; i--)
            {
                var marker = _markers[i];
                float x = marker.Retiring || _zoomActive ? 0.5f : GetViewportX(marker);
                int side = x < 0f ? -1 : x > 1f ? 1 : 0;
                if (side != 0 && marker.Side != side)
                {
                    marker.Side = side;
                    marker.Reveal = 0f;
                    marker.Badge.anchorMin = marker.Badge.anchorMax = new Vector2(side < 0 ? 0f : 1f, 0.5f);
                }

                marker.FadingOut = side == 0;
                marker.Distance = Mathf.Max(0f, Mathf.Max(-x, x - 1f));
                marker.Reveal = Mathf.MoveTowards(marker.Reveal, side == 0 ? 0f : 1f,
                    dt / (side == 0 ? 0.35f : 0.42f));
                if (marker.Retiring && marker.Reveal <= 0f)
                {
                    if (!ReferenceEquals(marker.Source, null)) _abilityMarkers.Remove(marker.Source);
                    Destroy(marker.Badge.gameObject);
                    _markers.RemoveAt(i);
                    continue;
                }
                if (marker.Reveal > 0f)
                {
                    if (marker.Side < 0) leftCount++;
                    else rightCount++;
                }
            }

            int leftSlot = 0;
            int rightSlot = 0;
            foreach (var marker in _markers)
            {
                marker.Group.alpha = Mathf.SmoothStep(0f, 0.84f, marker.Reveal);
                if (marker.Reveal <= 0f) continue;

                bool left = marker.Side < 0;
                int slot = left ? leftSlot++ : rightSlot++;
                if (marker.FadingOut) continue;

                int count = left ? leftCount : rightCount;
                float height = _canvasRect.rect.height;
                float spacing = Mathf.Min(LaneSpacing, height * 0.75f / count);
                float offset = Mathf.Lerp(-0.012f, 0.006f, Mathf.Clamp01(marker.Distance)) * height;
                if (count > 1) offset = Mathf.Clamp(offset, -spacing * 0.08f, spacing * 0.08f);
                float targetHeight = ((count - 1) * 0.5f - slot) * spacing + offset;
                marker.Height = marker.Reveal <= dt / 0.42f ? targetHeight :
                    Mathf.Lerp(marker.Height, targetHeight, 1f - Mathf.Exp(-10f * dt));

                float fade = Mathf.SmoothStep(0f, 1f, marker.Reveal);
                float settle = 1f - Mathf.Pow(1f - marker.Reveal, 3f);
                float width = marker.Scale * (1f + 0.045f * Mathf.Sin(settle * Mathf.PI));
                marker.Badge.localScale = new Vector3(marker.Side * width,
                    marker.Scale * Mathf.Lerp(0.66f, 1f, fade), 1f);
                float inset = IndicatorBrooch.TipX * width + marker.EdgeInset + Mathf.Lerp(15f, 0f, settle);
                marker.Badge.anchoredPosition = new Vector2(-marker.Side * inset, marker.Height);
            }
        }
    }
}
