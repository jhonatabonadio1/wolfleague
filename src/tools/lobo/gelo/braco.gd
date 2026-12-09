extends Node3D
# Maquete dos braços do lobo de gelo (IceAimPose.cs): a mesma conta, no mesmo esqueleto, com a medida da torção.
# MODO=ult (P, S, AR) ou MODO=mira (LANCE, BASE). VELHO=1 usa a conta e os números de antes de 08/12 (para comparar).
# ANIM=Walk_Left T=0.2 põe o clipe por baixo (lobo_anim.glb).
# VARRE=1 mede a torção ao longo do gesto, sem desenhar. K="nome=x,y,z;nome=v" troca números.
var sk: Skeleton3D
var b := {}
var anim_cena: Node3D
var anim_sk: Skeleton3D
var anim_ap: AnimationPlayer
var pior := 0.0
var pede := {}

func mat(nome: String, p: Dictionary = {}) -> ShaderMaterial:
	var m := ShaderMaterial.new(); m.shader = load("res://src/assets/efeitos/" + nome + ".gdshader")
	for k in p: m.set_shader_parameter(k, p[k])
	return m

func forma(mesh: Mesh, m: Material, pai: Node3D) -> MeshInstance3D:
	var i := MeshInstance3D.new(); i.mesh = mesh; i.material_override = m; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	pai.add_child(i); return i

func arco(de: Vector3, para: Vector3) -> Quaternion:
	if de.dot(para) > -0.9999: return Quaternion(de, para)
	return Quaternion(de.cross(Vector3.UP if abs(de.y) < 0.9 else Vector3.RIGHT).normalized(), PI)

func torcao(q: Quaternion, eixo: Vector3) -> Quaternion:
	var p := eixo * Vector3(q.x, q.y, q.z).dot(eixo)
	var t := Quaternion(p.x, p.y, p.z, q.w)
	return t.normalized() if t.length_squared() > 1e-8 else Quaternion.IDENTITY

# o ângulo (com sinal, de -180° a 180°) da parte do giro que é torção em torno do eixo
func ang(q: Quaternion, eixo: Vector3) -> float:
	return wrapf(2.0 * atan2(Vector3(q.x, q.y, q.z).dot(eixo), q.w), -PI, PI)

func poe(osso: int, base: Basis, mistura: float) -> void:
	var pose := sk.get_bone_global_pose(osso); var rest := sk.get_bone_global_rest(osso)
	pose.basis = Basis(pose.basis.get_rotation_quaternion().slerp(base.get_rotation_quaternion(), mistura)).scaled(rest.basis.get_scale())
	sk.set_bone_global_pose(osso, pose)

func gira(osso: int, eixo: Vector3, angulo: float, mistura: float) -> void:
	var pose := sk.get_bone_global_pose(osso)
	poe(osso, Basis(Quaternion(eixo, angulo)) * pose.basis.orthonormalized(), mistura)

func sstep(a: float, b_: float, x: float) -> float:
	var t: float = clamp((x - a) / (b_ - a), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)

func poe_rep(osso: int, q: Quaternion, mistura: float) -> void:
	poe(osso, Basis(q) * sk.get_bone_global_rest(osso).basis, mistura)

# ---------------------------------------------------------------- os números
var K := {
	"m_curva0": 22.0, "m_curva1": 30.0, "m_desce0": 0.13, "m_desce1": 0.15, "m_quadril": 0.3, "m_abre_e": 0.12, "m_abre_d": 0.17, "m_atras": 0.2, "m_cab_giro": 0.15, "m_cab_curva": 0.25,
	# ultimate: braço (direita g=-1, esquerda g=1); vetores em (para fora, cima, frente)
	"u_d_rec": Vector3(-0.5, 0.8, 0.2), "u_d_sobe": Vector3(-1, 0.3, 0), "u_d_alto": Vector3(0.15, 0.95, 0.1), "u_d_meio": Vector3(0.1, 0, 1), "u_d_chao": Vector3(0.25, -0.80, 0.55),
	"u_p_rec": Vector3(0, -0.6, -0.8), "u_p_sobe": Vector3(0, -1, 0.4), "u_p_alto": Vector3(0.2, 0.1, 0.95), "u_p_meio": Vector3(0, -1, 0.2), "u_p_chao": Vector3(0, -0.5, -0.7),
	"u_o_rec": Vector3(1, -0.4, -0.3), "u_o_alto": Vector3(1, 0, 0.2), "u_o_chao": Vector3(1, 0.4, -0.5),
	"ra_x": 0.10, "ra_y": 0.42, "ra_z": 0.45, "al_x": 0.30, "al_y": 0.78, "al_z": 0.18, "arco": 0.25, "ch_x": 0.45, "ch_y": 1.5, "ch_z": 1.0, "or_y": 1.25, "or_z": 0.2, "arco_s": 0.35,
	# mira: em (lado = esquerda, cima, frente)
	"m_dc0": Vector3(0.55, -0.18, 0.72), "m_db0": Vector3(-0.55, 0.18, 0.72), "m_dc1": Vector3(0, 0.97, 0.22), "m_db1": Vector3(0, -0.97, 0.22),
	"m_pc0": Vector3(0, -1, 0), "m_pb0": Vector3(-0.85, 0.45, -0.25), "m_pc1": Vector3(0, 0, 1), "m_pb1": Vector3(0, 0, 1),
	"m_oc": Vector3(-0.9, 0.3, -0.3), "m_ob": Vector3(0.8, -0.5, -0.2), "m_oc1": Vector3(-0.6, -0.8, -0.2), "m_ob1": Vector3(0.6, -0.8, -0.2),
	# o braço novo
	"livre": 50.0, "lim": 85.0, "ante": 0.5, "w1": 1.0, "ombro_max": 60.0,
}

