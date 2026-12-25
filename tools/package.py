"""Monta dist/Intercolonial-<versão>.zip a partir de out/release e confere o conteúdo."""
import pathlib
import re
import sys
import zipfile

root = pathlib.Path(__file__).resolve().parent.parent
DEV_MARKS = ["Marina", "intercolonial-dev", "DevTools", "sem-steam", "jogo-antigo"]


def version(path, pattern):
    return re.search(pattern, (root / path).read_text(encoding="utf-8")).group(1)


versions = {
    "src/Mod.cs": version("src/Mod.cs", r'Version = "([\d.]+)"'),
    "Intercolonial.csproj": version("Intercolonial.csproj", r"<Version>([\d.]+)<"),
    "assets/mod_info.yaml": version("assets/mod_info.yaml", r'version: "([\d.]+)"'),
    "assets/LEIA-ME.md": version("assets/LEIA-ME.md", r"Versão de teste (\d+\.\d+\.\d+)"),
    "assets/READ-ME.md": version("assets/READ-ME.md", r"Test version (\d+\.\d+\.\d+)"),
}
if len(set(versions.values())) != 1:
    sys.exit(f"As versões não batem: {versions}")

dll = (root / "out/release/Intercolonial.dll").read_bytes()
found = [m for m in DEV_MARKS if m.encode() in dll or m.encode("utf-16-le") in dll]
if found:
    sys.exit(f"A DLL tem ferramentas de teste: {found}")
if versions["src/Mod.cs"].encode("utf-16-le") not in dll:
    sys.exit("A DLL é de outra versão. Compile de novo.")

target = root / f"dist/Intercolonial-{versions['src/Mod.cs']}.zip"
target.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as z:
    z.write(root / "out/release/Intercolonial.dll", "Intercolonial/Intercolonial.dll")
    for name in ["LEIA-ME.md", "READ-ME.md", "mod.yaml", "mod_info.yaml"]:
        z.write(root / "assets" / name, f"Intercolonial/{name}")
    z.write(root / "LICENSE", "Intercolonial/LICENSE")
print(target)
