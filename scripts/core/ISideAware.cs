namespace Tactical5v5.Core;

// Участник матча, которому нужно знать свою сторону (цвет рукавов и формы).
public interface ISideAware
{
	void SetSide(TeamSide side);
}