var K_VELHO := {
	"m_curva0": 8.0, "m_curva1": 14.0, "m_desce0": 0.05, "m_desce1": 0.07, "m_quadril": 0.0, "m_abre_e": 0.07, "m_abre_d": 0.10, "m_atras": 0.12, "m_cab_giro": 0.15, "m_cab_curva": 0.25,
	# ultimate: braço (direita g=-1, esquerda g=1); vetores em (para fora, cima, frente)
	"u_d_rec": Vector3(-0.5, 0.8, 0.2), "u_d_alto": Vector3(0.12, 0.95, 0.1), "u_d_chao": Vector3(0.25, -0.80, 0.55),
	"u_p_rec": Vector3(0, 0, -1), "u_p_alto": Vector3(-0.8, 0, 0.6), "u_p_chao": Vector3(0, -0.5, -0.7),
	"u_o_rec": Vector3(1, -0.4, -0.3), "u_o_alto": Vector3(1, 0, 0.2), "u_o_chao": Vector3(1, 0.4, -0.5),
	"u_d_meio": Vector3.ZERO, "u_p_meio": Vector3.ZERO, "u_d_sobe": Vector3.ZERO, "u_p_sobe": Vector3.ZERO,
	"ra_x": 0.10, "ra_y": 0.42, "ra_z": 0.45, "al_x": 0.30, "al_y": 0.78, "al_z": 0.18, "arco": 0.25, "ch_x": 0.45, "ch_y": 1.5, "ch_z": 1.0, "or_y": 1.25, "or_z": 0.2, "arco_s": 0.0,
	# mira: em (lado = esquerda, cima, frente)
	"m_dc0": Vector3(0.55, -0.18, 0.72), "m_db0": Vector3(-0.55, 0.18, 0.72), "m_dc1": Vector3(0, 0.97, 0.22), "m_db1": Vector3(0, -0.97, 0.22),
	"m_pc0": Vector3(0, -1, 0), "m_pb0": Vector3(0, 1, 0), "m_pc1": Vector3(0, 0, 1), "m_pb1": Vector3(0, 0, 1),
	"m_oc": Vector3(-0.9, 0.3, -0.3), "m_ob": Vector3(0.8, -0.5, -0.2),
	# o braço novo
	"livre": 50.0, "lim": 85.0, "ante": 0.5, "w1": 1.0, "ombro_max": 60.0,
}

func kf(n: String) -> float: return float(K[n])
func kv(n: String, lado: Vector3, cima: Vector3, frente: Vector3, g: float = 1.0) -> Vector3:
	var v: Vector3 = K[n]
	return lado * g * v.x + cima * v.y + frente * v.z

# ---------------------------------------------------------------- o braço de antes
func braco_velho(lado_nome: String, punho: Vector3, polo: Vector3, dedos: Vector3, palma: Vector3, lado: Vector3, mistura: float) -> void:
	var o1: int = b[lado_nome + "Arm"]; var o2: int = b[lado_nome + "ForeArm"]; var o3: int = b[lado_nome + "Hand"]
	var r1 := sk.get_bone_global_rest(o1); var r2 := sk.get_bone_global_rest(o2); var r3 := sk.get_bone_global_rest(o3)
	var l1 := (r2.origin - r1.origin).length(); var l2 := (r3.origin - r2.origin).length()
	var s := sk.get_bone_global_pose(o1).origin
	var v := punho - s; var d: float = clamp(v.length(), abs(l1 - l2) + 0.001, (l1 + l2) * 0.999); var dir := v.normalized()
	var a := (l1 * l1 - l2 * l2 + d * d) / (2.0 * d); var h := sqrt(max(l1 * l1 - a * a, 0.0))
	var fora := (polo - dir * polo.dot(dir)).normalized()
	var cotovelo := s + dir * a + fora * h
	var alvo := s + dir * d
	var f0 := (r3.origin - r2.origin).normalized(); var n0 := -(f0.cross(lado)).normalized()
	var fr := (f0 * 0.79 + f0.cross(n0) * (0.61 if lado_nome == "Right" else -0.61)).normalized()
	var A := Basis(fr, n0, fr.cross(n0)); var F := dedos.normalized(); var N := (palma - F * palma.dot(F)).normalized(); var B := Basis(F, N, F.cross(N))
	var mao := Quaternion((B * A.transposed()).orthonormalized())
	var q1 := arco((r2.origin - r1.origin).normalized(), (cotovelo - s).normalized())
	var q2 := arco(f0, (alvo - cotovelo).normalized())
	var eixo2 := (alvo - cotovelo).normalized()
	q2 = Quaternion.IDENTITY.slerp(torcao(mao * q2.inverse(), eixo2), 0.6) * q2
	poe(o1, Basis(q1) * r1.basis, mistura)
	poe(o2, Basis(q2) * r2.basis, mistura)
	poe(o3, Basis(mao) * r3.basis, mistura)

