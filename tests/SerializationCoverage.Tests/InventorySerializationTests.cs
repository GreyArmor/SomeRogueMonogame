using System.Linq;
using System.Reflection;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.ItemComponents;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Stats;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization;
using Xunit;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression tests for inventory / equipment persistence. These cover the bugs where
/// <see cref="ItemsHolder"/> cleared itself on load without restoring item references,
/// equipped item components were dropped, and item stat components had no mapping.
/// </summary>
public class InventorySerializationTests
{
    [Fact]
    public void ItemsHolder_RoundTripsItemReferences()
    {
        var item = CreateItem("test-item", "drink.png");
        var holder = new ItemsHolder();
        holder.Items.Add(item);

        var bytes = ComponentMapper.SerializeComponent(holder, new SerializationContext());
        var restored = (ItemsHolder)ComponentMapper.DeserializeComponent(
            bytes, typeof(ItemsHolder), new SerializationContext());

        Assert.Single(restored.Items);
        Assert.Equal(item.Id, restored.Items[0].Id);
    }

    [Fact]
    public void EquipmentSlots_RestoreEquippedItemAndRuntimeReferences()
    {
        var item = CreateItem("equipped-item", "helmet.png");
        var equipment = new Equipment(Slot.Head);
        item.AddComponent(equipment);

        var originalHolder = new ItemsHolder();
        var originalModifiers = new ModifiersCollection();
        var originalOwner = new Entity();
        originalOwner.AddComponent(originalHolder);
        originalOwner.AddComponent(originalModifiers);

        var originalSlots = new EquipmentSlots(originalHolder, originalModifiers, null);
        originalSlots.Slots.First(slot => slot.Item1 == Slot.Head).Item2.Equipment = equipment;
        originalOwner.AddComponent(originalSlots);

        var bytes = ComponentMapper.SerializeComponent(originalSlots, new SerializationContext());

        var context = new SerializationContext();
        var restored = (EquipmentSlots)ComponentMapper.DeserializeComponent(
            bytes, typeof(EquipmentSlots), context);

        // Bind the restored component to a fresh owner so its runtime links can be resolved.
        var restoredOwner = new Entity();
        restoredOwner.AddComponent(new ItemsHolder());
        restoredOwner.AddComponent(new ModifiersCollection());
        restoredOwner.AddComponent(restored);
        context.RunLinkFixups();

        var headSlot = restored.Slots.First(slot => slot.Item1 == Slot.Head).Item2;
        Assert.NotNull(headSlot.Equipment);
        Assert.Equal(item.Id, headSlot.Equipment.ParentEntityId);
        Assert.NotNull(restored.Holder);
        Assert.NotNull(restored.ModifiersCollection);
    }

    [Fact]
    public void WeaponStats_RoundTripAllFields()
    {
        var stats = new WeaponStats(
            minimumDamage: 3,
            maximumDamage: 9,
            range: 12,
            attackType: AttackType.Ranged,
            ammoType: AmmoType.MediumCaliber,
            ammoInClip: 8,
            currentAmmo: 5)
        {
            DamageType = DamageType.Flame
        };

        var bytes = ComponentMapper.SerializeComponent(stats, new SerializationContext());
        var restored = (WeaponStats)ComponentMapper.DeserializeComponent(
            bytes, typeof(WeaponStats), new SerializationContext());

        Assert.Equal(stats.MinimumDamage, restored.MinimumDamage);
        Assert.Equal(stats.MaximumDamage, restored.MaximumDamage);
        Assert.Equal(stats.Range, restored.Range);
        Assert.Equal(stats.AttackType, restored.AttackType);
        Assert.Equal(stats.DamageType, restored.DamageType);
        Assert.Equal(stats.AmmoType, restored.AmmoType);
        Assert.Equal(stats.AmmoInClip, restored.AmmoInClip);
        Assert.Equal(stats.CurrentAmmo, restored.CurrentAmmo);
    }

    [Fact]
    public void FullGameRoundTrip_RestoresInventoryAndItemStats()
    {
        ClearGame();
        try
        {
            var item = CreateItem("roundtrip-item", "gunIcon.png");
            item.AddComponent(new WeaponStats(1, 5, 7, AttackType.Ranged, AmmoType.MediumCaliber, 4, 2));

            var holder = new ItemsHolder();
            holder.Items.Add(item);

            var player = new Entity();
            player.AddComponent(new Player());
            player.AddComponent(holder);

            var playerId = player.Id;
            var itemId = item.Id;

            var saveData = ComponentSerializer.SerializeGameInstance(null, new SerializationContext());

            // Simulate a fresh load: drop every entity and rebuild from the payload.
            ClearGame();
            ComponentSerializer.DeserializeGameInstance(saveData, new SerializationContext());

            var restoredPlayer = EntityInfrastructureManager.GetEntity(playerId);
            Assert.NotNull(restoredPlayer);

            var restoredHolder = restoredPlayer.GetComponentOfType<ItemsHolder>();
            Assert.NotNull(restoredHolder);
            Assert.Single(restoredHolder.Items);
            Assert.Equal(itemId, restoredHolder.Items[0].Id);

            var restoredStats = restoredHolder.Items[0].GetComponentOfType<WeaponStats>();
            Assert.NotNull(restoredStats);
            Assert.Equal(7, restoredStats.Range);
        }
        finally
        {
            ClearGame();
        }
    }

    /// <summary>
    /// The clear method is internal to the game assembly; reflection keeps the test project
    /// from needing InternalsVisibleTo just to reset static registry state.
    /// </summary>
    private static void ClearGame()
    {
        typeof(EntityInfrastructureManager)
            .GetMethod("ClearGame", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, null);
    }

    private static Entity CreateItem(string author, string icon)
    {
        var item = new Entity();
        item.AddComponent(new Item(ItemType.Consumable, 0f, 10, ItemQuality.Normal, 1, 1, author));
        item.AddComponent(new UiIconComponent(icon));
        return item;
    }
}
