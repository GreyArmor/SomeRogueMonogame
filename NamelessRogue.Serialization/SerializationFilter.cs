using System;

namespace NamelessRogue.Serialization;

/// <summary>
/// Marks a member to be excluded from FlatSharp serialization.
/// Used to annotate runtime-only state that should not be persisted.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
public class SerializationFilterAttribute : Attribute
{
	/// <summary>
	/// Gets or sets a description of why this member is excluded.
	/// </summary>
	public string Reason { get; set; } = "Runtime-only state";

	public SerializationFilterAttribute()
	{
	}

	public SerializationFilterAttribute(string reason)
	{
		Reason = reason;
	}
}