# ---------------------------------------------------------------- o braço novo
# A torção que a mão pode pedir ao antebraço: livre até "livre", encosta em "lim", e some perto de 180°
# (pedido impossível: de um lado ou do outro daria um salto; ali a mão desiste de torcer).
func teto(tau: float) -> float:
	var a := deg_to_rad(kf("livre")); var L := deg_to_rad(kf("lim")); var x: float = abs(tau)
	var y: float = x if x <= a else a + (L - a) * tanh((x - a) / (L - a))
	y *= 1.0 - sstep(deg_to_rad(140.0), PI, x)
	return sign(tau) * y

func braco_novo(lado_nome: String, punho: Vector3, polo: Vector3, dedos: Vector3, palma: Vector3, lado: Vector3, mistura: float) -> void:
	var o1: int = b[lado_nome + "Arm"]; var o2: int = b[lado_nome + "ForeArm"]; var o3: int = b[lado_nome + "Hand"]
	var r1 := sk.get_bone_global_rest(o1); var r2 := sk.get_bone_global_rest(o2); var r3 := sk.get_bone_global_rest(o3)
	var l1 := (r2.origin - r1.origin).length(); var l2 := (r3.origin - r2.origin).length()
	var s := sk.get_bone_global_pose(o1).origin
	var v := punho - s; var d: float = clamp(v.length(), abs(l1 - l2) + 0.001, (l1 + l2) * 0.999); var dir := v.normalized()
	var a := (l1 * l1 - l2 * l2 + d * d) / (2.0 * d); var h := sqrt(max(l1 * l1 - a * a, 0.0))
	var fora := (polo - dir * polo.dot(dir)).normalized()
	var cotovelo := s + dir * a + fora * h
	var alvo := s + dir * d
	var u0 := (r2.origin - r1.origin).normalized(); var f0 := (r3.origin - r2.origin).normalized()
	var u := (cotovelo - s).normalized(); var al := (alvo - cotovelo).normalized()
	# a mão pedida
	var n0 := -(f0.cross(lado)).normalized()
	var fr := (f0 * 0.79 + f0.cross(n0) * (0.61 if lado_nome == "Right" else -0.61)).normalized()
	var A := Basis(fr, n0, fr.cross(n0)); var F := dedos.normalized(); var N := (palma - F * palma.dot(F)).normalized(); var B := Basis(F, N, F.cross(N))
	var mao := Quaternion((B * A.transposed()).orthonormalized())
	# O braço sai do ombro como o ombro está, sem torcer em relação a ele, e o antebraço só dobra a partir do braço.
	var pai := sk.get_bone_parent(o1)
	var d0 := (sk.get_bone_global_pose(pai).basis.orthonormalized() * sk.get_bone_global_rest(pai).basis.orthonormalized().inverse()).get_rotation_quaternion()
	var qa := arco((d0 * u0).normalized(), u) * d0
	var q2 := arco((qa * f0).normalized(), al) * qa
	var tau := ang(mao * q2.inverse(), al)
	pede[lado_nome] = rad_to_deg(tau)
	if OS.get_environment("NAT") != "":
		var cima := Vector3.UP; var frente := lado.cross(cima).normalized(); var g := -1.0 if lado_nome == "Right" else 1.0
		var nf := q2 * fr; var nn := q2 * n0
		print("NAT ", lado_nome, " (fora,cima,frente) dedos ", snapped(nf.dot(lado) * g, 0.01), " ", snapped(nf.dot(cima), 0.01), " ", snapped(nf.dot(frente), 0.01), "  palma ", snapped(nn.dot(lado) * g, 0.01), " ", snapped(nn.dot(cima), 0.01), " ", snapped(nn.dot(frente), 0.01),
			" | pedido dedos ", snapped(F.dot(lado) * g, 0.01), " ", snapped(F.dot(cima), 0.01), " ", snapped(F.dot(frente), 0.01), "  palma ", snapped(N.dot(lado) * g, 0.01), " ", snapped(N.dot(cima), 0.01), " ", snapped(N.dot(frente), 0.01), " | antebraco ", snapped(al.dot(lado) * g, 0.01), " ", snapped(al.dot(cima), 0.01), " ", snapped(al.dot(frente), 0.01), " tau0 ", snapped(rad_to_deg(tau), 1))
	# A torção que a mão pede é repartida em três: o braço gira no ombro o quanto isso ajuda (com o braço dobrado
	# ajuda pouco), e o antebraço e o punho dividem o resto.
	var e := 0.02
	var qe := Quaternion(u, e) * qa
	var dt := wrapf(ang(mao * (arco((qe * f0).normalized(), al) * qe).inverse(), al) - tau, -PI, PI) / e
	var w1 := kf("w1"); var wf := 0.5
	var t1: float = clamp(-wf * teto(tau) * dt / (w1 + wf * dt * dt), -deg_to_rad(kf("ombro_max")), deg_to_rad(kf("ombro_max")))
	var q1 := Quaternion(u, t1) * qa
	q2 = arco((q1 * f0).normalized(), al) * q1
	tau = ang(mao * q2.inverse(), al)
	# o teto: o que passar, a mão cede (gira com o antebraço, em torno dele)
	var cabe := teto(tau)
	mao = Quaternion(al, cabe - tau) * mao
	q2 = Quaternion(al, cabe * kf("ante")) * q2
	poe(o1, Basis(q1) * r1.basis, mistura)
	poe(o2, Basis(q2) * r2.basis, mistura)
	poe(o3, Basis(mao) * r3.basis, mistura)

