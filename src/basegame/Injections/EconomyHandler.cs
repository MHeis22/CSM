using System;
using System.Collections.Generic;
using CSM.API.Commands;
using CSM.API.Helpers;
using CSM.BaseGame.Commands.Data.Economy;
using HarmonyLib;
using static EconomyManager;

namespace CSM.BaseGame.Injections
{
    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("TakeNewLoan")]
    public class TakeNewLoan
    {
        public static void Prefix(int index, int amount, int interest, int length)
        {
            if (IgnoreHelper.Instance.IsIgnored())
                return;

            Command.SendToAll(new EconomyTakeLoanCommand()
            {
                Index = index,
                Amount = amount,
                Interest = interest,
                Length = length
            });
        }
    }

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("PayLoanNow")]
    public class PayLoanNow
    {
        public static void Prefix(int index)
        {
            Loan[] loans = ReflectionHelper.GetAttr<Loan[]>(EconomyManager.instance, "m_loans");

            if (IgnoreHelper.Instance.IsIgnored() || index >= loans.Length)
                return;

            int availMoney = EconomyManager.instance.PeekResource(Resource.LoanAmount, loans[index].m_amountLeft);

            Command.SendToAll(new EconomyPayLoanCommand()
            {
                Index = index,
                Paid = availMoney
            });
        }
    }

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("AcceptBailout")]
    public class AcceptBailout
    {
        public static void Prefix()
        {
            if (IgnoreHelper.Instance.IsIgnored())
                return;

            Command.SendToAll(new EconomyBailoutCommand()
            {
                Accepted = true
            });
        }
    }

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("RejectBailout")]
    public class RejectBailout
    {
        public static void Prefix()
        {
            if (IgnoreHelper.Instance.IsIgnored())
                return;

            Command.SendToAll(new EconomyBailoutCommand()
            {
                Accepted = false
            });
        }
    }

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("SetBudget")]
    [HarmonyPatch(new Type[] { typeof(ItemClass.Service), typeof(ItemClass.SubService), typeof(int), typeof(bool) })]
    public class SetBudget
    {
        public static void Prefix(ItemClass.Service service, ItemClass.SubService subService, int budget, bool night, out bool __state)
        {
            if (IgnoreHelper.Instance.IsIgnored())
            {
                // Needed to prevent the postfix from recursively called methods from running
                __state = false;
                return;
            }

            __state = true;

            Command.SendToAll(new EconomySetBudgetCommand()
            {
                Service = service,
                SubService = subService,
                Budget = budget,
                Night = night
            });

            IgnoreHelper.Instance.StartIgnore("SetBudget");
        }

        public static void Postfix(ref bool __state)
        {
            if (!__state || IgnoreHelper.Instance.IsIgnored("SetBudget"))
                return;

            IgnoreHelper.Instance.EndIgnore("SetBudget");
        }
    }

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("SetTaxRate")]
    [HarmonyPatch(new Type[] { typeof(ItemClass.Service), typeof(ItemClass.SubService), typeof(ItemClass.Level), typeof(int) })]
    public class SetTaxRate
    {
        public static void Prefix(ItemClass.Service service, ItemClass.SubService subService, ItemClass.Level level, int rate, out bool __state)
        {
            if (IgnoreHelper.Instance.IsIgnored())
            {
                // Needed to prevent the postfix from recursively called methods from running
                __state = false;
                return;
            }

            __state = true;

            Command.SendToAll(new EconomySetTaxRateCommand()
            {
                Service = service,
                SubService = subService,
                Level = level,
                Rate = rate
            });

            IgnoreHelper.Instance.StartIgnore("SetTaxRate");
        }

        public static void Postfix(ref bool __state)
        {
            if (!__state || IgnoreHelper.Instance.IsIgnored("SetTaxRate"))
                return;

            IgnoreHelper.Instance.EndIgnore("SetTaxRate");
        }
    }

    // Approach for syncing resources (e.g. money)
    // Fetch the resource where it's initially fetched (e.g. building create) (and send changed amount over)
    // Prevent the other side from fetching it again (e.g. in the building create handler)!
    // Ignore some types on the clients as they are fetched by the simulation tick
    // (Only fetch them on the server and send changed amount over)

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("FetchResource")]
    [HarmonyPatch(new Type[] { typeof(Resource), typeof(int), typeof(ItemClass.Service), typeof(ItemClass.SubService), typeof(ItemClass.Level) })]
    public class FetchResource
    {
        public static bool DontFetchResource = false;
        public static bool DontRunPatch = false;
        public static int ReturnFetchedAmount = -1;

        public static bool Prefix(Resource resource, int amount, ref int __result, out bool __state)
        {
            __state = false;

            // Don't run patch when we are applying from the command handler
            if (DontRunPatch)
                return true;

            // Flag to prevent removing resources when it's not possible in the respective command handler
            if (DontFetchResource)
            {
                // Return a specific fetched amount to the caller of the FetchResource method
                if (ReturnFetchedAmount > -1)
                {
                    __result = ReturnFetchedAmount;
                    ReturnFetchedAmount = -1;
                }
                else
                {
                    __result = amount;
                }

                // Don't run actual method
                return false;
            }

            if (amount == 0)
                return true;

            // Check for resource types that only change in the simulation tick (ignore them in the client)
            if (Command.CurrentRole == MultiplayerRole.Client)
            {
                switch (resource)
                {
                    case Resource.CitizenIncome:
                    case Resource.LoanPayment:
                    case Resource.Maintenance:
                    case Resource.PolicyCost:
                    case Resource.ResourcePrice:
                    case Resource.FeePayment: // <-- Unsure if we need to sync this, maybe consider later
                        // Tell the method caller that the money was removed successfully
                        __result = amount;
                        return false;
                }
            }

            __state = true;
            return true;
        }

        public static void Postfix(Resource resource, ItemClass.Service service, ItemClass.SubService subService,
            ItemClass.Level level, ref int __result, ref bool __state)
        {
            if (!__state)
                return;

            ResourceCommandHandler.Queue(new EconomyResourceCommand()
            {
                Action = ResourceAction.FETCH,
                ResourceType = resource,
                ResourceAmount = __result,
                Service = service,
                SubService = subService,
                Level = level
            });
        }
    }

    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("AddResource")]
    [HarmonyPatch(new Type[] { typeof(Resource), typeof(int), typeof(ItemClass.Service), typeof(ItemClass.SubService), typeof(ItemClass.Level), typeof(DistrictPolicies.Taxation) })]
    public class AddResource
    {
        public static bool DontAddResource = false;
        public static bool DontRunPatch = false;

        public static bool Prefix(Resource resource, int amount, ItemClass.Service service, ItemClass.SubService subService,
            ItemClass.Level level, DistrictPolicies.Taxation taxationPolicies, ref int __result, out bool __state)
        {
            __state = false;

            // Always ignore the private income handler if it's called from AddResource
            AddPrivateIncome.DontRunPatch = true;

            // Don't run patch when we are applying from the command handler
            if (DontRunPatch)
                return true;

            // Flag to prevent adding resources when it's not possible in the respective command handler
            if (DontAddResource)
            {
                __result = amount;
                // Don't run actual method
                return false;
            }

            if (amount == 0)
                return true;

            // Check for resource types that only change in the simulation tick (ignore them in the client)
            if (Command.CurrentRole == MultiplayerRole.Client)
            {
                switch (resource)
                {
                    case Resource.RewardAmount:
                    case Resource.CitizenIncome:
                    case Resource.PublicIncome:
                    case Resource.TourismIncome:
                    case Resource.ResourcePrice:
                        // Tell the method caller that the money was added successfully
                        __result = amount;
                        return false;

                    case Resource.PrivateIncome:
                        // Return the same amount as the real method would return (see EconomyManager::AddPrivateIncome)
                        int taxRate = EconomyManager.instance.GetTaxRate(service, subService, level, taxationPolicies);
                        taxRate = UniqueFacultyAI.IncreaseByBonus(UniqueFacultyAI.FacultyBonus.Economics, taxRate);
                        int taxMultiplier = ReflectionHelper.GetAttr<int>(EconomyManager.instance, "m_taxMultiplier");
                        __result = (int)((amount * taxRate * taxMultiplier + 999999L) / 1000000L);
                        return false;
                }
            }

            __state = true;
            return true;
        }

        public static void Postfix(Resource resource, ItemClass.Service service, ItemClass.SubService subService,
            ItemClass.Level level, DistrictPolicies.Taxation taxationPolicies, int amount, int __result, ref bool __state)
        {
            AddPrivateIncome.DontRunPatch = false;

            if (!__state)
                return;

            ResourceCommandHandler.Queue(new EconomyResourceCommand()
            {
                Action = ResourceAction.ADD,
                ResourceType = resource,
                ResourceAmount = amount,
                Service = service,
                SubService = subService,
                Level = level,
                Taxation = taxationPolicies
            }, __result);
        }
    }

    // This method is mostly called by AddResource (we ignore it in this case), but also sometimes directly.
    [HarmonyPatch(typeof(EconomyManager))]
    [HarmonyPatch("AddPrivateIncome")]
    public class AddPrivateIncome
    {
        public static bool DontRunPatch = false;

        public static bool Prefix(int amount, ItemClass.Service service, ItemClass.SubService subService,
            ItemClass.Level level, int taxRate, ref int __result, out bool __state)
        {
            __state = false;

            if (DontRunPatch)
                return true;

            // This method is only called from the simulation tick, so only execute it on the server
            if (Command.CurrentRole == MultiplayerRole.Client)
            {
                __result = amount;
                return false;
            }

            __state = true;
            return true;
        }

        public static void Postfix(int amount, ItemClass.Service service, ItemClass.SubService subService,
            ItemClass.Level level, int taxRate, int __result, bool __state)
        {
            if (!__state)
                return;

            // Queued after the original ran, so the actual (taxed) result can be sent along
            ResourceCommandHandler.Queue(new EconomyResourceCommand()
            {
                Action = ResourceAction.PRIVATE,
                ResourceAmount = amount,
                Service = service,
                SubService = subService,
                Level = level,
                TaxRate = taxRate
            }, __result);
        }
    }

    /// <summary>
    ///     Class to buffer EconomyResourceCommands to prevent packet spam.
    ///     Queued packets are sent by the ThreadingExtension every 2 seconds.
    ///     Commands with the same parameters are aggregated: on the host every building's
    ///     income and upkeep goes through here, which used to create tens of thousands of
    ///     commands per batch in big cities.
    /// </summary>
    public static class ResourceCommandHandler
    {
        private struct Key : IEquatable<Key>
        {
            public ResourceAction Action;
            public Resource ResourceType;
            public ItemClass.Service Service;
            public ItemClass.SubService SubService;
            public ItemClass.Level Level;
            public DistrictPolicies.Taxation Taxation;
            public int TaxRate;

            public bool Equals(Key o)
            {
                return Action == o.Action && ResourceType == o.ResourceType && Service == o.Service &&
                       SubService == o.SubService && Level == o.Level && Taxation == o.Taxation && TaxRate == o.TaxRate;
            }

            public override bool Equals(object obj)
            {
                return obj is Key k && Equals(k);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)Action;
                    h = h * 31 + (int)ResourceType;
                    h = h * 31 + (int)Service;
                    h = h * 31 + (int)SubService;
                    h = h * 31 + (int)Level;
                    h = h * 31 + (int)Taxation;
                    h = h * 31 + TaxRate;
                    return h;
                }
            }
        }

        private class Entry
        {
            public long Amount;
            public long Result;
            public bool HasResult;
        }

        // Insertion order is kept so the receiver applies changes in roughly the original order
        private static readonly Dictionary<Key, Entry> _entries = new Dictionary<Key, Entry>();
        private static readonly List<Key> _order = new List<Key>();
        private static readonly List<EconomyResourceCommand> _flushed = new List<EconomyResourceCommand>();
        private static readonly object _lock = new object();

        // Keep aggregated amounts well within int range (ResourceAmount is an int)
        private const long MaxAggregate = int.MaxValue / 2;

        public static void Queue(EconomyResourceCommand cmd)
        {
            Queue(cmd, 0, false);
        }

        public static void Queue(EconomyResourceCommand cmd, long result)
        {
            Queue(cmd, result, true);
        }

        private static void Queue(EconomyResourceCommand cmd, long result, bool hasResult)
        {
            Key key = new Key
            {
                Action = cmd.Action,
                ResourceType = cmd.ResourceType,
                Service = cmd.Service,
                SubService = cmd.SubService,
                Level = cmd.Level,
                Taxation = cmd.Taxation,
                TaxRate = cmd.TaxRate
            };

            lock (_lock)
            {
                if (!_entries.TryGetValue(key, out Entry entry))
                {
                    entry = new Entry();
                    _entries[key] = entry;
                    _order.Add(key);
                }
                else if (Math.Abs(entry.Amount + cmd.ResourceAmount) > MaxAggregate)
                {
                    // Flush this entry early to avoid int overflow
                    _flushed.Add(ToCommand(key, entry));
                    entry.Amount = 0;
                    entry.Result = 0;
                }

                entry.Amount += cmd.ResourceAmount;
                if (hasResult)
                {
                    entry.Result += result;
                    entry.HasResult = true;
                }
            }
        }

        private static EconomyResourceCommand ToCommand(Key key, Entry entry)
        {
            return new EconomyResourceCommand
            {
                Action = key.Action,
                ResourceType = key.ResourceType,
                ResourceAmount = (int)entry.Amount,
                Service = key.Service,
                SubService = key.SubService,
                Level = key.Level,
                Taxation = key.Taxation,
                TaxRate = key.TaxRate,
                ExpectedResult = entry.Result,
                HasExpectedResult = entry.HasResult
            };
        }

        public static void Send()
        {
            EconomyResourceCommand[] cmdArray;
            // Take and clear atomically, otherwise commands queued from another thread
            // between reading and clearing were lost (money drifting out of sync).
            lock (_lock)
            {
                if (_order.Count == 0 && _flushed.Count == 0)
                    return;

                List<EconomyResourceCommand> cmds = new List<EconomyResourceCommand>(_flushed.Count + _order.Count);
                cmds.AddRange(_flushed);
                foreach (Key key in _order)
                {
                    Entry entry = _entries[key];
                    if (entry.Amount != 0 || entry.Result != 0)
                        cmds.Add(ToCommand(key, entry));
                }

                _flushed.Clear();
                _entries.Clear();
                _order.Clear();

                if (cmds.Count == 0)
                    return;
                cmdArray = cmds.ToArray();
            }

            Command.SendToAll(new EconomyResourcesCommand()
            {
                Commands = cmdArray
            });
        }

        /// <summary>
        ///     Drops all queued commands, e.g. when a session ends, so they don't leak into the next one.
        /// </summary>
        public static void Clear()
        {
            lock (_lock)
            {
                _flushed.Clear();
                _entries.Clear();
                _order.Clear();
            }
        }
    }
}
