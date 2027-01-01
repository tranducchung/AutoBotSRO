using System;
using System.Threading;
using System.Threading.Tasks;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Event;

namespace RSBot.Inventory.Subscriber;

internal static class InventoryUpdateSubscriber
{
    private static object _lock;
    private static int _sortScheduled;

    /// <summary>
    ///     Subscribes the events.
    /// </summary>
    public static void SubscribeEvents()
    {
        _lock = new object();
        EventManager.SubscribeEvent("OnInventoryUpdate", OnInventoryUpdate);
    }

    private static void OnInventoryUpdate()
    {
        var inventory = Game.Player?.Inventory;
        if (MallShoppingManager.PurchaseInProgress || inventory == null || !inventory.TryGetSortGeneration(out var generation))
        {
            Log.Debug("Skipping inventory auto-sort during an F10 purchase or exclusive inventory workflow.");
            return;
        }

        if (!PlayerConfig.Profile.Inventory.AutoSort || Interlocked.CompareExchange(ref _sortScheduled, 1, 0) != 0)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(250);
                if (!PlayerConfig.Profile.Inventory.AutoSort || Game.Player?.Inventory != inventory || MallShoppingManager.PurchaseInProgress)
                    return;

                lock (_lock)
                    inventory.SortScheduled(generation);
            }
            catch (Exception ex)
            {
                Log.Error($"Inventory auto-sort failed: {ex.Message}");
            }
            finally
            {
                Volatile.Write(ref _sortScheduled, 0);
            }
        });
    }
}
