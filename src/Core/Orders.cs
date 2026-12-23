using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MixCalculator.Core
{
    /// <summary>What a client wants, as the VIP Orders mod says it: one line of text, parts split by tabs. Effects are the game's own ids.</summary>
    public sealed record OrderCard(string Name, int Amount, int Pay, string[] Wanted, string[] Banned)
    {
        /// <summary>Null when the text makes no sense.</summary>
        public static OrderCard? Parse(string? text)
        {
            string[] parts = (text ?? "").Split('\t');
            if (parts.Length != 5 || parts[0] == "" || !Number(parts[1], out int amount) || !Number(parts[2], out int pay)) return null;
            string[] wanted = List(parts[3]);
            return wanted.Length == 0 ? null : new OrderCard(parts[0], amount, pay, wanted, List(parts[4]));
        }

        private static bool Number(string text, out int number) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        private static string[] List(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// Finds a mix a client will take, from any of several products. Fewest ingredients first, then the cheapest.
    /// Call Step repeatedly, like <see cref="MixSearch"/>.
    /// </summary>
    public sealed class OrderSearch
    {
        /// <param name="Max">The most ingredients to add to this product.</param>
        /// <param name="Fits">Whether the client takes these effects.</param>
        public sealed record Start(IMixRules Rules, int[] Effects, int Max, Func<int[], bool> Fits);

        private const int Kept = 4000;

        private sealed class Node
        {
            public int[] Effects = Array.Empty<int>();
            public float Cost;
            public Node? Parent;
            public int Ingredient;
        }

        private readonly Start[] _starts;
        private readonly Dictionary<string, float>[] _cheapest;
        private readonly Dictionary<string, Node>[] _next;
        private readonly List<Node>[] _layers;
        private readonly float[] _worth;
        private readonly int _deepest;
        private Node? _best;
        private float _bestPrice = float.MaxValue;
        private int _product, _node, _ingredient;

        public OrderSearch(IReadOnlyList<Start> starts)
        {
            _starts = starts.ToArray();
            // selling it plain is what you give up, so a cheap product is better than a dear one
            _worth = _starts.Select(s => s.Rules.Value(s.Effects)).ToArray();
            _layers = _starts.Select(s => new List<Node> { new Node { Effects = s.Effects } }).ToArray();
            _cheapest = _starts.Select(s => new Dictionary<string, float> { [MixSearch.Key(s.Effects)] = 0 }).ToArray();
            _next = _starts.Select(_ => new Dictionary<string, Node>()).ToArray();
            _deepest = _starts.Length == 0 ? 0 : _starts.Max(s => s.Max);
            for (int i = 0; i < _starts.Length; i++) Look(i, _layers[i][0]);
            Done = Found || _deepest <= 0;
        }

        public bool Done { get; private set; }
        public bool Found => _best != null;
        /// <summary>False when some mixes were skipped to keep the search short.</summary>
        public bool Complete { get; private set; } = true;
        /// <summary>How many ingredients the mixes it has finished with have.</summary>
        public int Depth { get; private set; }
        /// <summary>Which of the products the best mix starts from.</summary>
        public int Which { get; private set; } = -1;

        public MixResult? Best
        {
            get
            {
                if (_best == null) return null;
                var path = new List<int>();
                for (Node n = _best; n.Parent != null; n = n.Parent) path.Add(n.Ingredient);
                path.Reverse();
                return new MixResult(path.ToArray(), _best.Effects, _starts[Which].Rules.Value(_best.Effects), _best.Cost);
            }
        }

        /// <summary>Tries up to maxMixes mixes. Returns true when the search has finished.</summary>
        public bool Step(int maxMixes)
        {
            while (!Done && maxMixes-- > 0)
            {
                Start start = _starts[_product];
                if (Depth < start.Max && _node < _layers[_product].Count && start.Rules.IngredientCount > 0)
                {
                    Try(_layers[_product][_node], _ingredient);
                    if (++_ingredient < start.Rules.IngredientCount) continue;
                    _ingredient = 0;
                    if (++_node < _layers[_product].Count) continue;
                }
                _node = _ingredient = 0;
                if (++_product < _starts.Length) continue;
                _product = 0;
                NextLayer();
            }
            return Done;
        }

        private void Try(Node from, int ingredient)
        {
            IMixRules rules = _starts[_product].Rules;
            int[] effects = rules.Mix(from.Effects, ingredient);
            float cost = from.Cost + rules.Cost(ingredient);
            string key = MixSearch.Key(effects);
            if (_cheapest[_product].TryGetValue(key, out float known) && known <= cost) return;
            _cheapest[_product][key] = cost;
            var node = new Node { Effects = effects, Cost = cost, Parent = from, Ingredient = ingredient };
            _next[_product][key] = node;
            Look(_product, node);
        }

        private void Look(int product, Node node)
        {
            float price = node.Cost + _worth[product];
            if (price >= _bestPrice || !_starts[product].Fits(node.Effects)) return;
            _best = node;
            _bestPrice = price;
            Which = product;
        }

        private void NextLayer()
        {
            Depth++;
            if (Found || Depth >= _deepest || _next.All(n => n.Count == 0))
            {
                Done = true;
                return;
            }
            for (int i = 0; i < _starts.Length; i++)
            {
                _layers[i] = _next[i].Values.ToList();
                _next[i] = new Dictionary<string, Node>();
                if (_layers[i].Count <= Kept || Depth >= _starts[i].Max) continue;
                Complete = false;
                _layers[i] = _layers[i].OrderBy(n => n.Cost).Take(Kept).ToList();
            }
        }
    }
}
