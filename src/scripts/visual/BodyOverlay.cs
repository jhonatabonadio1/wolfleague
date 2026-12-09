using Godot;
using System.Collections.Generic;

/// <summary>
/// A passada por cima da malha (<see cref="GeometryInstance3D.MaterialOverlay"/>)
/// é uma só, e três efeitos querem ela nos corpos: o brilho do lobo
/// (<see cref="WolfFx"/>, a "aura"), a borda (<see cref="Silhouette"/>,
/// do time ou de quem te matou) e a crosta de gelo de quem foi pego
/// (<see cref="IceCrust"/>). Cada um diz o seu aqui e esta classe junta os
/// três — um como passada seguinte do outro, nesta ordem: brilho, borda,
/// gelo. Até 19/11 o lobo, ligando e desligando o brilho, apagava a borda
/// dele; até 08/12 a crosta de gelo não aparecia em ninguém, porque todo
/// corpo em jogo já tem a borda do time e ela só entrava em malha sem nada
/// por cima.
///
/// A última camada da fila entra como ela é (não é copiada): quem a anima
/// mudando parâmetros do material (o gelo crescendo e derretendo) continua
/// mandando nela. As de antes são copiadas para receber a seguinte.
/// </summary>
public static class BodyOverlay
{
	private const string AuraKey = "overlay_aura", EdgeKey = "overlay_borda", IceKey = "overlay_gelo";
	private static readonly string[] Order = { AuraKey, EdgeKey, IceKey };
	private static readonly Dictionary<string, Material> Mixed = new();

	public static void SetAura(GeometryInstance3D mesh, Material aura) => Set(mesh, AuraKey, aura);

	public static void SetEdge(GeometryInstance3D mesh, Material edge) => Set(mesh, EdgeKey, edge);

	public static void SetIce(GeometryInstance3D mesh, Material ice) => Set(mesh, IceKey, ice);

	public static Material Edge(GeometryInstance3D mesh) => Get(mesh, EdgeKey);

	public static Material Aura(GeometryInstance3D mesh) => Get(mesh, AuraKey);

	public static Material Ice(GeometryInstance3D mesh) => Get(mesh, IceKey);

	/// <summary>A malha tem algo por cima que não veio daqui (a máscara dos
	/// braços em primeira pessoa, por exemplo): quem não a conhece não mexe.</summary>
	public static bool Foreign(GeometryInstance3D mesh) =>
		mesh.MaterialOverlay != null && Aura(mesh) == null && Edge(mesh) == null && Ice(mesh) == null;

	/// <summary>Esquece as misturas feitas com <paramref name="material"/>
	/// (um material de vida curta, como a crosta de cada corpo).</summary>
	public static void Forget(Material material)
	{
		if (material == null) return;
		string id = material.GetInstanceId().ToString();
		var gone = new List<string>();
		foreach (string key in Mixed.Keys)
			if (System.Array.IndexOf(key.Split('+'), id) >= 0) gone.Add(key);
		foreach (string key in gone) Mixed.Remove(key);
	}

	private static Material Get(GeometryInstance3D mesh, string key) =>
		mesh.HasMeta(key) ? mesh.GetMeta(key).As<Material>() : null;

	private static void Set(GeometryInstance3D mesh, string key, Material material)
	{
		if (!GodotObject.IsInstanceValid(mesh) || Get(mesh, key) == material) return;
		if (material == null) mesh.RemoveMeta(key);
		else mesh.SetMeta(key, material);

		var layers = new List<Material>();
		foreach (string each in Order)
			if (Get(mesh, each) is Material layer && GodotObject.IsInstanceValid(layer)) layers.Add(layer);
		mesh.MaterialOverlay = layers.Count == 0 ? null : layers.Count == 1 ? layers[0] : Mix(layers);
	}

	private static Material Mix(List<Material> layers)
	{
		string key = string.Join("+", layers.ConvertAll(layer => layer.GetInstanceId().ToString()));
		if (Mixed.TryGetValue(key, out Material mixed) && GodotObject.IsInstanceValid(mixed)) return mixed;

		// Cada camada (menos a última) é copiada com as passadas dela, e a
		// seguinte entra no fim da fila.
		mixed = null;
		Material last = null;
		for (int i = 0; i < layers.Count; i++)
		{
			Material next = i < layers.Count - 1 ? (Material)layers[i].Duplicate() : layers[i];
			if (last == null) mixed = next;
			else last.NextPass = next;
			last = next;
			if (i < layers.Count - 1)
				while (last.NextPass != null) last = last.NextPass = (Material)last.NextPass.Duplicate();
		}
		Mixed[key] = mixed;
		return mixed;
	}
}
