using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2CppScheduleOne.Product;
using MixCalculator.Core;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;
using static MixCalculator.GameStyle;

namespace MixCalculator
{
    /// <summary>The phone screen. S1API finds this class and adds it to the phone.</summary>
    public sealed class MixCalculatorApp : PhoneApp
    {
        private const int MaxMix = 8;
        private const double SearchMsPerFrame = 4;

        private static Sprite? _icon;

        private readonly Dictionary<string, GameObject> _outlines = new Dictionary<string, GameObject>();
        private readonly List<int> _mix = new List<int>();
        private List<PropertyItemDefinition> _ingredients = new List<PropertyItemDefinition>();
        private ProductDefinition? _product;
        private GameRules? _rules;
        private MixSearch? _search;
        private OrderSearch? _orderSearch;
        private List<(ProductDefinition Product, GameRules Rules)> _starts = new List<(ProductDefinition, GameRules)>();
        private List<OrderCard> _cards = new List<OrderCard>();
        private OrderCard? _card;
        private int _nextCard;
        private bool _unlockedOnly = true;
        private int _limit = 4;
        private long _memoryBefore;
        private bool _wasOpen, _built, _broken;
        private float _nextCheck;
        private int _discovered, _unlocked;

        private GameObject? _container;
        private GameStyle _style = null!;
        private RectTransform _productPage = null!, _ingredientPage = null!, _productList = null!, _ingredientList = null!;
        private Text _productTab = null!, _ingredientTab = null!, _status = null!, _name = null!, _mixNames = null!, _value = null!, _cost = null!, _difference = null!, _limitText = null!, _findText = null!, _orderText = null!;
        private RectTransform _find = null!, _orderButton = null!;
        private GameObject _productLine = null!, _ingredientLine = null!, _tick = null!;
        private Image _picture = null!;
        private readonly Image[] _slots = new Image[MaxMix];
        private readonly Text[] _effects = new Text[MaxMix];

        internal static MixCalculatorApp? Current { get; private set; }

        protected override string AppName => "MixCalculator";
        protected override string AppTitle => "Mix Calculator";
        protected override string IconLabel => "Mix Calc";
        protected override string IconFileName => "MixCalculator.png";
        protected override Sprite? IconSprite => _icon != null ? _icon : _icon = DrawIcon();

        // The screen is built the first time it opens, when the game's own apps are ready to copy from.
        protected override void OnCreatedUI(GameObject container)
        {
            Current = this;
            _container = container;
            _built = _wasOpen = _broken = false;
            _search = null;
            _orderSearch = null;
        }

        protected override void OnDestroyed()
        {
            _built = false;
            _container = null;
            _search = null;
            _orderSearch = null;
            if (Current == this) Current = null;
            base.OnDestroyed();
        }

        /// <summary>Called every frame by the mod.</summary>
        internal void Tick()
        {
            if (_container == null || _broken) return;
            bool open = IsOpen();
            if (open && !_built)
            {
                try
                {
                    Build(_container.transform);
                    _built = true;
                }
                catch (Exception e)
                {
                    _broken = true;
                    Logger.Error("Mix Calculator couldn't build its screen: " + e);
                    return;
                }
            }
            if (!_built) return;
            if (open && !_wasOpen) Guard(() =>
            {
                Reload();
                CheckOrders();
            });
            else if (open && !Searching && Time.unscaledTime >= _nextCheck)
            {
                // something new was discovered or unlocked while the phone was out, by this player or a friend
                _nextCheck = Time.unscaledTime + 1;
                Guard(() =>
                {
                    if (GameRules.Discovered != _discovered || GameRules.Unlocked != _unlocked)
                    {
                        string said = _status.text;
                        Reload();
                        if (_rules != null && _ingredients.Count > 0) _status.text = said;
                    }
                    CheckOrders();
                });
            }
            if (!open && _wasOpen) StopSearch("");
            _wasOpen = open;
            if (open && _search != null) Guard(ContinueSearch);
            if (open && _orderSearch != null) Guard(ContinueOrder);
        }

