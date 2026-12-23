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
        private readonly List<string> _names = new List<string>();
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

        /// <summary>How many ingredients the players can buy. Goes up with their rank.</summary>
        public static int Unlocked => LoadIngredients(true).Count;

        public IReadOnlyList<PropertyItemDefinition> Ingredients { get; }
        public int[] Start { get; }
        public int IngredientCount => _costs.Length;
        public float Cost(int ingredient) => _costs[ingredient];

        public int[] Mix(int[] effects, int ingredient) =>
            Ids(EffectMixCalculator.MixProperties(ToGame(effects), _ingredientEffects[ingredient], _drug));

        public float Value(int[] effects) => ProductManager.CalculateProductValue(_basePrice, ToGame(effects));

        public Effect EffectOf(int id) => _effects[id];

        /// <summary>Whether a client takes these effects: everything they want and nothing they hate.</summary>
        public bool Fits(int[] effects, OrderCard order)
        {
            int found = 0;
            foreach (int e in effects)
            {
                string name = _names[e];
                if (Array.IndexOf(order.Banned, name) >= 0) return false;
                if (Array.IndexOf(order.Wanted, name) >= 0) found++;
            }
            return found == order.Wanted.Length;
        }

        /// <summary>An effect's name on screen.</summary>
        public static string NameOf(string effectId)
        {
            var products = ProductManager.Instance.AllProducts;
            for (int i = 0; i < products.Count; i++)
                if (products[i] != null && NameIn(products[i].Properties, effectId) is { } name) return name;
            var items = ProductManager.Instance.ValidMixIngredients;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && NameIn(items[i].Properties, effectId) is { } name) return name;
            return effectId;
        }

        private static string? NameIn(EffectList? effects, string id)
        {
            if (effects != null)
                foreach (Effect e in effects)
                    if (e.ID == id) return e.Name;
            return null;
        }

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
                    _names.Add(e.ID);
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
