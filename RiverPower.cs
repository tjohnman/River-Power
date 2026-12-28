using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using NSMedieval;
using NSMedieval.BuildingComponents;
using NSMedieval.State;
using NSMedieval.Construction;
using NSMedieval.UI;
using NSMedieval.Village;
using NSMedieval.Village.Map;
using UnityEngine;

namespace GrainToLoaf
{
    [BepInPlugin("johnman.grain_to_loaf.river", "River Power", "0.6.1")]
    public sealed class RiverPower : BaseUnityPlugin
    {
        const string Stones = "gmb_millstones";
        const string Water = "gmb_waterwheel";
        const string Wind = "gmb_sails";

        void Awake()
        {
            Logger.LogInfo($"Going Medieval {Application.version}");
            var patches = new Harmony("johnman.grain_to_loaf.river");
            try
            {
                // Resolve private placement fields before installing any callbacks.
                Selected = PlacementField<BaseBuildingBlueprint>("baseBuildingBlueprint");
                Origin = PlacementField<Vec3Int>("raycastGridCurrent");
                Angle = PlacementField<int>("previewAngle");
                UI = PlacementField<UIController>("uicontroller");
                patches.PatchAll(typeof(RiverPower));
            }
            catch (System.Exception error)
            {
                Logger.LogError($"River Power failed to initialise on Going Medieval {Application.version}. " +
                                $"Removing River Power patches.\n{error}");
                patches.UnpatchSelf();
                return;
            }
            foreach (var method in patches.GetPatchedMethods())
                Logger.LogInfo($"Checking {method.DeclaringType.Name}.{method.Name}");
            Logger.LogInfo("River Power active");
        }

        // The game rotates grid offsets clockwise in 90 degree increments.
        static Vec3Int Offset(Vec3Int origin, int angle, int x, int y, int z)
        {
            int dx = x, dz = z;
            switch ((angle % 360 + 360) % 360)
            {
                case 90: dx = z; dz = -x; break;
                case 180: dx = -x; dz = -z; break;
                case 270: dx = -z; dz = x; break;
            }
            return new Vec3Int(origin.x + dx, origin.y + y, origin.z + dz);
        }

        static bool Inside(VillageMap map, Vec3Int p) =>
            p.x >= 0 && p.y >= 0 && p.z >= 0 &&
            p.x < map.Size.x && p.y < map.Size.y && p.z < map.Size.z;

        // A single result drives placement, the live queue and the simulation.
        readonly struct Power
        {
            public readonly string Status;
            public readonly int Bonus;
            public readonly BaseBuildingInstance Drive;
            public bool Ready => Bonus >= 0;
            public Power(string status, int bonus = -1, BaseBuildingInstance drive = null)
            {
                Status = status;
                Bonus = bonus;
                Drive = drive;
            }
        }

        public static string DriveAt(VillageMap map, Vec3Int origin, int angle) =>
            Connection(map, origin, angle).Drive?.BlueprintId;