        // ---- building the screen (1201 x 655, same as the game's apps) ----

        private void Build(Transform root)
        {
            _style = new GameStyle(root.parent.parent);
            _style.Paint(Fill("Background", root), Back, null, 0, true);

            RectTransform header = Area("Header", root, 0, 0, 1201, 60);
            _style.Paint(header, Header);
            _style.Write(Area("Title", header, 15, 0, 300, 60), "Mix Calculator", 24, Rgb(0xEAFFF2), TextAnchor.MiddleLeft, true);
            _status = _style.Write(Area("Status", header, 330, 0, 856, 60), "", 16, Rgb(0xBFE3CE), TextAnchor.MiddleRight);

            RectTransform tabs = Area("Tabs", root, 0, 60, 810, 46);
            _style.Paint(tabs, Dark);
            (_productTab, _productLine) = Tab(tabs, "Products", 0, () => ShowPage(true));
            (_ingredientTab, _ingredientLine) = Tab(tabs, "Ingredients", 405, () => ShowPage(false));
            _productPage = Area("Product page", root, 0, 106, 810, 549);
            _productList = _style.ScrollList(_productPage);
            _ingredientPage = Area("Ingredient page", root, 0, 106, 810, 549);
            _ingredientList = _style.ScrollList(_ingredientPage);
            ShowPage(true);

            RectTransform side = Area("Details", root, 810, 60, 391, 595);
            _style.Paint(side, Panel);
            _picture = _style.Picture(Area("Picture", side, 15, 10, 56, 56), null);
            _name = _style.Write(Area("Name", side, 81, 10, 295, 56), "", 24, Color.white, TextAnchor.MiddleLeft, true, 14);

            Heading(side, "Your mix (tap to remove)", 74);
            RectTransform clear = Area("Clear", side, 306, 74, 70, 26);
            _style.SoftButton(clear, 30, () => Guard(() => ChangeMix(_mix.Clear)));
            _style.Write(Fill("Text", clear), "Clear", 16, Red, TextAnchor.MiddleCenter);
            for (int i = 0; i < MaxMix; i++)
            {
                int position = i;
                RectTransform slot = Area("Slot", side, 15 + i * 45.5f, 104, 42, 42);
                _style.Rounded(slot, Back, 40);
                _style.SoftButton(Fill("Shade", slot), 40, () => Guard(() =>
                {
                    if (position < _mix.Count) ChangeMix(() => _mix.RemoveAt(position));
                }));
                _slots[i] = _style.Picture(Fill("Icon", slot, 4), null);
            }
            _mixNames = _style.Write(Area("Names", side, 15, 150, 361, 38), "", 14, Muted, TextAnchor.UpperLeft, false, 10);

            Heading(side, "Effects", 194);
            for (int i = 0; i < MaxMix; i++)
                _effects[i] = _style.Write(Area("Effect", side, 15 + i % 2 * 182, 220 + i / 2 * 24, 178, 24), "", 16, Color.white, TextAnchor.MiddleLeft, false, 11);

            _value = MoneyRow(side, "Sells for", 326, false);
            _cost = MoneyRow(side, "Mix cost", 350, false);
            _difference = MoneyRow(side, "Difference", 374, true);
            _style.Write(Area("Note", side, 15, 402, 361, 34), "Per unit. Doesn't include the cost of the base product.", 13, Muted, TextAnchor.UpperLeft, false, 10);

            _style.Write(Area("Limit label", side, 15, 442, 220, 40), "Max ingredients to try", 16, Color.white);
            SmallButton(side, "-", 246, () => SetLimit(_limit - 1));
            RectTransform number = Area("Limit", side, 291, 442, 40, 40);
            _style.Rounded(number, Back, 30);
            _limitText = _style.Write(Fill("Text", number), "", 18, Color.white, TextAnchor.MiddleCenter, true);
            SmallButton(side, "+", 336, () => SetLimit(_limit + 1));

            RectTransform unlocked = Area("Unlocked", side, 9, 487, 373, 34);
            _style.SoftButton(unlocked, 30, () => Guard(ToggleUnlocked));
            _style.Write(Area("Text", unlocked, 6, 0, 300, 34), "Only show what I've unlocked", 16, Color.white);
            RectTransform check = Area("Check", unlocked, 341, 4, 26, 26);
            _style.Rounded(check, Back, 40);
            RectTransform tick = Fill("Tick", check, 5);
            _style.Paint(tick, Green, "Tick");
            _tick = tick.gameObject;

            _find = Area("Find", side, 15, 530, 361, 50);
            Click(_find.gameObject, _style.Rounded(_find, Color.white, 20, true), Blue, Rgb(0x54A5E2), Rgb(0x4287BB), () => Guard(ToggleSearch));
            _findText = _style.Write(Fill("Text", _find), "Find best mix", 18, Color.white, TextAnchor.MiddleCenter, true);
            // only there while a VIP client is waiting for something
            _orderButton = Area("Order", side, 200, 530, 176, 50);
            Click(_orderButton.gameObject, _style.Rounded(_orderButton, Color.white, 20, true), Rgb(0x2F8F57), Rgb(0x3AA868), Rgb(0x26774A), () => Guard(ToggleOrder));
            _orderText = _style.Write(Fill("Text", _orderButton, 6), "", 18, Color.white, TextAnchor.MiddleCenter, true, 11);
            _orderButton.gameObject.SetActive(false);

            SetLimit(_limit);
            _tick.SetActive(_unlockedOnly);
        }

