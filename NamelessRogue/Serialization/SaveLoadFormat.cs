using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace NamelessRogue.Serialization;

/// <summary>
/// Represents the on-disk file format for .nrws save files.
/// Layout:
///   [4 bytes] Magic: "NRWS"
///   [2 bytes] Schema version (big-endian ushort)
///   [1 byte]  Compression flag: 0 = uncompressed, 1 = gzip
///   [1 byte]  Payload version (internal format version)
///   [N bytes] FlatBuffers payload (optional gzip-compressed)
/// </summary>
public static class SaveLoadFormat
{
	public const string Magic = "NRWS";
	public const ushort CurrentSchemaVersion = 5;
	public const byte CurrentPayloadVersion = 1;

	private const int HeaderSize = 8; // 4 magic + 2 version + 1 compression + 1 payload version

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
	/// Writes a single chunk payload to disk as a .nrws file.
	/// </summary>
	public static void WriteChunkFile(string path, byte[] payload, bool compress = true)
	{
		WriteGameFile(path, payload, compress);
	}

	/// <summary>
	/// Reads a single chunk payload from disk.
	/// </summary>
	public static byte[] ReadChunkFile(string path)
	{
		return ReadGameFile(path);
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
