using Godot;

/// <summary>
/// O lobo de fogo (o Barut Darkness; Jhon, 11/12) no <see cref="WolfFx"/>: o gesto é o do lobo de gelo
/// (UpdateIce), e cada efeito dele escolhe aqui o do elemento — <see cref="FireFx"/> para o fogo,
/// <see cref="IceFx"/> para o gelo. E os braços em chamas (<see cref="FireArms"/>), que o lobo de fogo tem
/// sempre: baixos sem a bola, acesos com ela.
/// </summary>
public partial class WolfFx
{
	/// <summary>O som da bola se formando, do uivo e do fim do uivo do lobo de fogo.</summary>
	[Export] public string FireChargeSound = "fogo_carga";
	[Export] public string FireHowlSound = "fogo_uivo";
	[Export] public string FireHowlEndSound = "fogo_uivo_fim";

	/// <summary>A força das labaredas dos braços: sem a bola, com ela guardada, e na mira e na ultimate —
	/// ali elas baixam: o fogo vai para a bola entre as mãos. Com as duas patas juntas e as labaredas
	/// maiores, a bola armada sumia numa massa de fogo que tapava o tronco, e a de gelo é uma bola limpa
	/// com dois anéis (11/12, nas fotos dos dois lobos lado a lado).</summary>
	[Export] public float FireArmsIdle = 0.38f;
	[Export] public float FireArmsCharged = 1f;
	[Export] public float FireArmsAiming = 0.5f;

	/// <summary>
	/// Quanto a lava dos braços do lobo de fogo acende com a bola guardada (neon_level, lobo.gdshaderinc),
	/// no lugar do <see cref="IceChargedGlow"/> do gelo. Um pouco abaixo dele: a lava é mais clara que os
	/// veios de gelo. Depende da textura de emissão — com a do primeiro lobo de fogo, que cobria o antebraço
	/// inteiro, era 0,035, e 2,4 fazia do braço uma mancha branca; a de agora (12/12) são só as rachaduras.
	/// Com a malha do próprio modelo de lava (12/12, à tarde) 1,6 estourava as rachaduras em branco: a 1,0
	/// elas ficam laranja. Sem a bola a lava apaga e escurece, como os braços de gelo.
	/// </summary>
	[Export] public float FireChargedGlow = 1.0f;

	private float PowerChargedGlow => FireWolf ? FireChargedGlow : IceChargedGlow;

	private FireArms _fireArms;
	private float _fireLevel;

	private bool FireWolf => _weapon.FirePower;

	private Node3D PowerBall(Vector3 from, Vector3 to, float flight) => FireWolf
		? FireFx.Ball(_body.GetParent(), from, to, flight, IceFoe) : IceFx.Ball(_body.GetParent(), from, to, flight, IceFoe);

	private void PowerEndBall(Node3D ball, Vector3 at)
	{
		if (FireWolf) FireFx.EndBall(ball, at);
		else IceFx.EndBall(ball, at);
	}

	private Node3D PowerArea(Vector3 center, float windup) => FireWolf
		? FireFx.Area(_body.GetParent(), center, windup, foe: IceFoe) : IceFx.Area(_body.GetParent(), center, windup, foe: IceFoe);

	private void PowerCancelArea(Node3D area)
	{
		if (FireWolf) FireFx.CancelArea(area);
		else IceFx.CancelArea(area);
	}

	private Node3D PowerHowl(float feet) => FireWolf ? FireFx.Howl(_body, feet, IceFoe) : IceFx.Flurry(_body, feet, IceFoe);

	private void PowerSetHowl(bool roaring)
	{
		if (FireWolf) FireFx.SetHowl(_flurry, roaring, _iceHowl);
		else IceFx.SetFlurry(_flurry, roaring, _iceHowl);
	}

	private HowlFrostDisc PowerHowlGround(Vector3 ground) => FireWolf
		? FireFx.HowlGround(_body.GetParent(), ground, IceFoe) : IceFx.HowlFrost(_body.GetParent(), ground, IceFoe);

	private void PowerHowlBurst(Vector3 at)
	{
		if (FireWolf) FireFx.HowlBurst(_body.GetParent(), at, foe: IceFoe);
		else IceFx.SnowBurst(_body.GetParent(), at, foe: IceFoe);
	}

