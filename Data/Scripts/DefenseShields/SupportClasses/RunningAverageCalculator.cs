using System;
using System.Collections.Generic;

namespace DefenseShields.Support
{
    public class RunningAverageCalculator
    {
        private readonly int _maxEntries;
        private readonly Queue<float> _left = new Queue<float>();
        private readonly Queue<float> _right = new Queue<float>();
        private double _leftSum, _rightSum;

        public RunningAverageCalculator(int maxEntries)
        {
            if (maxEntries <= 0) _maxEntries = 1;
            else _maxEntries = maxEntries;
        }

        public void UpdateAverage(float left, float right, bool rapidExpunge = false)
        {
            if (float.IsNaN(left) || float.IsNaN(right) || float.IsInfinity(left) || float.IsInfinity(right)) return;
            _left.Enqueue(left);
            _right.Enqueue(right);
            _leftSum += left;
            _rightSum += right;
            var limit = Math.Max(1, rapidExpunge ? _maxEntries / 20 : _maxEntries);
            while (_left.Count > limit)
            {
                _leftSum -= _left.Dequeue();
                _rightSum -= _right.Dequeue();
            }
        }

        public float GetDifferenceRatio()
        {
            var total = _leftSum + _rightSum;
            return _left.Count == 0 || total == 0 ? 0 : (float)(2 * _leftSum / total - 1);
        }
        public float GetAverage() { return _left.Count == 0 ? 0 : (float)((_leftSum + _rightSum) / (2 * _left.Count)); }
        public void Clear() { _left.Clear(); _right.Clear(); _leftSum = _rightSum = 0; }
    }
}
