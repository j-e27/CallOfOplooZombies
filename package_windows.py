"""Package only the built Windows player, its runtime and player notes."""
from pathlib import Path
from argparse import ArgumentParser
from zipfile import ZipFile, ZIP_DEFLATED


def package(survival=False):
    root = Path(__file__).resolve().parent
    output = root / 'Build'
    if survival:
        output /= 'Survival'
    player = output / 'Windows'
    name = 'Call of Oploo Zombies'
    runtime = ['D3D12', 'MonoBleedingEdge', name + '_Data']
    required = [name + '.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe']
    for path in [*required, name + '_Data/level0', name + '_Data/Managed/Assembly-CSharp.dll']:
        if not (player / path).is_file():
            raise FileNotFoundError(f'Build the Windows player first. Missing {path}')
    files = [player / item for item in required]
    files += [file for file in player.glob('*.dll') if file.name not in required]
    for folder in runtime:
        files.extend(p for p in (player / folder).rglob('*') if p.is_file())
    target = player.parent / (name + '.zip')
    pending = target.with_suffix('.zip.tmp')
    with ZipFile(pending, 'w', compression=ZIP_DEFLATED, compresslevel=5) as archive:
        for file in sorted(files):
            archive.write(file, file.relative_to(player).as_posix())
        archive.write(root / 'Windows-Readme.txt', 'Readme.txt')
        archive.write(root / 'Survival-guide.md', 'Survival-guide.md')
    with ZipFile(pending) as archive:
        bad = archive.testzip()
        if bad:
            raise ValueError(f'Failed CRC check for {bad}')
    pending.replace(target)
    print(target, len(files)+2, 'files,', target.stat().st_size, 'bytes')


if __name__ == '__main__':
    parser = ArgumentParser()
    parser.add_argument('--survival', action='store_true', help='Package Build/Survival/Windows')
    package(parser.parse_args().survival)
