extends Node3D
# Maquete do hadouken do lobo de gelo (IceAimPose.cs): a mesma conta, no mesmo esqueleto.
# LANCE=0 armado (as mãos em concha ao lado do quadril, a bola entre elas), LANCE=1 lançado (braços à frente).
var sk: Skeleton3D
var b := {}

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

func poe(osso: int, base: Basis, mistura: float) -> void:
	var pose := sk.get_bone_global_pose(osso); var rest := sk.get_bone_global_rest(osso)
	pose.basis = Basis(pose.basis.get_rotation_quaternion().slerp(base.get_rotation_quaternion(), mistura)).scaled(rest.basis.get_scale())
	sk.set_bone_global_pose(osso, pose)

func gira(osso: int, eixo: Vector3, angulo: float, mistura: float) -> void:
	var pose := sk.get_bone_global_pose(osso)
	poe(osso, Basis(Quaternion(eixo, angulo)) * pose.basis.orthonormalized(), mistura)

# um braço: o punho vai ao alvo (o cotovelo dobra para o lado do polo), a mão fica com os dedos e a palma pedidos
func braco(lado_nome: String, punho: Vector3, polo: Vector3, dedos: Vector3, palma: Vector3, lado: Vector3, mistura: float) -> void:
	var o1: int = b[lado_nome + "Arm"]; var o2: int = b[lado_nome + "ForeArm"]; var o3: int = b[lado_nome + "Hand"]
	var r1 := sk.get_bone_global_rest(o1); var r2 := sk.get_bone_global_rest(o2); var r3 := sk.get_bone_global_rest(o3)
	var l1 := (r2.origin - r1.origin).length(); var l2 := (r3.origin - r2.origin).length()
	var s := sk.get_bone_global_pose(o1).origin
	var v := punho - s; var d: float = clamp(v.length(), abs(l1 - l2) + 0.001, (l1 + l2) * 0.999); var dir := v.normalized()
	var a := (l1 * l1 - l2 * l2 + d * d) / (2.0 * d); var h := sqrt(max(l1 * l1 - a * a, 0.0))
	var fora := (polo - dir * polo.dot(dir)).normalized()
	var cotovelo := s + dir * a + fora * h
	var alvo := s + dir * d
	# a mão no repouso: dedos = continuação do antebraço; palma = -(dedos x lado)
	var f0 := (r3.origin - r2.origin).normalized(); var n0 := -(f0.cross(lado)).normalized()
	# a mão do lobo não continua o antebraço: no repouso ela cai para o lado (medido na malha)
	var fr := (f0 * 0.79 + f0.cross(n0) * (0.61 if lado_nome == "Right" else -0.61)).normalized()
	var A := Basis(fr, n0, fr.cross(n0)); var F := dedos.normalized(); var N := (palma - F * palma.dot(F)).normalized(); var B := Basis(F, N, F.cross(N))
	var mao := Quaternion((B * A.transposed()).orthonormalized())
	# braço e antebraço apontam e dividem a torção da mão
	var q1 := arco((r2.origin - r1.origin).normalized(), (cotovelo - s).normalized())
	var q2 := arco(f0, (alvo - cotovelo).normalized())
	var eixo2 := (alvo - cotovelo).normalized()
	var t := torcao(mao * q2.inverse(), eixo2)
	var meia := Quaternion.IDENTITY.slerp(t, 0.6)
	q2 = meia * q2
	poe(o1, Basis(q1) * r1.basis, mistura)
	poe(o2, Basis(q2) * r2.basis, mistura)
	poe(o3, Basis(mao) * r3.basis, mistura)

# uma perna: o tornozelo vai ao alvo (o joelho dobra para o lado do polo) e o pé fica chato no chão, virado de "guinada"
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


func sstep(a: float, b_: float, x: float) -> float:
	var t: float = clamp((x - a) / (b_ - a), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)

