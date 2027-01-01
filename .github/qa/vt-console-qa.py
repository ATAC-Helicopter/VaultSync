import re
from pathlib import Path

def console_rows(frame, font):
    glyph_bytes = bytes(int(value, 16) for value in re.findall(r"^\s*0x([0-9a-f]{2}),", font.read_text(), re.MULTILINE))
    if len(glyph_bytes) != 4096:
        raise ValueError("Unexpected kernel console font")
    glyphs = {glyph_bytes[n * 16:(n + 1) * 16]: chr(n) for n in range(32, 127)}
    with frame.open("rb") as image:
        if image.readline().strip() != b"P6":
            raise ValueError("Expected raw QEMU image")
        width, height = map(int, image.readline().split())
        if image.readline().strip() != b"255":
            raise ValueError("Expected 8-bit RGB pixels")
        pixels = image.read()
    if len(pixels) != width * height * 3:
        raise ValueError("Incomplete QEMU image")
    for y in range(0, height - 15, 16):
        row = []
        for x in range(0, width - 7, 8):
            bitmap = []
            for dy in range(16):
                offset = ((y + dy) * width + x) * 3
                byte = 0
                for red in pixels[offset:offset + 24:3]:
                    byte = (byte << 1) | int(red >= 120)
                bitmap.append(byte)
            row.append(glyphs.get(bytes(bitmap), "?"))
        yield "".join(row).rstrip()

if __name__ == "__main__":
    import sys
    for row in console_rows(Path(sys.argv[1]), Path(sys.argv[2])):
        if "disk capture" in row or "Type exactly" in row or "Source " in row:
            print(row)
