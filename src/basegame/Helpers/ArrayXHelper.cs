using System;
using System.Collections.Generic;
using System.Reflection;
using CSM.API;
using CSM.API.Helpers;

namespace CSM.BaseGame.Helpers
{
    public static class ArrayXExtension
    {
        private class Fields
        {
            public FieldInfo UnusedItems;
            public FieldInfo UnusedCount;
        }

        // Reflection lookups are cached, they ran for every created object before
        private static readonly Dictionary<Type, Fields> _fields = new Dictionary<Type, Fields>();

        // How many free ids are inspected when looking for one with the wanted parity
        private const uint ParitySearchLimit = 1024;

        private static Fields GetFields(object arr)
        {
            Type type = arr.GetType();
            lock (_fields)
            {
                if (!_fields.TryGetValue(type, out Fields fields))
                {
                    fields = new Fields
                    {
                        UnusedItems = type.GetField("m_unusedItems", ReflectionHelper.AllAccessFlags),
                        UnusedCount = type.GetField("m_unusedCount", ReflectionHelper.AllAccessFlags)
                    };
                    _fields[type] = fields;
                }

                return fields;
            }
        }

        /// <summary>
        ///     Removes the given id from the array's list of free ids.
        /// </summary>
        /// <returns>false if the id is not free (already used by another object)</returns>
        public static bool RemoveUnused(object arr, uint id)
        {
            if (arr.GetType().Name.StartsWith("Array8"))
            {
                return RemoveUnused(arr, (byte)id, "Array8");
            }

            if (arr.GetType().Name.StartsWith("Array16"))
            {
                return RemoveUnused(arr, (ushort)id, "Array16");
            }

            if (arr.GetType().Name.StartsWith("Array32"))
            {
                return RemoveUnused(arr, id, "Array32");
            }

            Log.Error($"ArrayXExtension: {arr.GetType()} is not a supported type!");
            return false;
        }

        private static bool RemoveUnused<N>(object arr, N id, string type) where N : IConvertible
        {
            Fields fields = GetFields(arr);
            N[] unusedItems = (N[])fields.UnusedItems.GetValue(arr);
            uint unusedCount = (uint)fields.UnusedCount.GetValue(arr);

            uint expectedPos = Convert.ToUInt32(id) - 1;
            // Special case, when array was modified (search for the id)
            if (expectedPos >= unusedCount || !EqualityComparer<N>.Default.Equals(unusedItems[expectedPos], id))
            {
                bool found = false;
                for (uint num = 0; num < unusedCount; num++)
                {
                    if (EqualityComparer<N>.Default.Equals(unusedItems[num], id))
                    {
                        expectedPos = num;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    // The arrays are no longer in sync
                    Log.Error($"{arr.GetType().Name}: Received id {id} already in use.");
                    return false;
                }
            }

            unusedItems[expectedPos] = unusedItems[--unusedCount];

            fields.UnusedCount.SetValue(arr, unusedCount);
            return true;
        }

        /// <summary>
        ///     Number of free ids of an Array16 or Array32.
        /// </summary>
        public static uint GetUnusedCount(object arr)
        {
            return (uint)GetFields(arr).UnusedCount.GetValue(arr);
        }

        /// <summary>
        ///     Makes sure the free id at the given position of the free list (the one the game's
        ///     CreateItem takes next) has the wanted parity, by swapping in a nearby free id that has it.
        ///     The set of free ids is unchanged, only their order.
        /// </summary>
        /// <returns>false if no free id with that parity was found nearby</returns>
        public static bool PreferParity(object arr, uint position, uint parity)
        {
            Fields fields = GetFields(arr);
            uint count = (uint)fields.UnusedCount.GetValue(arr);
            if (position >= count)
                return false;

            object items = fields.UnusedItems.GetValue(arr);
            if (items is ushort[] items16)
            {
                if ((items16[position] & 1u) == parity)
                    return true;

                uint limit = Math.Min(count, ParitySearchLimit);
                for (uint k = 1; k < limit; k++)
                {
                    uint j = (position + count - k) % count;
                    if ((items16[j] & 1u) == parity)
                    {
                        ushort tmp = items16[j];
                        items16[j] = items16[position];
                        items16[position] = tmp;
                        return true;
                    }
                }
            }
            else if (items is uint[] items32)
            {
                if ((items32[position] & 1u) == parity)
                    return true;

                uint limit = Math.Min(count, ParitySearchLimit);
                for (uint k = 1; k < limit; k++)
                {
                    uint j = (position + count - k) % count;
                    if ((items32[j] & 1u) == parity)
                    {
                        uint tmp = items32[j];
                        items32[j] = items32[position];
                        items32[position] = tmp;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
