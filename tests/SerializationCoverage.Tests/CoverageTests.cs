using System;
using NamelessRogue.Engine.Components.AI.NonPlayerCharacter;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.UI;
using NamelessRogue.Engine.Systems.Map;
using NamelessRogue.Serialization;
using Xunit;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression guard for components that were silently losing their data on save/load because
/// they had neither a serialization table nor a marker entry in <see cref="ComponentMapper"/>.
/// Each type below must stay covered. ComponentMapper.GetUncoveredComponentTypes() surfaces the
/// full set of types missing from both lists; most remaining ones are runtime-transient (input,
/// UI links, 3D geometry, camera) and intentionally not persisted.
/// </summary>
public class CoverageTests
{
    [Theory]
    [InlineData(typeof(Screen))]                  // rendering-only viewport; dimensions persisted
    [InlineData(typeof(TergeterComponent))]      // transient targeting state; presence only
    [InlineData(typeof(WorldMapCameraComponent))] // map camera pan/zoom persisted
    [InlineData(typeof(Interactable))]           // marker
    [InlineData(typeof(Furniture))]              // marker
    [InlineData(typeof(PhantomEntity))]          // marker
    [InlineData(typeof(TerrainTemplateMarker))]  // terrain template singleton marker
    [InlineData(typeof(DialogComponent))]        // dialog library id persisted
    [InlineData(typeof(AIControlled))]           // affinity persisted (NPC AI signature)
    [InlineData(typeof(AbilityHolder))]          // ability entity references persisted
    [InlineData(typeof(AbilityBinder))]          // ability -> key bindings persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.ItemComponents.ItemsHolder))] // inventory item refs persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.ItemComponents.EquipmentSlots))] // equipped item refs persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.ItemComponents.Equipment))] // item slot requirements persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.ItemComponents.WeaponStats))] // item weapon stats persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.Stats.ArmorStats))] // item armor stats persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.Stats.ResistanceStat))] // item resist stats persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.AI.Pathfinder.MacroNavigator))] // pedestrian navigation graph persisted
    [InlineData(typeof(NamelessRogue.Engine.Components.AI.Pathfinder.FlowMoveComponent))] // pedestrian path state persisted
    public void ComponentIsCoveredByMapper(Type componentType)
    {
        Assert.DoesNotContain(componentType, ComponentMapper.GetUncoveredComponentTypes());
    }
}
