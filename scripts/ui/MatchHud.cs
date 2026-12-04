using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Player;
using Tactical5v5.Weapons;

namespace Tactical5v5.UI;

// HUD матча: раунд, счёт, таймер, деньги, здоровье, патроны, подсказки бомбы, баннер конца раунда.
public partial class MatchHud : Control
{
	private MatchManager _match;
	private PlayerSlot _local;
	private PlayerController _player;

	private Label _round;
	private Label _score;
	private Label _clock;
	private Label _hp;
	private Label _weapon;
	private Label _money;
	private Label _bonus;
	private Label _feed;
	private Label _title;
	private Label _sub;
	private Label _notice;
	private Label _hint;
	private ProgressBar _bar;

	private float _noticeUntil;
	private readonly List<(string text, float time)> _feedLines = new List<(string text, float time)>();

	private static float Now => Time.GetTicksMsec() / 1000f;

	public void Init(MatchManager match, PlayerSlot local, PlayerController player)
	{
		_match = match;
		_local = local;
		_player = player;

		match.Notice += OnNotice;
		match.Kill += OnKill;
		match.RoundStarted += OnRoundStarted;
		match.RoundEnded += OnRoundEnded;
		match.MatchEnded += OnMatchEnded;
	}

	public override void _ExitTree()
	{
		if (_match != null && GodotObject.IsInstanceValid(_match))
		{
			_match.Notice -= OnNotice;
			_match.Kill -= OnKill;
			_match.RoundStarted -= OnRoundStarted;
			_match.RoundEnded -= OnRoundEnded;
			_match.MatchEnded -= OnMatchEnded;
		}
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;

		// Левый верх: раунд, счёт, время.
		var tl = new VBoxContainer { Position = new Vector2(24f, 16f), MouseFilter = MouseFilterEnum.Ignore };
		AddChild(tl);
		_round = Make(tl, 22, new Color(0.8f, 0.8f, 0.8f));
		_score = Make(tl, 34, Colors.White);
		_clock = Make(tl, 40, Colors.White);

		// Правый верх: здоровье, оружие, деньги, лента убийств.
		var tr = new VBoxContainer
		{
			AnchorLeft = 1f,
			AnchorRight = 1f,
			OffsetLeft = -444f,
			OffsetRight = -24f,
			OffsetTop = 16f,
			MouseFilter = MouseFilterEnum.Ignore
		};
		AddChild(tr);
		_hp = Make(tr, 30, Colors.White, HorizontalAlignment.Right);
		_weapon = Make(tr, 26, Colors.White, HorizontalAlignment.Right);
		_money = Make(tr, 34, new Color(0.5f, 1f, 0.5f), HorizontalAlignment.Right);
		_bonus = Make(tr, 18, new Color(0.7f, 0.9f, 0.7f), HorizontalAlignment.Right);
		_feed = Make(tr, 20, new Color(1f, 0.9f, 0.7f), HorizontalAlignment.Right);

		// Центр: итог раунда и сообщения.
		var center = new VBoxContainer
		{
			AnchorLeft = 0.2f,
			AnchorRight = 0.8f,
			AnchorTop = 0.2f,
			MouseFilter = MouseFilterEnum.Ignore
		};
		AddChild(center);
		_title = Make(center, 46, new Color(1f, 0.85f, 0.3f), HorizontalAlignment.Center);
		_sub = Make(center, 26, Colors.White, HorizontalAlignment.Center);
		_notice = Make(center, 28, new Color(0.6f, 0.9f, 1f), HorizontalAlignment.Center);

		// Низ центра: подсказка и прогресс закладки или обезвреживания.
		var bottom = new VBoxContainer
		{
			AnchorLeft = 0.3f,
			AnchorRight = 0.7f,
			AnchorTop = 0.64f,
			MouseFilter = MouseFilterEnum.Ignore
		};
		AddChild(bottom);
		_hint = Make(bottom, 26, Colors.White, HorizontalAlignment.Center);
		_bar = new ProgressBar
		{
			MinValue = 0,
			MaxValue = 1,
			Step = 0.001,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(0f, 22f),
			MouseFilter = MouseFilterEnum.Ignore,
			Visible = false
		};
		bottom.AddChild(_bar);
	}