        private (Text, GameObject) Tab(Transform tabs, string title, float x, Action click)
        {
            RectTransform tab = Area(title, tabs, x, 0, 405, 46);
            _style.SoftButton(tab, 30, () => Guard(click));
            Text text = _style.Write(Fill("Text", tab), title, 16, Color.white, TextAnchor.MiddleCenter);
            RectTransform line = Area("Line", tab, 102, 42, 200, 2);
            _style.Paint(line, Color.white);
            return (text, line.gameObject);
        }

        private void ShowPage(bool products)
        {
            _productPage.gameObject.SetActive(products);
            _ingredientPage.gameObject.SetActive(!products);
            _productLine.SetActive(products);
            _ingredientLine.SetActive(!products);
            _productTab.color = products ? Color.white : Muted;
            _ingredientTab.color = products ? Muted : Color.white;
        }

        private void Heading(Transform side, string title, float y) =>
            _style.Write(Area("Heading", side, 15, y, 290, 26), title, 16, Color.white);

        private Text MoneyRow(Transform side, string title, float y, bool bold)
        {
            _style.Write(Area(title, side, 15, y, 200, 24), title, 16, Color.white, TextAnchor.MiddleLeft, bold);
            return _style.Write(Area(title + " amount", side, 216, y, 160, 24), "", bold ? 18 : 16, bold ? Green : Color.white, TextAnchor.MiddleRight, bold);
        }

        private void SmallButton(Transform side, string sign, float x, Action click)
        {
            RectTransform button = Area(sign, side, x, 442, 40, 40);
            _style.SoftButton(button, 30, () => Guard(click));
            _style.Write(Fill("Text", button), sign, 26, Color.white, TextAnchor.MiddleCenter, true);
        }

        // ---- data ----

