extends Node3D
# Maquete dos efeitos de gelo (IceFx.cs), com os shaders de verdade: as mesmas
# malhas, medidas e parâmetros que o jogo monta em código.
const FX := "res://src/assets/efeitos/"
const R := 6.0
var rng := RandomNumberGenerator.new()

const TINTAS := {"gelo_brilho": {"cor": Color(0.3, 0.7, 1.0)}, "gelo_clarao": {"cor": Color(0.3, 0.7, 1.0)}, "gelo_floco": {"cor": Color(0.86, 0.95, 1.0)}, "gelo_chao": {"cor": Color(0.55, 0.85, 1.0), "fundo": Color(0.12, 0.45, 0.95)},
	"gelo_cristal": {"cor": Color(0.55, 0.82, 1.0), "brilho": Color(0.2, 0.6, 1.0)}, "gelo_crosta": {"cor": Color(0.62, 0.86, 1.0), "brilho": Color(0.2, 0.6, 1.0), "lento": Color(0.30, 0.62, 1.0)},
	"gelo_barreira": {"fundo": Color(0.05, 0.30, 0.78), "corpo": Color(0.36, 0.70, 1.0), "geada": Color(0.90, 0.97, 1.0), "brilho": Color(0.15, 0.62, 1.0)}}
# o gelo do inimigo (IceFx.Enemy): o azul vira vermelho
func inimigo(c: Color) -> Color: return Color(c.b, c.g * lerp(0.2, 0.9, c.r * c.r), c.r * lerp(0.55, 0.95, c.r))
func mat(nome: String, p: Dictionary = {}) -> ShaderMaterial:
	var m := ShaderMaterial.new(); m.shader = load(FX + nome + ".gdshader")
	for k in p: m.set_shader_parameter(k, p[k])
	if OS.get_environment("INIMIGO") != "" and TINTAS.has(nome):
		for k in TINTAS[nome]: m.set_shader_parameter(k, inimigo(TINTAS[nome][k]))
	return m

func forma(mesh: Mesh, m: Material, pai: Node3D, pos := Vector3.ZERO) -> MeshInstance3D:
	var i := MeshInstance3D.new(); i.mesh = mesh; i.material_override = m; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	pai.add_child(i); i.position = pos; return i

func corpo(pos: Vector3, cobertura: float, parado: float, cor := Color(0.75, 0.35, 0.15)) -> void:
	var c := CapsuleMesh.new(); c.radius = 0.35; c.height = 1.75
	var m := StandardMaterial3D.new(); m.albedo_color = cor
	var i := MeshInstance3D.new(); i.mesh = c; i.material_override = m; add_child(i); i.position = pos + Vector3(0, 0.875, 0)
	if cobertura > 0: i.material_overlay = mat("gelo_crosta", {"cobertura": cobertura, "parado": parado})

func area(centro: Vector3, aviso: float, congelado: float, some: float) -> void:
	var raiz := Node3D.new(); add_child(raiz); raiz.position = centro
	var plano := PlaneMesh.new(); plano.size = Vector2(R * 2, R * 2)
	forma(plano, mat("gelo_chao", {"aviso": aviso, "congelado": congelado, "some": some, "raio": R}), raiz, Vector3(0, 0.05, 0))
	var cil := CylinderMesh.new(); cil.top_radius = R; cil.bottom_radius = R; cil.height = 2.6; cil.cap_top = false; cil.cap_bottom = false; cil.radial_segments = 64
	if congelado < 0.5: forma(cil, mat("gelo_brilho", {"modo": 1, "altura": 2.6, "potencia": 2.2, "forca": (0.35 + 0.5 * aviso) if congelado < 0.5 else 1.1 * (1.0 - some)}), raiz, Vector3(0, 1.3, 0))
	var luz := OmniLight3D.new(); luz.light_color = Color(0.3, 0.7, 1.0) if OS.get_environment("INIMIGO") == "" else Color(1.0, 0.4, 0.3); luz.light_energy = 0.6 + 1.2 * max(aviso, congelado); luz.omni_range = R * 1.5; raiz.add_child(luz); luz.position.y = 1.5
	if congelado > 0.5:
		rng.seed = 7
		barreira(raiz)

