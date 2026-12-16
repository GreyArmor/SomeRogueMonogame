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
			using var buffer = new MemoryStream(payload.Length + 128);
			using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
			{
				gzip.Write(payload, 0, payload.Length);
			}
			WriteChunkedFrameHeader(stream, (ulong)payload.Length, (ulong)buffer.Length);
			stream.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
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
	/// Reads and validates a chunked game save header. Throws
	/// InvalidDataException on a bad magic, truncated header, or an
	/// unsupported payload version (e.g. single-payload saves).
	/// </summary>
	public static ChunkedHeaderInfo ReadChunkedHeader(FileStream stream)
	{
		var header = new byte[ChunkedHeaderSize];
		ReadExactly(stream, header, ChunkedHeaderSize);

		var magic = Encoding.ASCII.GetString(header, 0, 4);
		if (magic != Magic)
			throw new InvalidDataException($"Invalid .nrws file: bad magic '{magic}'");

		var schemaVersion = (ushort)((header[4] << 8) | header[5]);
		var compressed = header[6] != 0;
		var payloadVersion = header[7];

		if (payloadVersion != ChunkedPayloadVersion)
			throw new InvalidDataException($"Unsupported .nrws payload version {payloadVersion}; expected chunked format (version {ChunkedPayloadVersion}). Schema version {schemaVersion}.");

		var seed = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(8));
		var turn = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(12));
		return new ChunkedHeaderInfo(seed, turn, compressed);
	}

	/// <summary>
	/// Reads the next chunked game save frame and decompresses it into an
	/// exact-length buffer. Returns null at the clean end of the frame stream.
	/// </summary>
	public static byte[] ReadChunkedFrame(FileStream stream, bool compress)
	{
		var frameHeader = new byte[FrameHeaderSize];
		var read = 0;
		while (read < FrameHeaderSize)
		{
			var got = stream.Read(frameHeader, read, FrameHeaderSize - read);
			if (got == 0)
				break;
			read += got;
		}
		if (read == 0)
			return null; // clean end of frames
		if (read < FrameHeaderSize)
			throw new InvalidDataException("Invalid .nrws file: truncated frame header");

		var uncompressedSize = BinaryPrimitives.ReadUInt64BigEndian(frameHeader.AsSpan(0));
		var compressedSize = BinaryPrimitives.ReadUInt64BigEndian(frameHeader.AsSpan(8));
		if (uncompressedSize > (ulong)int.MaxValue || compressedSize > (ulong)int.MaxValue)
			throw new InvalidDataException("Invalid .nrws file: frame size out of range");

		var uncompressed = (int)uncompressedSize;
		var output = new byte[uncompressed];
		if (!compress)
		{
			ReadExactly(stream, output, uncompressed);
			return output;
		}

		var compressedBuffer = ArrayPool<byte>.Shared.Rent((int)compressedSize);
		try
		{
			ReadExactly(stream, compressedBuffer, (int)compressedSize);
			using var gzip = new GZipStream(new MemoryStream(compressedBuffer, 0, (int)compressedSize), CompressionMode.Decompress);
			var written = 0;
			while (written < uncompressed)
			{
				var got = gzip.Read(output, written, uncompressed - written);
				if (got == 0)
					break;
				written += got;
			}
			if (written != uncompressed)
				throw new InvalidDataException("Invalid .nrws file: gzip stream ended early");
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(compressedBuffer);
		}
		return output;
	}

	/// <summary>
	/// Repositions the stream to the first frame of a chunked game save,
	/// just past the file header.
	/// </summary>
	public static void RewindChunkedFrames(FileStream stream)
	{
		stream.Seek(ChunkedHeaderSize, SeekOrigin.Begin);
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