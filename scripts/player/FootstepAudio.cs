using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Player;

// Шаги, прыжок и приземление. Громкость ограничена радиусом слышимости, события уходят в SoundBus.
public partial class FootstepAudio : Node3D
{
	// Расстояние между шагами при беге, м.
	public const float StrideMeters = 1.9f;
	// Радиус слышимости бега, м. Ходьба (шифт) и присед бесшумны.
	public const float RunRadius = 28f;
	public const float JumpRadius = 16f;

	private AudioStreamPlayer3D _player;
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
	private float _distance;
	private int _variant;

	public override void _Ready()
	{
		_rng.Randomize();
		_player = new AudioStreamPlayer3D
		{
			UnitSize = 8f,
			AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
		};
		AddChild(_player);
	}

	// noisy — игрок на земле и бежит быстрее скорости медленного шага.
	public void Tick(float dt, float speed, bool noisy)
	{
		if (!noisy)
		{
			_distance = StrideMeters * 0.6f;
			return;
		}

		_distance += speed * dt;
		if (_distance >= StrideMeters)
		{
			_distance -= StrideMeters;
			_variant++;
			Play(ProceduralSfx.Footstep(_variant), RunRadius, -6f, SoundKind.Footstep);
		}
	}

	public void Jumped()
	{
		_variant++;
		Play(ProceduralSfx.Footstep(_variant), JumpRadius, -9f, SoundKind.Jump);
	}

	public void Landed(float impactSpeed)
	{
		float k = Mathf.Clamp((impactSpeed - 3f) / 8f, 0f, 1f);
		Play(ProceduralSfx.Landing(), Mathf.Lerp(14f, 30f, k), -4f, SoundKind.Landing);
	}

	private void Play(AudioStreamWav stream, float radius, float volumeDb, SoundKind kind)
	{
		if (_player == null)
		{
			return;
		}

		_player.Stream = stream;
		_player.MaxDistance = radius;
		_player.VolumeDb = volumeDb;
		_player.PitchScale = _rng.RandfRange(0.92f, 1.08f);
		_player.Play();

		SoundBus.Emit(GlobalPosition, radius, kind, GetParent());
	}
}
