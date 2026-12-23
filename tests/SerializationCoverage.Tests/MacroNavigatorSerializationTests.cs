using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.AI.Pathfinder;
using NamelessRogue.Engine.Utility;
using NamelessRogue.Serialization;
using Xunit;
using BoundingBox = NamelessRogue.Engine.Utility.BoundingBox;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression test for macro navigation persistence: pedestrian AI depends on the
/// MacroLocation graph (location boxes, crossing boxes, waypoint nodes) surviving a
/// save/load cycle, otherwise pathfinding silently stops working after load.
/// </summary>
public class MacroNavigatorSerializationTests
{
    [Fact]
    public void MacroNavigator_RoundTrip_PreservesLocationsCrossingsAndNodes()
    {
        var navigator = new MacroNavigator();

        var building = new MacroLocation
        {
            Id = "building-1",
            Type = LocationType.Building,
            RealityPosition = new Vector3Int(10, 20, 0),
            ChunkPosition = new Vector3Int(1, 2, 0),
            BuildingPosition = new Vector3Int(3, 4, 0),
            BoundingBox = new BoundingBox(new Point(0, 0), new Point(16, 16)),
        };
        building.InternalNodes.Add(new MacroNode(building)
        {
            Id = "waypoint-0",
            RealityPosition = new Vector3Int(5, 5, 0),
        });
        navigator.Locations.Add(building);

        var crossing = new MacroLocation
        {
            Id = "crossing-1",
            Type = LocationType.CrossingHorizontal,
            BoundingBox = new BoundingBox(new Point(16, 0), new Point(32, 16)),
            CrossingBox = new BoundingBox(new Point(16, 4), new Point(32, 12)),
        };
        crossing.InternalNodes.Add(new MacroNode(crossing)
        {
            Id = "crossing-waypoint-0",
            RealityPosition = new Vector3Int(24, 8, 0),
            Type = NodeType.CrossingLeft,
        });
        // CrossingSeeds is the canonical pre-merge input that AnalyzeAndConnectLocations
        // captures before merging; it is what gets persisted.
        navigator.CrossingSeeds.Add(crossing);

        var context = new SerializationContext();
        var bytes = ComponentMapper.SerializeComponent(navigator, context);
        var restored = (MacroNavigator)ComponentMapper.DeserializeComponent(bytes, typeof(MacroNavigator), context);

        Assert.NotNull(restored);

        var restoredBuilding = Assert.Single(restored.Locations);
        Assert.Equal("building-1", restoredBuilding.Id);
        Assert.Equal(LocationType.Building, restoredBuilding.Type);
        Assert.Equal(new Vector3Int(10, 20, 0), restoredBuilding.RealityPosition);
        Assert.Equal(new Vector3Int(1, 2, 0), restoredBuilding.ChunkPosition);
        Assert.Equal(new Point(0, 0), restoredBuilding.BoundingBox.Min);
        Assert.Equal(new Point(16, 16), restoredBuilding.BoundingBox.Max);

        var node = Assert.Single(restoredBuilding.InternalNodes);
        Assert.Equal("waypoint-0", node.Id);
        Assert.Equal(new Vector3Int(5, 5, 0), node.RealityPosition);
        Assert.Same(restoredBuilding, node.ParentLocation);

        var restoredCrossing = Assert.Single(restored.Crossings);
        Assert.Equal("crossing-1", restoredCrossing.Id);
        Assert.Equal(LocationType.CrossingHorizontal, restoredCrossing.Type);
        Assert.Equal(new Point(16, 4), restoredCrossing.CrossingBox.Min);
        Assert.Equal(new Point(32, 12), restoredCrossing.CrossingBox.Max);
        Assert.Single(restored.CrossingSeeds);

        var crossingNode = Assert.Single(restoredCrossing.InternalNodes);
        Assert.Equal("crossing-waypoint-0", crossingNode.Id);
        Assert.Equal(NodeType.CrossingLeft, crossingNode.Type);
        Assert.Same(restoredCrossing, crossingNode.ParentLocation);
    }
}