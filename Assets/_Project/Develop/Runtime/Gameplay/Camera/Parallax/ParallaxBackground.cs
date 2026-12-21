using System.Collections.Generic;
using _Project.Develop.Gameplay.Train;
using UnityEngine;
using VContainer;
using UnityCamera = UnityEngine.Camera;

namespace _Project.Develop.Gameplay.Camera.Parallax
{
    [ExecuteInEditMode]
    public class ParallaxBackground : MonoBehaviour
    {
        private ParallaxCamera _parallaxCamera;
        private TrainMovement _train;
        [SerializeField, Range(0f, 1f)] private float stationFog = 0.84f;
        [SerializeField, Range(0f, 1f)] private float travellingFog = 0.09f;
        [SerializeField, Range(0f, 1f)] private float distantMist = 0.96f;
        [SerializeField, Range(0f, 1f)] private float middleMist = 0.69f;
        [SerializeField, Range(0f, 1f)] private float foregroundMist = 0.12f;
        private readonly List<(SpriteRenderer renderer, int depth)> _fogTiles = new();
        private readonly Sprite[] _fogSprites = new Sprite[3];
        private readonly List<ParallaxLayer> _parallaxLayers = new();
        private readonly List<(ParallaxLayer[] tiles, float width, float[] offsets)> _strips = new();
        
        [Inject]
        private void Construct(TrainMovement train)
        {
            _train = train;
        }
        
        private void Start()
        {
            _parallaxCamera = UnityCamera.main!.GetComponent<ParallaxCamera>();
            _parallaxCamera.onCameraTranslate += MoveWithCamera;

            SetLayers();
        }
        
        private void Update()
        {
            if (!Application.isPlaying)
                return;

            float distance = _train.CurrentSpeed * Time.deltaTime;
            foreach (var layer in _parallaxLayers)
                layer.MoveWithTrain(distance);
            float strength = Mathf.Lerp(stationFog, travellingFog, _train.Speed01.CurrentValue);
            foreach (var (renderer, depth) in _fogTiles)
            {
                float weight = depth == 0 ? distantMist : depth == 1 ? middleMist : foregroundMist;
                renderer.color = new Color(1f, 1f, 1f, strength * weight);
            }
        }
        
        private void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            var cameraX = _parallaxCamera.transform.position.x;

            foreach (var strip in _strips)
            {
                if (strip.width <= 0f)
                    continue;

                var totalWidth = strip.width * strip.tiles.Length;
                var leftBoundary = cameraX - totalWidth * 0.5f;

                for (int i = 0; i < strip.tiles.Length; i++)
                {
                    var tile = strip.tiles[i];
                    var position = tile.transform.position;
                    var centerX = position.x + strip.offsets[i];

                    position.x += leftBoundary + Mathf.Repeat(centerX - leftBoundary, totalWidth) - centerX;
                    tile.transform.position = position;
                }
            }
        }

        private void SetLayers()
        {
            _parallaxLayers.Clear();
            
            var originalCount = transform.childCount;

            for (var i = 0; i < originalCount; i++)
            {
                if (!transform.GetChild(i).TryGetComponent(out ParallaxLayer layer))
                    continue;

                _parallaxLayers.Add(layer);

                if (!Application.isPlaying)
                    continue;

                var source = layer.GetComponent<SpriteRenderer>();
                const float overlapInWorldUnits = 0.02f;
                var width = source.bounds.size.x - overlapInWorldUnits;

                var tiles = new ParallaxLayer[3];
                tiles[0] = layer;

                for (var j = 1; j < tiles.Length; j++)
                {
                    var copy = Instantiate(layer, transform);
                    copy.name = $"{layer.name}_Tile{j}";

                    int slot = j == 1 ? -1 : 1;
                    copy.transform.position += Vector3.right * (width * slot);

                    tiles[j] = copy;
                    _parallaxLayers.Add(copy);
                }

                var offsets = System.Array.ConvertAll(tiles, tile =>
                    tile.GetComponent<SpriteRenderer>().bounds.center.x - tile.transform.position.x);
                _strips.Add((tiles, width, offsets));

                int order = layer.GetComponent<SpriteRenderer>().sortingOrder;
                if (order == 2 || order == 4 || order == 7)
                {
                    int depth = order == 2 ? 0 : order == 4 ? 1 : 2;
                    foreach (var tile in tiles)
                        AddFog(tile, depth);
                }
            }
        }

