using FlatSharp;
using System;
using System.Buffers;

namespace NamelessRogue.Serialization;

/// <summary>
/// Writes FlatSharp tables to a byte[] buffer through a growable IBufferWriter, so correctness
/// never depends on GetMaxSize. GetMaxSize can under-report by a few bytes (vector alignment
/// padding — observed on chunk-heavy tables with sparse 3D layers), which made the old
/// GetMaxSize-then-Write pattern throw BufferTooSmallException on larger saves. GetMaxSize is
/// used only as an initial capacity hint; the writer grows on demand if it under-reports.
/// The working buffer is rented from ArrayPool.Shared, so after pool warm-up a Write costs
/// only the exact-size result copy — repeated autosaves no longer churn tens of KB of
/// transient heap per serialized component.
/// </summary>
internal static class BufferedWriter
{
    public static byte[] Write<T>(ISerializer<T> serializer, T table) where T : class
    {
        var writer = new PooledBufferWriter(serializer.GetMaxSize(table));
        try
        {
            serializer.Write(writer, table);
            return writer.ToArray();
        }
        finally
        {
            writer.Dispose();
        }
    }

    public static byte[] Write(FlatSharp.ISerializer serializer, object table)
    {
        var writer = new PooledBufferWriter(serializer.GetMaxSize(table));
        try
        {
            serializer.Write(writer, table);
            return writer.ToArray();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private sealed class PooledBufferWriter : IBufferWriter<byte>, IDisposable
    {
        private byte[] _buffer;
        private int _length;

        public PooledBufferWriter(int maxSizeHint)
        {
            // GetMaxSize is only a hint. Seed close to it (the pool rounds up to its
            // buckets) so large tables don't grow mid-write, but never let small
            // component tables seed tens of KB the old fixed overhead used to.
            var seed = Math.Min(Math.Max(maxSizeHint + (maxSizeHint >> 2) + 512, 1024), 1 << 22);
            _buffer = ArrayPool<byte>.Shared.Rent(seed);
        }

        public void Advance(int count) => _length += count;

        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            Ensure(sizeHint);
            return _buffer.AsMemory(_length);
        }

        public Span<byte> GetSpan(int sizeHint = 0)
        {
            Ensure(sizeHint);
            return _buffer.AsSpan(_length);
        }

        private void Ensure(int sizeHint)
        {
            // Grow by doubling so even badly under-reported sizes amortize to O(1)
            // reallocations. A modest headroom keeps FlatSharp's multi-write bursts
            // from triggering a grow between adjacent writes.
            int requiredCapacity = _length + Math.Max(sizeHint, 1024);
            if (requiredCapacity > _buffer.Length)
            {
                var grown = ArrayPool<byte>.Shared.Rent(Math.Max(_buffer.Length << 1, requiredCapacity));
                Array.Copy(_buffer, 0, grown, 0, _length);
                ArrayPool<byte>.Shared.Return(_buffer);
                _buffer = grown;
            }
        }

        public byte[] ToArray() => _buffer.AsSpan(0, _length).ToArray();

        public void Dispose()
        {
            if (_buffer != null)
            {
                ArrayPool<byte>.Shared.Return(_buffer);
                _buffer = null;
            }
        }
    }
}
