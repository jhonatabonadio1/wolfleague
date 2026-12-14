#!/usr/bin/env python3
"""
As texturas de fotografia do material das superfícies (``assets/mapas/detalhe/superficie.gdshader``, o caminho
``foto``): junta os conjuntos do Poly Haven (CC0) em três mosaicos de 5 × 4 camadas de 1024 px, que o Godot importa como
Texture2DArray —

    assets/mapas/detalhe/foto_c.jpg   a cor de cada camada **dividida pela cor média dela** (0,5 = a média): o material
                                      multiplica a cor da paleta do kit por isto, e o tijolo de fotografia sai da cor que
                                      o kit pintou a parede
    assets/mapas/detalhe/foto_n.jpg   o relevo (normal, convenção OpenGL)
    assets/mapas/detalhe/foto_a.jpg   oclusão (R), aspereza (G), metal (B)
    assets/mapas/detalhe/foto_medias.gdshaderinc   a cor média de cada camada (linear), para o material puxar a cor da
                                      paleta para a do material de verdade

    python3 src/tools/mapas/foto_texturas.py

A matéria-prima é ``src/assets/pacotes/polyhaven/texturas/<id>/<id>_{diff,nor_gl,arm}_1k.jpg`` (fora do git: baixa-se
de https://polyhaven.com/a/<id>, 1K, JPG; ``--baixar`` busca o que faltar). A ordem de ``CAMADAS`` é o número da camada
nas tabelas ``F1`` do shader: camada nova entra no fim, ou troca-se uma no lugar. Precisa de numpy e Pillow.
"""
import json
import os
import sys
import urllib.request

import numpy as np
from PIL import Image

AQUI = os.path.dirname(os.path.abspath(__file__))
RAIZ = os.path.dirname(os.path.dirname(AQUI))
PACOTES = os.path.join(RAIZ, "assets", "pacotes", "polyhaven", "texturas")
DESTINO = os.path.join(RAIZ, "assets", "mapas", "detalhe")
LADO, COLUNAS, LINHAS = 1024, 5, 4

# (o id no Poly Haven, o que é). A posição na lista é a camada.
CAMADAS = [
    ("asphalt_02", "asfalto rachado"),                  # 0
    ("concrete_pavement", "calçada de placas"),         # 1
    ("concrete_wall_008", "concreto liso de parede"),   # 2
    ("painted_plaster_wall", "reboco pintado"),         # 3
    ("worn_plaster_wall", "reboco gasto, descascando"), # 4
    ("red_brick_03", "tijolo vermelho"),                # 5
    ("green_metal_rust", "chapa pintada com ferrugem"), # 6
    ("weathered_brown_planks", "tábuas gastas"),        # 7
    ("brown_planks_09", "tábuas"),                      # 8
    ("roof_slates_02", "ardósia de telhado"),           # 9
    ("bitumen", "manta de telhado plano"),              # 10
    ("bark_brown_02", "casca de árvore"),               # 11
    ("concrete_floor_worn_001", "piso de concreto gasto"),  # 12
    ("cobblestone_pavement", "calçamento de pedra"),    # 13
    ("painted_metal_shutter", "porta de enrolar"),      # 14
    ("concrete_pavement_02", "calçada de placas grandes"),  # 15
    ("container_side", "chapa ondulada de contêiner"),      # 16 (o Armazém, 11/12)
    ("painted_brick", "tijolo pintado (parede de galpão)"),  # 17 (o Armazém, 11/12)
]


def baixar(ident):
    pasta = os.path.join(PACOTES, ident); os.makedirs(pasta, exist_ok=True)
    with urllib.request.urlopen(f"https://api.polyhaven.com/files/{ident}", timeout=60) as r: arquivos = json.load(r)
    for mapa, chave in (("diff", "Diffuse"), ("nor_gl", "nor_gl"), ("arm", "arm")):
        destino = os.path.join(pasta, f"{ident}_{mapa}_1k.jpg")
        if not os.path.exists(destino):
            urllib.request.urlretrieve(arquivos[chave]["1k"]["jpg"]["url"], destino); print("  baixado:", destino)


def abrir(ident, mapa):
    return Image.open(os.path.join(PACOTES, ident, f"{ident}_{mapa}_1k.jpg")).convert("RGB").resize((LADO, LADO), Image.LANCZOS)


def linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def main(args):
    if "--baixar" in args:
        for ident, _ in CAMADAS: baixar(ident)
    assert len(CAMADAS) <= COLUNAS * LINHAS
    cor = Image.new("RGB", (LADO * COLUNAS, LADO * LINHAS), (128, 128, 128)); nor = Image.new("RGB", cor.size, (128, 128, 255)); arm = Image.new("RGB", cor.size, (255, 200, 0))
    medias = []
    for k, (ident, _) in enumerate(CAMADAS):
        onde = ((k % COLUNAS) * LADO, (k // COLUNAS) * LADO)
        c = np.asarray(abrir(ident, "diff"), float) / 255; media = c.reshape(-1, 3).mean(0)
        # a cor sobre a média, no espaço da tela (o shader desfaz: (2 × t)^2,2); o que passa do dobro satura
        cor.paste(Image.fromarray((np.clip(c / np.maximum(media, 1e-3) * 0.5, 0, 1) * 255 + 0.5).astype(np.uint8)), onde)
        nor.paste(abrir(ident, "nor_gl"), onde); arm.paste(abrir(ident, "arm"), onde)
        medias.append(linear(c).reshape(-1, 3).mean(0))
    for nome, img in (("foto_c", cor), ("foto_n", nor), ("foto_a", arm)):
        caminho = os.path.join(DESTINO, nome + ".jpg"); img.save(caminho, quality=92, subsampling=0)
        if not os.path.exists(caminho + ".import"):
            with open(caminho + ".import", "w", encoding="utf-8") as fh:
                fh.write('[remap]\n\nimporter="2d_array_texture"\ntype="CompressedTexture2DArray"\n\n[params]\n\ncompress/mode=2\ncompress/high_quality=true\n'
                         'compress/lossy_quality=0.7\ncompress/uastc_level=0\ncompress/rdo_quality_loss=0.0\ncompress/hdr_compression=1\ncompress/channel_pack=1\n'
                         f'mipmaps/generate=true\nmipmaps/limit=-1\nslices/horizontal={COLUNAS}\nslices/vertical={LINHAS}\n')
        print(f"  {nome}.jpg: {os.path.getsize(caminho) / 1e6:.1f} MB")
    with open(os.path.join(DESTINO, "foto_medias.gdshaderinc"), "w", encoding="utf-8") as fh:
        fh.write("// Escrito por src/tools/mapas/foto_texturas.py: a cor média (linear) de cada camada de fotografia.\n")
        fh.write(f"const vec3 FOTO_MEDIA[{COLUNAS * LINHAS}] = {{\n")
        linhas = [f"\tvec3({m[0]:.4f}, {m[1]:.4f}, {m[2]:.4f})" for m in medias] + ["\tvec3(0.5)"] * (COLUNAS * LINHAS - len(medias))
        fh.write(",\n".join(linhas) + "\n};\n")
    for k, ((ident, o_que), m) in enumerate(zip(CAMADAS, medias)): print(f"  {k:2d} {ident:28s} {o_que:28s} média {m.round(3)}")


if __name__ == "__main__":
    main(sys.argv[1:])
