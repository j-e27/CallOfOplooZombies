"""Writes Unity .meta files for generated assets. The GUID follows from the path, and an existing one is kept."""
import hashlib
import os
import re

TEXTURE = """TextureImporter:
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb}
    mipMapsPreserveCoverage: {cut}
    alphaTestReferenceValue: 0.4
  isReadable: 0
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 8
    mipBias: 0
    wrapU: {wrap}
    wrapV: {wrap}
    wrapW: {wrap}
  nPOTScale: 0
  compressionQuality: 50
  alphaUsage: 1
  alphaIsTransparency: {cut}
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 2
    compressionQuality: 50
    crunchedCompression: 0
    overridden: 0
"""


def write_meta(path, root, linear=False, cut=False, repeat=False):
    target = path + ".meta"
    guid = hashlib.md5(os.path.relpath(path, root).replace(os.sep, "/").encode()).hexdigest()
    if os.path.exists(target):
        guid = re.search(r"guid: (\w+)", open(target).read()).group(1)
    head = f"fileFormatVersion: 2\nguid: {guid}\n"
    if os.path.isdir(path):
        body = "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n"
    elif path.endswith((".png", ".jpg")):
        body = TEXTURE.format(srgb=int(not linear), cut=int(cut), wrap=0 if repeat else 1)
    elif path.endswith(".mat"):
        body = "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n"
    else:
        body = "TextScriptImporter:\n  externalObjects: {}\n" if path.endswith((".bytes", ".txt", ".md")) else \
            "DefaultImporter:\n  externalObjects: {}\n"
    open(target, "w", newline="\n").write(head + body)