# o cristal de seis lados com ponta (y de 0 a 1, raio 1), sombreado por face
func cristal() -> ArrayMesh:
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var topo := Vector3(0.14, 1.0, 0.06)
	for k in 6:
		var a0 := TAU * k / 6.0; var a1 := TAU * (k + 1) / 6.0
		var b0 := Vector3(cos(a0), 0, sin(a0)); var b1 := Vector3(cos(a1), 0, sin(a1))
		var o0 := Vector3(cos(a0) * 0.84, 0.70 + 0.05 * sin(k * 2.1), sin(a0) * 0.84); var o1 := Vector3(cos(a1) * 0.84, 0.70 + 0.05 * sin((k + 1) * 2.1), sin(a1) * 0.84)
		for tri in [[b0, o0, o1], [b0, o1, b1], [o0, topo, o1]]:
			var n: Vector3 = (tri[1] - tri[0]).cross(tri[2] - tri[0]).normalized()
			if n.dot((tri[0] + tri[1] + tri[2]) / 3.0 - Vector3(0, 0.5, 0)) < 0.0: n = -n; tri = [tri[0], tri[2], tri[1]]
			# o Godot vê a frente no sentido horário: a face sai com a ordem invertida
			for p in [tri[0], tri[2], tri[1]]: st.set_normal(n); st.add_vertex(p)
	return st.commit()

# o pé da barreira: um anel inteiro de gelo, de crista serrilhada, por trás dos cristais — sem ele dava para ver o chão entre eles
func anel_de_gelo(raio: float) -> ArrayMesh:
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var n := 84; var perfis := []
	var sorte := RandomNumberGenerator.new(); sorte.seed = 5
	for i in n:
		var ang := TAU * i / float(n); var fora := Vector3(cos(ang), 0, sin(ang))
		var crista := sorte.randf_range(0.62, 1.0) * (1.0 if i % 2 == 0 else 0.8)
		perfis.append([fora * (raio - 0.46), fora * (raio - 0.26) + Vector3.UP * crista * sorte.randf_range(0.5, 0.72), fora * (raio + sorte.randf_range(-0.08, 0.08)) + Vector3.UP * crista,
			fora * (raio + 0.26) + Vector3.UP * crista * sorte.randf_range(0.5, 0.72), fora * (raio + 0.46)])
	for i in n:
		var p: Array = perfis[i]; var q: Array = perfis[(i + 1) % n]
		for k in 4:
			for tri in [[p[k], p[k + 1], q[k + 1]], [p[k], q[k + 1], q[k]]]:
				var nm: Vector3 = (tri[1] - tri[0]).cross(tri[2] - tri[0]).normalized()
				var centro: Vector3 = (tri[0] + tri[1] + tri[2]) / 3.0
				var de_dentro := Vector3(centro.x, 0, centro.z).normalized() * raio + Vector3.UP * 0.3
				if nm.dot(centro - de_dentro) < 0.0: nm = -nm; tri = [tri[0], tri[2], tri[1]]
				for v in [tri[0], tri[2], tri[1]]: st.set_normal(nm); st.add_vertex(v)
	return st.commit()

# a barreira: 26 grupos em volta do círculo — um cristal alto, dois de lado que se abrem dele, e o entulho de gelo que fecha o pé
func barreira(raiz: Node3D) -> void:
	var malha := cristal(); var m := mat("gelo_barreira", {"luz": 1.0, "nasce": float(OS.get_environment("NASCE")), "some": float(OS.get_environment("SOME"))})
	var pe := forma(anel_de_gelo(R), m, raiz, Vector3(0, -0.3, 0)); pe.scale = Vector3(1, 1.9, 1)
	rng.seed = 11
	var grupos := 26
	for g in grupos:
		var ang := TAU * g / float(grupos) + rng.randf_range(-0.03, 0.03)
		var fora := Vector3(cos(ang), 0, sin(ang)); var lado := Vector3(-fora.z, 0, fora.x)
		var setor := Node3D.new(); raiz.add_child(setor)
		var alto := rng.randf_range(2.9, 4.3) if g % 2 == 0 else rng.randf_range(2.3, 3.3)
		var pecas := [[0.0, 0.0, alto, rng.randf_range(0.46, 0.6), rng.randf_range(3.0, 9.0), rng.randf_range(-4.0, 4.0)]]
		for sg in [-1.0, 1.0]:
			pecas.append([sg * rng.randf_range(0.40, 0.52), rng.randf_range(-0.15, 0.2), alto * rng.randf_range(0.5, 0.72), rng.randf_range(0.36, 0.48), rng.randf_range(6.0, 13.0), sg * rng.randf_range(9.0, 17.0)])
		for q in 4:
			pecas.append([rng.randf_range(-0.72, 0.72), rng.randf_range(-0.4, 0.5), rng.randf_range(0.75, 1.45), rng.randf_range(0.38, 0.55), rng.randf_range(-6.0, 20.0), rng.randf_range(-14.0, 14.0)])
		for pc in pecas:
			# [de lado (m), para fora (m), altura, raio, tomba para fora (graus), tomba de lado (graus)]
			var c := MeshInstance3D.new(); c.mesh = malha; c.material_override = m; c.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			setor.add_child(c)
			var eixo: Vector3 = (Vector3.UP + fora * tan(deg_to_rad(pc[4])) + lado * tan(deg_to_rad(pc[5]))).normalized()
			c.basis = (Basis(Quaternion(Vector3.UP, eixo)) * Basis(Vector3.UP, rng.randf() * TAU)).scaled_local(Vector3(pc[3], pc[2] + 0.35, pc[3]))
			c.position = fora * (R + pc[1]) + lado * pc[0] - eixo * 0.35

