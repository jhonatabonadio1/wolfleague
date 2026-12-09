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

func mira(mistura: float, lance: float, base: float) -> Vector3:
	var cima := (sk.get_bone_global_rest(b["Head"]).origin - sk.get_bone_global_rest(b["Hips"]).origin).normalized()
	var lr := (sk.get_bone_global_rest(b["LeftArm"]).origin - sk.get_bone_global_rest(b["RightArm"]).origin).normalized()
	var frente := lr.cross(cima).normalized(); var lado := cima.cross(frente).normalized()
	var u := lance * lance * (3.0 - 2.0 * lance)
	var pe := mistura * base
	# ---- a base: discreta. O quadril desce um pouco; no lance, o pé da frente dá meio passo e o quadril acompanha
	var Lp := (sk.get_bone_global_rest(b["LeftLeg"]).origin - sk.get_bone_global_rest(b["LeftUpLeg"]).origin).length() + (sk.get_bone_global_rest(b["LeftFoot"]).origin - sk.get_bone_global_rest(b["LeftLeg"]).origin).length()
	var q := sk.get_bone_global_pose(b["Hips"])
	q.origin += (-cima * Lp * lerp(0.05, 0.07, u) + frente * Lp * lerp(-0.02, 0.12, u)) * pe
	sk.set_bone_global_pose(b["Hips"], q)
	if pe > 0.001:
		var ae := sk.get_bone_global_rest(b["LeftFoot"]).origin; var ad := sk.get_bone_global_rest(b["RightFoot"]).origin
		var pe_e: Vector3 = ae + lado * Lp * lerp(0.07, 0.05, u) + frente * Lp * lerp(0.10, 0.30, u) + cima * Lp * 0.04 * sin(u * PI)
		var pe_d: Vector3 = ad - lado * Lp * lerp(0.10, 0.08, u) - frente * Lp * lerp(0.12, 0.20, u)
		perna("Left", pe_e, frente + lado * 0.35, lerp(deg_to_rad(8.0), deg_to_rad(2.0), u), cima, pe)
		perna("Right", pe_d, frente * 0.9 - lado * 0.5, lerp(deg_to_rad(-22.0), deg_to_rad(-25.0), u), cima, pe)
	# ---- a coluna: curva para a frente (mais no lance) e gira para o lado das mãos ao armar
	var curva: float = lerp(deg_to_rad(8.0), deg_to_rad(14.0), u) * mistura
	gira(b["Spine"], lado, curva * 0.4, 1.0); gira(b["Spine1"], lado, curva * 0.3, 1.0); gira(b["Spine2"], lado, curva * 0.3, 1.0)
	gira(b["Head"], lado, -curva * 0.8, 1.0)
	var m := (sk.get_bone_global_pose(b["LeftArm"]).origin + sk.get_bone_global_pose(b["RightArm"]).origin) * 0.5
	var giro: float = lerp(deg_to_rad(-24.0), deg_to_rad(6.0), u) * mistura
	gira(b["Spine1"], cima, giro * 0.5, 1.0); gira(b["Spine2"], cima, giro * 0.5, 1.0); gira(b["Head"], cima, -giro * 0.85, 1.0)
	var L := (sk.get_bone_global_rest(b["LeftForeArm"]).origin - sk.get_bone_global_rest(b["LeftArm"]).origin).length() + (sk.get_bone_global_rest(b["LeftHand"]).origin - sk.get_bone_global_rest(b["LeftForeArm"]).origin).length()
	var P := float(OS.get_environment("P")) if OS.get_environment("P") != "" else 0.0
	# ---- armado: a bola à frente do lado direito do abdômen, a mão direita por cima (palma para baixo), a esquerda por baixo (palma para cima)
	var cx := 0.16; var cy := 0.54; var cz := 0.64; var vg := 0.32
	if OS.get_environment("C0") != "":
		var v := OS.get_environment("C0").split(","); cx = float(v[0]); cy = float(v[1]); cz = float(v[2]); vg = float(v[3])
	var c0 := m - lado * L * cx - cima * L * cy + frente * L * cz
	var dc0 := (frente * 0.72 + lado * 0.55 - cima * 0.18).normalized(); var db0 := (frente * 0.72 - lado * 0.55 + cima * 0.18).normalized()
	var pc0 := c0 + cima * L * vg - dc0 * L * 0.31; var pb0 := c0 - cima * L * vg - db0 * L * 0.31
	# ---- lançado: os punhos juntos à frente do peito, as palmas para o alvo, a bola na frente delas
	var w1 := m - cima * L * 0.12 + frente * L * 0.78
	var c1 := w1 + frente * L * 0.40
	var dc1 := (cima * 0.97 + frente * 0.22).normalized(); var db1 := (-cima * 0.97 + frente * 0.22).normalized()
	var pc1 := w1 + cima * L * 0.05 - lado * L * 0.04; var pb1 := w1 - cima * L * 0.05 + lado * L * 0.04
	var c := c0.lerp(c1, u) + cima * L * 0.08 * sin(u * PI)
	var dedos_cima := dc0.lerp(dc1, u); var dedos_baixo := db0.lerp(db1, u)
	var palma_cima := (-cima).lerp(frente, u); var palma_baixo := cima.lerp(frente, u)
	var punho_cima: Vector3 = pc0.lerp(pc1, u) + cima * L * 0.08 * sin(u * PI); var punho_baixo: Vector3 = pb0.lerp(pb1, u) + cima * L * 0.08 * sin(u * PI)
	for par in [["Right", punho_cima], ["Left", punho_baixo]]:
		print(par[0], " alcance ", snapped((par[1] - sk.get_bone_global_pose(b[par[0] + "Arm"]).origin).length() / L, 0.01))
	braco("Right", punho_cima, -lado * 0.9 - frente * 0.3 + cima * 0.3, dedos_cima, palma_cima, lado, mistura)
	braco("Left", punho_baixo, lado * 0.8 - cima * 0.5 - frente * 0.2, dedos_baixo, palma_baixo, lado, mistura)
	return c