func braco(lado_nome: String, punho: Vector3, polo: Vector3, dedos: Vector3, palma: Vector3, lado: Vector3, mistura: float) -> void:
	if OS.get_environment("VELHO") == "": braco_novo(lado_nome, punho, polo, dedos, palma, lado, mistura)
	else: braco_velho(lado_nome, punho, polo, dedos, palma, lado, mistura)

func perna(nome: String, tornozelo: Vector3, polo: Vector3, guinada: float, cima: Vector3, mistura: float) -> void:
	var o1: int = b[nome + "UpLeg"]; var o2: int = b[nome + "Leg"]; var o3: int = b[nome + "Foot"]
	var r1 := sk.get_bone_global_rest(o1); var r2 := sk.get_bone_global_rest(o2); var r3 := sk.get_bone_global_rest(o3)
	var l1 := (r2.origin - r1.origin).length(); var l2 := (r3.origin - r2.origin).length()
	var s := sk.get_bone_global_pose(o1).origin
	var v := tornozelo - s; var d: float = clamp(v.length(), abs(l1 - l2) + 0.001, (l1 + l2) * 0.999); var dir := v.normalized()
	var a := (l1 * l1 - l2 * l2 + d * d) / (2.0 * d); var h := sqrt(max(l1 * l1 - a * a, 0.0))
	var fora := (polo - dir * polo.dot(dir)).normalized()
	var joelho := s + dir * a + fora * h
	var alvo := s + dir * d
	poe(o1, Basis(arco((r2.origin - r1.origin).normalized(), (joelho - s).normalized())) * r1.basis, mistura)
	poe(o2, Basis(arco((r3.origin - r2.origin).normalized(), (alvo - joelho).normalized())) * r2.basis, mistura)
	poe(o3, Basis(Quaternion(cima, guinada)) * r3.basis, mistura)

# ---------------------------------------------------------------- a medida
func _delta(osso: int) -> Quaternion:
	return (sk.get_bone_global_pose(osso).basis.orthonormalized() * sk.get_bone_global_rest(osso).basis.orthonormalized().inverse()).get_rotation_quaternion()

func medir(rotulo: String) -> void:
	var linha := rotulo
	for nome in ["Right", "Left"]:
		var o1: int = b[nome + "Arm"]; var o2: int = b[nome + "ForeArm"]; var o3: int = b[nome + "Hand"]
		var pai := sk.get_bone_parent(o1)
		var r1 := sk.get_bone_global_rest(o1); var r2 := sk.get_bone_global_rest(o2); var r3 := sk.get_bone_global_rest(o3)
		var u0 := (r2.origin - r1.origin).normalized(); var f0 := (r3.origin - r2.origin).normalized()
		var d0 := _delta(pai); var d1 := _delta(o1); var d2 := _delta(o2); var d3 := _delta(o3)
		var t := [rad_to_deg(ang(d0.inverse() * d1, u0)), rad_to_deg(ang(d1.inverse() * d2, f0)), rad_to_deg(ang(d2.inverse() * d3, f0))]
		var dob := rad_to_deg((d2.inverse() * d3).get_angle()); if dob > 180.0: dob = 360.0 - dob
		for x in t: pior = max(pior, abs(x))
		linha += "  %s pede %4d: ombro %4d cotovelo %4d punho %4d (mão dobra %3d)" % ["dir" if nome == "Right" else "esq", round(pede.get(nome, 0.0)), round(t[0]), round(t[1]), round(t[2]), round(dob)]
	print("TORCE ", linha)

# ---------------------------------------------------------------- o clipe por baixo (o delta de cada osso, do repouso do clipe para o deste lobo)
func anima(clipe: String, t: float) -> void:
	if anim_cena == null:
		anim_cena = load("res://lobo_anim.glb").instantiate(); add_child(anim_cena); anim_cena.visible = false
		anim_sk = anim_cena.find_children("*", "Skeleton3D", true, false)[0]
		anim_ap = anim_cena.find_children("*", "AnimationPlayer", true, false)[0]
	anim_ap.play(clipe); anim_ap.seek(t, true); anim_ap.pause()
	anim_sk.force_update_all_bone_transforms()
	var Ma := anim_sk.global_transform.basis.orthonormalized(); var Mg := sk.global_transform.basis.orthonormalized()
	var conv := Mg.inverse() * Ma
	for i in sk.get_bone_count():
		var j := anim_sk.find_bone(sk.get_bone_name(i))
		if j < 0: continue
		var da := anim_sk.get_bone_global_pose(j).basis.orthonormalized() * anim_sk.get_bone_global_rest(j).basis.orthonormalized().inverse()
		var dg := conv * da * conv.inverse()
		var pose := sk.get_bone_global_pose(i); var rest := sk.get_bone_global_rest(i)
		pose.basis = (dg * rest.basis.orthonormalized()).scaled(rest.basis.get_scale())
		if sk.get_bone_name(i).ends_with("Hips"):
			var ra := anim_sk.get_bone_global_rest(j).origin; var pa := anim_sk.get_bone_global_pose(j).origin
			var esc: float = rest.origin.length() / max(ra.length(), 0.001)
			pose.origin = rest.origin + conv * (pa - ra) * esc
		sk.set_bone_global_pose(i, pose)

