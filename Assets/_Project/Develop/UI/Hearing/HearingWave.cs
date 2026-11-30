using UnityEngine;

namespace _Project.Develop.UI.Hearing
{
    public class HearingWave : MonoBehaviour
    {
        private static readonly int WaveShape = Shader.PropertyToID("_CarriageWaveShape");
        private static readonly int WaveColor = Shader.PropertyToID("_CarriageWaveColor");
        [SerializeField] private float waveHeight = 8f;
        private float _centerY;
        [SerializeField] private SpriteRenderer[] carriages;
        private Material _windowMaterial;

        private GameObject _waveSurface;

        public void CreateWindowSurfaces()
        {
            var rooms = (SpriteRenderer[])carriages.Clone();
            System.Array.Sort(rooms, (left, right) => left.bounds.center.x.CompareTo(right.bounds.center.x));
            var bounds = rooms[0].bounds;
            var joints = new Vector4[32];
            if (rooms.Length + 1 > joints.Length)
                throw new System.InvalidOperationException("Hearing wave exceeds the shader joint capacity.");
            joints[0] = new Vector4(bounds.min.x, bounds.center.y, 0f, 0f);
            for (int i = 1; i < rooms.Length; i++)
            {
                var left = rooms[i - 1].bounds;
                var right = rooms[i].bounds;
                joints[i] = new Vector4((left.max.x + right.min.x) * 0.5f,
                    (left.center.y + right.center.y) * 0.5f, 0f, 0f);
                bounds.Encapsulate(right);
            }
            joints[rooms.Length] = new Vector4(bounds.max.x, rooms[rooms.Length - 1].bounds.center.y, 0f, 0f);
            Shader.SetGlobalVectorArray("_CarriageWaveJoints", joints);
            Shader.SetGlobalInt("_CarriageWaveJointCount", rooms.Length + 1);

            _windowMaterial = new Material(Resources.Load<Shader>("HearingWindowWave"));
            _waveSurface = new GameObject("Carriage hearing wave", typeof(MeshFilter), typeof(MeshRenderer));
            _waveSurface.layer = rooms[0].gameObject.layer;
            _centerY = bounds.center.y;
            _waveSurface.transform.position = bounds.center;
            _waveSurface.transform.localScale = new Vector3(bounds.size.x, bounds.size.y, 1f);
            _waveSurface.transform.SetParent(rooms[0].transform.parent, true);
            _waveSurface.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = _waveSurface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _windowMaterial;
            renderer.sortingLayerID = rooms[0].sortingLayerID;
            renderer.sortingOrder = short.MaxValue;
        }

        private void OnDestroy()
        {
            Destroy(_waveSurface);
            Destroy(_windowMaterial);
        }
        [SerializeField, Range(0f, 0.45f)] private float amplitudeFraction = 0.30f;
        [SerializeField] private Color signalColor = new Color32(240, 231, 251, 215);

        private float _time;
        private float _amplitude = 1f;
        private float _targetAmplitude = 1f;
        private float _progress;
        private float _flash;
        private bool _flashRising;
        private float _tilt;

        public void ResetSignal()
        {
            _targetAmplitude = 1f;
            _flashRising = false;
            _progress = _flash = 0f;
        }

        public void Tune(float distance, float tolerance)
        {
            float noise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tolerance, tolerance + 0.18f, distance));
            _targetAmplitude = Mathf.Lerp(0.13f, 1f, noise);
        }

        public void FacePlayer(Vector2 direction)
        {
            _tilt = 0.035f * direction.normalized.x;
        }

        public void SetProgress(float progress) => _progress = progress;

        public void Flash() => _flashRising = true;

        public void Draw(float opacity)
        {
            float delta = Time.unscaledDeltaTime;
            _time += delta * 2f;
            _amplitude = Mathf.Lerp(_amplitude, _targetAmplitude, 1f - Mathf.Exp(-delta * 7f));
            _flash = Mathf.MoveTowards(_flash, _flashRising ? 1f : 0f, delta * (_flashRising ? 12.5f : 2.8f));
            if (_flash >= 1f) _flashRising = false;
            Color ink = Color.Lerp(signalColor, Color.white, 0.25f * _progress + 0.5f * _flash);
            float pulse = 0.68f + 0.32f * Mathf.Cos(_time * 2.2f);
            ink.a *= opacity * Mathf.Lerp(pulse, 1f, opacity);
            Shader.SetGlobalColor(WaveColor, ink);
            Shader.SetGlobalVector(WaveShape, new Vector4(_time, waveHeight * amplitudeFraction * _amplitude * Mathf.Lerp(0.12f, 1f, opacity), _centerY, _tilt));
        }
    }
}