        static Power Connection(VillageMap map, Vec3Int origin, int angle)
        {
            var wall = Offset(origin, angle, 1, 0, 1);
            var outside = Offset(origin, angle, 1, 0, 2);
            if (map == null || !Inside(map, outside) || !Inside(map, wall) ||
                !map.BuildingsManagerMain.WallTypeBuildingExists(wall))
                return new Power("Needs wall at centre");
            var items = map.BuildingsManagerMain.GetBuildings(outside);
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (item.BlueprintId != Water && item.BlueprintId != Wind) continue;
                    if (item.ConstructionPhase != ConstructionPhase.Finished)
                        return new Power("Finish drive");
                    if (!item.AttachedToSocketComponent || ((int)item.Angle + 90 - angle) % 360 != 0)
                        return new Power("Realign drive");
                    return Supply(map, item.BlueprintId, outside, (int)item.Angle, item);
                }
            }
            return new Power("Attach drive opposite");
        }

        static bool Blocked(VillageMap map, Vec3Int p)
        {
            if (!Inside(map, p)) return true;
            var node = map.GetNode(p);
            const NSMedieval.Enums.BuildingType barrier = NSMedieval.Enums.BuildingType.Wall |
                NSMedieval.Enums.BuildingType.Roof | NSMedieval.Enums.BuildingType.Floor;
            return node.VoxelTypeIdByte != 0 || (node.BuildingType & barrier) != 0;
        }

        static readonly string[] WindLabels = {
            "Wind", "Wind +5%", "Wind +10%", "Wind +15%", "Wind +20%", "Wind +25%"
        };

        static Power Supply(VillageMap map, string id, Vec3Int pos, int angle,
                            BaseBuildingInstance drive = null)
        {
            if (map == null || !Inside(map, pos)) return new Power("Outside map");
            if (id == Water)
            {
                var first = Offset(pos, angle + 90, -2, -1, 0);
                return Channel(map, first, angle + 90, drive);
            }
            // The six-tile arms turn just beyond the face of the socket.
            // A two-storey drop leaves the lowest tip above the ground.
            for (int dy = 0; dy >= -2; dy--)
                if (Blocked(map, Offset(pos, angle, 0, dy, 0)))
                    return new Power("Raise sails");
            for (int side = -6; side <= 6; side++)
            {
                // Approximate the swept disc by storeys intersecting each column.
                float reach = Mathf.Sqrt(36 - side * side);
                int bottom = Mathf.FloorToInt((0.77f - reach) / NSMedieval.Map.World.MapBlockHeight);
                int top = Mathf.FloorToInt((0.77f + reach) / NSMedieval.Map.World.MapBlockHeight);
                for (int y = bottom; y <= top; y++)
                    if (Blocked(map, Offset(pos, angle, 1, y, side)))
                        return new Power("Clear sail sweep");
            }

            // Sample three outward lanes at axle height. Reward an extra
            // storey above the local surface, independent of map altitude.
            int bonus = 0;
            for (int side = -3; side <= 3; side += 3)
            {
                bool open = true;
                for (int distance = 2; distance <= 6; distance++)
                    if (Blocked(map, Offset(pos, angle, distance, 0, side)))
                    {
                        open = false;
                        break;
                    }
                if (open) bonus += 5;
            }
            var below = Offset(pos, angle, 1, -3, 0);
            if (bonus > 0 && !Blocked(map, below) && !map.GetNode(below).IsWater) bonus += 10;
            return new Power(WindLabels[bonus / 5], bonus, drive);
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VillageMap, Channels>
            maps = new System.Runtime.CompilerServices.ConditionalWeakTable<VillageMap, Channels>();

        static Power Channel(VillageMap map, Vec3Int first, int angle, BaseBuildingInstance drive)
        {
            if (map?.WaterManager?.WaterSimLogic == null) return new Power("Water unavailable");
            var channels = maps.GetOrCreateValue(map);
            for (int i = 0; i < 5; i++)
            {
                var cell = Offset(first, angle, i, 0, 0);
                if (!Inside(map, cell) || map.WaterManager.GetWaterLevel(cell) < 0.65f)
                    return new Power("Need 5 deep tiles");
                if (!channels.Connected(map, cell)) return new Power("No river flow");
            }
            return new Power("Waterwheel", 0, drive);
        }

        // Cache connected water bodies across preview frames and production
        // ticks. Pools without both a simulated inlet and outlet don't count.
        sealed class Channels
        {
            readonly Dictionary<int, bool> connected = new Dictionary<int, bool>();
            readonly HashSet<int> seen = new HashSet<int>();
            readonly Queue<Vec3Int> pending = new Queue<Vec3Int>();
            float expires;
            public Channels() {}

            public bool Connected(VillageMap map, Vec3Int start)
            {
                float now = Time.realtimeSinceStartup;
                if (now >= expires)
                {
                    connected.Clear();
                    expires = now + 2;
                }
                int key = map.GetNode(start).Index;
                if (connected.TryGetValue(key, out bool cached)) return cached;
                var sim = map.WaterManager.WaterSimLogic;
                var size = map.Size;
                bool inlet = false, outlet = false;
                seen.Clear();
                pending.Clear();

                void Visit(int x, int y, int z)
                {
                    if (x < 0 || y < 0 || z < 0 || x >= size.x || y >= size.y || z >= size.z)
                        return;
                    var node = map.GetNode(x, y, z);
                    if (node == null || !node.IsWater || !seen.Add(node.Index)) return;
                    inlet |= sim.IsFlowInAt(node.Index);
                    outlet |= sim.FlowOutData[node.Index];
                    pending.Enqueue(node.Position);
                }
                Visit(start.x, start.y, start.z);
                while (pending.Count != 0)
                {
                    var p = pending.Dequeue();
                    Visit(p.x + 1, p.y, p.z);
                    Visit(p.x - 1, p.y, p.z);
                    Visit(p.x, p.y, p.z + 1);
                    Visit(p.x, p.y, p.z - 1);
                    Visit(p.x, p.y + 1, p.z);
                    Visit(p.x, p.y - 1, p.z);
                }
                foreach (int i in seen) connected[i] = inlet && outlet;
                return inlet && outlet;
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(BuildingsManagerMain), "CanPlace")]
        static void CheckBank(BaseBuildingBlueprint blueprint, Vec3Int gridPosition,
                              int angle, VillageMap ___map, ref bool __result)
        {
            if (!__result) return;
            var id = blueprint?.ID;
            if (id == Water || id == Wind)
                __result = Supply(___map, id, gridPosition, angle).Ready;
        }

        // Keep the water check separate from the game's cost tooltip. A valid
        // channel can still fail ordinary terrain and collision checks.
        static AccessTools.FieldRef<BuildingPlacementManager, T> PlacementField<T>(string name) =>
            AccessTools.FieldRefAccess<BuildingPlacementManager, T>(name)
            ?? throw new System.MissingFieldException(nameof(BuildingPlacementManager), name);

        static AccessTools.FieldRef<BuildingPlacementManager, BaseBuildingBlueprint> Selected;
        static AccessTools.FieldRef<BuildingPlacementManager, Vec3Int> Origin;
        static AccessTools.FieldRef<BuildingPlacementManager, int> Angle;
        static AccessTools.FieldRef<BuildingPlacementManager, UIController> UI;
        const string Hint = "gmb_river_power";
        static string previous;
        static string selection;

        [HarmonyPostfix, HarmonyPatch(typeof(RtsCamera), "OnUnscaledTick")]
        static void ShowBank()
        {
            if (VillageManager.ActiveVillage == null) return;
            var manager = BuildingPlacementManager.Instance;
            if (!manager) return;
            var id = Selected(manager)?.ID;
            if (id != selection)
            {
                selection = id;
                if (id != null && id.StartsWith("gmb_"))
                    Debug.Log($"River Power preview {id} selected {manager.HasSelectedItem}");
            }
            if ((id != Stones && id != Water && id != Wind) || !manager.HasSelectedItem)
            {
                if (previous != null && UI(manager) != null)
                    UI(manager).ToggleInfoCursor(false, Hint);
                previous = null;
                return;
            }
            var pos = Origin(manager);
            int angle = Angle(manager);
            var power = id == Stones ? Connection(manager.Map, pos, angle)
                                     : Supply(manager.Map, id, pos, angle);
            string message = power.Ready ? $"<color=#9BEAC2>{power.Status} ready</color>"
                : $"<color=#FFCF8F>{power.Status}</color>";
            if (previous == message) return;
            previous = message;
            Debug.Log($"River Power {id} at {pos} angle {angle} {message}");
            UI(manager).ToggleInfoCursor(true, Hint);
            UI(manager).UpdateInfoCursorContent(new List<string> { message }, Hint, 1, true, 1f);
        }

        static bool UsesPower(ProductionInstance job) =>
            job?.BlueprintId == Stones + "_grind";

        static Power Evaluate(ProductionInstance job)
        {
            var station = job.OwnerProductionComponentInstance;
            var map = station.OwnerBuilding.Village.Map;
            return Connection(map, station.GridDataPosition, (int)station.Angle);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(ProductionLayoutItemView), "SetupBarPhase")]
        static void ShowStatus(ProductionLayoutItemView __instance, ProductionInstance production)
        {
            if (!UsesPower(production) || production.State != ProductionState.InProgress ||
                !(production.CurrentStep is ProductionStepPassive) || !production.IsCurrentProduction()) return;
            var power = Evaluate(production);
            __instance.StatusText.text = power.Ready ? power.Status :
                $"<color=#FFCF8F>{power.Status}</color>";
        }

        // Scale only the passive step. Vanilla retains its other multipliers,
        // queue management, save data and all worker and material costs.
        [HarmonyPrefix, HarmonyPatch(typeof(ProductionStepPassive), "OnTick")]
        static bool CheckPower(ProductionStepPassive __instance, ref float delta)
        {
            var job = __instance.OwnerProductionInstance;
            if (delta <= 0 || __instance.HasDisposed || !UsesPower(job)) return true;
            var power = Evaluate(job);
            if (!power.Ready) return false;
            delta *= 1f + power.Bonus * 0.01f;
            if (power.Drive != null)
            {
                float turn = delta * (power.Drive.BlueprintId == Wind ? 36 : 24);
                MillMotion.Turn(power.Drive, job.OwnerProductionComponentInstance.OwnerBuilding, turn);
            }
            return true;
        }
    }
}
