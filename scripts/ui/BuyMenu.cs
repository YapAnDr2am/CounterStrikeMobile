using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Player;
using Tactical5v5.Weapons;

namespace Tactical5v5.UI;

// Меню закупки в стиле CS2 для тача. Открывается кнопкой BUY, закрывается кнопкой «Закрыть»
// или автоматически, когда время закупки вышло. Весь интерфейс строится из кода.
public partial class BuyMenu : CanvasLayer
{
	private const Control.SizeFlags Fill = Control.SizeFlags.ExpandFill;

	private sealed class BuyItem
	{
		public string Id = "";
		public WeaponData Weapon;
		public GrenadeData Grenade;
		public GearData Gear;
		public bool Unavailable;
	}

	// Открывать меню автоматически в начале каждой закупки.
	public bool AutoOpenOnFreeze { get; set; }
	public bool IsOpen => _root != null && _root.Visible;

	private static float Now => Time.GetTicksMsec() / 1000f;

	private MatchManager _match;
	private PlayerSlot _local;

	private Control _root;
	private Label _timer;
	private Label _money;
	private ScrollContainer _scroll;
	private GridContainer _grid;
	private VBoxContainer _sidePanel;
	private Button _quickButton;
	private Button _rebuyButton;
	private PanelContainer _toastPanel;
	private Label _toast;
	private AudioStreamPlayer _sfx;

	private readonly Dictionary<string, Button> _tabs = new Dictionary<string, Button>();
	private readonly List<BuyItem> _items = new List<BuyItem>();
	private readonly List<BuyCard> _cards = new List<BuyCard>();

	private string _category;
	private Loadout _last;
	private TeamSide _lastSide = TeamSide.Any;
	private string _lastSignature = "";
	private float _signatureTimer;
	private float _toastUntil;

	public void Init(MatchManager match, PlayerSlot local)
	{
		_match = match;
		_local = local;

		match.PhaseChanged += OnPhaseChanged;
		match.SidesSwitched += OnSidesSwitched;
		InputBridge.ActionPressed += OnAction;
	}

	public override void _ExitTree()
	{
		InputBridge.ActionPressed -= OnAction;
		InputBridge.UiBlocked = false;

		if (_match != null && GodotObject.IsInstanceValid(_match))
		{
			_match.PhaseChanged -= OnPhaseChanged;
			_match.SidesSwitched -= OnSidesSwitched;
		}
	}

	public override void _Ready()
	{
		Layer = 30;
		BuildUi();
		_root.Visible = false;

		_sfx = new AudioStreamPlayer { VolumeDb = -6f };
		AddChild(_sfx);
	}

	// ---------- Открытие и закрытие ----------

	public void Open()
	{
		if (_match == null || _local == null || _root == null)
		{
			return;
		}

		InputBridge.ReleaseAll();
		InputBridge.UiBlocked = true;
		_root.Visible = true;

		SelectCategory(_category ?? DefaultCategory());
		Refresh();
	}

	public void Close()
	{
		if (_root == null)
		{
			return;
		}

		_root.Visible = false;
		InputBridge.UiBlocked = false;
		InputBridge.ReleaseAll();
	}

	private void OnAction(ControlAction action)
	{
		if (action != ControlAction.Buy || _match == null || _local == null)
		{
			return;
		}

		if (IsOpen)
		{
			Close();
			return;
		}

		if (!_local.Alive || !BuyWindow.IsOpen(_match))
		{
			_match.Say("Закупка закрыта");
			return;
		}

		Open();
	}

	private void OnPhaseChanged(MatchPhase phase)
	{
		if (phase == MatchPhase.Live)
		{
			// Снаряжение на старте раунда запоминаем для «как в прошлом раунде».
			_last = QuickBuy.Clone(_local.Loadout);
			_lastSide = _match.SideOf(_local.Team);
		}

		if (IsOpen && !BuyWindow.IsOpen(_match))
		{
			Close();
		}

		if (phase == MatchPhase.Freeze && AutoOpenOnFreeze)
		{
			Open();
		}
	}

	private void OnSidesSwitched()
	{
		_last = null;
		_lastSide = TeamSide.Any;
	}

