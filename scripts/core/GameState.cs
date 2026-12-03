using Godot;

namespace Tactical5v5.Core;

public enum MatchPhase
{
	Warmup,
	Freeze,
	Live,
	RoundEnd,
	MatchEnd
}

public partial class GameState : Node
{
	public const string Version = "0.1.0";

	public MatchPhase Phase { get; private set; } = MatchPhase.Warmup;

	[Signal]
	public delegate void PhaseChangedEventHandler(int newPhase);

	public void SetPhase(MatchPhase phase)
	{
		if (Phase == phase)
		{
			return;
		}

		Phase = phase;
		EmitSignal(SignalName.PhaseChanged, (int)phase);
	}
}