func bola(pos: Vector3, dir: Vector3) -> void:
	var raiz := Node3D.new(); add_child(raiz); raiz.position = pos
	var e := SphereMesh.new(); e.radius = 0.15; e.height = 0.3; e.radial_segments = 16; e.rings = 8
	forma(e, mat("gelo_cristal", {"luz": 3.5, "opaco": 1.0, "escala": 14.0}), raiz)
	var h := SphereMesh.new(); h.radius = 0.36; h.height = 0.72
	forma(h, mat("gelo_brilho", {"modo": 3, "potencia": 2.0, "forca": 1.3}), raiz)
	var c := CylinderMesh.new(); c.top_radius = 0.17; c.bottom_radius = 0.0; c.height = 2.0; c.radial_segments = 12; c.cap_top = false; c.cap_bottom = false
	var rastro := forma(c, mat("gelo_brilho", {"modo": 2, "altura": 2.0, "potencia": 1.6, "forca": 1.6}), raiz)
	# +Y da malha aponta para onde a bola vai; o rastro fica atrás dela.
	rastro.basis = Basis(Quaternion(Vector3.UP, dir.normalized())); rastro.position = -dir.normalized() * 1.0
	var luz := OmniLight3D.new(); luz.light_color = Color(0.3, 0.7, 1.0) if OS.get_environment("INIMIGO") == "" else Color(1.0, 0.4, 0.3); luz.light_energy = 2.5; luz.omni_range = 5.0; raiz.add_child(luz)

func estouro(pos: Vector3, t: float, raio := 2.0) -> void:
	var raiz := Node3D.new(); add_child(raiz); raiz.position = pos
	var e := SphereMesh.new(); e.radius = 1.0; e.height = 2.0
	var casca := forma(e, mat("gelo_brilho", {"modo": 0, "potencia": 2.5, "forca": 2.2 * (1.0 - t)}), raiz); casca.scale = Vector3.ONE * raio * (0.3 + 0.7 * sqrt(t))
	var plano := PlaneMesh.new(); plano.size = Vector2(raio * 2, raio * 2)
	forma(plano, mat("gelo_chao", {"aviso": 1.0, "congelado": 1.0, "some": 0.0, "raio": raio}), raiz, Vector3(0, 0.05, 0))
	rng.seed = 3
	for k in 14:
		var d := Vector3(rng.randf_range(-1, 1), rng.randf_range(0.2, 1), rng.randf_range(-1, 1)).normalized()
		var l := PrismMesh.new(); l.size = Vector3(0.12, 0.2, 0.08)
		var s := forma(l, mat("gelo_cristal", {"luz": 2.0, "opaco": 0.9, "escala": 20.0}), raiz, d * raio * t * 1.2 + Vector3(0, 0.3, 0)); s.rotation = d * 3.0
	var luz := OmniLight3D.new(); luz.light_color = Color(0.7, 0.9, 1.0); luz.light_energy = 4.0 * (1.0 - t); luz.omni_range = raio * 2.5; raiz.add_child(luz); luz.position.y = 0.5