        private void Reload()
        {
            StopSearch("");
            string? productId = _product != null ? _product.ID : null;
            List<string> mixIds = _mix.Where(i => i < _ingredients.Count).Select(i => _ingredients[i].ID).ToList();

            _discovered = GameRules.Discovered;
            _unlocked = GameRules.Unlocked;
            List<ProductDefinition> products = GameRules.LoadProducts(_unlockedOnly);
            _ingredients = GameRules.LoadIngredients(_unlockedOnly);
            _mix.Clear();
            _mix.AddRange(mixIds.Select(id => _ingredients.FindIndex(i => i.ID == id)).Where(i => i >= 0));

            _outlines.Clear();
            Empty(_productList);
            ProductDefinition? first = null;
            foreach (IGrouping<EDrugType, ProductDefinition> group in products.GroupBy(p => p.DrugType).OrderBy(g => (int)g.Key))
            {
                (string title, Color color) = TypeStyle(group.Key);
                Transform tiles = _style.Section(_productList, title, color);
                // Plain products first, then mixes.
                foreach (ProductDefinition p in group.OrderBy(p => p.Recipes != null && p.Recipes.Count > 0 ? 1 : 0).ThenBy(p => p.Name))
                {
                    ProductDefinition product = p;
                    first ??= product;
                    _outlines[product.ID] = _style.Tile(tiles, product.Icon, product.Name, "$" + Money(product.MarketValue), () => Guard(() => PickProduct(product)));
                }
            }
            _product = products.FirstOrDefault(p => p.ID == productId) ?? first;

            Empty(_ingredientList);
            if (_ingredients.Count > 0)
            {
                Transform tiles = _style.Section(_ingredientList, "Tap to add", Color.white);
                for (int i = 0; i < _ingredients.Count; i++)
                {
                    int index = i;
                    _style.Tile(tiles, _ingredients[i].Icon, _ingredients[i].Name, "$" + Money(_ingredients[i].BasePurchasePrice), () => Guard(() => AddIngredient(index)));
                }
            }

            _rules = _product != null ? new GameRules(_product, _ingredients) : null;
            Show();
        }

        private static (string, Color) TypeStyle(EDrugType type) => type switch
        {
            EDrugType.Marijuana => ("Marijuana", Rgb(0x67AF4B)),
            EDrugType.Methamphetamine => ("Methamphetamine", Rgb(0xC55E55)),
            EDrugType.Cocaine => ("Cocaine", Rgb(0x578DC3)),
            EDrugType.Shrooms => ("Shrooms", Rgb(0xC256C8)),
            _ => (type.ToString(), Color.white)
        };

        private void PickProduct(ProductDefinition product)
        {
            StopSearch("");
            _product = product;
            _rules = new GameRules(product, _ingredients);
            Show();
        }

        private void AddIngredient(int index)
        {
            if (_mix.Count >= MaxMix) _status.text = $"Your mix is full ({MaxMix} ingredients)";
            else ChangeMix(() => _mix.Add(index));
        }

        private void ChangeMix(Action change)
        {
            StopSearch("");
            change();
            Show();
        }

        private void SetLimit(int limit)
        {
            limit = Math.Clamp(limit, 1, MaxMix);
            _limitText.text = limit.ToString();
            if (limit == _limit) return;
            _limit = limit;
            StopSearch("");
            if (_rules != null) Show();
        }

        private void ToggleUnlocked()
        {
            _unlockedOnly = !_unlockedOnly;
            _tick.SetActive(_unlockedOnly);
            Reload();
        }

        // ---- search ----

        private void ToggleSearch()
        {
            if (_search != null)
            {
                StopSearch("Search stopped");
                return;
            }
            StopSearch("");
            if (_rules == null || _ingredients.Count == 0)
            {
                _status.text = _product == null ? "No products discovered yet" : _ingredients.Count == 0 ? "No ingredients unlocked yet" : "Couldn't read the game's mixing data. Pick a product to try again.";
                return;
            }
            // Up to 4 ingredients nothing is likely to be skipped. Deeper searches keep the most promising mixes.
            _memoryBefore = MemoryMb();
            _search = new MixSearch(_rules, _rules.Start, _limit, 5000, 2000);
            _findText.text = "Stop";
            _status.text = "Searching...";
        }