	public override void _Process(double delta)
	{
		if (_match == null || _local == null)
		{
			return;
		}

		TeamSide mySide = _match.SideOf(_local.Team);
		TeamSide enemySide = mySide == TeamSide.T ? TeamSide.CT : TeamSide.T;
		TeamId enemy = TeamIdUtil.Other(_local.Team);

		_round.Text = _match.InOvertime
			? $"Раунд {_match.RoundNumber}  ОТ {_match.OvertimeNumber}"
			: $"Раунд {_match.RoundNumber}";
		_score.Text = $"{MatchText.Side(mySide)} {_match.ScoreOf(_local.Team)} : " +
			$"{_match.ScoreOf(enemy)} {MatchText.Side(enemySide)}   " +
			$"({_match.AliveCount(mySide)}:{_match.AliveCount(enemySide)})";

		UpdateClock();

		PlayerHealth health = _player.Health;
		_hp.Text = $"HP {health.Health}   AR {health.Armor}{(health.HasHelmet ? "+H" : "")}";

		var st = _player.Gun.Current;
		_weapon.Text = st == null
			? "-"
			: (st.Data.MagSize <= 0 ? st.Data.Name : $"{st.Data.Name}  {st.Mag}/{st.Reserve}");

		_money.Text = $"$ {_local.Money}";
		_bonus.Text = $"Бонус за поражение: ${_match.Economy.NextLossBonus(_local.Team)}";

		// Лента убийств.
		float now = Now;
		_feedLines.RemoveAll(x => now - x.time > 6f);
		var sb = new System.Text.StringBuilder();
		foreach (var line in _feedLines)
		{
			sb.AppendLine(line.text);
		}

		_feed.Text = sb.ToString();

		if (_notice.Text != "" && now > _noticeUntil)
		{
			_notice.Text = "";
		}

		// Подсказка и прогресс.
		BombController bomb = _match.Bomb;
		_hint.Text = bomb.HintFor(_local);
		bool active = (bomb.State == BombState.Planting && bomb.Planter == _local)
			|| (bomb.IsDefusing && bomb.Defuser == _local);
		_bar.Visible = active;
		if (active)
		{
			_bar.Value = bomb.Progress01;
		}
	}

	private void UpdateClock()
	{
		switch (_match.Phase)
		{
			case MatchPhase.Freeze:
				_clock.Text = $"Закупка {MatchText.Clock(_match.PhaseTimeLeft)}";
				_clock.AddThemeColorOverride("font_color", new Color(0.6f, 0.9f, 1f));
				break;

			case MatchPhase.Live:
				if (_match.Bomb.IsPlanted)
				{
					_clock.Text = $"БОМБА {MatchText.Clock(_match.Bomb.TimeLeft)}";
					_clock.AddThemeColorOverride("font_color", new Color(1f, 0.3f, 0.25f));
				}
				else
				{
					_clock.Text = MatchText.Clock(_match.RoundTimeLeft);
					Color c = _match.RoundTimeLeft < 10f ? new Color(1f, 0.5f, 0.3f) : Colors.White;
					_clock.AddThemeColorOverride("font_color", c);
				}

				break;

			case MatchPhase.RoundEnd:
				_clock.Text = "Конец раунда";
				_clock.AddThemeColorOverride("font_color", Colors.White);
				break;

			case MatchPhase.MatchEnd:
				_clock.Text = "Матч окончен";
				_clock.AddThemeColorOverride("font_color", Colors.White);
				break;

			default:
				_clock.Text = "";
				break;
		}
	}

	// ---------- События ----------

	private void OnNotice(string text)
	{
		if (_notice == null)
		{
			return;
		}

		_notice.Text = text;
		_noticeUntil = Now + 3f;
	}

	private void OnKill(PlayerSlot killer, PlayerSlot victim, HitReport report, int reward)
	{
		string who = killer != null ? killer.Name : "Бомба";
		string text = $"{who} > {victim.Name} ({WeaponName(report.WeaponId)})";
		if (reward != 0)
		{
			text += reward > 0 ? $" +${reward}" : $" -${-reward}";
		}

		_feedLines.Add((text, Now));
		if (_feedLines.Count > 4)
		{
			_feedLines.RemoveAt(0);
		}
	}

	private void OnRoundStarted(int round)
	{
		if (_title == null)
		{
			return;
		}

		_title.Text = "";
		_sub.Text = "";
	}

	private void OnRoundEnded(RoundPayout payout)
	{
		bool won = _local.Team == payout.Winner;
		_title.Text = won ? "Раунд выигран" : "Раунд проигран";
		_title.AddThemeColorOverride("font_color", won ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.45f, 0.4f));

		string reward = won
			? $"Награда: +${payout.WinAmount}"
			: $"Бонус за поражение: +${payout.LossAmount}" +
				(payout.PlantBonus > 0 ? $"  +${payout.PlantBonus} за закладку" : "");
		_sub.Text = $"{MatchText.Side(payout.WinnerSide)}: {MatchText.Reason(payout.Reason)}\n{reward}";
	}

	private void OnMatchEnded(TeamId? winner)
	{
		_title.Text = "Матч окончен";
		_sub.Text = winner == null
			? "Ничья"
			: (winner == _local.Team ? "Ваша команда победила" : "Ваша команда проиграла");
	}

	private static string WeaponName(string id)
	{
		if (id == "bomb")
		{
			return "Бомба";
		}

		foreach (WeaponData w in WeaponDb.All)
		{
			if (w.Id == id)
			{
				return w.Name;
			}
		}

		foreach (GrenadeData g in WeaponDb.Grenades)
		{
			if (g.Id == id)
			{
				return g.Name;
			}
		}

		return id ?? "?";
	}

	private Label Make(Control parent, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		var label = new Label { HorizontalAlignment = align, MouseFilter = MouseFilterEnum.Ignore };
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		label.AddThemeColorOverride("font_outline_color", Colors.Black);
		label.AddThemeConstantOverride("outline_size", 6);
		parent.AddChild(label);
		return label;
	}
}
