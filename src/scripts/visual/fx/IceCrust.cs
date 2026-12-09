using Godot;
using System.Collections.Generic;

/// <summary>
/// A crosta de gelo em quem foi pego (Jhon, 07/12: "os inimigos congelados
/// devem ter uma crosta de gelo formada ao seu redor até ficarem normais"):
/// o shader <c>assets/efeitos/gelo_crosta.gdshader</c> por cima de cada malha
/// de pele do corpo. Ela cresce cristal por cristal ao pegar, fica — fina em
/// quem está lento, grossa e quase opaca em quem está parado de vez — e
/// derrete do mesmo jeito quando o tempo acaba. Em quem joga, a geada toma as
/// bordas da tela pelo mesmo tempo (<c>gelo_tela.gdshader</c>): é como ele
/// sabe que foi pego.
/// </summary>
public partial class IceCrust : Node
{
	public const string NodeName = "CrostaDeGelo";

	/// <summary>Quanto leva para a crosta fechar e para derreter (s).</summary>
	public const float GrowTime = 0.35f, MeltTime = 0.6f;

	private double _left, _age;
	private bool _frozen;
	/// <summary>O gelo é de um inimigo de quem joga aqui: a crosta sai avermelhada.</summary>
	private bool _foe;
	private ShaderMaterial _material, _frost;
	private readonly List<GeometryInstance3D> _dressed = new();
	private CanvasLayer _veil;

	/// <summary>Põe (ou estende) a crosta em <paramref name="body"/>.</summary>
	public static void On(Node3D body, float seconds, bool frozen, bool foe = false)
	{
		if (DisplayServer.GetName() == "headless" || body == null || !IsInstanceValid(body) || !body.IsInsideTree()) return;
		IceCrust crust = body.GetNodeOrNull<IceCrust>(NodeName);
		if (crust == null)
		{
			crust = new IceCrust { Name = NodeName, _foe = foe };
			body.AddChild(crust);
			// O instante em que o gelo pega: as lascas saltam do chão nos pés
			// dele, e ele treme de frio.
			IceFx.Caught(body, frozen, seconds, foe);
			foreach (Node child in body.GetChildren())
				if (child is CombatantAudio voice) voice.Shiver();
		}
		crust.Extend(seconds, frozen);
	}

	private void Extend(float seconds, bool frozen)
	{
		_left = System.Math.Max(_left, seconds);
		_frozen |= frozen;
		_material ??= IceFx.MaterialFor(_foe, "gelo_crosta", ("cobertura", 0f));
		_material.SetShaderParameter("parado", _frozen ? 1f : 0f);
		Dress();
		_frost?.SetShaderParameter("alcance", _frozen ? 0.2f : 0.09f);
	}

	/// <summary>Veste as malhas de pele do corpo (as duas formas: o humano e o
	/// lobo são modelos diferentes). Só as que têm esqueleto: os discos dos
	/// olhos, os rastros e a arma na mão não são corpo. A crosta entra pela
	/// <see cref="BodyOverlay"/>, junto da borda do time e do brilho do lobo
	/// que o corpo já tenha — antes ela só entrava em malha sem nada por cima,
	/// e em jogo todo corpo tem a borda: não aparecia em ninguém (Jhon, 08/12:
	/// "os inimigos precisam ficar com aparência de congelados, azulados...
	/// isso não está acontecendo").</summary>
	private void Dress()
	{
		if (GetParent() is not Node3D body) return;
		foreach (Node node in body.FindChildren("*", "MeshInstance3D", true, false))
			if (node is MeshInstance3D { Mesh: not null, Skin: not null } mesh && !_dressed.Contains(mesh) && !BodyOverlay.Foreign(mesh))
			{
				BodyOverlay.SetIce(mesh, _material);
				_dressed.Add(mesh);
			}

		if (_veil == null && body is Player { Driven: false } player && player.IsMultiplayerAuthority() && player == Groups.LocalPlayer(GetTree()))
		{
			_frost = IceFx.MaterialFor(_foe, "gelo_tela", ("alcance", _frozen ? 0.2f : 0.09f), ("forca", 0f));
			_veil = new CanvasLayer { Layer = 4, Name = "GeadaNaTela" };
			var tint = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = _frost };
			tint.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			_veil.AddChild(tint);
			AddChild(_veil);
			if (Sfx.Has("gelo_pego")) Sfx.Local("gelo_pego");
		}
	}

	public override void _Process(double delta)
	{
		_left -= delta;
		_age += delta;
		if (_left <= 0)
		{
			QueueFree();
			return;
		}

		float cover = Mathf.Min(Mathf.Clamp((float)_age / GrowTime, 0f, 1f), Mathf.Clamp((float)_left / MeltTime, 0f, 1f));
		_material?.SetShaderParameter("cobertura", cover);
		_frost?.SetShaderParameter("forca", cover);
	}

	public override void _ExitTree()
	{
		foreach (GeometryInstance3D mesh in _dressed)
			if (IsInstanceValid(mesh) && BodyOverlay.Ice(mesh) == _material) BodyOverlay.SetIce(mesh, null);
		_dressed.Clear();
		BodyOverlay.Forget(_material);
	}
}
