using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Serialization;
using Xunit;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression tests for the terrain template marker component. The marker distinguishes
/// TerrainFurnitureFactory's singleton templates from cloned world copies and must survive
/// a save/load round trip as a presence-only marker.
/// </summary>
public class TerrainTemplateFactoryTests
{
    [Fact]
    public void TerrainTemplateMarker_RoundTrips()
    {
        var marker = new TerrainTemplateMarker();
        var bytes = ComponentMapper.SerializeComponent(marker, new SerializationContext());
        var restored = ComponentMapper.DeserializeComponent(bytes, typeof(TerrainTemplateMarker), new SerializationContext());

        Assert.IsType<TerrainTemplateMarker>(restored);
    }
}