	public override void _Process(double delta)
	{
		if (_root == null || !_root.Visible || _match == null || _local == null)
		{
			return;
		}

		if (!BuyWindow.IsOpen(_match) || !_local.Alive)
		{
			Close();
			return;
		}

		_timer.Text = MatchText.Clock(BuyWindow.TimeLeft(_match));

		if (_toastPanel.Visible && Now > _toastUntil)
		{
			_toastPanel.Visible = false;
		}

		_signatureTimer -= (float)delta;
		if (_signatureTimer <= 0f)
		{
			_signatureTimer = 0.25f;
			if (Signature() != _lastSignature)
			{
				Refresh();
			}
		}
	}

	// ---------- Построение интерфейса ----------

	private void BuildUi()
	{
		var theme = new Theme();
		theme.SetFontSize("font_size", "Label", 24);
		theme.SetFontSize("font_size", "Button", 26);

		_root = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Stop };
		AddChild(_root);
		_root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		var bg = new ColorRect
		{
			Color = new Color(0.05f, 0.06f, 0.08f, 0.97f),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		_root.AddChild(bg);
		bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 28);
		margin.AddThemeConstantOverride("margin_right", 28);
		margin.AddThemeConstantOverride("margin_top", 18);
		margin.AddThemeConstantOverride("margin_bottom", 18);
		_root.AddChild(margin);
		margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		column.AddThemeConstantOverride("separation", 14);
		margin.AddChild(column);

		BuildHeader(column);

		var body = new HBoxContainer { SizeFlagsVertical = Fill, MouseFilter = Control.MouseFilterEnum.Ignore };
		body.AddThemeConstantOverride("separation", 24);
		column.AddChild(body);