func _ready() -> void:
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.3, 0.33, 0.38); env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.8, 0.85, 0.95); env.ambient_light_energy = 0.9
	env.glow_enabled = true; env.glow_hdr_threshold = 1.0; env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sol := DirectionalLight3D.new(); sol.rotation_degrees = Vector3(-40, 150, 0); add_child(sol)
	var lobo: Node3D = load("res://lobo_gelo.glb").instantiate(); add_child(lobo)
	sk = lobo.find_children("*", "Skeleton3D", true, false)[0]
	for i in sk.get_bone_count():
		var n := sk.get_bone_name(i)
		for k in ["Hips", "Head", "Spine", "Spine1", "Spine2", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand"]:
			if n.ends_with(k) and not b.has(k): b[k] = i
	var lance := float(OS.get_environment("LANCE"))
	var base := 1.0 if OS.get_environment("BASE") == "" else float(OS.get_environment("BASE"))
	var c := mira(1.0, lance, base)
	# a bola entre as palmas, com tudo o que a cerca (IceFx.Orb)
	var orbe := Node3D.new(); sk.add_child(orbe); orbe.position = c; orbe.scale = Vector3.ONE / sk.global_transform.basis.get_scale().x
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
	var cam := Camera3D.new(); add_child(cam); cam.projection = Camera3D.PROJECTION_ORTHOGONAL; cam.size = 2.0
	var vistas := {"frente": Vector3(0, 0.95, 5), "lado": Vector3(-5, 0.95, 0.2), "tq": Vector3(-3.2, 1.6, 3.6), "costas": Vector3(-1.2, 1.9, -4.5)}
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
		cam.position = vistas[v]; cam.look_at(Vector3(0, 0.95, 0.2))
		await get_tree().create_timer(0.25).timeout
		get_viewport().get_texture().get_image().save_png("res://pose_%s.png" % v)
	get_tree().quit()
