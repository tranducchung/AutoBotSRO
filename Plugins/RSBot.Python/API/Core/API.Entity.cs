using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Python.Runtime;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Extensions;
using RSBot.Core.Objects;
using RSBot.Core.Objects.Skill;
using RSBot.Core.Objects.Spawn;
using RSBot.General.Components;
using RSBot.Python.Runtime;

namespace RSBot.Python.API.Core
{
    public class EntityAPI : IPythonPlugin
    {
        private int _storageMovementRunning;

        /// <summary>
        /// Unique module name of the plugin.
        /// </summary>
        public string ModuleName => "entity";

        public void Init(PythonContext context) { }

        private static string GetCosType(byte typeId)
        {
            return typeId switch
            {
                1 => "Transport",
                2 => "Job Transport",
                3 => "Growth",
                4 => "Ability",
                9 => "Fellow",
                _ => "Unknown",
            };
        }

        public PyList get_pets()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                    return result;
                if (!SpawnManager.TryGetEntities<SpawnedCos>(out var pets))
                    return result;

                foreach (var cos in pets)
                {
                    if (cos == null)
                        continue;
                    var pyItem = PythonData.Dict(
                        ("uid", cos.UniqueId),
                        ("model", cos.Id),
                        ("servername", cos.Record.CodeName),
                        ("name", cos.Record.GetRealName()),
                        ("type", GetCosType(cos.Record.TypeID4)),
                        ("state", cos.State.LifeState.ToString()),
                        ("owner", cos.OwnerName),
                        ("owner_id", cos.OwnerUniqueId),
                        ("x", cos.Position.X),
                        ("y", cos.Position.Y),
                        ("z", cos.Position.ZOffset),
                        ("distance", cos.DistanceToPlayer),
                        ("hp", cos.Health),
                        ("max_hp", cos.Record.MaxHealth)
                    );
                    result.Append(pyItem);
                }
                return result;
            }
        }

        public PyList get_monsters()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                    return result;
                if (!SpawnManager.TryGetEntities<SpawnedMonster>(out var monsters))
                    return new PyList();

                foreach (var monster in monsters)
                {
                    if (monster == null)
                        continue;
                    var pyItem = PythonData.Dict(
                        ("uid", monster.UniqueId),
                        ("model", monster.Id),
                        ("servername", monster.Record.CodeName),
                        ("name", monster.Record.GetRealName()),
                        ("type", monster.Rarity.GetName()),
                        ("x", monster.Position.X.ToString()),
                        ("y", monster.Position.Y.ToString()),
                        ("z", monster.Position.ZOffset.ToString()),
                        ("region", monster.Position.Region.Id.ToString()),
                        ("region_name", Game.ReferenceManager.GetTranslation(monster.Position.Region.ToString())),
                        ("distance", monster.DistanceToPlayer.ToString()),
                        ("hp", monster.Health.ToString()),
                        ("max_hp", monster.MaxHealth.ToString())
                    );
                    result.Append(pyItem);
                }
                return result;
            }
        }

        public PyList get_party()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                    return result;
                if (!Game.Party.IsInParty)
                    return result;

                var members = Game.Party.Members;

                foreach (var member in members)
                {
                    if (member == null)
                        continue;
                    var pyItem = PythonData.Dict(
                        ("uid", member.MemberId),
                        ("player_id", member.Player?.UniqueId ?? 0),
                        ("name", member.Name),
                        ("level", member.Level),
                        ("guild", member.Guild),
                        ("mastery1_id", member.MasteryId1),
                        ("mastery2_id", member.MasteryId2),
                        ("hp_percentage", Convert.ToByte(member.HealthMana.ToString("X2")[0].ToString(), 16) * 10),
                        ("mp_percentage", Convert.ToByte(member.HealthMana.ToString("X2")[1].ToString(), 16) * 10),
                        ("x", member.Player?.Position.X.ToString() ?? ""),
                        ("y", member.Player?.Position.Y.ToString() ?? ""),
                        ("z", member.Player?.Position.ZOffset.ToString() ?? ""),
                        ("region", member.Player?.Position.Region.Id.ToString() ?? ""),
                        (
                            "region_name",
                            Game.ReferenceManager.GetTranslation(member.Player?.Position.Region.ToString() ?? "")
                        ),
                        ("distance", member.Player?.DistanceToPlayer.ToString() ?? "")
                    );
                    result.Append(pyItem);
                }

                return result;
            }
        }

        public PyList get_players()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                {
                    return result;
                }
                if (!SpawnManager.TryGetEntities<SpawnedPlayer>(out var players))
                    return new PyList();

                foreach (var player in players)
                {
                    if (player == null)
                        continue;
                    var pyItem = PythonData.Dict(
                        ("uid", player.UniqueId),
                        ("name", player.Name),
                        ("guild", player.Guild.Name),
                        ("x", player.Position.X.ToString()),
                        ("y", player.Position.Y.ToString()),
                        ("z", player.Position.ZOffset.ToString()),
                        ("region", player.Position.Region.Id.ToString()),
                        ("region_name", Game.ReferenceManager.GetTranslation(player.Position.Region.ToString())),
                        ("distance", player.DistanceToPlayer.ToString())
                    );
                    result.Append(pyItem);
                }
                return result;
            }
        }

        public PyList get_npcs()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                {
                    return result;
                }
                if (!SpawnManager.TryGetEntities<SpawnedNpcNpc>(out var entities))
                    return new PyList();
                foreach (var entity in entities)
                {
                    if (entity == null)
                        continue;
                    var pyItem = PythonData.Dict(
                        ("uid", entity.UniqueId),
                        ("model", entity.Id),
                        ("servername", entity.Record.CodeName),
                        ("name", entity.Record.GetRealName()),
                        ("x", entity.Position.X.ToString()),
                        ("y", entity.Position.Y.ToString()),
                        ("z", entity.Position.ZOffset.ToString()),
                        ("region", entity.Position.Region.Id.ToString()),
                        ("region_name", Game.ReferenceManager.GetTranslation(entity.Position.Region.ToString())),
                        ("distance", entity.DistanceToPlayer.ToString())
                    );
                    result.Append(pyItem);
                }
                return result;
            }
        }

        public PyDict get_character()
        {
            using (Py.GIL())
            {
                var player = Game.Player;
                if (player == null)
                    return new PyDict();
                var position = player.Position;
                var serverName = Game.JoinedServer ?? Serverlist.Joining?.Name ?? string.Empty;

                return PythonData.Dict(
                    ("name", player.Name ?? string.Empty),
                    ("server", serverName),
                    ("guild", player.GuildName ?? string.Empty),
                    ("uid", player.UniqueId),
                    ("model", player.Id),
                    ("x", player.Position.X),
                    ("y", player.Position.Y),
                    ("z", player.Position.ZOffset),
                    ("region", player.Position.Region.Id),
                    ("region_name", Game.ReferenceManager.GetTranslation(player.Position.Region.ToString())),
                    ("hp", player.Health),
                    ("mp", player.Mana),
                    ("max_hp", player.MaximumHealth),
                    ("max_mp", player.MaximumMana),
                    ("exp", player.Experience),
                    ("max_exp", Game.ReferenceManager.GetRefLevel(player.Level).Exp_C),
                    ("sp", player.SkillPoints),
                    ("gold", player.Gold),
                    ("level", player.Level),
                    ("berserker", player.BerzerkPoints)
                );
            }
        }

        public PyDict get_position()
        {
            using (Py.GIL())
            {
                if (Game.Player == null)
                    return new PyDict();

                Position pos = Game.Player.Position;

                return PythonData.Dict(("x", pos.X), ("y", pos.Y), ("z", pos.ZOffset), ("region", pos.Region.Id));
            }
        }

        public PyList get_active_skills()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                    return result;

                foreach (var skill in Game.Player.State.ActiveBuffs)
                {
                    var pySkill = PythonData.Dict(
                        ("id", skill.Id),
                        ("name", skill.Record.GetRealName()),
                        ("servername", skill.Record.UI_SkillName),
                        ("can_cast", skill.CanBeCasted),
                        ("cooldown", skill.HasCooldown)
                    );
                    result.Append(pySkill);
                }
                return result;
            }
        }

        public PyList get_skills()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                    return result;

                foreach (SkillInfo skill in Game.Player.Skills.KnownSkills)
                {
                    if (skill == null)
                        continue;

                    var pySkill = PythonData.Dict(
                        ("name", skill.Record.GetRealName()),
                        ("id", skill.Id),
                        ("servername", skill.Record.UI_SkillName),
                        ("can_cast", skill.CanBeCasted),
                        ("on_cooldown", skill.HasCooldown),
                        ("reuse_time", skill.Record.Action_ReuseDelay),
                        ("duration", skill.Record.Action_ActionDuration.ToString()),
                        (
                            "mastery",
                            Game.ReferenceManager.GetRefSkillMastery(
                                Convert.ToUInt32(skill.Record.ReqCommon_Mastery1)
                            ).Name
                        ),
                        ("mastery_id", skill.Record.ReqCommon_Mastery1),
                        ("group", skill.Record.Basic_Group),
                        ("level", skill.Record.Basic_Level.ToString()),
                        (
                            "type",
                            skill.IsAttack ? "Attack"
                            : skill.IsDot ? "Dot"
                            : skill.IsImbue ? "Imbue"
                            : skill.IsPassive ? "Passive"
                            : ""
                        )
                    );
                    result.Append(pySkill);
                }
                return result;
            }
        }

        public PyList get_mastery()
        {
            using (Py.GIL())
            {
                var result = new PyList();
                if (Game.Player == null)
                    return result;

                foreach (MasteryInfo mastery in Game.Player.Skills.Masteries)
                {
                    var pySkill = PythonData.Dict(
                        ("name", Game.ReferenceManager.GetRefSkillMastery(Convert.ToUInt32(mastery.Id)).Name),
                        ("id", mastery.Id),
                        ("level", mastery.Level)
                    );
                    result.Append(pySkill);
                }
                return result;
            }
        }

        /// <summary>
        /// Starts the Guild Storage + Restock workflow. Coordinates are world X/Y from the plugin UI;
        /// a value of 0 for both X and Y of a point means "use the built-in default".
        /// </summary>
        public bool move_to_guild_storage_then_restock_mall(
            float guildNpcX,
            float guildNpcY,
            float blacksmithX,
            float blacksmithY,
            float restockX,
            float restockY
        ) => StartGuildStorageMovement(guildNpcX, guildNpcY, blacksmithX, blacksmithY, restockX, restockY);

        public bool stop_guild_storage_restock()
        {
            var state = Interlocked.CompareExchange(ref _storageMovementRunning, 2, 1);
            if (state == 1)
            {
                Log.Notify("Stop requested for the Guild Storage + Restock workflow.");
                return true;
            }

            if (state == 2)
            {
                Log.Notify("Guild Storage + Restock workflow is already stopping.");
                return true;
            }

            Log.Notify("No Guild Storage + Restock workflow is currently running.");
            return false;
        }

        private bool IsStorageMovementStopRequested() => Volatile.Read(ref _storageMovementRunning) == 2;

        private sealed class GuildStorageRoute
        {
            public Position GuildNpcAnchor { get; set; }
            public Position Blacksmith { get; set; }
            public Position Restock { get; set; }
        }

        private const string GuildStorageNpcCodeName = "NPC_CH_GENARAL_SP";
        private const float GuildStorageNpcSearchRadius = 20f;

        /// <summary>
        /// Finds the guild storage NPC closest to the anchor. The known code name is preferred when several NPCs are in range.
        /// </summary>
        private static SpawnedNpcNpc FindGuildStorageNpc(IEnumerable<SpawnedNpcNpc> npcs, Position anchor) =>
            npcs
                .Where(npc => npc?.Record != null && npc.Position.DistanceTo(anchor) <= GuildStorageNpcSearchRadius)
                .OrderBy(npc => npc.Record.CodeName == GuildStorageNpcCodeName ? 0 : 1)
                .ThenBy(npc => npc.Position.DistanceTo(anchor))
                .FirstOrDefault();

        private static Position ResolveUiPosition(float x, float y, Position fallback, float zOffset)
        {
            if (x == 0 && y == 0)
                return fallback;

            return new Position(x, y) { ZOffset = zOffset };
        }

        private bool StartGuildStorageMovement(
            float guildNpcX,
            float guildNpcY,
            float blacksmithX,
            float blacksmithY,
            float restockX,
            float restockY
        )
        {
            var player = Game.Player;
            if (player == null)
            {
                Log.Warn("Cannot walk to guild storage: no character is loaded.");
                return false;
            }

            if (Kernel.Bot?.Running == true || ScriptManager.Running)
            {
                Log.Warn("Stop the bot and any running script before walking to the guild storage NPC.");
                return false;
            }

            var defaultGuildAnchor = new Position(new Region(25255), 1027f, 569.8f, player.Position.ZOffset);
            var route = new GuildStorageRoute
            {
                GuildNpcAnchor = ResolveUiPosition(guildNpcX, guildNpcY, defaultGuildAnchor, player.Position.ZOffset),
                Blacksmith = ResolveUiPosition(blacksmithX, blacksmithY, new Position(6372f, 1099f), player.Position.ZOffset),
                Restock = ResolveUiPosition(restockX, restockY, new Position(6383f, 1116f), player.Position.ZOffset),
            };

            var guildStorageNpc = SpawnManager.TryGetEntities<SpawnedNpcNpc>(out var npcs)
                ? FindGuildStorageNpc(npcs, route.GuildNpcAnchor)
                : null;

            var destination = guildStorageNpc?.Position ?? route.GuildNpcAnchor;
            var npcId = guildStorageNpc?.UniqueId ?? 0;
            var npcName = guildStorageNpc?.Record?.GetRealName() ?? "guild storage NPC";
            var distanceToGuildStorage = player.Position.DistanceTo(destination);
            if (guildStorageNpc != null)
            {
                Log.Debug($"Found guild storage NPC [{npcName}] code={guildStorageNpc.Record.CodeName}, UID={npcId}, X={destination.X:0.##}, Y={destination.Y:0.##}, distance={distanceToGuildStorage:0.##}m.");
            }
            else
            {
                Log.Notify($"Guild storage NPC is not spawned yet; navigating to the guild NPC coordinates X={destination.X:0.##}, Y={destination.Y:0.##}, distance={distanceToGuildStorage:0.##}m.");
            }

            if (Interlocked.CompareExchange(ref _storageMovementRunning, 1, 0) != 0)
            {
                Log.Warn("Already walking to a storage NPC or running a chained movement task.");
                return false;
            }

            var inventory = player.Inventory;
            if (inventory == null || !inventory.TryBeginExclusiveWorkflow())
            {
                Interlocked.Exchange(ref _storageMovementRunning, 0);
                Log.Warn("Cannot start Guild Storage + Restock while character inventory is unavailable, sorting, or in another workflow.");
                return false;
            }

            var playerId = player.UniqueId;
            Log.Notify($"Starting guild storage, then move to X={route.Restock.X:0.##}, Y={route.Restock.Y:0.##} and restock F10. Walking to [{npcName}]...");
            _ = Task.Run(() => WalkToGuildStorageNpc(player, inventory, playerId, npcId, destination, npcName, route));
            return true;
        }

        private void WalkToGuildStorageNpc(Player player, CharacterInventory inventory, uint playerId, uint npcId, Position destination, string npcName, GuildStorageRoute route)
        {
            try
            {
                if (IsStorageMovementStopRequested())
                {
                    Log.Notify("Guild Storage + Restock workflow stopped before preparation.");
                    return;
                }

                if (Game.Player != player || player.UniqueId != playerId)
                {
                    Log.Warn("Stopped before guild-storage preparation because the character changed or disconnected.");
                    return;
                }

                if (Kernel.Bot?.Running == true || ScriptManager.Running)
                {
                    Log.Warn("Stopped before guild-storage preparation because the bot or a script started running.");
                    return;
                }

                if (!MallShoppingManager.EnsureWildpigScrollAndUse(() => IsStorageMovementStopRequested()))
                    return;

                var vigorPotionStackCount = GetVigorPotionStackCount(player);
                if (!MallShoppingManager.UnequipNasrunForSale(
                    vigorPotionStackCount,
                    () => IsStorageMovementStopRequested(),
                    out var nasrunAvatarSlot,
                    out var nasrunItemCodeName
                ))
                    return;

                if (!MoveVigorPotionsFromAbilityPetToPlayer(player, playerId, out var hasVigorPotions))
                    return;

                if (!MoveEquipmentFromAbilityPetToPlayer(player, playerId))
                    return;

                if ((hasVigorPotions || nasrunAvatarSlot != null)
                    && !WalkToBlacksmithAndSellPreparationItems(player, playerId, route.Blacksmith, nasrunItemCodeName, hasVigorPotions))
                    return;

                if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(player.Position, destination, out var path))
                {
                    Log.Warn("Could not calculate a walkable route to the guild storage NPC.");
                    return;
                }

                var pathIndex = 0;
                var loggedWaypointIndex = -1;
                var noProgressCount = 0;
                for (var step = 0; step < 1000; step++)
                {
                    if (IsStorageMovementStopRequested())
                    {
                        Log.Notify("Guild Storage + Restock workflow stopped while walking to the NPC.");
                        return;
                    }

                    if (Game.Player != player || player.UniqueId != playerId)
                    {
                        Log.Warn("Stopped walking to guild storage because the character changed or disconnected.");
                        return;
                    }

                    if (Kernel.Bot?.Running == true || ScriptManager.Running)
                    {
                        Log.Warn("Stopped walking to guild storage because the bot or a script started running.");
                        return;
                    }

                    if (SpawnManager.TryGetEntities<SpawnedNpcNpc>(out var nearbyNpcs))
                    {
                        var spawnedGuildStorageNpc = FindGuildStorageNpc(nearbyNpcs, route.GuildNpcAnchor);
                        if (spawnedGuildStorageNpc != null)
                        {
                            var spawnedPosition = spawnedGuildStorageNpc.Position;
                            if (npcId != spawnedGuildStorageNpc.UniqueId || destination.DistanceTo(spawnedPosition) > 3)
                            {
                                npcId = spawnedGuildStorageNpc.UniqueId;
                                destination = spawnedPosition;
                                npcName = spawnedGuildStorageNpc.Record.GetRealName();
                                Log.Notify($"Guild storage NPC [{npcName}] is spawned (UID={npcId}); recalculating route to its exact position.");
                                if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(player.Position, destination, out path))
                                {
                                    Log.Warn("Could not recalculate the walkable route to the spawned guild storage NPC.");
                                    return;
                                }

                                pathIndex = 0;
                                loggedWaypointIndex = -1;
                                noProgressCount = 0;
                            }
                        }
                    }

                    var current = player.Position;
                    while (pathIndex < path.Count && current.DistanceTo(path[pathIndex]) <= 3)
                        pathIndex++;

                    if (pathIndex >= path.Count)
                    {
                        if (current.DistanceTo(destination) > 3)
                        {
                            if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(current, destination, out path))
                            {
                                Log.Warn("The route ended before reaching the guild NPC, and route recalculation failed.");
                                return;
                            }

                            pathIndex = 0;
                            loggedWaypointIndex = -1;
                            continue;
                        }

                        if (npcId == 0 || !SpawnManager.TryGetEntity<SpawnedNpcNpc>(npcId, out _))
                        {
                            Log.Notify("Reached the guild NPC coordinates; waiting for the NPC to appear...");
                            for (var attempt = 0; attempt < 20; attempt++)
                            {
                                if (IsStorageMovementStopRequested())
                                {
                                    Log.Notify("Guild Storage + Restock workflow stopped while waiting for the storage NPC.");
                                    return;
                                }

                                if (SpawnManager.TryGetEntities<SpawnedNpcNpc>(out var waitingNpcs))
                                {
                                    var spawnedGuildStorageNpc = FindGuildStorageNpc(waitingNpcs, route.GuildNpcAnchor);
                                    if (spawnedGuildStorageNpc != null)
                                    {
                                        npcId = spawnedGuildStorageNpc.UniqueId;
                                        npcName = spawnedGuildStorageNpc.Record.GetRealName();
                                        destination = spawnedGuildStorageNpc.Position;
                                        Log.Notify($"Found guild storage NPC [{npcName}] code={spawnedGuildStorageNpc.Record.CodeName}, UID={npcId}.");
                                        break;
                                    }
                                }

                                Thread.Sleep(500);
                            }
                        }

                        if (npcId == 0 || !SpawnManager.TryGetEntity<SpawnedNpcNpc>(npcId, out _))
                        {
                            Log.Warn($"Arrived at the guild NPC coordinates, but no guild storage NPC was found within {GuildStorageNpcSearchRadius:0}m; stopping. Check the guild NPC coordinates in the plugin UI.");
                            return;
                        }

                        if (current.DistanceTo(destination) > 3)
                        {
                            if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(current, destination, out path))
                            {
                                Log.Warn("Could not route from the known guild-storage location to the spawned NPC.");
                                return;
                            }

                            pathIndex = 0;
                            loggedWaypointIndex = -1;
                            continue;
                        }

                        if (IsStorageMovementStopRequested())
                        {
                            Log.Notify("Guild Storage + Restock workflow stopped before opening storage.");
                            return;
                        }

                        Log.Notify($"Arrived near guild storage NPC [{npcName}] (UID={npcId}). Opening guild storage...");
                        if (!ShoppingManager.OpenGuildStorageAtNpc(npcId))
                            return;

                        if (IsStorageMovementStopRequested())
                        {
                            Log.Notify("Guild Storage + Restock workflow stopped after guild storage.");
                            return;
                        }

                        var restockPosition = new Position(route.Restock.X, route.Restock.Y) { ZOffset = player.Position.ZOffset };
                        Log.Notify($"Guild storage workflow completed. Walking to the F10 restock position X={restockPosition.X:0.##}, Y={restockPosition.Y:0.##}...");
                        if (!WalkToPosition(player, playerId, restockPosition))
                            return;

                        if (IsStorageMovementStopRequested())
                        {
                            Log.Notify("Guild Storage + Restock workflow stopped before F10 restock.");
                            return;
                        }

                        Log.Notify("Arrived at the F10 restock position; starting F10 item restock.");
                        if (!MallShoppingManager.RestockTargetItems(
                            () => IsStorageMovementStopRequested(),
                            nasrunAvatarSlot,
                            nasrunItemCodeName,
                            sortAfterRestock: false
                        ))
                            return;

                        var sortDeadline = DateTime.UtcNow.AddSeconds(15);
                        while (Game.Player == player && player.Inventory == inventory && player.InAction
                            && !IsStorageMovementStopRequested() && DateTime.UtcNow < sortDeadline)
                            Thread.Sleep(100);

                        if (IsStorageMovementStopRequested())
                        {
                            Log.Notify("Guild Storage + Restock stopped before final inventory sorting.");
                            return;
                        }

                        if (Game.Player != player || player.Inventory != inventory || player.InAction)
                        {
                            Log.Warn("Final inventory sorting was skipped because the character changed, disconnected, or remained busy.");
                            return;
                        }

                        Log.Notify("All Guild Storage + Restock steps completed; sorting character inventory.");
                        if (!inventory.SortForExclusiveWorkflow(() => IsStorageMovementStopRequested()))
                            Log.Warn("Final inventory sorting was stopped or could not start.");
                        return;
                    }

                    var waypoint = path[pathIndex];
                    if (loggedWaypointIndex != pathIndex)
                    {
                        Log.Debug($"Guild-storage route waypoint {pathIndex + 1}/{path.Count}: X={waypoint.X:0.##}, Y={waypoint.Y:0.##}, distance={current.DistanceTo(waypoint):0.##}m.");
                        loggedWaypointIndex = pathIndex;
                    }

                    var distanceBeforeMove = current.DistanceTo(waypoint);
                    if (!MoveOneStep(player, current, waypoint))
                    {
                        noProgressCount++;
                    }
                    else
                    {
                        var distanceAfterMove = player.Position.DistanceTo(waypoint);
                        noProgressCount = distanceAfterMove < distanceBeforeMove - 0.5 ? 0 : noProgressCount + 1;
                    }

                    if (noProgressCount >= 3)
                    {
                        Log.Warn("Movement made no progress on the guild-storage route; recalculating path from the current position.");
                        if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(player.Position, destination, out path))
                        {
                            Log.Warn("Could not find an alternate walkable route to the guild storage NPC.");
                            return;
                        }

                        pathIndex = 0;
                        loggedWaypointIndex = -1;
                        noProgressCount = 0;
                    }
                }

                Log.Warn("Stopped walking to guild storage after reaching the movement safety limit.");
            }
            catch (Exception ex)
            {
                Log.Error($"Walking to guild storage NPC failed: {ex.Message}");
            }
            finally
            {
                inventory.EndExclusiveWorkflow();
                Interlocked.Exchange(ref _storageMovementRunning, 0);
            }
        }

        private bool WalkToBlacksmithAndSellPreparationItems(
            Player player,
            uint playerId,
            Position blacksmithPosition,
            string nasrunItemCodeName,
            bool hasVigorPotions
        )
        {
            blacksmithPosition = new Position(blacksmithPosition.X, blacksmithPosition.Y) { ZOffset = player.Position.ZOffset };
            var itemsToSell = new[] { nasrunItemCodeName, hasVigorPotions ? "ITEM_ETC_ALL_POTION_05" : null }
                .Where(itemCodeName => !string.IsNullOrWhiteSpace(itemCodeName))
                .ToList();
            Log.Notify($"Walking to X={blacksmithPosition.X:0.##}, Y={blacksmithPosition.Y:0.##} to sell prepared items: {string.Join(", ", itemsToSell)}.");
            if (!WalkToPosition(player, playerId, blacksmithPosition))
                return false;

            if (IsStorageMovementStopRequested())
            {
                Log.Notify("Guild Storage + Restock workflow stopped before selling preparation items.");
                return false;
            }

            if (!SpawnManager.TryGetEntities<SpawnedNpcNpc>(out var nearbyNpcs))
            {
                Log.Warn("Cannot sell preparation items: nearby NPC list is unavailable at the blacksmith location.");
                return false;
            }

            var blacksmith = nearbyNpcs
                .Where(npc =>
                    npc?.Record != null
                    && (npc.Record.CodeName.Contains("WEAPON", StringComparison.OrdinalIgnoreCase)
                        || npc.Record.CodeName.Contains("SMITH", StringComparison.OrdinalIgnoreCase))
                    && Game.ReferenceManager.GetRefShopGroup(npc.Record.CodeName) != null
                )
                .OrderBy(npc => npc.Position.DistanceTo(blacksmithPosition))
                .FirstOrDefault();
            if (blacksmith == null)
            {
                Log.Warn($"Cannot sell preparation items: no blacksmith shop NPC was found near X={blacksmithPosition.X:0.##}, Y={blacksmithPosition.Y:0.##}.");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(nasrunItemCodeName)
                && !ShoppingManager.SellInventoryItemsAtNpc(
                    blacksmith.UniqueId,
                    nasrunItemCodeName,
                    () => IsStorageMovementStopRequested()
                ))
                return false;

            return !hasVigorPotions
                || ShoppingManager.SellInventoryItemsAtNpc(
                    blacksmith.UniqueId,
                    "ITEM_ETC_ALL_POTION_05",
                    () => IsStorageMovementStopRequested()
                );
        }

        private int GetVigorPotionStackCount(Player player)
        {
            return player?.AbilityPet?.Inventory?.GetItems(item =>
                item?.Record != null
                && item.Record.IsAllPotion
                && string.Equals(item.Record.CodeName, "ITEM_ETC_ALL_POTION_05", StringComparison.OrdinalIgnoreCase)
            ).Count() ?? 0;
        }

        private bool MoveVigorPotionsFromAbilityPetToPlayer(Player player, uint playerId, out bool hasVigorPotions)
        {
            hasVigorPotions = false;
            var abilityPet = player.AbilityPet;
            if (abilityPet?.Inventory == null)
            {
                Log.Notify("No active ability pet inventory; skipping Vigor Recovery Potion transfer.");
                return true;
            }

            const string vigorPotionXlargeCodeName = "ITEM_ETC_ALL_POTION_05";
            var potions = abilityPet.Inventory.GetItems(item =>
                item?.Record != null
                && item.Record.IsAllPotion
                && string.Equals(item.Record.CodeName, vigorPotionXlargeCodeName, StringComparison.OrdinalIgnoreCase)
            ).OrderBy(item => item.Slot).ToList();
            if (potions.Count == 0)
            {
                Log.Notify("No Vigor Recovery Potion (X-Large) found in the ability pet inventory.");
                return true;
            }

            hasVigorPotions = true;
            if (player.Inventory == null || player.Inventory.FreeSlots < potions.Count)
            {
                Log.Warn($"Cannot transfer all {potions.Count} Vigor Recovery Potion (X-Large) stack(s) from the ability pet: not enough free character inventory slots.");
                return false;
            }

            var potionAmount = potions.Sum(item => (long)item.Amount);
            Log.Notify($"Moving {potionAmount:#,0} Vigor Recovery Potion (X-Large) from the ability pet to character inventory before walking to guild storage.");
            foreach (var potion in potions)
            {
                if (IsStorageMovementStopRequested())
                {
                    Log.Notify("Guild Storage + Restock workflow stopped during pet potion transfer.");
                    return false;
                }

                if (Game.Player != player || player.UniqueId != playerId)
                {
                    Log.Warn("Stopped transferring Vigor Recovery Potions because the character changed or disconnected.");
                    return false;
                }

                var playerSlot = abilityPet.MoveItemToPlayer(potion.Slot);
                var movedPotion = playerSlot == 0xFF ? null : player.Inventory.GetItemAt(playerSlot);
                if (movedPotion?.ItemId != potion.ItemId)
                {
                    Log.Warn($"Could not move Vigor Recovery Potion (X-Large) from pet slot {potion.Slot}; guild-storage travel was cancelled.");
                    return false;
                }
            }

            Log.Notify("All Vigor Recovery Potion (X-Large) stacks were moved to character inventory.");
            return true;
        }

        private bool MoveEquipmentFromAbilityPetToPlayer(Player player, uint playerId)
        {
            var abilityPet = player.AbilityPet;
            if (abilityPet?.Inventory == null)
                return true;

            var equipments = abilityPet.Inventory.GetItems(item => item?.Record != null && item.Record.IsEquip)
                .OrderBy(item => item.Slot)
                .ToList();
            if (equipments.Count == 0)
                return true;

            if (player.Inventory == null || player.Inventory.FreeSlots < equipments.Count)
            {
                Log.Warn($"Cannot transfer {equipments.Count} equipment item(s) from the ability pet: not enough free character inventory slots.");
                return false;
            }

            Log.Notify($"Moving {equipments.Count} equipment item(s) from the ability pet to character inventory before walking to guild storage.");
            foreach (var equipment in equipments)
            {
                if (IsStorageMovementStopRequested())
                {
                    Log.Notify("Guild Storage + Restock workflow stopped during pet equipment transfer.");
                    return false;
                }

                if (Game.Player != player || player.UniqueId != playerId)
                {
                    Log.Warn("Stopped transferring pet equipment because the character changed or disconnected.");
                    return false;
                }

                var playerSlot = abilityPet.MoveItemToPlayer(equipment.Slot);
                var movedItem = playerSlot == 0xFF ? null : player.Inventory.GetItemAt(playerSlot);
                if (movedItem?.ItemId != equipment.ItemId)
                {
                    Log.Warn($"Could not move equipment [{equipment.Record.CodeName}] from pet slot {equipment.Slot}; guild-storage travel was cancelled.");
                    return false;
                }
            }

            Log.Notify("All pet equipment items were moved to character inventory.");
            return true;
        }

        private bool WalkToPosition(Player player, uint playerId, Position destination)
        {
            if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(player.Position, destination, out var path))
            {
                Log.Warn($"Could not calculate a walkable route to X={destination.X:0.##}, Y={destination.Y:0.##}.");
                return false;
            }

            var pathIndex = 0;
            var noProgressCount = 0;
            for (var step = 0; step < 1000; step++)
            {
                if (IsStorageMovementStopRequested())
                {
                    Log.Notify("Guild Storage + Restock workflow stopped while walking to the F10 position.");
                    return false;
                }

                if (Game.Player != player || player.UniqueId != playerId)
                {
                    Log.Warn("Stopped walking to the F10 restock position because the character changed or disconnected.");
                    return false;
                }

                if (Kernel.Bot?.Running == true || ScriptManager.Running)
                {
                    Log.Warn("Stopped walking to the F10 restock position because the bot or a script started running.");
                    return false;
                }

                var current = player.Position;
                if (current.DistanceTo(destination) <= 3)
                    return true;

                while (pathIndex < path.Count && current.DistanceTo(path[pathIndex]) <= 3)
                    pathIndex++;

                if (pathIndex >= path.Count || noProgressCount >= 3)
                {
                    if (!RSBot.Training.Bot.NavigationManager.TryFindWalkPath(current, destination, out path))
                    {
                        Log.Warn("Could not recalculate the route to the F10 restock position.");
                        return false;
                    }

                    pathIndex = 0;
                    noProgressCount = 0;
                    continue;
                }

                var waypoint = path[pathIndex];
                var distanceBeforeMove = current.DistanceTo(waypoint);
                if (!MoveOneStep(player, current, waypoint))
                {
                    noProgressCount++;
                    continue;
                }

                Thread.Sleep(250);
                var distanceAfterMove = player.Position.DistanceTo(waypoint);
                noProgressCount = distanceAfterMove < distanceBeforeMove - 0.5 ? 0 : noProgressCount + 1;
            }

            Log.Warn("Stopped walking to the F10 restock position after reaching the movement safety limit.");
            return false;
        }

        private static bool MoveOneStep(Player player, Position current, Position destination)
        {
            var distance = current.DistanceTo(destination);
            if (distance <= 3)
                return true;

            var stepDistance = Math.Min(100, distance - 2);
            var ratio = stepDistance / distance;
            var targetX = current.X + (destination.X - current.X) * ratio;
            var targetY = current.Y + (destination.Y - current.Y) * ratio;
            var waypoint = new Position((float)targetX, (float)targetY, destination.Region)
            {
                ZOffset = destination.ZOffset,
            };

            return player.MoveTo(waypoint);
        }
    }
}
