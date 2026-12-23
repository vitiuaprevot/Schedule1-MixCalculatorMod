using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Effects;
using Il2CppScheduleOne.Product;
using MixCalculator.Core;
using UnityEngine;
using EffectList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>;

namespace MixCalculator
{
    /// <summary>
    /// Answers the calculator's questions by calling the game's own mixing and pricing functions.
    /// Read only: nothing here changes the game or the save.
    /// </summary>
    public sealed class GameRules : IMixRules
    {
        private readonly ProductDefinition _product;
        private readonly EDrugType _drug;
        private readonly float _basePrice;
        private readonly List<Effect> _effects = new List<Effect>();
        private readonly Dictionary<IntPtr, int> _effectIds = new Dictionary<IntPtr, int>();
        private readonly EffectList _scratch = new EffectList();
        private readonly Effect[] _ingredientEffects;
        private readonly float[] _costs;

        public GameRules(ProductDefinition product, IReadOnlyList<PropertyItemDefinition> ingredients)
        {
            _product = product;
            _drug = product.DrugType;
            _basePrice = product.BasePrice;
            Ingredients = ingredients;
            _ingredientEffects = ingredients.Select(i => i.Properties[0]).ToArray();
            _costs = ingredients.Select(i => i.BasePurchasePrice).ToArray();
            Start = Ids(product.Properties);
        }

        /// <summary>How many products the players know. Goes up with every new one.</summary>
        public static int Discovered => ProductManager.DiscoveredProducts.Count;

        public IReadOnlyList<PropertyItemDefinition> Ingredients { get; }
        public int[] Start { get; }
        public int IngredientCount => _costs.Length;
        public float Cost(int ingredient) => _costs[ingredient];

        public int[] Mix(int[] effects, int ingredient) =>
            Ids(EffectMixCalculator.MixProperties(ToGame(effects), _ingredientEffects[ingredient], _drug));

        public float Value(int[] effects) => ProductManager.CalculateProductValue(_basePrice, ToGame(effects));

        public Effect EffectOf(int id) => _effects[id];

        public int[] Ids(EffectList list)
        {
            var ids = new int[list.Count];
            for (int i = 0; i < ids.Length; i++)
            {
                Effect e = list[i];
                if (!_effectIds.TryGetValue(e.Pointer, out int id))
                {
                    id = _effects.Count;
                    _effects.Add(e);
                    _effectIds[e.Pointer] = id;
                }
                ids[i] = id;
            }
            return ids;
        }

        private EffectList ToGame(int[] ids)
        {
            // One list is reused for every question, because a search asks tens of thousands of them.
            _scratch.Clear();
            foreach (int id in ids) _scratch.Add(_effects[id]);
            return _scratch;
        }

        // ---- lists for the screen ----

        public static List<PropertyItemDefinition> LoadIngredients(bool unlockedOnly)
        {
            var result = new List<PropertyItemDefinition>();
            var all = ProductManager.Instance.ValidMixIngredients;
            for (int i = 0; i < all.Count; i++)
            {
                PropertyItemDefinition item = all[i];
                if (item == null || item.Properties == null || item.Properties.Count == 0) continue;
                if (unlockedOnly && !item.IsUnlocked) continue;
                result.Add(item);
            }
            return result.OrderBy(i => i.Name).ToList();
        }

        public static List<ProductDefinition> LoadProducts(bool discoveredOnly)
        {
            var result = new List<ProductDefinition>();
            var all = discoveredOnly ? ProductManager.DiscoveredProducts : ProductManager.Instance.AllProducts;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null) result.Add(all[i]);
            return result.OrderBy(p => p.Name).ToList();
        }
    }
}