func tela(alcance: float, forca: float) -> void:
	var c := CanvasLayer.new(); add_child(c)
	var r := ColorRect.new(); r.set_anchors_preset(Control.PRESET_FULL_RECT); r.material = mat("gelo_tela", {"alcance": alcance, "forca": forca}); c.add_child(r)

func _ready() -> void:
	var cena: String = OS.get_environment("CENA")
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.32, 0.36, 0.42); env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.6, 0.65, 0.75); env.ambient_light_energy = 0.7
	env.glow_enabled = true; env.glow_hdr_threshold = 1.0; env.glow_intensity = 0.8; env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sol := DirectionalLight3D.new(); sol.rotation_degrees = Vector3(-50, 35, 0); sol.light_energy = 1.0; add_child(sol)
	var chao := PlaneMesh.new(); chao.size = Vector2(60, 60)
	var mc := StandardMaterial3D.new(); mc.albedo_color = Color(0.36, 0.34, 0.32) if cena != "neve" else Color(0.9, 0.92, 0.95)
	var ch := MeshInstance3D.new(); ch.mesh = chao; ch.material_override = mc; add_child(ch)
	var cam := Camera3D.new(); add_child(cam); cam.fov = 60
	cam.position = Vector3(0, 5.2, 11.5); cam.look_at(Vector3(0, 0.6, 0))
	if cena == "aviso":
		area(Vector3.ZERO, 0.55, 0.0, 0.0)
		corpo(Vector3(-2.5, 0, 1.0), 0, 0); corpo(Vector3(1.5, 0, -2), 0, 0); corpo(Vector3(4.4, 0, 2.2), 0, 0)
		corpo(Vector3(0, 0, 0), 0, 0, Color(0.3, 0.45, 0.7))
	elif cena == "congelado" or cena == "neve":
		area(Vector3.ZERO, 1.0, 1.0, 0.0)
		corpo(Vector3(-2.5, 0, 1.0), 1.0, 1.0); corpo(Vector3(1.5, 0, -2), 1.0, 1.0); corpo(Vector3(4.4, 0, 2.2), 0.55, 1.0)
		corpo(Vector3(0, 0, 0), 0, 0, Color(0.3, 0.45, 0.7))
	elif cena == "bola":
		cam.position = Vector3(0, 2.6, 7.5); cam.look_at(Vector3(0.5, 0.9, 0))
		bola(Vector3(-2.6, 1.3, 1.0), Vector3(1, -0.08, -0.25))
		estouro(Vector3(2.4, 0, -0.5), 0.35)
		corpo(Vector3(2.9, 0, -1.2), 1.0, 0.0); corpo(Vector3(1.4, 0, 0.3), 0.6, 0.0); corpo(Vector3(5.2, 0, 0.5), 0, 0)
	elif cena == "perto":
		cam.position = Vector3(0, 1.5, 3.2); cam.look_at(Vector3(0, 0.95, 0))
		corpo(Vector3(-1.5, 0, 0), 1.0, 0.0); corpo(Vector3(-0.5, 0, 0), 1.0, 1.0); corpo(Vector3(0.5, 0, 0), 0.5, 1.0); corpo(Vector3(1.5, 0, 0), 0.25, 0.0)
	elif cena == "tela_lento" or cena == "tela_parado":
		cam.position = Vector3(0, 1.7, 6); cam.look_at(Vector3(0, 1.0, 0))
		corpo(Vector3(-1.5, 0, 0), 0, 0); corpo(Vector3(1.5, 0, -2), 0, 0)
		tela(0.09 if cena == "tela_lento" else 0.2, 1.0)
	if OS.get_environment("OLHO") == "fora": cam.position = Vector3(2.0, 1.6, 13.5); cam.look_at(Vector3(0, 1.4, 0))
	if OS.get_environment("OLHO") == "dentro": cam.position = Vector3(0.5, 1.6, 1.5); cam.look_at(Vector3(-2, 1.3, -6))
	if OS.get_environment("OLHO") == "baixo": cam.position = Vector3(-7.5, 0.9, 6.5); cam.look_at(Vector3(-3.5, 0.9, 4.2)); cam.fov = 50
	await get_tree().create_timer(0.6).timeout
	get_viewport().get_texture().get_image().save_png("res://shot_%s.png" % cena)
	get_tree().quit()
