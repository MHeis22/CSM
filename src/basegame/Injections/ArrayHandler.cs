using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using ColossalFramework.Math;
using CSM.API;
using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Helpers;
using HarmonyLib;

namespace CSM.BaseGame.Injections
{
    public static class ArrayHandler
    {
        // All the types for Array16<T> and Array32<T> we currently need to track
        private static readonly Type[] _array16Types = {
            typeof(Building), typeof(NetNode), typeof(NetSegment),
            typeof(PropInstance), typeof(TransportLine), typeof(ZoneBlock)
        };

        private static readonly Type[] _array32Types = { typeof(TreeInstance) };

        private static readonly List<ushort> _array16Collected = new List<ushort>();
        private static readonly List<uint> _array32Collected = new List<uint>();

        private static int _list16Pointer, _list32Pointer;

        private static bool _collecting = false;
        private static bool _applying = false;

        public static ushort[] Collected16
        {
            get { return _array16Collected.ToArray(); }
        }

        public static uint[] Collected32
        {
            get { return _array32Collected.ToArray(); }
        }

        /// <summary>
        /// True if collecting or applying is still active (e.g. after an exception skipped the Stop call).
        /// </summary>
        public static bool IsActive => _collecting || _applying;

        /// <summary>
        /// Resets all state. Used to recover when a handler or patched game method threw
        /// before StopCollecting/StopApplying was reached; otherwise the stuck state would
        /// break id synchronization for the rest of the session.
        /// </summary>
        public static void Reset()
        {
            _collecting = false;
            _applying = false;
            _array16Collected.Clear();
            _array32Collected.Clear();
            _list16Pointer = 0;
            _list32Pointer = 0;
        }

        /// <summary>
        /// Start collecting ids from id reservations.
        /// </summary>
        public static void StartCollecting()
        {
            if (_collecting)
            {
                Log.Warn("ArrayHandler: Collecting already in progress! Ignoring.");
                return;
            }

            if (_applying)
            {
                Log.Warn("ArrayHandler: Started collecting while applying! Ignoring.");
                return;
            }

            _collecting = true;
            _array16Collected.Clear();
            _array32Collected.Clear();
        }

        /// <summary>
        /// Stop collecting ids. The result can be found in Collected16 and Collected32 properties.
        /// </summary>
        public static void StopCollecting()
        {
            _collecting = false;
        }

        /// <summary>
        /// Start to intercept id reservations and apply the given ids.
        /// </summary>
        /// <param name="array16Ids">Ids to apply to Array16 calls (can be null)</param>
        /// <param name="array32Ids">Ids to apply to Array32 calls (can be null)</param>
        public static void StartApplying(ushort[] array16Ids, uint[] array32Ids)
        {
            if (_collecting)
            {
                Log.Warn("ArrayHandler: Started applying while collecting! Ignoring.");
                return;
            }

            if (_applying)
            {
                Log.Warn("ArrayHandler: Applying already in progress! Ignoring.");
                return;
            }

            _applying = true;

            _array16Collected.Clear();
            if (array16Ids != null)
            {
                _array16Collected.AddRange(array16Ids);
            }

            _array32Collected.Clear();
            if (array32Ids != null)
            {
                _array32Collected.AddRange(array32Ids);
            }

            _list16Pointer = 0;
            _list32Pointer = 0;
        }

        /// <summary>
        /// Stop intercepting id reservations, will print a warning if not all ids were applied.
        /// </summary>
        public static void StopApplying()
        {
            _applying = false;
            if (_list16Pointer != _array16Collected.Count || _list32Pointer != _array32Collected.Count)
            {
                Log.Warn("ArrayHandler: Not all collected array elements have been applied!");
            }
        }

        // Number of received ids that were already used by another object locally
        private static int _collisions;
        private static bool _parityMismatchLogged;

        /// <summary>
        ///     Returns true (and resets the counter) if received ids collided with existing objects
        ///     since the last call. The objects were then created with another free id, so the
        ///     games no longer agree on ids and need a resync.
        /// </summary>
        public static bool TakeCollisions()
        {
            return Interlocked.Exchange(ref _collisions, 0) > 0;
        }

        /// <summary>
        ///     Ids of objects that are sent to the other players are taken from separate pools:
        ///     even ids on the host, odd ids on the clients. Otherwise both sides picked the same
        ///     free id when they created something at about the same time (e.g. the host's city
        ///     growing while the client builds), and the received object overwrote the local one.
        /// </summary>
        private static bool WantsParity(out uint parity)
        {
            parity = 0;
            if (_applying)
                return false;

            MultiplayerRole role = Command.CurrentRole;
            if (role == MultiplayerRole.None)
                return false;

            // Objects created while applying received commands keep the game's normal choice
            if (!_collecting && IgnoreHelper.Instance.IsIgnored())
                return false;

            parity = role == MultiplayerRole.Server ? 0u : 1u;
            return true;
        }

        private static void CheckParity(uint item, bool arranged)
        {
            if (!arranged || _parityMismatchLogged)
                return;

            if (WantsParity(out uint parity) && (item & 1u) != parity)
            {
                _parityMismatchLogged = true;
                Log.Warn($"ArrayHandler: Created id {item} does not have the expected parity.");
            }
        }

