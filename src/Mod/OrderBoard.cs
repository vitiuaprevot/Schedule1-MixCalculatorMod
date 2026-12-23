using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MixCalculator.Core;

namespace MixCalculator
{
    /// <summary>What the VIP Orders mod says its clients want, when that mod is there too. Neither mod needs the other.</summary>
    internal static class OrderBoard
    {
        private static Func<string[]>? _ask;
        private static bool _looked;

        public static List<OrderCard> Cards()
        {
            if (!_looked)
            {
                _looked = true;
                MethodInfo? method = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "VipOrders")
                    ?.GetType("VipOrders.OrderCards")?.GetMethod("Current", BindingFlags.Public | BindingFlags.Static);
                if (method != null) _ask = (Func<string[]>)Delegate.CreateDelegate(typeof(Func<string[]>), method);
            }
            return _ask == null ? new List<OrderCard>() : _ask().Select(OrderCard.Parse).OfType<OrderCard>().ToList();
        }
    }
}
