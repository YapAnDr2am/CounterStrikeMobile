using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Economy;

// Настройки матча и экономики из data/economy.json. Значения по умолчанию совпадают с файлом.
public static class EconomyConfig
{
	public const string DataPath = "res://data/economy.json";

	public static bool Loaded { get; private set; }

	public static int HalfRounds { get; private set; } = 12;
	public static int WinRounds => HalfRounds + 1;
	public static float FreezeTime { get; private set; } = 15f;
	public static float RoundTime { get; private set; } = 115f;
	public static float RoundEndDelay { get; private set; } = 6f;
	public static float ExtraBuyTime { get; private set; } = 0f;

	public static float BombTimer { get; private set; } = 40f;
	public static float PlantTime { get; private set; } = 3.2f;
	public static float DefuseReach { get; private set; } = 1.8f;
	public static float PickupRadius { get; private set; } = 1.3f;
	public static float ExplosionRadius { get; private set; } = 35f;
	public static float ExplosionDamage { get; private set; } = 500f;

	public static int StartMoney { get; private set; } = 800;
	public static int MaxMoney { get; private set; } = 16000;

	public static int WinElimination { get; private set; } = 3250;
	public static int WinTimeExpired { get; private set; } = 3250;
	public static int WinBombExploded { get; private set; } = 3500;
	public static int WinBombDefused { get; private set; } = 3500;

	public static int[] LossBonus { get; private set; } = new[] { 1400, 1900, 2400, 2900, 3400 };

	public static int PlantTeamBonus { get; private set; } = 800;
	public static int PlanterBonus { get; private set; } = 300;
	public static int DefuserBonus { get; private set; } = 300;
	public static int TeamKillPenalty { get; private set; } = -300;
	public static bool SurvivingAttackersNoBonusOnTimeout { get; private set; } = true;

	public static bool OvertimeEnabled { get; private set; } = true;
	public static int OvertimeHalfRounds { get; private set; } = 3;
	public static int OvertimeWinRounds { get; private set; } = 4;
	public static int OvertimeStartMoney { get; private set; } = 10000;
	public static bool OvertimeResetMoneyEveryHalf { get; private set; } = true;

	public static string PistolT { get; private set; } = "pistol_fang";
	public static string PistolCT { get; private set; } = "pistol_guard";
	public static string KnifeId { get; private set; } = "knife_edge";

	public static string DefaultPistol(TeamSide side)
	{
		EnsureLoaded();
		return side == TeamSide.CT ? PistolCT : PistolT;
	}

	public static void EnsureLoaded()
	{
		if (!Loaded)
		{
			Reload();
		}
	}

	public static bool Reload()
	{
		Loaded = true;

		if (!Godot.FileAccess.FileExists(DataPath))
		{
			GD.PushWarning($"EconomyConfig: file not found: {DataPath}, using defaults");
			return false;
		}

		using var file = Godot.FileAccess.Open(DataPath, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			GD.PushWarning($"EconomyConfig: cannot open {DataPath}");
			return false;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PushWarning($"EconomyConfig: invalid JSON in {DataPath}");
			return false;
		}

		var root = parsed.AsGodotDictionary();

		var m = DataReader.D(root, "match");
		HalfRounds = Mathf.Max(1, DataReader.I(m, "halfRounds", HalfRounds));
		FreezeTime = Mathf.Max(0.1f, DataReader.F(m, "freezeTime", FreezeTime));
		RoundTime = Mathf.Max(1f, DataReader.F(m, "roundTime", RoundTime));
		RoundEndDelay = Mathf.Max(0.5f, DataReader.F(m, "roundEndDelay", RoundEndDelay));
		ExtraBuyTime = Mathf.Max(0f, DataReader.F(m, "extraBuyTime", ExtraBuyTime));

		var b = DataReader.D(root, "bomb");
		BombTimer = Mathf.Max(1f, DataReader.F(b, "timer", BombTimer));
		PlantTime = Mathf.Max(0.1f, DataReader.F(b, "plantTime", PlantTime));
		DefuseReach = Mathf.Max(0.5f, DataReader.F(b, "defuseReach", DefuseReach));
		PickupRadius = Mathf.Max(0.5f, DataReader.F(b, "pickupRadius", PickupRadius));
		ExplosionRadius = Mathf.Max(1f, DataReader.F(b, "explosionRadius", ExplosionRadius));
		ExplosionDamage = Mathf.Max(0f, DataReader.F(b, "explosionDamage", ExplosionDamage));

		var money = DataReader.D(root, "money");
		StartMoney = Mathf.Max(0, DataReader.I(money, "start", StartMoney));
		MaxMoney = Mathf.Max(StartMoney, DataReader.I(money, "max", MaxMoney));

		var win = DataReader.D(root, "roundWin");
		WinElimination = DataReader.I(win, "elimination", WinElimination);
		WinTimeExpired = DataReader.I(win, "timeExpired", WinTimeExpired);
		WinBombExploded = DataReader.I(win, "bombExploded", WinBombExploded);
		WinBombDefused = DataReader.I(win, "bombDefused", WinBombDefused);

		var loss = DataReader.A(root, "lossBonus");
		if (loss.Count > 0)
		{
			var table = new int[loss.Count];
			for (int i = 0; i < table.Length; i++)
			{
				table[i] = (int)System.Math.Round(loss[i].AsDouble());
			}

			LossBonus = table;
		}

		var bonus = DataReader.D(root, "bonuses");
		PlantTeamBonus = DataReader.I(bonus, "plantTeamOnLoss", PlantTeamBonus);
		PlanterBonus = DataReader.I(bonus, "planter", PlanterBonus);
		DefuserBonus = DataReader.I(bonus, "defuser", DefuserBonus);
		TeamKillPenalty = DataReader.I(bonus, "teamKillPenalty", TeamKillPenalty);
		SurvivingAttackersNoBonusOnTimeout = DataReader.B(
			bonus, "survivingAttackersGetNothingOnTimeout", SurvivingAttackersNoBonusOnTimeout);

		var ot = DataReader.D(root, "overtime");
		OvertimeEnabled = DataReader.B(ot, "enabled", OvertimeEnabled);
		OvertimeHalfRounds = Mathf.Max(1, DataReader.I(ot, "halfRounds", OvertimeHalfRounds));
		OvertimeWinRounds = Mathf.Max(1, DataReader.I(ot, "winRounds", OvertimeWinRounds));
		OvertimeStartMoney = Mathf.Clamp(DataReader.I(ot, "startMoney", OvertimeStartMoney), 0, MaxMoney);
		OvertimeResetMoneyEveryHalf = DataReader.B(ot, "resetMoneyEveryHalf", OvertimeResetMoneyEveryHalf);

		var def = DataReader.D(root, "defaults");
		PistolT = DataReader.S(def, "pistolT", PistolT);
		PistolCT = DataReader.S(def, "pistolCT", PistolCT);
		KnifeId = DataReader.S(def, "knife", KnifeId);

		return true;
	}
}
