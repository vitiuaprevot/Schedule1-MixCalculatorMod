using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MixCalculator.Core
{
    /// <summary>What the calculator needs to know. Effects and ingredients are plain numbers.</summary>
    public interface IMixRules
    {
        int IngredientCount { get; }
        int[] Mix(int[] effects, int ingredient);
        float Value(int[] effects);
        float Cost(int ingredient);
    }

    public sealed class MixResult
    {
        public MixResult(int[] ingredients, int[] effects, float value, float cost)
        {
            Ingredients = ingredients;
            Effects = effects;
            Value = value;
            Cost = cost;
        }

        public int[] Ingredients { get; }
        public int[] Effects { get; }
        public float Value { get; }
        public float Cost { get; }
        public float Difference => Value - Cost;
    }

    public static class MixCore
    {
        public static MixResult Preview(IMixRules rules, int[] start, IReadOnlyList<int> ingredients)
        {
            int[] effects = start;
            float cost = 0;
            foreach (int ingredient in ingredients)
            {
                effects = rules.Mix(effects, ingredient);
                cost += rules.Cost(ingredient);
            }
            return new MixResult(ingredients.ToArray(), effects, rules.Value(effects), cost);
        }
    }

    /// <summary>
    /// Finds the mix with the biggest difference between value and ingredient cost.
    /// Works one ingredient deeper at a time and keeps only the cheapest route to each set of effects.
    /// Call Step repeatedly so the work can be spread over many frames.
    /// </summary>
    public sealed class MixSearch
    {
        private sealed class Node
        {
            public int[] Effects = Array.Empty<int>();
            public float Cost;
            public float Value;
            public Node? Parent;
            public int Ingredient;
        }

        private readonly IMixRules _rules;
        private readonly int _maxIngredients;
        private readonly int _maxStates, _deepStates;
        private readonly Dictionary<string, float> _cheapest = new Dictionary<string, float>();
        private Dictionary<string, Node> _next = new Dictionary<string, Node>();
        private List<Node> _layer;
        private Node _best;
        private int _depth;
        private int _nodeIndex;
        private int _ingredient;

        /// <param name="deepStates">How many to keep once a mix has more than 3 ingredients. The first ones are never cut shorter, or a higher limit could find less.</param>
        public MixSearch(IMixRules rules, int[] start, int maxIngredients, int maxStatesPerLayer, int deepStates = int.MaxValue)
        {
            _deepStates = Math.Max(1, deepStates);
            _rules = rules;
            _maxIngredients = maxIngredients;
            _maxStates = Math.Max(1, maxStatesPerLayer);
            _best = new Node { Effects = start, Value = rules.Value(start) };
            _layer = new List<Node> { _best };
            _cheapest[Key(start)] = 0;
            Done = maxIngredients <= 0 || rules.IngredientCount == 0;
        }

        public bool Done { get; private set; }

        /// <summary>False when some mixes were skipped to keep the search short.</summary>
        public bool Complete { get; private set; } = true;

        public int Depth => _depth;

        public MixResult Best
        {
            get
            {
                var path = new List<int>();
                for (Node n = _best; n.Parent != null; n = n.Parent) path.Add(n.Ingredient);
                path.Reverse();
                return new MixResult(path.ToArray(), _best.Effects, _best.Value, _best.Cost);
            }
        }

        /// <summary>Tries up to maxMixes mixes. Returns true when the search has finished.</summary>
        public bool Step(int maxMixes)
        {
            while (!Done && maxMixes-- > 0)
            {
                Try(_layer[_nodeIndex], _ingredient);
                if (++_ingredient < _rules.IngredientCount) continue;
                _ingredient = 0;
                if (++_nodeIndex < _layer.Count) continue;
                NextLayer();
            }
            return Done;
        }

        private void Try(Node from, int ingredient)
        {
            int[] effects = _rules.Mix(from.Effects, ingredient);
            float cost = from.Cost + _rules.Cost(ingredient);
            string key = Key(effects);
            if (_cheapest.TryGetValue(key, out float known) && known <= cost) return;
            _cheapest[key] = cost;
            var node = new Node
            {
                Effects = effects, Cost = cost, Value = _rules.Value(effects), Parent = from, Ingredient = ingredient
            };
            _next[key] = node;
            if (node.Value - node.Cost > _best.Value - _best.Cost) _best = node;
        }

        private void NextLayer()
        {
            _nodeIndex = 0;
            _depth++;
            if (_depth >= _maxIngredients || _next.Count == 0)
            {
                Done = true;
                return;
            }
            _layer = _next.Values.ToList();
            _next = new Dictionary<string, Node>();
            int most = _depth > 3 ? Math.Min(_maxStates, _deepStates) : _maxStates;
            if (_layer.Count > most)
            {
                Complete = false;
                _layer = _layer.OrderByDescending(n => n.Value - n.Cost).Take(most).ToList();
            }
        }

        // Order is kept on purpose: we do not assume the game ignores it.
        internal static string Key(int[] effects)
        {
            var sb = new StringBuilder(effects.Length);
            foreach (int e in effects) sb.Append((char)(e + 1));
            return sb.ToString();
        }
    }
}
