using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace NamelessRogue.Serialization;

/// <summary>
/// Represents the on-disk file format for .nrws save files.
/// Two layouts share the "NRWS" magic; the payload version byte selects one:
///
/// Single payload (payload version 1 — chunk sidecars, world templates):
///   [4 bytes] Magic: "NRWS"
///   [2 bytes] Schema version (big-endian ushort)
///   [1 byte]  Compression flag: 0 = uncompressed, 1 = gzip
///   [1 byte]  Payload version: 1
///   [N bytes] FlatBuffers payload (optional gzip-compressed)
///
/// Chunked game save (payload version 2):
///   [4 bytes]  Magic: "NRWS"
///   [2 bytes]  Schema version (big-endian ushort)
///   [1 byte]   Compression flag: 0 = uncompressed, 1 = gzip
///   [1 byte]   Payload version: 2
///   [4 bytes]  Seed (big-endian int)
///   [4 bytes]  Turn (big-endian int)
///   N frames, each:
///     [8 bytes] Uncompressed payload size (big-endian ulong)
///     [8 bytes] Compressed payload size (big-endian ulong)
///     [N bytes] Payload (optional gzip-compressed)
/// </summary>
public static class SaveLoadFormat
{
	public const string Magic = "NRWS";
	public const ushort CurrentSchemaVersion = 6;
	public const byte CurrentPayloadVersion = 1;
	public const byte ChunkedPayloadVersion = 2;

	private const int HeaderSize = 8; // 4 magic + 2 version + 1 compression + 1 payload version
	private const int ChunkedHeaderSize = 16; // 4 magic + 2 version + 1 compression + 1 payload + 4 seed + 4 turn
	private const int FrameHeaderSize = 16; // 8 uncompressed size + 8 compressed size

	/// <summary>
	/// Writes a serialized game payload to disk as a .nrws file.
	/// </summary>
	public static void WriteGameFile(string path, byte[] payload, bool compress = true)
	{
		var header = BuildHeader(compress);
		using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
		fs.Write(header, 0, header.Length);
		if (compress)
		{
			using var gzip = new GZipStream(fs, CompressionLevel.Optimal);
			gzip.Write(payload, 0, payload.Length);
		}
		else
		{
			fs.Write(payload, 0, payload.Length);
		}
	}

	/// <summary>
	/// Reads a .nrws file from disk and returns the deserialized FlatBuffers payload.
	/// </summary>
	public static byte[] ReadGameFile(string path)
	{
		using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		var header = new byte[HeaderSize];
		var read = fs.Read(header, 0, HeaderSize);
		if (read < HeaderSize)
			throw new InvalidDataException("Invalid .nrws file: header too short");

		var magic = Encoding.ASCII.GetString(header, 0, 4);
		if (magic != Magic)
			throw new InvalidDataException($"Invalid .nrws file: bad magic '{magic}'");

		var schemaVersion = (ushort)((header[4] << 8) | header[5]);
		var compressed = header[6] != 0;
		var payloadVersion = header[7];

		// Backward compatibility check — warn but allow
		if (schemaVersion > CurrentSchemaVersion)
		{
			// Could throw; for now we log and proceed
		}

		byte[] payload;
		if (compressed)
		{
			using var gzip = new GZipStream(fs, CompressionMode.Decompress);
			payload = gzip.ToArray();
		}
		else
		{
			payload = fs.ToArray();
		}

		return payload;
	}

