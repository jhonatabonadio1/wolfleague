extends Node3D
# Maquete do uivo de gelo (IceFx.Flurry/SnowBurst), das mãos acesas/apagadas (lobo.gdshader, neon_level) e do golpe da ultimate.
func mat(nome: String, p: Dictionary = {}) -> ShaderMaterial:
	var m := ShaderMaterial.new(); m.shader = load("res://src/assets/efeitos/" + nome + ".gdshader")
	for k in p: m.set_shader_parameter(k, p[k])
	return m

func flocos(qtd: int, vida: float, grao: float, tam_min: float, tam_max: float) -> CPUParticles3D:
	var f := CPUParticles3D.new()
	f.amount = qtd; f.lifetime = vida; f.preprocess = vida
	var q := QuadMesh.new(); q.size = Vector2(1, 1); f.mesh = q
	f.material_override = mat("gelo_floco", {"grao": grao, "forca": 1.8})
	f.emission_shape = CPUParticles3D.EMISSION_SHAPE_RING; f.emission_ring_axis = Vector3.UP
	f.emission_ring_radius = 1.25; f.emission_ring_inner_radius = 0.45; f.emission_ring_height = 0.3
	f.direction = Vector3.UP; f.spread = 22.0
	f.initial_velocity_min = 0.9; f.initial_velocity_max = 2.3
	f.gravity = Vector3(0, -0.35, 0)
	f.tangential_accel_min = 1.6; f.tangential_accel_max = 3.4
	f.radial_accel_min = -1.2; f.radial_accel_max = -0.3
	f.angle_min = 0.0; f.angle_max = 360.0; f.angular_velocity_min = -140.0; f.angular_velocity_max = 140.0
	f.scale_amount_min = tam_min; f.scale_amount_max = tam_max
	f.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return f

func _ready() -> void:
	var cena: String = OS.get_environment("CENA")
	var env := Environment.new(); env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.20, 0.23, 0.28); env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.7, 0.75, 0.85); env.ambient_light_energy = 0.8
	env.glow_enabled = true; env.glow_hdr_threshold = 1.0; env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sol := DirectionalLight3D.new(); sol.rotation_degrees = Vector3(-40, 150, 0); add_child(sol)
	var piso := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(80, 80); piso.mesh = pm
	var mp := StandardMaterial3D.new(); mp.albedo_color = Color(0.22, 0.24, 0.28); piso.material_override = mp; add_child(piso)
	var lobo: Node3D = load("res://lobo_gelo.glb").instantiate(); add_child(lobo)
	# o material do jogo (WolfSkin): lobo.gdshader com as texturas do arquivo
	var nivel := 1.0 if OS.get_environment("MAOS") == "" else float(OS.get_environment("MAOS"))
	for mi in lobo.find_children("*", "MeshInstance3D", true, false):
		var src: BaseMaterial3D = mi.get_active_material(0)
		var m := ShaderMaterial.new(); m.shader = load("res://src/assets/efeitos/lobo.gdshader")
		m.set_shader_parameter("albedo_tex", src.albedo_texture); m.set_shader_parameter("normal_tex", src.normal_texture)
		m.set_shader_parameter("orm_tex", src.roughness_texture); m.set_shader_parameter("emission_tex", src.emission_texture)
		m.set_shader_parameter("roughness", src.roughness); m.set_shader_parameter("metallic", src.metallic); m.set_shader_parameter("masks", 1.0)
		mi.set_surface_override_material(0, m)
		mi.set_instance_shader_parameter("neon_level", nivel)
		mi.set_instance_shader_parameter("neon_boost", 0.85 if nivel > 0.9 else 0.0)
		mi.set_instance_shader_parameter("frost_glow", float(OS.get_environment("GELO")))
	if cena == "uivo":
		var raiz := Node3D.new(); add_child(raiz); raiz.position = Vector3(0, 0.1, 0)
		raiz.add_child(flocos(90, 1.5, 0.0, 0.06, 0.19))
		raiz.add_child(flocos(130, 1.2, 1.0, 0.015, 0.04))
		var luz := OmniLight3D.new(); luz.light_color = Color(0.3, 0.7, 1.0); luz.light_energy = 2.6; luz.omni_range = 6.0; luz.position = Vector3(0, 1.2, 0); add_child(luz)
		var plano := PlaneMesh.new(); plano.size = Vector2(3.8, 3.8)
		var ch := MeshInstance3D.new(); ch.mesh = plano; ch.material_override = mat("gelo_chao", {"aviso": 1.0, "congelado": 0.8, "some": 0.0, "raio": 1.9}); ch.position = Vector3(0, 0.05, 0); add_child(ch)
	var cam := Camera3D.new(); add_child(cam); cam.fov = 50
	var vistas := {"tq": [Vector3(-2.6, 1.7, 3.4), Vector3(0, 1.0, 0)], "costas": [Vector3(1.0, 2.0, -3.6), Vector3(0, 1.0, 0)], "longe": [Vector3(4, 1.6, 14), Vector3(0, 1.0, 0)]}
	if cena == "maos": vistas = {"tq": [Vector3(-1.6, 1.3, 2.4), Vector3(0, 0.95, 0)]}
	if cena == "costas": vistas = {"costas": [Vector3(0.5, 1.6, -1.7), Vector3(0, 1.2, 0)], "lado": [Vector3(-2.0, 1.3, -0.5), Vector3(0, 1.2, 0)], "tq": [Vector3(-1.2, 1.7, -1.5), Vector3(0, 1.2, 0)], "frente": [Vector3(0.8, 1.5, 2.6), Vector3(0, 1.1, 0)]}
	for v in vistas:
		cam.position = vistas[v][0]; cam.look_at(vistas[v][1])
		await get_tree().create_timer(0.5).timeout
		get_viewport().get_texture().get_image().save_png("res://uivo_%s_%s.png" % [cena, v])
	get_tree().quit()
