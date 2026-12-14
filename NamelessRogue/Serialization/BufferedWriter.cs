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
        // Add significant overhead (20%) to handle alignment padding and GetMaxSize under-reporting
        // For large tables, alignment padding can add significant overhead
        int bufferWithOverhead = (int)Math.Min((long)maxSize + (maxSize / 5) + 65536, int.MaxValue / 2);
        int initialCapacity = Math.Max(1024, bufferWithOverhead);
        var writer = new GrowingBuffer(initialCapacity);
        serializer.Write(writer, table);
        return writer.ToArray();
    }

    public static byte[] Write(FlatSharp.ISerializer serializer, object table)
    {
        var maxSize = serializer.GetMaxSize(table);
        // Add significant overhead (20%) to handle alignment padding and GetMaxSize under-reporting
        int bufferWithOverhead = (int)Math.Min((long)maxSize + (maxSize / 5) + 65536, int.MaxValue / 2);
        int initialCapacity = Math.Max(1024, bufferWithOverhead);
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
            // Ensure we always have a substantial amount of buffer space available.
            // FlatSharp writes at offsets within the span without necessarily calling GetSpan 
            // between writes, so we need a large buffer to handle multiple writes before the span
            // position moves. Use the larger of: sizeHint or 128KB to handle alignment padding
            // and nested structures with many string arrays.
            int minRequired = Math.Max(sizeHint, 131072); // 128KB minimum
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
