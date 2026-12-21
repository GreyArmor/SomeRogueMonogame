using Microsoft.Xna.Framework;

namespace NamelessRogue.Engine.Components.Environment
{
	/// <summary>
	/// Street lamp: a colored light source rendered into the post-process
	/// light-strength buffer by DayNightPostProcess.
	/// </summary>
	public class StreetlightsComponent : Component
	{
		public static readonly Color DefaultColor = new Color(128, 104, 75); // warm sodium-lamp glow

		public Color Color { get; set; } = DefaultColor;

		public StreetlightsComponent() { }

		public StreetlightsComponent(Color color)
		{
			Color = color;
		}

		public override IComponent Clone()
		{
			return new StreetlightsComponent { Color = Color };
		}
	}
}