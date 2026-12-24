"""Writes the URP Lit materials that code loads from Resources.

A shipped build only keeps the shader variants that some material asset uses, so every look that
code creates at runtime needs one of these to start from.
"""
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, os.path.join(ROOT, "tools/characters"))
from unity_meta import write_meta  # noqa: E402

BASE = open(os.path.join(ROOT, "Game/Assets/Oploo/Frame.mat")).read()


def material(path, keywords, colour=(1, 1, 1, 1), smooth=1., metal=0., bump=1., cut=False, glass=False,
             both=False, emission=None):
    name = os.path.splitext(os.path.basename(path))[0]
    text = re.sub(r"m_Texture: \{fileID: 2800000[^}]*\}", "m_Texture: {fileID: 0}", BASE)
    text = text.replace("m_Name: Frame", "m_Name: " + name)
    text = re.sub(r"m_ValidKeywords:\n(  - .*\n)+", "m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in sorted(keywords)), text)

    def put(key, value):
        nonlocal text
        text, n = re.subn(rf"(    - {key}: ).*", rf"\g<1>{value}", text)
        assert n, key
    put("_Smoothness", smooth)
    put("_Metallic", metal)
    put("_BumpScale", bump)
    c = "{r: %g, g: %g, b: %g, a: %g}" % tuple(colour)
    put("_BaseColor", c)
    put("_Color", c)
    if emission:
        put("_EmissionColor", "{r: %g, g: %g, b: %g, a: 1}" % tuple(emission))
        text = text.replace("m_LightmapFlags: 4", "m_LightmapFlags: 2")
    if both:
        put("_Cull", 0)
        text = text.replace("m_DoubleSidedGI: 0", "m_DoubleSidedGI: 1")
    if cut:
        put("_AlphaClip", 1)
        put("_AlphaToMask", 1)
        put("_Cutoff", .4)
        text = text.replace("m_CustomRenderQueue: -1", "m_CustomRenderQueue: 2450").replace("RenderType: Opaque", "RenderType: TransparentCutout")
    if glass:
        for key, value in (("_Surface", 1), ("_SrcBlend", 1), ("_DstBlend", 10), ("_SrcBlendAlpha", 1),
                           ("_DstBlendAlpha", 10), ("_ZWrite", 0)):
            put(key, value)
        text = text.replace("m_CustomRenderQueue: -1", "m_CustomRenderQueue: 3000").replace("RenderType: Opaque", "RenderType: Transparent")
        text = text.replace("  - MOTIONVECTORS\n", "  - DepthOnly\n  - SHADOWCASTER\n  - MOTIONVECTORS\n")
    path = os.path.join(ROOT, "Game/Assets/Oploo/Resources", path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, "w", newline="\n").write(text)
    write_meta(path, ROOT)


FULL = ["_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP"]
if __name__ == "__main__":
    material("Hollow/Infected.mat", FULL)
    material("Arms/Gun.mat", FULL)
    material("Arms/Glass.mat", ["_SURFACE_TYPE_TRANSPARENT", "_ALPHAPREMULTIPLY_ON"], (.55, .72, .78, .10), smooth=.96, glass=True)
    material("Hollow/InfectedHair.mat", ["_ALPHATEST_ON"], smooth=.3, cut=True, both=True)