# ---------------------------------------------------------------- a ultimate
func curva(a: Vector3, m: Vector3, c: Vector3, t: float) -> Vector3:
	if m == Vector3.ZERO: return a.lerp(c, t)
	return a.lerp(m, t).lerp(m.lerp(c, t), t)

func ult(mistura: float, p: float, s: float, ar: float) -> Vector3:
	var cima := Vector3.UP
	var lr := (sk.get_bone_global_rest(b["LeftArm"]).origin - sk.get_bone_global_rest(b["RightArm"]).origin).normalized()
	var frente := lr.cross(cima).normalized(); var lado := cima.cross(frente).normalized()
	var a := sstep(0.0, 0.12, p); var r := sstep(0.04, 0.62, p)
	var Lp := (sk.get_bone_global_rest(b["LeftLeg"]).origin - sk.get_bone_global_rest(b["LeftUpLeg"]).origin).length() + (sk.get_bone_global_rest(b["LeftFoot"]).origin - sk.get_bone_global_rest(b["LeftLeg"]).origin).length()
	var L := (sk.get_bone_global_rest(b["LeftForeArm"]).origin - sk.get_bone_global_rest(b["LeftArm"]).origin).length() + (sk.get_bone_global_rest(b["LeftHand"]).origin - sk.get_bone_global_rest(b["LeftForeArm"]).origin).length()
	var desce: float = lerp(lerp(lerp(0.0, 0.16, a), 0.02, r), 0.55, s)
	var avanca: float = lerp(lerp(0.0, -0.03, r), 0.06, s)
	var q := sk.get_bone_global_rest(b["Hips"])
	q.origin += -cima * Lp * desce + frente * Lp * avanca
	var incl: float = deg_to_rad(lerp(lerp(lerp(0.0, 26.0, a), -14.0, r), 100.0, s))
	var Rh := Quaternion(lado, incl * 0.25)
	q.basis = Basis(Rh) * q.basis
	var baixo := mistura * (1.0 - 0.92 * ar)
	sk.set_bone_global_pose(b["Hips"], sk.get_bone_global_pose(b["Hips"]).interpolate_with(q, baixo))
	var abre: float = lerp(lerp(0.10, 0.12, r), 0.3, s)
	var ae := sk.get_bone_global_rest(b["LeftFoot"]).origin; var ad := sk.get_bone_global_rest(b["RightFoot"]).origin
	perna("Left", ae + lado * Lp * abre + frente * Lp * 0.15 * s, frente + lado * 0.5, deg_to_rad(lerp(10.0, 16.0, s)), cima, baixo)
	perna("Right", ad - lado * Lp * abre - frente * Lp * 0.30 * s, frente - lado * 0.5, deg_to_rad(lerp(-10.0, -18.0, s)), cima, baixo)
	var R := Rh
	for nome in ["Spine", "Spine1", "Spine2"]:
		R = Quaternion(lado, incl * 0.25) * R
		poe_rep(b[nome], R, mistura)
	var cab: float = deg_to_rad(lerp(lerp(lerp(0.0, 22.0, a), -34.0, r), -28.0, s))
	if b.has("Neck"): poe_rep(b["Neck"], Quaternion(lado, lerp(incl, cab, 0.5)), mistura)
	poe_rep(b["Head"], Quaternion(lado, cab), mistura)
	var m := (sk.get_bone_global_pose(b["LeftArm"]).origin + sk.get_bone_global_pose(b["RightArm"]).origin) * 0.5
	var pivo := sk.get_bone_global_pose(b["Hips"]).origin
	var chao0 := pivo - cima * (pivo.dot(cima) - ae.dot(cima))
	var treme: float = sin(p * 140.0) * 0.012 * L * sstep(0.7, 0.95, p) * (1.0 - s)
	for par in [["Right", -1.0], ["Left", 1.0]]:
		var g: float = par[1]
		var rec: Vector3 = m - lado * g * L * kf("ra_x") - cima * L * (kf("ra_y") + (0.10 if g > 0 else 0.0)) + frente * L * kf("ra_z")
		var alto: Vector3 = m + lado * g * L * kf("al_x") + cima * L * kf("al_y") + frente * L * kf("al_z")
		var cravado: Vector3 = chao0 + cima * ae.dot(cima) * 0.5 + lado * g * L * kf("ch_x") + frente * L * kf("ch_z")
		var w: Vector3 = (rec.lerp(alto, r) + lado * g * L * kf("arco") * sin(r * PI) + cima * treme).lerp(cravado, s) + (frente * 0.8 + cima * 0.6) * L * kf("arco_s") * sin(s * PI)
		var dedos: Vector3 = curva(curva(kv("u_d_rec", lado, cima, frente, g).normalized(), kv("u_d_sobe", lado, cima, frente, g), kv("u_d_alto", lado, cima, frente, g).normalized(), r), kv("u_d_meio", lado, cima, frente, g), kv("u_d_chao", lado, cima, frente, g).normalized(), s)
		var palma: Vector3 = curva(curva(kv("u_p_rec", lado, cima, frente, g), kv("u_p_sobe", lado, cima, frente, g), kv("u_p_alto", lado, cima, frente, g), r), kv("u_p_meio", lado, cima, frente, g), kv("u_p_chao", lado, cima, frente, g), s)
		var polo: Vector3 = kv("u_o_rec", lado, cima, frente, g).lerp(kv("u_o_alto", lado, cima, frente, g), r).lerp(kv("u_o_chao", lado, cima, frente, g), s)
		braco(par[0], w, polo, dedos, palma, lado, mistura)
	var topo: Vector3 = m + cima * L * kf("or_y") + frente * L * kf("or_z")
	return (m - cima * L * 0.36 + frente * L * 0.75).lerp(topo, r).lerp(chao0 - cima * ae.dot(cima) * 0.2 + frente * L * 1.2, s)

