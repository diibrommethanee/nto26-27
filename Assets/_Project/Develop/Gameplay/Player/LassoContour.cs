using System.Collections.Generic;
using UnityEngine;

namespace _Project.Develop.Gameplay.Player
{
    internal class LassoContour
    {
        private readonly List<Vector2> _points = new();
        private readonly List<float> _crossings = new();

        public IReadOnlyList<Vector2> Points => _points;
        public Vector2 Min { get; private set; }
        public Vector2 Max { get; private set; }

        public void Clear() => _points.Clear();

        public void Begin(Vector2 point)
        {
            Clear();
            Min = Max = point;
            _points.Add(point);
        }

        public void Add(Vector2 point)
        {
            Min = Vector2.Min(Min, point);
            Max = Vector2.Max(Max, point);
            _points.Add(point);
        }

        public bool Contains(Vector2 point, float tolerance)
        {
            var inside = false;
            var nearEdge = false;

            for (int i = 0, j = _points.Count - 1; i < _points.Count; j = i++)
            {
                var a = _points[i];
                var b = _points[j];

                var edge = b - a;
                if (tolerance > 0f && !nearEdge && edge.sqrMagnitude > 0f)
                {
                    var t = Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude);
                    nearEdge = (point - (a + edge * t)).sqrMagnitude <= tolerance * tolerance;
                }

                if (TryGetCrossing(a, b, point.y, out var x) && point.x < x)
                    inside = !inside;
            }

            return inside || nearEdge;
        }

        public bool ExceedsArea(float limit, float sampleSpacing)
        {
            var size = Max - Min;
            if (_points.Count < 3 || size.x * size.y <= limit)
                return false;

            // Pair crossings on each row to measure only the spans inside the contour.
            var rowCount = Mathf.CeilToInt(size.y / sampleSpacing);
            var rowHeight = size.y / rowCount;
            var area = 0f;
            for (var row = 0; row < rowCount; row++)
            {
                var y = Min.y + (row + 0.5f) * rowHeight;
                _crossings.Clear();
                for (int i = 0, j = _points.Count - 1; i < _points.Count; j = i++)
                {
                    if (TryGetCrossing(_points[i], _points[j], y, out var x))
                        _crossings.Add(x);
                }

                _crossings.Sort();
                for (var i = 0; i < _crossings.Count; i += 2)
                    area += (_crossings[i + 1] - _crossings[i]) * rowHeight;

                if (area > limit)
                    return true;
            }

            return false;
        }

        private static bool TryGetCrossing(Vector2 a, Vector2 b, float y, out float x)
        {
            if ((a.y > y) == (b.y > y))
            {
                x = 0f;
                return false;
            }

            x = a.x + (b.x - a.x) * (y - a.y) / (b.y - a.y);
            return true;
        }
    }
}
