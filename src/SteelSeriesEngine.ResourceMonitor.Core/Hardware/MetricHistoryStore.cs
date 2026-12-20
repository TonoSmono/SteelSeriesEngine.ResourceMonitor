using System.Collections.Concurrent;

namespace SteelSeriesEngine.ResourceMonitor.Core.Hardware;

public sealed class MetricHistoryStore
{
    private readonly int _capacity;
    private readonly ConcurrentDictionary<string, RingBuffer> _buffers = new();

    public MetricHistoryStore(int capacity = 64)
    {
        _capacity = Math.Max(8, capacity);
    }

    public void AddSample(string key, double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return;

        var buffer = _buffers.GetOrAdd(key, _ => new RingBuffer(_capacity));
        buffer.Add(value);
    }

    public double[] GetSamples(string key)
    {
        return _buffers.TryGetValue(key, out var buffer)
            ? buffer.Snapshot()
            : [];
    }

    public void Clear() => _buffers.Clear();

    private sealed class RingBuffer
    {
        private readonly double[] _data;
        private readonly Lock _lock = new();
        private int _head;
        private int _count;

        public RingBuffer(int capacity) => _data = new double[capacity];

        public void Add(double value)
        {
            lock (_lock)
            {
                _data[_head] = value;
                _head = (_head + 1) % _data.Length;
                if (_count < _data.Length) _count++;
            }
        }

        public double[] Snapshot()
        {
            lock (_lock)
            {
                if (_count == 0) return [];
                var result = new double[_count];
                int start = (_head - _count + _data.Length) % _data.Length;
                for (int i = 0; i < _count; i++)
                {
                    result[i] = _data[(start + i) % _data.Length];
                }
                return result;
            }
        }
    }
}