# ---------------------------------------------------------------- a mira (o hadouken)
func perna_base(nome: String, tornozelo: Vector3, polo: Vector3, pe: Basis, mistura: float) -> void:
	var o1: int = b[nome + "UpLeg"]; var o2: int = b[nome + "Leg"]; var o3: int = b[nome + "Foot"]
	var r1 := sk.get_bone_global_rest(o1); var r2 := sk.get_bone_global_rest(o2)
	var r3 := sk.get_bone_global_rest(o3)
	var l1 := (r2.origin - r1.origin).length(); var l2 := (r3.origin - r2.origin).length()
	var s := sk.get_bone_global_pose(o1).origin
	var v := tornozelo - s; var d: float = clamp(v.length(), abs(l1 - l2) + 0.001, (l1 + l2) * 0.999); var dir := v.normalized()
	var a := (l1 * l1 - l2 * l2 + d * d) / (2.0 * d); var h := sqrt(max(l1 * l1 - a * a, 0.0))
	var fora := (polo - dir * polo.dot(dir)).normalized()
	var joelho := s + dir * a + fora * h
	var alvo := s + dir * d
	poe(o1, Basis(arco((r2.origin - r1.origin).normalized(), (joelho - s).normalized())) * r1.basis, mistura)
	poe(o2, Basis(arco((r3.origin - r2.origin).normalized(), (alvo - joelho).normalized())) * r2.basis, mistura)
	poe(o3, pe, mistura)

