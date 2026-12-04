using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Economy;

// Награды: за убийства, за раунд, бонус за проигрыш с серией.
public sealed class EconomyManager
{
	private readonly int[] _lossStreak = new int[2];

	public void ResetStreaks()
	{
		_lossStreak[0] = 0;
		_lossStreak[1] = 0;
	}

	public int LossStreak(TeamId team)
	{
		return _lossStreak[(int)team];
	}

	// Сколько получит команда, если проиграет следующий раунд.
	public int NextLossBonus(TeamId team)
	{
		int[] table = EconomyConfig.LossBonus;
		return table[Mathf.Clamp(_lossStreak[(int)team], 0, table.Length - 1)];
	}

	public void AddMoney(PlayerSlot slot, int amount)
	{
		slot.Money = Mathf.Clamp(slot.Money + amount, 0, EconomyConfig.MaxMoney);
	}

	// Возвращает начисленную сумму (отрицательная — штраф за убийство своего).
	public int AwardKill(PlayerSlot killer, PlayerSlot victim, string weaponId)
	{
		if (killer == null || victim == null || killer == victim)
		{
			return 0;
		}

		int amount = killer.Team == victim.Team
			? EconomyConfig.TeamKillPenalty
			: KillReward(weaponId);

		AddMoney(killer, amount);
		return amount;
	}

	public static int KillReward(string weaponId)
	{
		if (string.IsNullOrEmpty(weaponId))
		{
			return 0;
		}

		foreach (WeaponData w in WeaponDb.All)
		{
			if (w.Id == weaponId)
			{
				return w.KillReward;
			}
		}

		foreach (GrenadeData g in WeaponDb.Grenades)
		{
			if (g.Id == weaponId)
			{
				return g.KillReward;
			}
		}

		return 0;
	}

	public RoundPayout PayRound(
		IReadOnlyList<PlayerSlot> players,
		TeamId winner,
		RoundEndReason reason,
		TeamId attackers,
		bool bombWasPlanted)
	{
		TeamId loser = TeamIdUtil.Other(winner);

		int winAmount = reason switch
		{
			RoundEndReason.BombExploded => EconomyConfig.WinBombExploded,
			RoundEndReason.BombDefused => EconomyConfig.WinBombDefused,
			RoundEndReason.TimeExpired => EconomyConfig.WinTimeExpired,
			_ => EconomyConfig.WinElimination
		};

		int lossAmount = NextLossBonus(loser);
		int plantBonus = bombWasPlanted && loser == attackers ? EconomyConfig.PlantTeamBonus : 0;

		foreach (PlayerSlot p in players)
		{
			if (p.Team == winner)
			{
				AddMoney(p, winAmount);
				continue;
			}

			int amount = lossAmount;
			bool timeoutSurvivor = reason == RoundEndReason.TimeExpired
				&& EconomyConfig.SurvivingAttackersNoBonusOnTimeout
				&& p.Team == attackers
				&& p.Alive;

			if (timeoutSurvivor)
			{
				amount = 0;
			}

			AddMoney(p, amount + plantBonus);
		}

		_lossStreak[(int)winner] = Mathf.Max(0, _lossStreak[(int)winner] - 1);
		_lossStreak[(int)loser] = Mathf.Min(_lossStreak[(int)loser] + 1, EconomyConfig.LossBonus.Length - 1);

		return new RoundPayout
		{
			Winner = winner,
			Reason = reason,
			WinAmount = winAmount,
			LossAmount = lossAmount,
			PlantBonus = plantBonus
		};
	}
}
