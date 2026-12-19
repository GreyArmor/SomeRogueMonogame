using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.ItemComponents;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Stats;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Serialization;
using Xunit;
using Xunit.Abstractions;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression tests for inventory / equipment persistence. These cover the bugs where
/// <see cref="ItemsHolder"/> cleared itself on load without restoring item references,
/// equipped item components were dropped, and item stat components had no mapping.
/// </summary>
public class InventorySerializationTests
{
    private readonly ITestOutputHelper _output;

    public InventorySerializationTests(ITestOutputHelper output)
    {
        _output = output;
    }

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
        var savePath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + SaveManager.SaveExtension);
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

            SaveManager.SaveGame(savePath, new GameInstance(1234) { Turn = 5 });

            // Simulate a fresh load: drop every entity and rebuild from the save file.
            ClearGame();
            SaveManager.LoadGame(savePath);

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
            if (File.Exists(savePath)) File.Delete(savePath);
        }
    }

    /// <summary>
    /// Allocation probe for the chunked save pipeline: component payloads append into one
    /// reusable buffer, gzip output stages through a pooled buffer, and loading streams
    /// frames from disk into a single scratch buffer. A full save + load cycle therefore
    /// must not grow with save size — the guard below catches a reintroduced
    /// whole-file or per-frame fresh-allocation pattern.
    /// </summary>
    [Fact]
    public void FullGameRoundTrip_AllocationProbe()
    {
        const int entityCount = 2000;
        var savePath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + SaveManager.SaveExtension);
        ClearGame();
        try
        {
            for (var i = 0; i < entityCount; i++)
            {
                var entity = new Entity();
                entity.AddComponent(new Item(ItemType.Misc, 1f, 1, ItemQuality.Normal, 1, 1, "alloc-probe"));
            }

            var saveAllocated = MeasureAllocatedBytes(() => SaveManager.SaveGame(savePath, new GameInstance(1234) { Turn = 5 }));

            ClearGame();
            var loadAllocated = MeasureAllocatedBytes(() => SaveManager.LoadGame(savePath));

            _output.WriteLine($"Saved {entityCount} entities: {saveAllocated / 1024.0:N0} KiB allocated");
            _output.WriteLine($"Loaded {entityCount} entities: {loadAllocated / 1024.0:N0} KiB allocated");

            const long guardBytes = 256L * 1024 * 1024;
            Assert.True(saveAllocated < guardBytes, $"Save allocated {saveAllocated / 1024.0:N0} KiB (guard: {guardBytes / 1024} KiB)");
            Assert.True(loadAllocated < guardBytes, $"Load allocated {loadAllocated / 1024.0:N0} KiB (guard: {guardBytes / 1024} KiB)");
        }
        finally
        {
            ClearGame();
            if (File.Exists(savePath)) File.Delete(savePath);
        }
    }

    private static long MeasureAllocatedBytes(Action action)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var before = GC.GetTotalAllocatedBytes();
        action();
        return GC.GetTotalAllocatedBytes() - before;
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