func mira(mistura: float, lance: float, base: float) -> Vector3:
	var cima := (sk.get_bone_global_rest(b["Head"]).origin - sk.get_bone_global_rest(b["Hips"]).origin).normalized()
	var lr := (sk.get_bone_global_rest(b["LeftArm"]).origin - sk.get_bone_global_rest(b["RightArm"]).origin).normalized()
	var frente := lr.cross(cima).normalized(); var lado := cima.cross(frente).normalized()
	var u := lance * lance * (3.0 - 2.0 * lance)
	var pe := mistura * base
	var Lp := (sk.get_bone_global_rest(b["LeftLeg"]).origin - sk.get_bone_global_rest(b["LeftUpLeg"]).origin).length() + (sk.get_bone_global_rest(b["LeftFoot"]).origin - sk.get_bone_global_rest(b["LeftLeg"]).origin).length()
	var velho := OS.get_environment("VELHO") != ""
	var curva_: float = deg_to_rad(lerp(kf("m_curva0"), kf("m_curva1"), u)) * mistura
	var giro: float = lerp(deg_to_rad(-24.0), deg_to_rad(6.0), u) * mistura
	if velho:
		if pe > 0.001:
			var q := sk.get_bone_global_pose(b["Hips"])
			q.origin += (-cima * Lp * lerp(0.05, 0.07, u) + frente * Lp * lerp(-0.02, 0.12, u)) * pe
			sk.set_bone_global_pose(b["Hips"], q)
			var ae := sk.get_bone_global_rest(b["LeftFoot"]).origin; var ad := sk.get_bone_global_rest(b["RightFoot"]).origin
			var pe_e: Vector3 = ae + lado * Lp * lerp(0.07, 0.05, u) + frente * Lp * lerp(0.10, 0.30, u) + cima * Lp * 0.04 * sin(u * PI)
			var pe_d: Vector3 = ad - lado * Lp * lerp(0.10, 0.08, u) - frente * Lp * lerp(0.12, 0.20, u)
			perna("Left", pe_e, frente + lado * 0.35, lerp(deg_to_rad(8.0), deg_to_rad(2.0), u), cima, pe)
			perna("Right", pe_d, frente * 0.9 - lado * 0.5, lerp(deg_to_rad(-22.0), deg_to_rad(-25.0), u), cima, pe)
		gira(b["Spine"], lado, curva_ * 0.4, 1.0); gira(b["Spine1"], lado, curva_ * 0.3, 1.0); gira(b["Spine2"], lado, curva_ * 0.3, 1.0)
		gira(b["Head"], lado, -curva_ * 0.8, 1.0)
		gira(b["Spine1"], cima, giro * 0.5, 1.0); gira(b["Spine2"], cima, giro * 0.5, 1.0); gira(b["Head"], cima, -giro * 0.85, 1.0)
	else:
		# A base vale parado e andando: o quadril desce sempre (a cabeça não sobe quando o lobo dá o passo), e as
		# pernas vão por alcance ao pé — o da base, parado; o do clipe, andando.
		var pe_e0 := sk.get_bone_global_pose(b["LeftFoot"]); var pe_d0 := sk.get_bone_global_pose(b["RightFoot"])
		var q := sk.get_bone_global_pose(b["Hips"])
		var desce: float = lerp(kf("m_desce0"), kf("m_desce1"), u)
		var alt0 := sk.get_bone_global_rest(b["Hips"]).origin.dot(cima)
		q.origin += cima * ((alt0 - Lp * desce) - q.origin.dot(cima)) * mistura + frente * Lp * lerp(-0.02, 0.12, u) * pe
		# o quadril inclina com a coluna (um pouco): a curva começa na base
		q.basis = Basis(Quaternion(lado, curva_ * kf("m_quadril"))) * q.basis
		sk.set_bone_global_pose(b["Hips"], q)
		var ae := sk.get_bone_global_rest(b["LeftFoot"]).origin; var ad := sk.get_bone_global_rest(b["RightFoot"]).origin
		var pe_e: Vector3 = ae + lado * Lp * lerp(kf("m_abre_e"), kf("m_abre_e") - 0.02, u) + frente * Lp * lerp(0.10, 0.30, u) + cima * Lp * 0.04 * sin(u * PI)
		var pe_d: Vector3 = ad - lado * Lp * lerp(kf("m_abre_d"), kf("m_abre_d") - 0.02, u) - frente * Lp * lerp(kf("m_atras"), kf("m_atras") + 0.08, u)
		var re := sk.get_bone_global_rest(b["LeftFoot"]).basis; var rd := sk.get_bone_global_rest(b["RightFoot"]).basis
		var chato_e := Basis(Quaternion(cima, lerp(deg_to_rad(8.0), deg_to_rad(2.0), u))) * re
		var chato_d := Basis(Quaternion(cima, lerp(deg_to_rad(-22.0), deg_to_rad(-25.0), u))) * rd
		perna_base("Left", pe_e0.origin.lerp(pe_e, pe), (frente + lado * 0.35).lerp(frente + lado * 0.35, pe), Basis(pe_e0.basis.get_rotation_quaternion().slerp(chato_e.get_rotation_quaternion(), pe)).scaled(re.get_scale()), mistura)
		perna_base("Right", pe_d0.origin.lerp(pe_d, pe), frente * 0.9 - lado * 0.5 * pe, Basis(pe_d0.basis.get_rotation_quaternion().slerp(chato_d.get_rotation_quaternion(), pe)).scaled(rd.get_scale()), mistura)
		# a coluna sai do repouso (não do clipe): o tronco fica o mesmo parado ou andando; o primeiro osso só vai até uma parte
		var parte := env("COLUNA", 0.5)
		var qh := Quaternion(lado, curva_ * kf("m_quadril"))
		poe_rep(b["Spine"], Quaternion(lado, curva_ * 0.4) * qh, mistura * parte)
		poe_rep(b["Spine1"], Quaternion(cima, giro * 0.5) * Quaternion(lado, curva_ * 0.7) * qh, mistura)
		poe_rep(b["Spine2"], Quaternion(cima, giro) * Quaternion(lado, curva_) * qh, mistura)
		# a cabeça também sai do repouso, olhando o alvo: no clipe ela vem erguida para compensar a corcunda dele,
		# e em cima do tronco reto apontava para o céu ("a cabeça dele sobe estranhamente")
		var olha := Quaternion(cima, giro * kf("m_cab_giro")) * Quaternion(lado, curva_ * kf("m_cab_curva"))
		if b.has("Neck"): poe_rep(b["Neck"], Quaternion(cima, giro * 0.5) * Quaternion(lado, curva_ * 0.6) * qh, mistura)
		poe_rep(b["Head"], olha, mistura)
	var m := (sk.get_bone_global_pose(b["LeftArm"]).origin + sk.get_bone_global_pose(b["RightArm"]).origin) * 0.5
	var L := (sk.get_bone_global_rest(b["LeftForeArm"]).origin - sk.get_bone_global_rest(b["LeftArm"]).origin).length() + (sk.get_bone_global_rest(b["LeftHand"]).origin - sk.get_bone_global_rest(b["LeftForeArm"]).origin).length()
	var c0 := m - lado * L * 0.16 - cima * L * 0.54 + frente * L * 0.64
	var dc0 := kv("m_dc0", lado, cima, frente).normalized(); var db0 := kv("m_db0", lado, cima, frente).normalized()
	var pc0 := c0 + cima * L * 0.32 - dc0 * L * 0.31; var pb0 := c0 - cima * L * 0.32 - db0 * L * 0.31
	if K.has("m_wc0"): pc0 = c0 + kv("m_wc0", lado, cima, frente) * L
	if K.has("m_wb0"): pb0 = c0 + kv("m_wb0", lado, cima, frente) * L
	var w1 := m - cima * L * 0.12 + frente * L * 0.78
	var c1 := w1 + frente * L * 0.40
	var dc1 := kv("m_dc1", lado, cima, frente).normalized(); var db1 := kv("m_db1", lado, cima, frente).normalized()
	var pc1 := w1 + cima * L * 0.05 - lado * L * 0.04; var pb1 := w1 - cima * L * 0.05 + lado * L * 0.04
	if K.has("m_wc1"): pc1 = w1 + kv("m_wc1", lado, cima, frente) * L
	if K.has("m_wb1"): pb1 = w1 + kv("m_wb1", lado, cima, frente) * L
	var sobe := cima * L * 0.08 * sin(u * PI)
	var c := c0.lerp(c1, u) + sobe
	var oc := kv("m_oc", lado, cima, frente); var ob := kv("m_ob", lado, cima, frente)
	if K.has("m_oc1"): oc = oc.lerp(kv("m_oc1", lado, cima, frente), u)
	if K.has("m_ob1"): ob = ob.lerp(kv("m_ob1", lado, cima, frente), u)
	braco("Right", pc0.lerp(pc1, u) + sobe, oc, dc0.lerp(dc1, u), kv("m_pc0", lado, cima, frente).lerp(kv("m_pc1", lado, cima, frente), u), lado, mistura)
	braco("Left", pb0.lerp(pb1, u) + sobe, ob, db0.lerp(db1, u), kv("m_pb0", lado, cima, frente).lerp(kv("m_pb1", lado, cima, frente), u), lado, mistura)
	return c