# absoluto, a partir do repouso
func poe_rep(osso: int, q: Quaternion, mistura: float) -> void:
	poe(osso, Basis(q) * sk.get_bone_global_rest(osso).basis, mistura)

# a ultimate: p = quanto do aviso passou (0..1); o golpe no chão entra no fim (s 0..1)
func ult(mistura: float, p: float, s: float) -> Vector3:
	var cima := (sk.get_bone_global_rest(b["Head"]).origin - sk.get_bone_global_rest(b["Hips"]).origin).normalized()
	cima = Vector3.UP
	var lr := (sk.get_bone_global_rest(b["LeftArm"]).origin - sk.get_bone_global_rest(b["RightArm"]).origin).normalized()
	var frente := lr.cross(cima).normalized(); var lado := cima.cross(frente).normalized()
	var a := sstep(0.0, 0.2, p)        # recolhe
	var r := sstep(0.2, 0.8, p)        # sobe
	var Lp := (sk.get_bone_global_rest(b["LeftLeg"]).origin - sk.get_bone_global_rest(b["LeftUpLeg"]).origin).length() + (sk.get_bone_global_rest(b["LeftFoot"]).origin - sk.get_bone_global_rest(b["LeftLeg"]).origin).length()
	var L := (sk.get_bone_global_rest(b["LeftForeArm"]).origin - sk.get_bone_global_rest(b["LeftArm"]).origin).length() + (sk.get_bone_global_rest(b["LeftHand"]).origin - sk.get_bone_global_rest(b["LeftForeArm"]).origin).length()
	# ---- quadril
	var desce: float = lerp(lerp(lerp(0.0, float(KS["d_a"]), a), float(KS["d_r"]), r), float(KS["d_s"]), s)
	var avanca: float = lerp(lerp(0.0, float(KS["f_r"]), r), float(KS["f_s"]), s)
	var q := sk.get_bone_global_rest(b["Hips"])
	q.origin += -cima * Lp * desce + frente * Lp * avanca
	var incl: float = deg_to_rad(lerp(lerp(lerp(0.0, float(KS["i_a"]), a), float(KS["i_r"]), r), float(KS["i_s"]), s))
	var Rh := Quaternion(lado, incl * 0.25)
	q.basis = Basis(Rh) * q.basis
	var atual := sk.get_bone_global_pose(b["Hips"])
	sk.set_bone_global_pose(b["Hips"], atual.interpolate_with(q, mistura))
	# ---- pernas
	var abre: float = lerp(lerp(float(KS["p_a"]), float(KS["p_r"]), r), float(KS["p_s"]), s)
	var ae := sk.get_bone_global_rest(b["LeftFoot"]).origin; var ad := sk.get_bone_global_rest(b["RightFoot"]).origin
	var pe_e: Vector3 = ae + lado * Lp * abre + frente * Lp * lerp(0.0, float(KS["pf_s"]), s)
	var pe_d: Vector3 = ad - lado * Lp * abre - frente * Lp * lerp(0.0, float(KS["pt_s"]), s)
	perna("Left", pe_e, frente + lado * 0.5, deg_to_rad(lerp(10.0, 16.0, s)), cima, mistura)
	perna("Right", pe_d, frente - lado * 0.5, deg_to_rad(lerp(-10.0, -18.0, s)), cima, mistura)
	# ---- coluna (absoluta, do repouso)
	var R := Rh
	for par in [["Spine", 0.25], ["Spine1", 0.25], ["Spine2", 0.25]]:
		R = Quaternion(lado, incl * par[1]) * R
		poe_rep(b[par[0]], R, mistura)
	var cab: float = deg_to_rad(lerp(lerp(lerp(0.0, float(KS["c_a"]), a), float(KS["c_r"]), r), float(KS["c_s"]), s))
	if b.has("Neck"): poe_rep(b["Neck"], Quaternion(lado, lerp(incl, cab, 0.5)), mistura)
	poe_rep(b["Head"], Quaternion(lado, cab), mistura)
	var m := (sk.get_bone_global_pose(b["LeftArm"]).origin + sk.get_bone_global_pose(b["RightArm"]).origin) * 0.5
	# ---- braços. direita = -lado
	var treme: float = sin(p * 140.0) * 0.012 * sstep(0.7, 0.95, p) * (1.0 - s)
	var orbe := Vector3.ZERO
	for par in [["Right", -1.0], ["Left", 1.0]]:
		var g: float = par[1]
		var rec: Vector3 = m + lado * L * (-g) * float(KS["ra_x"]) - cima * L * (float(KS["ra_y"]) + (0.10 if g > 0 else 0.0)) + frente * L * float(KS["ra_z"])   # recolhido: cruzados no peito
		var alto: Vector3 = m + lado * L * g * float(KS["al_x"]) + cima * L * float(KS["al_y"]) + frente * L * float(KS["al_z"])                       # no alto
		var w: Vector3 = rec.lerp(alto, r) + lado * g * L * float(KS["arco"]) * sin(r * PI) + cima * treme
		var chao: Vector3 = lado * g * L * float(KS["ch_x"]) + frente * (q.origin.dot(frente) + L * float(KS["ch_z"])) + cima * ae.y * float(KS["ch_y"])
		w = w.lerp(chao, s) + cima * L * 0.0 * sin(s * PI)
		var d_rec: Vector3 = (cima * 0.8 + lado * (-g) * 0.5 + frente * 0.2).normalized(); var d_alto: Vector3 = (cima * 0.95 + lado * g * 0.12 + frente * 0.1).normalized()
		var d_chao: Vector3 = (-cima * 0.80 + frente * 0.55 + lado * g * 0.25).normalized()
		var dedos: Vector3 = d_rec.lerp(d_alto, r).lerp(d_chao, s)
		var p_rec: Vector3 = -frente; var p_alto: Vector3 = (lado * (-g) * 0.8 + frente * 0.6); var p_chao: Vector3 = (-frente * 0.7 - cima * 0.5)
		var palma: Vector3 = p_rec.lerp(p_alto, r).lerp(p_chao, s)
		var polo: Vector3 = (lado * g * 1.0 - frente * 0.3 - cima * 0.4).lerp(lado * g * 1.0 + frente * 0.2, r).lerp(lado * g * 1.0 - frente * 0.5 + cima * 0.4, s)
		print(par[0], " alcance ", snapped((w - sk.get_bone_global_pose(b[par[0] + "Arm"]).origin).length() / L, 0.01))
		braco(par[0], w, polo, dedos, palma, lado, mistura)
	var topo: Vector3 = m + cima * L * float(KS["or_y"]) + frente * L * float(KS["or_z"])
	orbe = (m - cima * L * 0.36 + frente * L * 0.75).lerp(topo, r)
	orbe = orbe.lerp(cima * ae.y * 0.8 + frente * (q.origin.dot(frente) + L * (float(KS["ch_z"]) + 0.2)), s)
	return orbe

