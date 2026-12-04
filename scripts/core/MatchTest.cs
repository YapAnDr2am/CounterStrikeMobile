using System.Collections.Generic;
using Godot;
using Tactical5v5.Bots;
using Tactical5v5.Player;
using Tactical5v5.UI;

namespace Tactical5v5.Core;

// Тестовая сцена: матч 5 на 5 с ботами, закупкой, бомбой и навигацией.
public partial class MatchTest : Node3D
{
	// Деньги игрока в первом раунде для проверки меню закупки.
	private const int TestMoney = 12000;

	private MatchManager _match;
	private BotManager _bots;
	private PlayerController _player;
	private PlayerSlot _local;
	private PlayerSlot _human2Slot;
	private BuyMenu _buyMenu;
	private NavigationRegion3D _nav;
	private Button _replaceButton;
	private Button _difficultyButton;
	private BotDifficulty _enemyDifficulty = BotDifficulty.Normal;
	private TargetDummy _human2;

	public override void _Ready()
	{
		BuildWorld();

		_player = new PlayerController { Position = new Vector3(0f, 0f, -34f) };
		AddChild(_player);