# ---------------------------------------------------------------- a cena
func env(n: String, padrao: float) -> float:
	return padrao if OS.get_environment(n) == "" else float(OS.get_environment(n))

func pose(modo: String, x: float, y: float) -> Vector3:
	sk.reset_bone_poses()
	if OS.get_environment("ANIM") != "": anima(OS.get_environment("ANIM"), env("T", 0.0))
	if modo == "ult": return ult(env("M", 1.0), x, y, env("AR", 0.0))
	return mira(env("M", 1.0), x, env("BASE", 1.0))

func _ready() -> void:
	var amb := Environment.new(); amb.background_mode = Environment.BG_COLOR; amb.background_color = Color(0.3, 0.33, 0.38); amb.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; amb.ambient_light_color = Color(0.8, 0.85, 0.95); amb.ambient_light_energy = 0.9
	amb.glow_enabled = true; amb.glow_hdr_threshold = 1.0; amb.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new(); we.environment = amb; add_child(we)
	var sol := DirectionalLight3D.new(); sol.rotation_degrees = Vector3(-40, 150, 0); add_child(sol)
	var lobo: Node3D = load("res://lobo_gelo.glb").instantiate(); add_child(lobo)
	sk = lobo.find_children("*", "Skeleton3D", true, false)[0]
	for i in sk.get_bone_count():
		var n := sk.get_bone_name(i)
		for k in ["Hips", "Neck", "Head", "Spine", "Spine1", "Spine2", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand"]:
			if n.ends_with(k) and not b.has(k): b[k] = i
	if OS.get_environment("VELHO") != "": K = K_VELHO
	if OS.get_environment("K") != "":
		for par in OS.get_environment("K").split(";"):
			var kv_ := par.split("="); var vs := kv_[1].split(",")
			K[kv_[0]] = Vector3(float(vs[0]), float(vs[1]), float(vs[2])) if vs.size() == 3 else float(vs[0])
	var modo := OS.get_environment("MODO")
	if OS.get_environment("VARRE") != "":
		if modo == "ult":
			for i in 21: pose("ult", i / 20.0, 0.0); medir("P %.2f S 0.00" % (i / 20.0))
			for i in range(1, 11): pose("ult", 1.0, i / 10.0); medir("P 1.00 S %.2f" % (i / 10.0))
			for i in range(1, 11): pose("ult", 0.62, i / 10.0); medir("P 0.62 S %.2f" % (i / 10.0))
		else:
			for i in 11: pose("mira", i / 10.0, 0.0); medir("LANCE %.1f" % (i / 10.0))
		print("PIOR ", snapped(pior, 1)); get_tree().quit(); return
	var c := pose(modo, env("P", 0.0) if modo == "ult" else env("LANCE", 0.0), env("S", 0.0))
	medir("pose")
	if OS.get_environment("SO_MEDE") != "": get_tree().quit(); return
	if OS.get_environment("SEM_BOLA") == "" and not (modo == "ult" and env("S", 0.0) > 0.9):
		var orbe := Node3D.new(); sk.add_child(orbe); orbe.position = c; orbe.scale = Vector3.ONE * env("BOLA", 1.0) / sk.global_transform.basis.get_scale().x
		var e := SphereMesh.new(); e.radius = 0.15; e.height = 0.30; e.radial_segments = 16; e.rings = 8
		forma(e, mat("gelo_cristal", {"luz": 3.5, "opaco": 1.0, "escala": 14.0}), orbe)
		var hm := SphereMesh.new(); hm.radius = 0.36; hm.height = 0.72
		forma(hm, mat("gelo_brilho", {"modo": 3, "potencia": 2.0, "forca": 1.3}), orbe)
	var piso := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(80, 80); piso.mesh = pm
	var mp := StandardMaterial3D.new(); mp.albedo_color = Color(0.22, 0.24, 0.28); piso.material_override = mp; add_child(piso)
	var cam := Camera3D.new(); add_child(cam); cam.projection = Camera3D.PROJECTION_ORTHOGONAL; cam.size = env("TAM", 3.0)
	var alvo := Vector3(0, env("ALT", 1.15), 0.2)
	# frente, lado, três-quartos, e as costas vistas de cima: é de onde o jogador vê
	var vistas := {"frente": Vector3(0, 1.15, 5), "lado": Vector3(-5, 1.15, 0.2), "tq": Vector3(-3.2, 1.8, 3.6), "costas": Vector3(0.9, 2.3, -4.5)}
	for v in vistas:
		cam.position = vistas[v]; cam.look_at(alvo)
		await get_tree().create_timer(0.25).timeout
		get_viewport().get_texture().get_image().save_png("res://b_%s.png" % v)
	get_tree().quit()