var KS := {"d_a": 0.16, "d_r": 0.02, "d_s": 0.55, "f_r": -0.03, "f_s": 0.06, "i_a": 26.0, "i_r": -14.0, "i_s": 100.0, "p_a": 0.10, "p_r": 0.12, "p_s": 0.3, "pf_s": 0.15, "pt_s": 0.3,
	"c_a": 22.0, "c_r": -34.0, "c_s": -28.0, "ra_x": 0.10, "ra_y": 0.42, "ra_z": 0.45, "al_x": 0.30, "al_y": 0.78, "al_z": 0.18, "arco": 0.25, "ch_x": 0.45, "ch_y": 1.5, "ch_z": 1.0, "or_y": 1.25, "or_z": 0.2}

func _ready() -> void:
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.3, 0.33, 0.38); env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.8, 0.85, 0.95); env.ambient_light_energy = 0.9
	env.glow_enabled = true; env.glow_hdr_threshold = 1.0; env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sol := DirectionalLight3D.new(); sol.rotation_degrees = Vector3(-40, 150, 0); add_child(sol)
	var lobo: Node3D = load("res://lobo_gelo.glb").instantiate(); add_child(lobo)
	sk = lobo.find_children("*", "Skeleton3D", true, false)[0]
	for i in sk.get_bone_count():
		var n := sk.get_bone_name(i)
		for k in ["Hips", "Neck", "Head", "Spine", "Spine1", "Spine2", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand"]:
			if n.ends_with(k) and not b.has(k): b[k] = i
	if OS.get_environment("K") != "":
		for par in OS.get_environment("K").split(","):
			var kv := par.split("="); KS[kv[0]] = float(kv[1])
	var fase := float(OS.get_environment("P")); var golpe := float(OS.get_environment("S"))
	var mis := 1.0 if OS.get_environment("M") == "" else float(OS.get_environment("M"))
	var c := ult(mis, fase, golpe)
	var tam: float = 0.0 if golpe > 0.9 else lerp(0.25, 1.0, sstep(0.2, 0.9, fase))
	# a bola entre as palmas, com tudo o que a cerca (IceFx.Orb)
	var orbe := Node3D.new(); sk.add_child(orbe); orbe.position = c; orbe.scale = Vector3.ONE * max(tam, 0.001) / sk.global_transform.basis.get_scale().x
	var e := SphereMesh.new(); e.radius = 0.15; e.height = 0.30; e.radial_segments = 16; e.rings = 8
	forma(e, mat("gelo_cristal", {"luz": 3.5, "opaco": 1.0, "escala": 14.0}), orbe)
	var h := SphereMesh.new(); h.radius = 0.36; h.height = 0.72
	forma(h, mat("gelo_brilho", {"modo": 3, "potencia": 2.0, "forca": 1.3}), orbe)
	var qd := QuadMesh.new(); qd.size = Vector2(1, 1)
	var clarao := forma(qd, mat("gelo_clarao", {"forca": 1.5, "raios": 0.7}), orbe); clarao.scale = Vector3.ONE * 2.4
	for k in 2:
		var t := TorusMesh.new(); t.inner_radius = 0.40 + 0.09 * k; t.outer_radius = 0.425 + 0.09 * k; t.rings = 48; t.ring_segments = 6
		var anel := forma(t, mat("gelo_brilho", {"modo": 3, "potencia": 0.3, "forca": 2.2}), orbe); anel.rotation = Vector3(0.9 + 1.1 * k, 0.4 * k, 0.5 - 1.3 * k)
	var luz := OmniLight3D.new(); luz.light_color = Color(0.3, 0.7, 1.0); luz.light_energy = 4.0; luz.omni_range = 8.0; orbe.add_child(luz)
	var piso := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(80, 80); piso.mesh = pm
	var mp := StandardMaterial3D.new(); mp.albedo_color = Color(0.22, 0.24, 0.28); piso.material_override = mp; add_child(piso)
	if OS.get_environment("FX") != "":
		# o golpe (IceFx.Slam): o chão congelado da área, o anel correndo, as lanças à frente das mãos
		orbe.visible = false
		var R := 6.0
		var plano := PlaneMesh.new(); plano.size = Vector2(R * 2.2, R * 2.2)
		var chao := forma(plano, mat("gelo_chao", {"aviso": 1.0, "congelado": 1.0, "some": 0.0, "raio": R}), self); chao.position = Vector3(0, 0.05, 0)
		var maos: Vector3 = sk.global_transform * c
		var fr := Vector3(maos.x, 0, maos.z).normalized(); var ld := Vector3.UP.cross(fr)
		var origem := Vector3(maos.x, 0, maos.z)
		var cristal := mat("gelo_cristal", {"luz": 1.6, "opaco": 0.85})
		var sorte := RandomNumberGenerator.new(); sorte.seed = 7
		for k in 9:
			var atr: float = (k - 4) / 4.0
			var alt: float = lerp(2.1, 0.9, abs(atr)) * sorte.randf_range(0.85, 1.1)
			var incl: Vector3 = (fr * 0.55 + ld * atr * 0.8).normalized()
			var onde: Vector3 = origem + fr * (0.35 + 0.5 * (1.0 - abs(atr))) + ld * atr * 1.1
			var cm := CylinderMesh.new(); cm.top_radius = 0.0; cm.bottom_radius = alt * sorte.randf_range(0.11, 0.15); cm.height = alt; cm.radial_segments = 5; cm.rings = 1
			var lan := forma(cm, cristal, self)
			var eixo: Vector3 = (Vector3.UP + incl * 0.55).normalized()
			lan.basis = Basis(Quaternion(Vector3.UP, eixo)) * Basis(Vector3.UP, sorte.randf() * TAU)
			lan.position = onde + eixo * (alt * 0.5 - 0.1)
		var tor := TorusMesh.new(); tor.inner_radius = 0.93; tor.outer_radius = 1.0; tor.rings = 64; tor.ring_segments = 6
		var an := forma(tor, mat("gelo_brilho", {"modo": 3, "potencia": 0.3, "forca": 2.2}), self); an.position = Vector3(0, 0.12, 0)
		var raio_anel := float(OS.get_environment("FX")); an.scale = Vector3(raio_anel, 0.25, raio_anel)
		var lz := OmniLight3D.new(); lz.light_color = Color(0.82, 0.95, 1.0); lz.light_energy = 5.0; lz.omni_range = 9.0; lz.position = origem + Vector3.UP * 0.8; add_child(lz)
		var camp := Camera3D.new(); add_child(camp); camp.fov = 60
		var pv := {"tq": [Vector3(-3.6, 2.0, 4.6), Vector3(0, 0.8, 0.6)], "dono": [Vector3(0.0, 2.0, -3.1), Vector3(0, 1.0, 1.5)], "longe": [Vector3(7, 2.2, 15), Vector3(0, 0.8, 0)]}
		for v in pv:
			camp.position = pv[v][0]; camp.look_at(pv[v][1]); camp.current = true
			await get_tree().create_timer(0.3).timeout
			get_viewport().get_texture().get_image().save_png("res://golpe_%s.png" % v)
		get_tree().quit(); return
	var cam := Camera3D.new(); add_child(cam); cam.projection = Camera3D.PROJECTION_ORTHOGONAL; cam.size = 3.0
	var vistas := {"frente": Vector3(0, 1.05, 5), "lado": Vector3(-5, 1.05, 0.2), "tq": Vector3(-3.2, 1.6, 3.6), "costas": Vector3(-1.2, 1.9, -4.5)}
	if OS.get_environment("VISTAS") == "jogo":
		# a câmera de quem joga (por cima do ombro direito, mais perto, mais fechada) e alguém olhando de 22 m
		cam.projection = Camera3D.PROJECTION_PERSPECTIVE
		cam.fov = 60; cam.position = Vector3(-0.77, 1.34, -1.41); cam.rotation = Vector3(0, PI, 0)
		await get_tree().create_timer(0.3).timeout
		get_viewport().get_texture().get_image().save_png("res://pose_jogador.png")
		cam.fov = 75; cam.position = Vector3(6, 1.5, 21); cam.look_at(Vector3(0, 1.0, 0))
		await get_tree().create_timer(0.3).timeout
		get_viewport().get_texture().get_image().save_png("res://pose_longe.png")
		get_tree().quit(); return
	for v in vistas:
		cam.position = vistas[v]; cam.look_at(Vector3(0, 1.05, 0.2))
		await get_tree().create_timer(0.25).timeout
		get_viewport().get_texture().get_image().save_png("res://ult_%s.png" % v)
	get_tree().quit()