	private Node3D PowerOrb(Node world) => FireWolf ? FireFx.Orb(world, IceFoe) : IceFx.Orb(world, IceFoe);

	private void PowerAnimateOrb(float size)
	{
		float seconds = Time.GetTicksMsec() * 0.001f;
		if (FireWolf) FireFx.AnimateOrb(_iceOrb, size, seconds);
		else IceFx.AnimateOrb(_iceOrb, size, seconds);
	}

	private void PowerSlam(Vector3 hands, Vector3 forward, Vector3 ground)
	{
		if (FireWolf) FireFx.Slam(_body.GetParent(), hands, forward, ground, foe: IceFoe);
		else IceFx.Slam(_body.GetParent(), hands, forward, ground, foe: IceFoe);
	}

	private string PowerChargeSound => FireWolf ? FireChargeSound : IceChargeSound;

	private Color PowerSightColor => FireWolf ? FireFx.Core(false) : IceFx.Core;

	/// <summary>O som do uivo do lobo com poder (nulo: o elétrico de sempre).</summary>
	private string PowerHowlSound => FireWolf ? FireHowlSound : _weapon.IcePower ? IceHowlSound : null;
	private string PowerHowlEndSound => FireWolf ? FireHowlEndSound : _weapon.IcePower ? IceHowlEndSound : null;

	/// <summary>O corpo inteiro aceso no uivo de fogo (o <c>frost_glow</c> do lobo de gelo, em brasa): a força
	/// e a cor. Mais baixo que o do gelo: o laranja sobre o pelo preto aparece mais que o azul sobre o branco.</summary>
	[Export] public float FireHowlBodyGlow = 0.2f;
	[Export] public Color FireHowlBodyColor = new(1f, 0.34f, 0.06f);

	private float PowerHowlBodyGlow => FireWolf ? FireHowlBodyGlow : _weapon.IcePower ? IceHowlBodyGlow : 0f;

	/// <summary>
	/// A cor do brilho do corpo no uivo (<c>frost_color</c>, lobo.gdshaderinc), posta no material do lobo de
	/// fogo: o do gelo é azul, e o lobo de fogo uivava sem acender o corpo — o resto do uivo já era o do gelo
	/// em chamas (Jhon, 11/12: "praticamente os mesmos efeitos, porém de chamas"). O material é do modelo
	/// (todo lobo de fogo divide o mesmo), não do de outro lobo.
	/// </summary>
	private void TintHowlGlow()
	{
		foreach (MeshInstance3D mesh in _meshes)
		{
			if (!IsInstanceValid(mesh) || mesh.Mesh == null) continue;
			for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
				if (mesh.GetActiveMaterial(surface) is ShaderMaterial material)
					material.SetShaderParameter("frost_color", FireHowlBodyColor);
		}
	}

	/// <summary>Os braços em chamas: nascem com o esqueleto do lobo de fogo e acompanham a bola.</summary>
	private void UpdateFireArms(bool shown)
	{
		if (!FireWolf)
		{
			if (_fireArms != null && IsInstanceValid(_fireArms)) _fireArms.Shown = false;
			return;
		}
		if (_fireArms == null && _skeleton != null && IsInstanceValid(_skeleton))
		{
			_fireArms = FireArms.For(_skeleton, IceFoe);
			if (_fireArms != null) AddChild(_fireArms);
			TintHowlGlow();
		}
		if (_fireArms == null || !IsInstanceValid(_fireArms)) return;

		bool charged = _weapon.IceShotReady || _weapon.RemoteIceReady || _weapon.RemoteIceAim;
		bool hot = _weapon.IceAimBlend > 0.2f || _weapon.IceUltPosed;
		float want = !shown ? 0f : hot ? FireArmsAiming : charged ? FireArmsCharged : Mathf.Max(FireArmsIdle, FireArmsCharged * _iceHowl);
		float dt = (float)GetProcessDeltaTime();
		_fireLevel = Mathf.MoveToward(_fireLevel, want, dt / (want > _fireLevel ? 0.25f : 0.5f));
		_fireArms.Level = _fireLevel;
		_fireArms.Shown = shown;
	}
}
