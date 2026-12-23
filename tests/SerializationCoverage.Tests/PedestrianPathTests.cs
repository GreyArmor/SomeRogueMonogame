using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.AI.Pathfinder;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Systems.Ingame;
using NamelessRogue.Engine.Utility;
using NamelessRogue.Serialization;
using Xunit;
using BoundingBox = NamelessRogue.Engine.Utility.BoundingBox;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression guard for pedestrian path persistence: the path chain references precalculated
/// navigation-graph ids that are recalculated per session, so the anchor node (location id +
/// position + type) must survive a save/load cycle and resolve against the rebuilt graph.
/// </summary>
public class PedestrianPathTests
{
    private static MacroNode Node(MacroLocation parent, string id, Vector3Int position, NodeType type = NodeType.None)
    {
        return new MacroNode(parent)
        {
            Id = id,
            RealityPosition = position,
            Type = type
        };
    }

    [Fact]
    public void FlowMoveComponent_RoundTrip_PreservesNodeAnchor()
    {
        var flow = new FlowMoveComponent
        {
            To = new Point(12, 34),
            CurrentState = PedestrianAiState.Move,
            AnchorLocationId = "building-1",
            AnchorNodePosition = new Vector3Int(5, 7, 0),
            AnchorNodeType = NodeType.CrossingLeft
        };

        var context = new SerializationContext();
        var bytes = ComponentMapper.SerializeComponent(flow, context);
        var restored = (FlowMoveComponent)ComponentMapper.DeserializeComponent(bytes, typeof(FlowMoveComponent), context);

        Assert.NotNull(restored);
        Assert.Equal("building-1", restored.AnchorLocationId);
        Assert.Equal(new Vector3Int(5, 7, 0), restored.AnchorNodePosition);
        Assert.Equal(NodeType.CrossingLeft, restored.AnchorNodeType);
        Assert.Equal(new Point(12, 34), restored.To);
        Assert.Equal(PedestrianAiState.Move, restored.CurrentState);
    }

    [Fact]
    public void ResolveSavedNode_PrefersAnchorOverCloserNodes()
    {
        var building = new MacroLocation
        {
            Id = "building-1",
            Type = LocationType.Building,
            BoundingBox = new BoundingBox(new Point(0, 0), new Point(20, 20))
        };
        building.InternalNodes.Add(Node(building, "waypoint-0", new Vector3Int(5, 5, 0)));
        building.InternalNodes.Add(Node(building, "crossing-0", new Vector3Int(10, 10, 0), NodeType.CrossingLeft));

        var navigator = new MacroNavigator();
        navigator.Locations.Add(building);

        var flow = new FlowMoveComponent
        {
            To = new Point(10, 10), // the decoy node is closest to the destination
            AnchorLocationId = "building-1",
            AnchorNodePosition = new Vector3Int(5, 5, 0),
            AnchorNodeType = NodeType.None
        };

        var resolved = PedestrianAiProcessor.ResolveSavedNode(navigator, flow, new Vector3Int(6, 6, 0));
        Assert.NotNull(resolved);
        Assert.Equal("waypoint-0", resolved.Id);
    }

    [Fact]
    public void ResolveSavedNode_FallsBackToNodeClosestToDestination()
    {
        var building = new MacroLocation
        {
            Id = "building-1",
            Type = LocationType.Building,
            BoundingBox = new BoundingBox(new Point(0, 0), new Point(20, 20))
        };
        building.InternalNodes.Add(Node(building, "waypoint-0", new Vector3Int(5, 5, 0)));
        building.InternalNodes.Add(Node(building, "waypoint-1", new Vector3Int(15, 15, 0)));

        var navigator = new MacroNavigator();
        navigator.Locations.Add(building);

        var flow = new FlowMoveComponent { To = new Point(15, 16) };

        var resolved = PedestrianAiProcessor.ResolveSavedNode(navigator, flow, new Vector3Int(14, 14, 0));
        Assert.NotNull(resolved);
        Assert.Equal("waypoint-1", resolved.Id);
    }

    [Fact]
    public void ResolveSavedNode_ReturnsNull_WhenNoLocationContainsPedestrian()
    {
        var building = new MacroLocation
        {
            Id = "building-1",
            Type = LocationType.Building,
            BoundingBox = new BoundingBox(new Point(0, 0), new Point(20, 20))
        };
        building.InternalNodes.Add(Node(building, "waypoint-0", new Vector3Int(5, 5, 0)));

        var navigator = new MacroNavigator();
        navigator.Locations.Add(building);

        var flow = new FlowMoveComponent { To = new Point(5, 5) };

        Assert.Null(PedestrianAiProcessor.ResolveSavedNode(navigator, flow, new Vector3Int(100, 100, 0)));
    }

    [Fact]
    public void MacroLocationIds_AreUnique_ForSameTemplate()
    {
        var first = BuildingFactory.NextMacroLocationId("house");
        var second = BuildingFactory.NextMacroLocationId("house");

        Assert.NotEqual(first, second);
        Assert.StartsWith("house_", first);
    }

    [Fact]
    public void ResolveSavedNode_PicksCorrectInstance_WhenSameTemplateLocationsExist()
    {
        // Two instances of the same building template now carry distinct ids, so the
        // anchor resolves to the right instance instead of the first template match.
        var first = new MacroLocation
        {
            Id = BuildingFactory.NextMacroLocationId("house"),
            Type = LocationType.Building,
            BoundingBox = new BoundingBox(new Point(0, 0), new Point(20, 20))
        };
        first.InternalNodes.Add(Node(first, "waypoint-0", new Vector3Int(5, 5, 0)));

        var second = new MacroLocation
        {
            Id = BuildingFactory.NextMacroLocationId("house"),
            Type = LocationType.Building,
            BoundingBox = new BoundingBox(new Point(30, 0), new Point(50, 20))
        };
        var anchoredNode = Node(second, "waypoint-1", new Vector3Int(40, 10, 0));
        second.InternalNodes.Add(anchoredNode);

        var navigator = new MacroNavigator();
        navigator.Locations.Add(first);
        navigator.Locations.Add(second);

        var flow = new FlowMoveComponent
        {
            To = new Point(40, 10),
            AnchorLocationId = second.Id,
            AnchorNodePosition = new Vector3Int(40, 10, 0),
            AnchorNodeType = NodeType.None
        };

        var resolved = PedestrianAiProcessor.ResolveSavedNode(navigator, flow, new Vector3Int(40, 10, 0));
        Assert.NotNull(resolved);
        Assert.Same(anchoredNode, resolved);
    }
}