        private void ContinueSearch()
        {
            MixSearch search = _search!;
            var time = Stopwatch.StartNew();
            while (time.Elapsed.TotalMilliseconds < SearchMsPerFrame)
                if (search.Step(20)) break;

            if (!search.Done)
            {
                _status.text = $"Searching... {search.Depth + 1} of {_limit} ingredients, best +${Money(search.Best.Difference)}";
                return;
            }
            bool complete = search.Complete;
            MixResult best = search.Best;
            _search = search = null!;
            long peak = MemoryMb();
            GC.Collect();
            Logger.Msg($"Search finished. Game memory: {_memoryBefore} MB before, {peak} MB after, {MemoryMb()} MB cleaned up");
            if (_rules != null && _mix.Count > 0 && MixCore.Preview(_rules, _rules.Start, _mix).Difference > best.Difference + 0.01f)
            {
                StopSearch("Kept your mix, because nothing better was found");
                return;
            }
            StopSearch(best.Ingredients.Length == 0 ? complete ? "No mix beats selling it plain" : "Found nothing better than selling it plain (not every mix was checked)"
                : complete ? $"Best mix with up to {Count(_limit)}" : $"Best found with up to {Count(_limit)} (not every mix was checked)");
            _mix.Clear();
            _mix.AddRange(best.Ingredients);
            Show();
        }

        private bool Searching => _search != null || _orderSearch != null;

        // ---- a client's order ----

        /// <summary>Shows the button while the VIP Orders mod has a client waiting.</summary>
        private void CheckOrders()
        {
            List<OrderCard> cards = OrderBoard.Cards();
            string Text(IEnumerable<OrderCard> all) => string.Join(";", all.Select(c => $"{c.Name} {c.Amount} {c.Pay} {string.Join(",", c.Wanted)} {string.Join(",", c.Banned)}"));
            if (Text(cards) == Text(_cards)) return;
            _cards = cards;
            _nextCard = 0;
            _orderButton.gameObject.SetActive(cards.Count > 0);
            _find.sizeDelta = new Vector2(cards.Count > 0 ? 176 : 361, 50);
            NameOrder();
            if (cards.Count > 0 && _status.text == "") _status.text = Wants(cards[0]);
        }

        private void NameOrder() => _orderText.text = _cards.Count == 0 ? "" : $"For {_cards[_nextCard % _cards.Count].Name}'s order";

        private static string Wants(OrderCard c) => $"{c.Name} wants {c.Amount} x {string.Join(" + ", c.Wanted.Select(GameRules.NameOf))}"
            + string.Concat(c.Banned.Select(b => ", no " + GameRules.NameOf(b)));

        private void ToggleOrder()
        {
            if (_orderSearch != null)
            {
                StopSearch("Search stopped");
                return;
            }
            if (_cards.Count == 0) return;
            StopSearch("");
            OrderCard card = _card = _cards[_nextCard++ % _cards.Count];
            // a mix you already know is a fine place to start too, but there can be a lot of them
            _starts = GameRules.LoadProducts(_unlockedOnly).Select(p => (p, new GameRules(p, _ingredients))).ToList();
            _orderSearch = new OrderSearch(_starts.Select(s => new OrderSearch.Start(s.Rules, s.Rules.Start, s.Product.Recipes != null && s.Product.Recipes.Count > 0 ? Math.Min(_limit, 2) : _limit,
                effects => s.Rules.Fits(effects, card))).ToList());
            _orderText.text = "Stop";
            _status.text = $"Looking for {card.Name}'s mix...";
        }

