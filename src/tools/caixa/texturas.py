"""As texturas da caixa de recompensa: fotografia de material de verdade.

Jhon, 11/12: "a textura da caixa não está boa, procure texturas na internet,
deixe-a mais realista e profissional". A caixa era pintada só por conta
(ruído): faltava o que só a fotografia tem — o risco de verdade na tinta, o
escovado do aço, a mancha de dedo no ouro. Quatro conjuntos do ambientCG
(ambientcg.com), todos **CC0** (uso comercial livre, sem crédito obrigatório;
estão na tela de créditos assim mesmo):

    tinta   PaintedMetal002   tinta azul riscada e lascada (a cor é trocada pela da caixa)
    aco     Metal009          aço escovado
    ouro    Metal048B         ouro com marcas de dedo
    preto   Metal027          aço com pintura eletrostática preta

A matéria-prima (1K, JPG) fica em src/assets/pacotes/ambientcg/<id>/, fora do
git (docs/PACOTES.md); o que falta é baixado na hora. O que o jogo usa são
cópias de 512 px em src/assets/ui/caixa/texturas/<nome>_{cor,aspereza,normal}.jpg
(o palco da abertura, LootStage, lê pelos três lados da peça: o modelo não
tem mapa de textura). A foto de loja (caixa.py) usa a matéria-prima.

    /Applications/Blender.app/Contents/MacOS/Blender -b -P src/tools/caixa/texturas.py

refaz as cópias do jogo e escreve as médias de cada conjunto — que estão em
`MEDIAS` aqui e em `LootStage.World.cs` (`Skins`): é dividindo pela média
que a textura vira "detalhe" e aceita a cor que a peça quiser.
"""
import io
import pathlib
import urllib.request
import zipfile

RAIZ = pathlib.Path(__file__).resolve().parents[3]
PACOTES = RAIZ / "src/assets/pacotes/ambientcg"
JOGO = RAIZ / "src/assets/ui/caixa/texturas"
LADO = 512

CONJUNTOS = {"tinta": "PaintedMetal002", "aco": "Metal009", "ouro": "Metal048B", "preto": "Metal027"}

# A média de cada conjunto: a cor (linear) e a aspereza. Escritas por este roteiro.
MEDIAS = {
	"tinta": ((0.0537, 0.1605, 0.7778), 0.209),
	"aco": ((0.2884, 0.2990, 0.3139), 0.469),
	"ouro": ((0.9655, 0.7500, 0.3234), 0.144),
	"preto": ((0.0274, 0.0262, 0.0351), 0.649),
}

MAPAS = {"cor": "Color", "aspereza": "Roughness", "normal": "NormalGL", "relevo": "Displacement"}


def garantir(nome):
	"""Os arquivos de um conjunto na pasta da matéria-prima (baixa o que falta).
	Devolve {"cor": caminho, "aspereza": ..., "normal": ..., "relevo": ...}."""
	ident = CONJUNTOS[nome]
	pasta = PACOTES / ident
	achados = {mapa: pasta / f"{ident}_1K-JPG_{sufixo}.jpg" for mapa, sufixo in MAPAS.items()}
	if not all(p.exists() for p in achados.values()):
		pasta.mkdir(parents=True, exist_ok=True)
		pedido = urllib.request.Request(f"https://ambientcg.com/get?file={ident}_1K-JPG.zip", headers={"User-Agent": "texture-fetch/1.0"})
		with urllib.request.urlopen(pedido, timeout=120) as resposta:
			pacote = zipfile.ZipFile(io.BytesIO(resposta.read()))
		for item in pacote.namelist():
			if item.endswith(".jpg"):
				(pasta / pathlib.Path(item).name).write_bytes(pacote.read(item))
		print("baixado:", ident)
	return achados


def limpar(caminho):
	"""Tira do JPEG os blocos de câmera e de perfil de cor (APP1 e APP2) que o
	Blender grava: o de câmera vem vazio, e o Godot recusa o arquivo por ele
	("Error loading image")."""
	dados = caminho.read_bytes()
	saida, i = bytearray(dados[:2]), 2
	while i + 4 <= len(dados) and dados[i] == 0xFF and dados[i + 1] != 0xDA:
		tamanho = 2 + int.from_bytes(dados[i + 2:i + 4], "big")
		if dados[i + 1] not in (0xE1, 0xE2):
			saida += dados[i:i + tamanho]
		i += tamanho
	caminho.write_bytes(bytes(saida) + dados[i:])


def copiar():
	"""Refaz as cópias de 512 px do jogo e escreve as médias. Dentro do Blender."""
	import bpy
	import numpy as np

	JOGO.mkdir(parents=True, exist_ok=True)
	for nome in CONJUNTOS:
		arquivos = garantir(nome)
		for mapa in ("cor", "aspereza", "normal"):
			imagem = bpy.data.images.load(str(arquivos[mapa]))
			w, h = imagem.size
			px = np.empty(w * h * 4, dtype=np.float32)
			imagem.pixels.foreach_get(px)
			bpy.data.images.remove(imagem)
			passo = w // LADO
			px = px.reshape(h, w, 4)[:LADO * passo, :LADO * passo].reshape(LADO, passo, LADO, passo, 4).mean(axis=(1, 3))
			px[..., 3] = 1.0
			if mapa == "cor":
				linear = np.where(px[..., :3] <= 0.04045, px[..., :3] / 12.92, ((px[..., :3] + 0.055) / 1.055) ** 2.4)
				print(f'\t"{nome}" cor (linear):', tuple(round(float(x), 4) for x in linear.mean(axis=(0, 1))))
			elif mapa == "aspereza":
				print(f'\t"{nome}" aspereza:', round(float(px[..., 0].mean()), 3))
			copia = bpy.data.images.new(f"{nome}_{mapa}", LADO, LADO)
			copia.pixels.foreach_set(px.ravel())
			copia.filepath_raw = str(JOGO / f"{nome}_{mapa}.jpg")
			copia.file_format = "JPEG"
			copia.save(quality=90)
			bpy.data.images.remove(copia)
			limpar(JOGO / f"{nome}_{mapa}.jpg")
			# Com mipmaps (a textura fica pequena na tela e cintilava sem eles) e sem
			# compressão de placa (o mapa de normal é lido pelos canais, cru).
			importar = JOGO / f"{nome}_{mapa}.jpg.import"
			if not importar.exists():
				importar.write_text('[remap]\n\nimporter="texture"\ntype="CompressedTexture2D"\n\n[params]\n\n'
					'compress/mode=0\nmipmaps/generate=true\ndetect_3d/compress_to=0\n')
		print("copiado:", nome)


if __name__ == "__main__":
	copiar()