		BuildSidebar(body);
		BuildCenter(body);
		BuildSidePanel(body);
		BuildToast();
	}

	private void BuildHeader(Control parent)
	{
		var header = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		header.AddThemeConstantOverride("separation", 24);
		parent.AddChild(header);

		Label title = MakeLabel("ЗАКУПКА", 40, Colors.White);
		title.CustomMinimumSize = new Vector2(300f, 0f);
		header.AddChild(title);

		_timer = MakeLabel("", 38, new Color(0.6f, 0.9f, 1f));
		_timer.CustomMinimumSize = new Vector2(160f, 0f);
		header.AddChild(_timer);

		_money = MakeLabel("", 48, new Color(0.5f, 1f, 0.5f));
		_money.SizeFlagsHorizontal = Fill;
		_money.HorizontalAlignment = HorizontalAlignment.Center;
		header.AddChild(_money);

		Button close = MakeButton("Закрыть", Close, 72f);
		close.CustomMinimumSize = new Vector2(240f, 72f);
		header.AddChild(close);
	}

	private void BuildSidebar(Control parent)
	{
		var side = new VBoxContainer
		{
			CustomMinimumSize = new Vector2(300f, 0f),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		side.AddThemeConstantOverride("separation", 10);
		parent.AddChild(side);

		var group = new ButtonGroup();
		foreach (BuyGroupInfo g in WeaponDb.BuyGroups)
		{
			string id = g.Id;
			var button = new Button
			{
				Text = g.Name,
				ToggleMode = true,
				ButtonGroup = group,
				CustomMinimumSize = new Vector2(0f, 74f)
			};
			button.Pressed += () => SelectCategory(id);
			side.AddChild(button);
			_tabs[id] = button;
		}

		side.AddChild(new Control { SizeFlagsVertical = Fill, MouseFilter = Control.MouseFilterEnum.Ignore });

		_quickButton = MakeButton("Быстрая закупка", OnQuickBuy, 104f);
		side.AddChild(_quickButton);

		_rebuyButton = MakeButton("Как в прошлом раунде", OnRebuy, 104f);
		side.AddChild(_rebuyButton);
	}

	private void BuildCenter(Control parent)
	{
		_scroll = new ScrollContainer
		{
			SizeFlagsHorizontal = Fill,
			SizeFlagsVertical = Fill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		parent.AddChild(_scroll);

		_grid = new GridContainer { Columns = BuyMenuConfig.Columns, SizeFlagsHorizontal = Fill };
		_grid.AddThemeConstantOverride("h_separation", 16);
		_grid.AddThemeConstantOverride("v_separation", 16);
		_scroll.AddChild(_grid);
	}

	private void BuildSidePanel(Control parent)
	{
		var panel = new PanelContainer { CustomMinimumSize = new Vector2(420f, 0f) };
		parent.AddChild(panel);

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 18);
		margin.AddThemeConstantOverride("margin_right", 18);
		margin.AddThemeConstantOverride("margin_top", 14);
		margin.AddThemeConstantOverride("margin_bottom", 14);
		panel.AddChild(margin);

		_sidePanel = new VBoxContainer();
		_sidePanel.AddThemeConstantOverride("separation", 8);
		margin.AddChild(_sidePanel);
	}

	private void BuildToast()
	{
		_toastPanel = new PanelContainer
		{
			Visible = false,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			AnchorLeft = 0.2f,
			AnchorRight = 0.8f,
			AnchorTop = 0.93f,
			AnchorBottom = 0.93f,
			GrowVertical = Control.GrowDirection.Begin
		};
		_root.AddChild(_toastPanel);

		var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 18);
		margin.AddThemeConstantOverride("margin_right", 18);
		margin.AddThemeConstantOverride("margin_top", 10);
		margin.AddThemeConstantOverride("margin_bottom", 10);
		_toastPanel.AddChild(margin);

		_toast = MakeLabel("", 28, Colors.White);
		_toast.HorizontalAlignment = HorizontalAlignment.Center;
		_toast.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		margin.AddChild(_toast);
	}

	// ---------- Категории и карточки ----------

	private string DefaultCategory()
	{
		string wanted = BuyMenuConfig.DefaultCategory;
		if (_tabs.ContainsKey(wanted))
		{
			return wanted;
		}

		foreach (BuyGroupInfo g in WeaponDb.BuyGroups)
		{
			return g.Id;
		}

		return "";
	}

	private void SelectCategory(string group)
	{
		_category = group;
		if (_tabs.TryGetValue(group, out Button tab))
		{
			tab.SetPressedNoSignal(true);
		}

		BuildItems();
		RebuildCards();
		_scroll.ScrollVertical = 0;
	}

	private void BuildItems()
	{
		_items.Clear();
		TeamSide side = _match.SideOf(_local.Team);

		if (_category == "grenades")
		{
			foreach (GrenadeData g in WeaponDb.GrenadesFor(side))
			{
				_items.Add(new BuyItem { Id = g.Id, Grenade = g });
			}
		}
		else if (_category == "equipment")
		{
			foreach (GearData g in WeaponDb.Gear)
			{
				if (!TeamSideUtil.Allows(g.Side, side))
				{
					continue;
				}

				if (g.Kind != GearData.KindWeapon)
				{
					_items.Add(new BuyItem { Id = g.Id, Gear = g });
					continue;
				}

				// Оружие в снаряжении: нож не продаётся, электрошокер пока недоступен.
				WeaponData w = FindWeapon(g.WeaponId);
				if (w != null && w.Slot == 3)
				{
					_items.Add(new BuyItem { Id = g.Id, Gear = g, Unavailable = true });
				}
			}
		}
		else
		{
			foreach (WeaponData w in WeaponDb.BuyList(_category, side))
			{
				_items.Add(new BuyItem { Id = w.Id, Weapon = w });
			}
		}
	}

	private void RebuildCards()
	{
		foreach (Node child in _grid.GetChildren())
		{
			_grid.RemoveChild(child);
			child.QueueFree();
		}

		_cards.Clear();

		if (_items.Count == 0)
		{
			_grid.AddChild(MakeLabel("В этой категории ничего нет", 26, new Color(0.7f, 0.7f, 0.7f)));
			return;
		}

		foreach (BuyItem item in _items)
		{
			BuyItem captured = item;
			var card = new BuyCard
			{
				CustomMinimumSize = new Vector2(0f, 300f),
				SizeFlagsHorizontal = Fill
			};
			card.Tapped += () => OnCardTapped(captured);
			_grid.AddChild(card);
			_cards.Add(card);
		}

		UpdateCards();
	}

	private void UpdateCards()
	{
		TeamSide side = _match.SideOf(_local.Team);
		for (int i = 0; i < _cards.Count && i < _items.Count; i++)
		{
			_cards[i].Apply(MakeInfo(_items[i], side));
		}
	}

	// ---------- Состояние и данные карточек ----------

	private (CardState state, int price) Evaluate(BuyItem item, TeamSide side)
	{
		Loadout l = _local.Loadout;
		int money = _local.Money;

		if (item.Weapon != null)
		{
			WeaponData w = item.Weapon;
			if (l.Primary == w.Id || l.Secondary == w.Id)
			{
				return (CardState.Owned, w.Price);
			}

			return (money >= w.Price ? CardState.Normal : CardState.TooExpensive, w.Price);
		}

		if (item.Grenade != null)
		{
			GrenadeData g = item.Grenade;
			int gp = g.PriceFor(side);
			if (l.CountGrenade(g.Id) >= g.MaxCarry || l.Grenades.Count >= WeaponDb.MaxGrenadesTotal)
			{
				return (CardState.Limit, gp);
			}

			return (money >= gp ? CardState.Normal : CardState.TooExpensive, gp);
		}

		GearData gear = item.Gear;
		if (item.Unavailable)
		{
			return (CardState.Unavailable, gear.Price);
		}

		int price = gear.Price;
		switch (gear.Kind)
		{
			case GearData.KindArmor:
				if (l.Armor >= (gear.Armor > 0 ? gear.Armor : 100))
				{
					return (CardState.Owned, price);
				}

				break;

			case GearData.KindHelmet:
				if (l.Helmet)
				{
					return (CardState.Owned, price);
				}

				if (l.Armor <= 0 && gear.ComboPrice > 0)
				{
					price = gear.ComboPrice;
				}

				break;

			case GearData.KindDefuseKit:
				if (l.DefuseKit)
				{
					return (CardState.Owned, price);
				}

				break;
		}

		return (money >= price ? CardState.Normal : CardState.TooExpensive, price);
	}

	private CardInfo MakeInfo(BuyItem item, TeamSide side)
	{
		var (state, price) = Evaluate(item, side);
		var info = new CardInfo { State = state, Price = $"${price}" };

		switch (state)
		{
			case CardState.Owned:
				info.Badge = "ЕСТЬ";
				break;
			case CardState.Limit:
				info.Badge = "ЛИМИТ";
				break;
			case CardState.Unavailable:
				info.Badge = "СКОРО";
				break;
			case CardState.TooExpensive:
				info.Badge = $"не хватает ${price - _local.Money}";
				break;
		}

		if (item.Weapon != null)
		{
			FillWeapon(info, item.Weapon);
		}
		else if (item.Grenade != null)
		{
			FillGrenade(info, item.Grenade);
		}
		else
		{
			FillGear(info, item.Gear, item.Unavailable);
		}

		return info;
	}

	private void FillWeapon(CardInfo info, WeaponData w)
	{
		info.Title = w.Name;

		string subtitle = ClassName(w.Category);
		if (w.Side != TeamSide.Any)
		{
			subtitle += " • " + MatchText.Side(w.Side);
		}

		info.Subtitle = subtitle;

		float perShot = w.Damage * Mathf.Max(1, w.Pellets);
		string damage = w.Pellets > 1 ? $"{w.Damage:0}x{w.Pellets}" : $"{w.Damage:0}";

		info.Bars.Add(new CardBar { Label = $"Урон {damage}", Value = perShot / 120f });
		info.Bars.Add(new CardBar { Label = $"Темп {w.Rpm:0}", Value = w.Rpm / 900f });
		info.Bars.Add(new CardBar { Label = $"Скорость {w.MoveSpeed:0.0}", Value = (w.MoveSpeed - 3.5f) / 3f });
		info.Bars.Add(new CardBar { Label = $"Пробитие {w.PenetrationDepth:0.0}", Value = w.PenetrationDepth });

		info.Lines.Add(w.MagSize > 0
			? $"Патроны {w.MagSize}/{w.Reserve}   Награда ${w.KillReward}"
			: $"Награда ${w.KillReward}");

		string flags = "";
		if (w.Suppressed)
		{
			flags += "Глушитель  ";
		}

		if (w.ZoomFov > 0f)
		{
			flags += "Оптический прицел";
		}

		if (flags != "")
		{
			info.Lines.Add(flags.Trim());
		}
	}

	private void FillGrenade(CardInfo info, GrenadeData g)
	{
		info.Title = g.Name;
		info.Subtitle = "Граната" + (g.Side != TeamSide.Any ? " • " + MatchText.Side(g.Side) : "");

		switch (g.Type)
		{
			case GrenadeData.Frag:
				info.Lines.Add($"Урон до {g.Damage:0}, радиус {g.Radius:0.#} м");
				break;
			case GrenadeData.Flash:
				info.Lines.Add($"Ослепление до {g.BlindMax:0.#} с");
				break;
			case GrenadeData.Smoke:
				info.Lines.Add($"Дымовая завеса {g.Duration:0} с");
				break;
			case GrenadeData.Fire:
				info.Lines.Add($"Огонь {g.Duration:0} с, {g.DamagePerSecond:0} урона/с");
				break;
			case GrenadeData.Decoy:
				info.Lines.Add($"Имитация выстрелов {g.Duration:0} с");
				break;
		}

		info.Lines.Add($"У вас: {_local.Loadout.CountGrenade(g.Id)} из {g.MaxCarry}");
		if (g.KillReward > 0)
		{
			info.Lines.Add($"Награда за убийство ${g.KillReward}");
		}
	}

	private void FillGear(CardInfo info, GearData g, bool unavailable)
	{
		info.Title = g.Name;
		info.Subtitle = "Снаряжение" + (g.Side != TeamSide.Any ? " • " + MatchText.Side(g.Side) : "");

		if (unavailable)
		{
			info.Lines.Add("Скоро: нужен отдельный слот в инвентаре");
			return;
		}

		switch (g.Kind)
		{
			case GearData.KindArmor:
				info.Lines.Add($"Броня {(g.Armor > 0 ? g.Armor : 100)}");
				info.Lines.Add("Защита корпуса и рук");
				break;
			case GearData.KindHelmet:
				info.Lines.Add("Защита от попаданий в голову");
				if (_local.Loadout.Armor <= 0 && g.ComboPrice > 0)
				{
					info.Lines.Add("Без брони продаётся комплектом");
				}

				break;
			case GearData.KindDefuseKit:
				info.Lines.Add($"Обезвреживание {g.DefuseTime:0.#} с вместо {WeaponDb.DefuseTimeBase:0.#} с");
				break;
		}
	}

	// ---------- Действия ----------

	private void OnCardTapped(BuyItem item)
	{
		TeamSide side = _match.SideOf(_local.Team);
		var (state, price) = Evaluate(item, side);
		string name = ItemName(item);

		switch (state)
		{
			case CardState.Owned:
				Toast($"{name}: уже есть");
				return;
			case CardState.Limit:
				Toast($"{name}: достигнут лимит");
				return;
			case CardState.Unavailable:
				Toast($"{name}: пока недоступно");
				return;
			case CardState.TooExpensive:
				Toast($"{name}: не хватает ${price - _local.Money}");
				return;
		}

		int before = _local.Money;
		BuyResult result = _match.TryBuy(_local, item.Id, out string boughtName);
		if (result == BuyResult.Ok)
		{
			Feedback();
			Toast($"Куплено: {boughtName}   -${before - _local.Money}");
		}
		else
		{
			Toast($"{name}: {BuyService.Describe(result)}");
		}

		Refresh();
	}

	private void OnQuickBuy()
	{
		BuyPlan plan = QuickBuy.PlanFull(_local, _match.SideOf(_local.Team));
		ExecutePlan(plan, "Быстрая закупка");
	}

	private void OnRebuy()
	{
		TeamSide side = _match.SideOf(_local.Team);
		if (_last == null || _lastSide != side)
		{
			Toast("Нет данных о прошлом раунде");
			return;
		}

		BuyPlan plan = QuickBuy.PlanRebuy(_local, side, _last);
		ExecutePlan(plan, "Как в прошлом раунде");
	}

	private void ExecutePlan(BuyPlan plan, string title)
	{
		if (plan.Items.Count == 0)
		{
			Toast($"{title}: нечего покупать");
			return;
		}

		int before = _local.Money;
		var names = new List<string>();
		foreach (string id in plan.Items)
		{
			if (_match.TryBuy(_local, id, out string name) == BuyResult.Ok)
			{
				names.Add(name);
			}
		}

		if (names.Count > 0)
		{
			Feedback();
		}

		Toast(names.Count > 0
			? $"{title}: {string.Join(", ", names)}   -${before - _local.Money}"
			: $"{title}: ничего не куплено");
		Refresh();
	}

	private void OnGive(PlayerSlot mate, bool primary)
	{
		bool ok = WeaponTransfer.TryGive(_match, _local, mate, primary, out string message);
		if (ok)
		{
			Feedback();
		}

		Toast(message);
		Refresh();
	}

	// ---------- Обновление ----------

	private void Refresh()
	{
		if (_local == null || _match == null)
		{
			return;
		}

		_money.Text = $"$ {_local.Money}";
		UpdateCards();
		RebuildSidePanel();
		UpdateQuickButtons();
		_lastSignature = Signature();
	}

	private void UpdateQuickButtons()
	{
		TeamSide side = _match.SideOf(_local.Team);

		BuyPlan full = QuickBuy.PlanFull(_local, side);
		_quickButton.Text = full.Items.Count > 0
			? $"Быстрая закупка\n-${full.Cost}"
			: "Быстрая закупка\nнечего покупать";
		_quickButton.Disabled = full.Items.Count == 0;

		if (_last != null && _lastSide == side)
		{
			BuyPlan rebuy = QuickBuy.PlanRebuy(_local, side, _last);
			_rebuyButton.Text = rebuy.Items.Count > 0
				? $"Как в прошлом раунде\n-${rebuy.Cost}"
				: "Как в прошлом раунде\nуже всё есть";
			_rebuyButton.Disabled = rebuy.Items.Count == 0;
		}
		else
		{
			_rebuyButton.Text = "Как в прошлом раунде\nнет данных";
			_rebuyButton.Disabled = true;
		}
	}

	private void RebuildSidePanel()
	{
		foreach (Node child in _sidePanel.GetChildren())
		{
			_sidePanel.RemoveChild(child);
			child.QueueFree();
		}

		Loadout l = _local.Loadout;
		TeamSide side = _match.SideOf(_local.Team);
		var gray = new Color(0.62f, 0.66f, 0.72f);

		_sidePanel.AddChild(MakeLabel("ВАШЕ СНАРЯЖЕНИЕ", 22, gray));
		_sidePanel.AddChild(MakeLabel($"Основное: {WeaponName(l.Primary)}", 24, Colors.White));
		_sidePanel.AddChild(MakeLabel($"Пистолет: {WeaponName(l.Secondary)}", 24, Colors.White));

		string armor = l.Armor > 0 ? $"{l.Armor}{(l.Helmet ? " + шлем" : "")}" : (l.Helmet ? "только шлем" : "нет");
		_sidePanel.AddChild(MakeLabel($"Броня: {armor}", 24, Colors.White));

		if (side == TeamSide.CT)
		{
			_sidePanel.AddChild(MakeLabel($"Набор сапёра: {(l.DefuseKit ? "есть" : "нет")}", 24, Colors.White));
		}

		Label grenades = MakeLabel($"Гранаты: {GrenadeSummary(l)}", 24, Colors.White);
		grenades.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		grenades.ClipText = false;
		_sidePanel.AddChild(grenades);

		_sidePanel.AddChild(new HSeparator());
		_sidePanel.AddChild(MakeLabel("СОЮЗНИКИ", 22, gray));

		bool any = false;
		foreach (PlayerSlot mate in _match.Players)
		{
			if (mate == _local || mate.Team != _local.Team)
			{
				continue;
			}

			any = true;
			_sidePanel.AddChild(MakeLabel(
				$"{mate.Name}   ${mate.Money}", 24, mate.Alive ? Colors.White : gray));
			_sidePanel.AddChild(MakeLabel(
				$"Осн: {WeaponName(mate.Loadout.Primary)}   Пист: {WeaponName(mate.Loadout.Secondary)}", 20, gray));

			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 8);
			row.AddChild(MakeGiveButton("Отдать осн.", mate, true));
			row.AddChild(MakeGiveButton("Отдать пист.", mate, false));
			_sidePanel.AddChild(row);
		}

		if (!any)
		{
			_sidePanel.AddChild(MakeLabel("Союзников нет", 22, gray));
		}
	}

	private Button MakeGiveButton(string text, PlayerSlot mate, bool primary)
	{
		bool ok = WeaponTransfer.Check(_match, _local, mate, primary, out string _);
		Button button = MakeButton(text, () => OnGive(mate, primary), 60f);
		button.SizeFlagsHorizontal = Fill;
		button.Disabled = !ok;
		return button;
	}

	// Короткая строка состояния. Если она изменилась, меню обновляется.
	private string Signature()
	{
		var sb = new StringBuilder();
		Loadout l = _local.Loadout;
		sb.Append(_local.Money).Append('|')
			.Append(l.Primary).Append('|')
			.Append(l.Secondary).Append('|')
			.Append(l.Armor).Append(l.Helmet).Append(l.DefuseKit).Append('|')
			.Append(string.Join(",", l.Grenades));

		foreach (PlayerSlot p in _match.Players)
		{
			if (p != _local && p.Team == _local.Team)
			{
				sb.Append('|').Append(p.Id).Append(p.Alive).Append(p.Money)
					.Append(p.Loadout.Primary).Append(p.Loadout.Secondary);
			}
		}

		return sb.ToString();
	}

	// ---------- Мелочи ----------

	private void Toast(string text)
	{
		_toast.Text = text;
		_toastPanel.Visible = true;
		_toastUntil = Now + BuyMenuConfig.ToastSeconds;
	}

	private void Feedback()
	{
		if (_sfx != null)
		{
			_sfx.Stream = ProceduralSfx.Click();
			_sfx.Play();
		}

		if (InputBridge.Settings.Haptics)
		{
			Input.VibrateHandheld(15);
		}
	}

	private static string ItemName(BuyItem item)
	{
		if (item.Weapon != null)
		{
			return item.Weapon.Name;
		}

		return item.Grenade != null ? item.Grenade.Name : item.Gear.Name;
	}

	private static string WeaponName(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return "-";
		}

		WeaponData w = FindWeapon(id);
		return w != null ? w.Name : id;
	}

	private static WeaponData FindWeapon(string id)
	{
		foreach (WeaponData w in WeaponDb.All)
		{
			if (w.Id == id)
			{
				return w;
			}
		}

		return null;
	}

	private static string ClassName(string category)
	{
		foreach (WeaponClassInfo c in WeaponDb.Classes)
		{
			if (c.Id == category)
			{
				return c.Name;
			}
		}

		return category;
	}

	private static string GrenadeSummary(Loadout l)
	{
		if (l.Grenades.Count == 0)
		{
			return "нет";
		}

		var parts = new List<string>();
		var done = new HashSet<string>();
		foreach (string id in l.Grenades)
		{
			if (!done.Add(id))
			{
				continue;
			}

			string name = id;
			foreach (GrenadeData g in WeaponDb.Grenades)
			{
				if (g.Id == id)
				{
					name = g.Name;
					break;
				}
			}

			int count = l.CountGrenade(id);
			parts.Add(count > 1 ? $"{name} x{count}" : name);
		}

		return string.Join(", ", parts);
	}

	private static Label MakeLabel(string text, int size, Color color)
	{
		var label = new Label { Text = text, ClipText = true, MouseFilter = Control.MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	private static Button MakeButton(string text, Action onPressed, float minHeight)
	{
		var button = new Button { Text = text, CustomMinimumSize = new Vector2(0f, minHeight) };
		button.Pressed += onPressed;
		return button;
	}
}