        private void ContinueOrder()
        {
            OrderSearch search = _orderSearch!;
            OrderCard card = _card!;
            var time = Stopwatch.StartNew();
            while (!search.Done && time.Elapsed.TotalMilliseconds < SearchMsPerFrame) search.Step(20);
            if (!search.Done)
            {
                _status.text = $"Looking for {card.Name}'s mix... {Count(search.Depth + 1)}";
                return;
            }
            if (search.Best is not { } best)
            {
                StopSearch(_limit < MaxMix ? $"No mix for {card.Name} with up to {Count(_limit)}. Tap + to try more." : $"Found no mix for {card.Name}");
                return;
            }
            (_product, _rules) = _starts[search.Which];
            _mix.Clear();
            _mix.AddRange(best.Ingredients);
            string pay = card.Pay.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            StopSearch(best.Ingredients.Length == 0 ? $"{card.Name} takes {_product.Name} as it is: {card.Amount} for ${pay}"
                : $"For {card.Name}: mix this into {_product.Name}. {card.Amount} for ${pay}");
            Show();
        }

        private static string Count(int ingredients) => ingredients == 1 ? "1 ingredient" : $"{ingredients} ingredients";

        private static long MemoryMb()
        {
            using Process game = Process.GetCurrentProcess();
            return game.PrivateMemorySize64 / (1024 * 1024);
        }

        private void StopSearch(string status)
        {
            _search = null;
            _orderSearch = null;
            _starts = new List<(ProductDefinition, GameRules)>();
            _findText.text = "Find best mix";
            NameOrder();
            _status.text = status;
        }

        // ---- showing the result ----

        private void Show()
        {
            foreach (KeyValuePair<string, GameObject> outline in _outlines)
                outline.Value.SetActive(_product != null && outline.Key == _product.ID);

            _name.text = _product != null ? _product.Name : "No product";
            SetPicture(_picture, _product != null ? _product.Icon : null);
            for (int i = 0; i < MaxMix; i++) SetPicture(_slots[i], i < _mix.Count ? _ingredients[_mix[i]].Icon : null);
            _mixNames.text = _mix.Count == 0 ? "Empty. Add some from the Ingredients tab."
                : string.Join(" + ", _mix.Select(i => _ingredients[i].Name));

            if (_product == null) _status.text = "No products discovered yet";
            else if (_ingredients.Count == 0) _status.text = "No ingredients unlocked yet";
            if (_rules == null)
            {
                ClearNumbers();
                return;
            }
            MixResult result = MixCore.Preview(_rules, _rules.Start, _mix);
            for (int i = 0; i < MaxMix; i++)
            {
                bool used = i < result.Effects.Length;
                _effects[i].text = used ? "\u2022 " + _rules.EffectOf(result.Effects[i]).Name : i == 0 ? "None" : "";
                _effects[i].color = used ? _rules.EffectOf(result.Effects[i]).LabelColor : Muted;
            }
            _value.text = "$" + Money(result.Value);
            _cost.text = "$" + Money(result.Cost);
            _difference.text = (result.Difference < 0 ? "-$" : "$") + Money(Math.Abs(result.Difference));
            _difference.color = result.Difference < 0 ? Red : Green;
        }

        private void ClearNumbers()
        {
            foreach (Text effect in _effects) effect.text = "";
            _value.text = _cost.text = _difference.text = "";
        }

        /// <summary>If the game data can't be read, show a message instead of wrong numbers.</summary>
        private void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Logger.Error("Mix Calculator: " + e);
                StopSearch("Couldn't read the game's mixing data");
                _rules = null;
                ClearNumbers();
            }
        }

        private static string Money(float amount) => amount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static Sprite DrawIcon()
        {
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var background = new Color(0.12f, 0.42f, 0.30f);
            var liquid = new Color(0.55f, 0.95f, 0.45f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // A flask: straight neck on top, widening body below.
                    float half = y > 78 ? 11 : Mathf.Lerp(40, 11, (y - 22) / 56f);
                    float side = Mathf.Abs(x - 63.5f);
                    bool inside = y >= 22 && y <= 104 && side <= half;
                    bool glass = inside && (side > half - 6 || y < 28);
                    bool lip = y > 98 && y <= 106 && side <= 18;
                    texture.SetPixel(x, y, glass || lip ? Color.white : inside && y < 58 ? liquid : background);
                }
            texture.Apply();
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }
}