	/// <summary>
	/// Writes the header of a chunked game save: magic, schema version,
	/// compression flag, chunked payload version, seed, and turn.
	/// </summary>
	public static void WriteChunkedHeader(FileStream stream, int seed, int turn, bool compress = true)
	{
		var header = new byte[ChunkedHeaderSize];
		var magicBytes = Encoding.ASCII.GetBytes(Magic);
		Array.Copy(magicBytes, 0, header, 0, 4);
		header[4] = (byte)((CurrentSchemaVersion >> 8) & 0xFF);
		header[5] = (byte)(CurrentSchemaVersion & 0xFF);
		header[6] = compress ? (byte)1 : (byte)0;
		header[7] = ChunkedPayloadVersion;
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(8), seed);
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(12), turn);
		stream.Write(header, 0, header.Length);
	}

	/// <summary>
	/// Writes one chunked game save frame: sizes, then the payload
	/// (gzip-compressed when requested).
	/// </summary>
	public static void WriteChunkedFrame(FileStream stream, byte[] payload, bool compress = true)
	{
		if (compress)
		{
			// Stage the gzip output in a pooled buffer: repeated chunk writes
			// recycle the same few-MB bucket across saves (and stay out of the
			// large object heap once the pool is warm) rather than allocating a
			// fresh MemoryStream per frame.
			var staging = ArrayPool<byte>.Shared.Rent(Math.Max(payload.Length + 128, 1024));
			try
			{
				using var buffer = new MemoryStream(staging, 0, staging.Length, writable: true, publiclyVisible: true);
				using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
				{
					gzip.Write(payload, 0, payload.Length);
				}
				var compressedLength = (int)buffer.Length;
				WriteChunkedFrameHeader(stream, (ulong)payload.Length, (ulong)compressedLength);
				if (buffer.TryGetBuffer(out var segment) && segment.Array == staging)
					stream.Write(staging, 0, compressedLength);
				else
					buffer.WriteTo(stream); // gzip expanded past the rented bucket; rare
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(staging);
			}
		}
		else
		{
			WriteChunkedFrameHeader(stream, (ulong)payload.Length, (ulong)payload.Length);
			stream.Write(payload, 0, payload.Length);
		}
	}

	private static void WriteChunkedFrameHeader(FileStream stream, ulong uncompressedSize, ulong compressedSize)
	{
		var header = new byte[FrameHeaderSize];
		BinaryPrimitives.WriteUInt64BigEndian(header.AsSpan(0), uncompressedSize);
		BinaryPrimitives.WriteUInt64BigEndian(header.AsSpan(8), compressedSize);
		stream.Write(header, 0, header.Length);
	}

	/// <summary>
	/// Opens a chunked game save for streaming iteration: the file stays on disk
	/// and is seeked frame by frame, each frame decompressed into one reusable
	/// scratch buffer per pass. Nothing save-sized is ever materialized in
	/// memory, so load-time allocations stay flat regardless of save size. The
	/// scratch buffer returns to the pool when the returned reader is disposed.
	/// Throws InvalidDataException on a bad magic, truncated header, or an
	/// unsupported payload version (e.g. single-payload saves).
	/// </summary>
	public static ChunkedSaveReader OpenChunkedSave(string path)
	{
		if (!File.Exists(path))
			throw new InvalidDataException($"Not a valid .nrws save file: {path}");

		var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		try
		{
			if (fs.Length > int.MaxValue)
				throw new InvalidDataException($"Save file too large: {path}");

			var length = (int)fs.Length;
			if (length < ChunkedHeaderSize)
				throw new InvalidDataException($"Invalid .nrws file: header too short: {path}");

			Span<byte> header = stackalloc byte[ChunkedHeaderSize];
			ReadExactly(fs, header);
			var headerInfo = ParseChunkedHeader(header);
			return new ChunkedSaveReader(fs, headerInfo, length);
		}
		catch
		{
			fs.Dispose();
			throw;
		}
	}

	/// <summary>
	/// Streaming handle over an opened chunked save file. Frames returned by
	/// <see cref="TryReadFrame"/> are views into a reusable scratch buffer and
	/// stay valid only until the next call.
	/// </summary>
	public sealed class ChunkedSaveReader : IDisposable
	{
		private readonly FileStream _stream;
		private byte[] _frameScratch;
		private byte[] _uncompressedFrame;
		private long _frameCursor;
		private readonly long _length;
		private bool _disposed;

		internal ChunkedSaveReader(FileStream stream, ChunkedHeaderInfo header, long length)
		{
			_stream = stream;
			_length = length;
			_frameCursor = ChunkedHeaderSize;
			Header = header;
		}

		/// <summary>Seed, turn, and compression flag from the file header.</summary>
		public ChunkedHeaderInfo Header { get; }

		/// <summary>World seed from the file header.</summary>
		public int Seed => Header.Seed;

		/// <summary>Turn counter from the file header.</summary>
		public int Turn => Header.Turn;

		/// <summary>True when frames are gzip-compressed.</summary>
		public bool Compressed => Header.Compressed;

		/// <summary>
		/// Reads the next frame, decompressing it into the reusable scratch
		/// buffer. Returns false at the clean end of the frame stream. The
		/// returned memory is valid only until the next call to this method.
		/// Writable so Progressive parsers can materialize byte-vector fields.
		/// </summary>
		public bool TryReadFrame(out Memory<byte> payload)
		{
			payload = default;

			var remaining = _length - _frameCursor;
			if (remaining == 0)
				return false; // clean end of frames
			if (remaining < FrameHeaderSize)
				throw new InvalidDataException("Invalid .nrws file: truncated frame header");

			Span<byte> header = stackalloc byte[FrameHeaderSize];
			_stream.Seek(_frameCursor, SeekOrigin.Begin);
			ReadExactly(_stream, header);
			var uncompressedSize = BinaryPrimitives.ReadUInt64BigEndian(header.Slice(0, 8));
			var compressedSize = BinaryPrimitives.ReadUInt64BigEndian(header.Slice(8, 8));
			if (uncompressedSize > (ulong)int.MaxValue || compressedSize > (ulong)int.MaxValue)
				throw new InvalidDataException("Invalid .nrws file: frame size out of range");

			var compressed = (int)compressedSize;
			var payloadOffset = _frameCursor + FrameHeaderSize;
			if (payloadOffset + compressed > _length)
				throw new InvalidDataException("Invalid .nrws file: truncated frame");
			_frameCursor = payloadOffset + compressed;

			if (!Compressed)
			{
				// Uncompressed frames store the payload directly on disk. Copy
				// it into a freshly rented buffer so the returned view survives
				// until the next call; the previous copy is recycled here.
				var previous = _uncompressedFrame;
				_uncompressedFrame = ArrayPool<byte>.Shared.Rent(Math.Max(compressed, 1024));
				if (previous != null) ArrayPool<byte>.Shared.Return(previous);

				_stream.Seek(payloadOffset, SeekOrigin.Begin);
				ReadExactly(_stream, _uncompressedFrame.AsSpan(0, compressed));
				payload = _uncompressedFrame.AsMemory(0, compressed);
				return true;
			}

			var uncompressed = (int)uncompressedSize;
			if (_frameScratch == null || uncompressed > _frameScratch.Length)
			{
				if (_frameScratch != null) ArrayPool<byte>.Shared.Return(_frameScratch);
				_frameScratch = ArrayPool<byte>.Shared.Rent(Math.Max(uncompressed, 1 << 16));
			}

			_stream.Seek(payloadOffset, SeekOrigin.Begin);
			using var gzip = new GZipStream(_stream, CompressionMode.Decompress, leaveOpen: true);
			ReadExactly(gzip, _frameScratch, uncompressed);
			payload = _frameScratch.AsMemory(0, uncompressed);
			return true;
		}

		/// <summary>Repositions the reader to the first frame, just past the file header.</summary>
		public void Rewind() => _frameCursor = ChunkedHeaderSize;

		public void Dispose()
		{
			if (_disposed) return;
			_disposed = true;
			if (_frameScratch != null)
			{
				ArrayPool<byte>.Shared.Return(_frameScratch);
				_frameScratch = null;
			}
			if (_uncompressedFrame != null)
			{
				ArrayPool<byte>.Shared.Return(_uncompressedFrame);
				_uncompressedFrame = null;
			}
			_stream.Dispose();
		}
	}

	private static ChunkedHeaderInfo ParseChunkedHeader(ReadOnlySpan<byte> header)
	{
		var magic = Encoding.ASCII.GetString(header.Slice(0, 4).ToArray());
		if (magic != Magic)
			throw new InvalidDataException($"Invalid .nrws file: bad magic '{magic}'");

		var schemaVersion = (ushort)((header[4] << 8) | header[5]);
		var compressed = header[6] != 0;
		var payloadVersion = header[7];

		if (payloadVersion != ChunkedPayloadVersion)
			throw new InvalidDataException($"Unsupported .nrws payload version {payloadVersion}; expected chunked format (version {ChunkedPayloadVersion}). Schema version {schemaVersion}.");

		var seed = BinaryPrimitives.ReadInt32BigEndian(header.Slice(8));
		var turn = BinaryPrimitives.ReadInt32BigEndian(header.Slice(12));
		return new ChunkedHeaderInfo(seed, turn, compressed);
	}

	private static void ReadExactly(Stream stream, byte[] buffer, int count)
	{
		var read = 0;
		while (read < count)
		{
			var got = stream.Read(buffer, read, count - read);
			if (got == 0)
				throw new InvalidDataException("Invalid .nrws file: unexpected end of file");
			read += got;
		}
	}

	private static void ReadExactly(Stream stream, Span<byte> buffer)
	{
		var read = 0;
		while (read < buffer.Length)
		{
			var got = stream.Read(buffer.Slice(read));
			if (got == 0)
				throw new InvalidDataException("Invalid .nrws file: unexpected end of file");
			read += got;
		}
	}

	/// <summary>Seed, turn, and compression flag from a chunked game save header.</summary>
	public readonly record struct ChunkedHeaderInfo(int Seed, int Turn, bool Compressed);

	/// <summary>
	/// Writes a single chunk payload to disk as an .nrws file.
	/// </summary>
	public static void WriteChunkFile(string path, byte[] payload, bool compress = true)
	{
		WriteGameFile(path, payload, compress);
	}

	/// <summary>
	/// Reads a single chunk from disk and returns the raw FlatBuffers payload.
	/// </summary>
	public static byte[] ReadChunkFile(string path)
	{
		return ReadGameFile(path);
	}

	/// <summary>
	/// Validates that a file exists and has a valid .nrws header.
	/// </summary>
	public static bool IsValidSaveFile(string path)
	{
		if (!File.Exists(path))
			return false;
		try
		{
			using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
			if (fs.Length < HeaderSize)
				return false;
			var header = new byte[HeaderSize];
			fs.Read(header, 0, HeaderSize);
			var magic = Encoding.ASCII.GetString(header, 0, 4);
			return magic == Magic;
		}
		catch
		{
			return false;
		}
	}

	private static byte[] BuildHeader(bool compress)
	{
		var header = new byte[HeaderSize];
		var magicBytes = Encoding.ASCII.GetBytes(Magic);
		Array.Copy(magicBytes, 0, header, 0, 4);
		header[4] = (byte)((CurrentSchemaVersion >> 8) & 0xFF);
		header[5] = (byte)(CurrentSchemaVersion & 0xFF);
		header[6] = compress ? (byte)1 : (byte)0;
		header[7] = CurrentPayloadVersion;
		return header;
	}
}

/// <summary>
/// Extension for Stream.ToArray() — avoids intermediate MemoryStream.
/// </summary>
internal static class StreamExtensions
{
	public static byte[] ToArray(this Stream stream)
	{
		if (stream.CanSeek)
		{
			var buffer = new byte[stream.Length - stream.Position];
			stream.Read(buffer, 0, buffer.Length);
			return buffer;
		}
		using var ms = new MemoryStream();
		stream.CopyTo(ms);
		return ms.ToArray();
	}
}