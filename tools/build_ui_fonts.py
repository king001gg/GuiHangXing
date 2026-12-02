"""Instantiate the bundled variable font at real UI weights for Unity TMP."""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont


def main():
    folder = Path(__file__).resolve().parents[1] / "GuiHangXing/Assets/Fonts"
    source = folder / "NotoSansSC-VF.ttf"
    license_lines = []
    with TTFont(source) as original:
        for name_id in (0, 13, 14):
            entry = original["name"].getDebugName(name_id)
            if entry:
                license_lines.append(entry)
    (folder / "NotoSansSC-LICENSE.txt").write_text(
        "\n\n".join(license_lines) + "\n\nUI instances generated from the bundled Noto Sans SC variable font at weights 400 and 600.\n",
        encoding="utf-8",
    )
    for weight, style in ((400, "Regular"), (600, "SemiBold")):
        output = folder / f"NotoSansSC-{style}.ttf"
        if output.exists():
            with TTFont(output) as existing:
                if "fvar" not in existing and existing["OS/2"].usWeightClass == weight and existing["name"].getDebugName(2) == style:
                    print(f"Verified {output.name}: static weight {weight}")
                    continue
        with TTFont(source) as variable:
            font = instantiateVariableFont(variable, {"wght": weight}, inplace=False, optimize=True)
            names = {1: "Noto Sans SC", 2: style, 4: f"Noto Sans SC {style}",
                     6: f"NotoSansSC-{style}", 16: "Noto Sans SC", 17: style}
            for record in list(font["name"].names):
                if record.nameID in names:
                    font["name"].setName(names[record.nameID], record.nameID, record.platformID, record.platEncID, record.langID)
            font["OS/2"].usWeightClass = weight
            font["OS/2"].fsSelection &= ~((1 << 0) | (1 << 5) | (1 << 6))
            if weight == 400:
                font["OS/2"].fsSelection |= 1 << 6
            font["head"].macStyle &= ~3
            font.save(output)
            font.close()
        with TTFont(output) as verified:
            assert "fvar" not in verified
            assert verified["OS/2"].usWeightClass == weight
            assert verified["name"].getDebugName(2) == style
        print(f"Generated {output.name}: static weight {weight}")


if __name__ == "__main__":
    main()