        /// <summary>
        ///     Applies the next received id. Returns false if the original method should allocate
        ///     a free id instead (no id left, or the received id is already in use here).
        /// </summary>
        private static bool Apply16(ref ushort item, object instance)
        {
            if (_list16Pointer == _array16Collected.Count)
            {
                Log.Warn("ArrayHandler: Applying more items than collected!");
                return false;
            }

            ushort id = _array16Collected[_list16Pointer];
            _list16Pointer++;

            if (!ArrayXExtension.RemoveUnused(instance, id))
            {
                // Never overwrite the existing object, that corrupted the city (e.g. road lists)
                Interlocked.Increment(ref _collisions);
                return false;
            }

            item = id;
            return true;
        }

        private static bool Apply32(ref uint item, object instance)
        {
            if (_list32Pointer == _array32Collected.Count)
            {
                Log.Warn("ArrayHandler: Applying more items than collected!");
                return false;
            }

            uint id = _array32Collected[_list32Pointer];
            _list32Pointer++;

            if (!ArrayXExtension.RemoveUnused(instance, id))
            {
                Interlocked.Increment(ref _collisions);
                return false;
            }

            item = id;
            return true;
        }

        [HarmonyPatch]
        public class CreateItemRand16
        {
            public static bool Prefix(ref ushort item, ref Randomizer r, object __instance, ref bool __result, out bool __state)
            {
                __state = false;

                if (_applying)
                {
                    if (!Apply16(ref item, __instance))
                        return true;

                    // Skip this randomizer value
                    r.Int32(1);

                    __result = true;
                    // Don't execute original method
                    return false;
                }

                if (WantsParity(out uint parity))
                {
                    uint count = ArrayXExtension.GetUnusedCount(__instance);
                    if (count > 0)
                    {
                        // Predict the position the original method picks, without using up the value
                        Randomizer copy = r;
                        uint position = (uint)copy.Int32(count);
                        __state = ArrayXExtension.PreferParity(__instance, position, parity);
                    }
                }

                return true;
            }

            public static void Postfix(ref ushort item, bool __result, bool __state)
            {
                if (_collecting)
                {
                    _array16Collected.Add(item);
                }

                if (__result)
                    CheckParity(item, __state);
            }

            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type t in _array16Types)
                {
                    Type arr = typeof(Array16<>).MakeGenericType(t);
                    yield return arr.GetMethod("CreateItem", new Type[] { typeof(ushort).MakeByRefType(), typeof(Randomizer).MakeByRefType() });
                }
            }
        }

        [HarmonyPatch]
        public class CreateItem16
        {
            public static bool Prefix(ref ushort item, object __instance, ref bool __result, out bool __state)
            {
                __state = false;

                if (_applying)
                {
                    if (!Apply16(ref item, __instance))
                        return true;

                    // Return true, id reservation was successful
                    __result = true;
                    // Don't execute original method
                    return false;
                }

                if (WantsParity(out uint parity))
                {
                    uint count = ArrayXExtension.GetUnusedCount(__instance);
                    // The original method takes the last free id
                    if (count > 0)
                        __state = ArrayXExtension.PreferParity(__instance, count - 1, parity);
                }

                return true;
            }

            public static void Postfix(ref ushort item, bool __result, bool __state)
            {
                if (_collecting)
                {
                    _array16Collected.Add(item);
                }

                if (__result)
                    CheckParity(item, __state);
            }

            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type t in _array16Types)
                {
                    Type arr = typeof(Array16<>).MakeGenericType(t);
                    yield return arr.GetMethod("CreateItem", new Type[] { typeof(ushort).MakeByRefType() });
                }
            }
        }

        [HarmonyPatch]
        public class CreateItemRand32
        {
            public static bool Prefix(ref uint item, ref Randomizer r, object __instance, ref bool __result, out bool __state)
            {
                __state = false;

                if (_applying)
                {
                    if (!Apply32(ref item, __instance))
                        return true;

                    // Skip this randomizer value
                    r.Int32(1);

                    __result = true;
                    // Don't execute original method
                    return false;
                }

                if (WantsParity(out uint parity))
                {
                    uint count = ArrayXExtension.GetUnusedCount(__instance);
                    if (count > 0)
                    {
                        Randomizer copy = r;
                        uint position = (uint)copy.Int32(count);
                        __state = ArrayXExtension.PreferParity(__instance, position, parity);
                    }
                }

                return true;
            }

            public static void Postfix(ref uint item, bool __result, bool __state)
            {
                if (_collecting)
                {
                    _array32Collected.Add(item);
                }

                if (__result)
                    CheckParity(item, __state);
            }

            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type t in _array32Types)
                {
                    Type arr = typeof(Array32<>).MakeGenericType(t);
                    yield return arr.GetMethod("CreateItem", new Type[] { typeof(uint).MakeByRefType(), typeof(Randomizer).MakeByRefType() });
                }
            }
        }

        [HarmonyPatch]
        public class CreateItem32
        {
            public static bool Prefix(ref uint item, object __instance, ref bool __result, out bool __state)
            {
                __state = false;

                if (_applying)
                {
                    if (!Apply32(ref item, __instance))
                        return true;

                    __result = true;
                    return false;
                }

                if (WantsParity(out uint parity))
                {
                    uint count = ArrayXExtension.GetUnusedCount(__instance);
                    if (count > 0)
                        __state = ArrayXExtension.PreferParity(__instance, count - 1, parity);
                }

                return true;
            }

            public static void Postfix(ref uint item, bool __result, bool __state)
            {
                if (_collecting)
                {
                    _array32Collected.Add(item);
                }

                if (__result)
                    CheckParity(item, __state);
            }

            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type t in _array32Types)
                {
                    Type arr = typeof(Array32<>).MakeGenericType(t);
                    yield return arr.GetMethod("CreateItem", new Type[] { typeof(uint).MakeByRefType() });
                }
            }
        }
    }
}