        private static Sprite CreateFogSprite(int depth)
        {
            const int w = 384, h = 128;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[w * h];
            Color shade = Color.Lerp(new Color32(149, 168, 184, 255), new Color32(131, 155, 165, 255), depth / 2f);
            Color light = new Color32(235, 228, 211, 255);
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float ridge = PeriodicNoise(u, depth + 0.4f, 4f, 1f);
                for (int y = 0; y < h; y++)
                {
                    float v = (float)y / (h - 1);
                    float warp = PeriodicNoise(u, v + depth, 3f, 3f) - 0.5f;
                    float sheet = PeriodicNoise(u, v + warp * 0.22f + depth, 5f, 5f + 1.5f * depth);
                    float detail = PeriodicNoise(u, v + sheet * 0.06f + depth, 9f, 14f);
                    float height = 0.55f - depth * 0.09f + (ridge - 0.5f) * 0.55f;
                    float envelope = Mathf.Exp(-Mathf.Pow((v - height) / (0.44f - depth * 0.09f), 2f));
                    float crest = Mathf.Lerp(sheet, detail, 0.08f);
                    Color color = Color.Lerp(shade, light, 0.22f + crest * 0.24f + v * 0.2f);
                    float verticalDensity = Mathf.SmoothStep(0.08f, 1f, Mathf.InverseLerp(0.18f, 0.55f, v));
                    color.a = verticalDensity * envelope * Mathf.Lerp(0.31f, 0.57f, crest)
                        * Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) * 15f);
                    pixels[y * w + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), Vector2.one * 0.5f, 1f, 0, SpriteMeshType.FullRect);
        }

        private void AddFog(ParallaxLayer tile, int depth)
        {
            if (!_fogSprites[depth]) _fogSprites[depth] = CreateFogSprite(depth);
            var sprite = _fogSprites[depth];
            var source = tile.GetComponent<SpriteRenderer>();
            var fog = new GameObject("Station mist", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            fog.gameObject.layer = source.gameObject.layer;
            fog.transform.SetParent(tile.transform, false);
            var bounds = source.localBounds;
            fog.transform.localPosition = bounds.center;
            fog.transform.localScale = new Vector3(bounds.size.x / sprite.rect.width,
                bounds.size.y / sprite.rect.height, 1f);
            fog.sprite = sprite;
            fog.sortingLayerID = source.sortingLayerID;
            fog.sortingOrder = source.sortingOrder + 1;
            fog.maskInteraction = source.maskInteraction;
            var group = tile.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingLayerID = source.sortingLayerID;
            group.sortingOrder = source.sortingOrder;
            _fogTiles.Add((fog, depth));
        }

        private static float PeriodicNoise(float u, float v, float width, float height)
        {
            float y = 11f + v * height;
            return Mathf.Lerp(Mathf.PerlinNoise(17f + u * width, y),
                Mathf.PerlinNoise(17f + (u - 1f) * width, y), Mathf.SmoothStep(0f, 1f, u));
        }

        private void MoveWithCamera(float delta)
        {
            foreach (var layer in _parallaxLayers)
                layer.MoveWithCamera(delta);
        }

        private void OnDestroy()
        {
            foreach (var strip in _strips)
                for (var i = 1; i < strip.tiles.Length; i++)
                    if (strip.tiles[i] != null)
                        Destroy(strip.tiles[i].gameObject);
            
            foreach (var sprite in _fogSprites)
            {
                if (!sprite) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
            // Edit-mode instances can be destroyed before Start runs.
            if (_parallaxCamera != null)
                _parallaxCamera.onCameraTranslate -= MoveWithCamera;
        }
    }
}
