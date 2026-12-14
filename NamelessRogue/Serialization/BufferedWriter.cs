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
/// </summary>
internal static class BufferedWriter
{
    public static byte[] Write<T>(ISerializer<T> serializer, T table) where T : class
    {
        var maxSize = serializer.GetMaxSize(table);
        // Clamp to reasonable bounds to avoid integer overflow or negative values
        int initialCapacity = Math.Max(1024, Math.Min(maxSize, int.MaxValue / 2));
        var writer = new GrowingBuffer(initialCapacity);
        serializer.Write(writer, table);
        return writer.ToArray();
    }

    public static byte[] Write(FlatSharp.ISerializer serializer, object table)
    {
        var maxSize = serializer.GetMaxSize(table);
        // Clamp to reasonable bounds to avoid integer overflow or negative values
        int initialCapacity = Math.Max(1024, Math.Min(maxSize, int.MaxValue / 2));
        var writer = new GrowingBuffer(initialCapacity);
        serializer.Write(writer, table);
        return writer.ToArray();
    }

    private sealed class GrowingBuffer : IBufferWriter<byte>
    {
        private byte[] _buffer;
        private int _length;

        public GrowingBuffer(int initialCapacity) => _buffer = new byte[Math.Max(initialCapacity, 1024)];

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
            // Ensure we have at least max(sizeHint, 1024) bytes available.
            // FlatSharp's WriteString and other methods may write at offsets beyond sizeHint
            // due to alignment padding, especially with many nested string arrays.
            // This handles the case where GetMaxSize under-reports due to vector alignment.
            int minRequired = Math.Max(sizeHint, 1024);
            int requiredCapacity = _length + minRequired;

            if (requiredCapacity > _buffer.Length)
            {
                // Grow by 50% plus the required space to amortize allocation cost
                int newCapacity = Math.Max(_buffer.Length + (_buffer.Length >> 1), requiredCapacity);
                Array.Resize(ref _buffer, newCapacity);
            }
        }

        public byte[] ToArray() => _buffer.AsSpan(0, _length).ToArray();
    }
}
