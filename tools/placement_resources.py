"""Writes the resources make_package.sh adds besides layouts, icons and texts, and prints
the --resource and --name arguments of package_update.py for them:

    python3 tools/placement_resources.py REPOSITORY_ROOT OUT_FOLDER

- the trigger tables of resources/triggers (type F0FF5598; the game finds a table by the
  FNV-64 hash of its name, lower case);
- the placement module's size resources (tools/placement/scale_resources.py: the blends
  that size and move the carrier's root bone, and the carrier's slot).
"""
import importlib.util
import os
import sys

TRIGGERS = 0xF0FF5598


def fnv64(text):
    h = 0xCBF29CE484222325
    for c in text.lower().encode('ascii'):
        h = ((h * 0x00000100000001B3) & 0xFFFFFFFFFFFFFFFF) ^ c
    return h


def main():
    root, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    args = []
    folder = os.path.join(root, 'resources', 'triggers')
    for name in sorted(os.listdir(folder)):
        if name.endswith('.triggers'):
            args.append('--resource %08X:%08X:%016X=%s' % (TRIGGERS, 0, fnv64(name[:-len('.triggers')]),
                                                             os.path.join(folder, name)))
            args.append('--name %016X=%s' % (fnv64(name[:-len('.triggers')]), name[:-len('.triggers')]))
    spec = importlib.util.spec_from_file_location(
        'scale_resources', os.path.join(root, 'tools', 'placement', 'scale_resources.py'))
    scale = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(scale)
    # The names S3PE shows for the size resources (they are not stored under a name's hash).
    names = {scale.FACE[2]: 'BetterBuild_Size_Face', scale.VPXY[2]: 'BetterBuild_Size_Vpxy',
             scale.BOND[2]: 'BetterBuild_Size_Bond', scale.RSLT[2]: 'BetterBuild_Size_Slot'}
    for axis, keys in zip('XYZ', scale.TRANSLATIONS):
        for part, key in zip(('Face', 'Vpxy', 'Bond'), keys):
            names[key[2]] = 'BetterBuild_Offset_%s_%s' % (axis, part)
    for (kind, group, instance), data in scale.resources():
        path = os.path.join(out, '%08X_%08X_%016X.bin' % (kind, group, instance))
        with open(path, 'wb') as f:
            f.write(data)
        args.append('--resource %08X:%08X:%016X=%s' % (kind, group, instance, path))
        args.append('--name %016X=%s' % (instance, names[instance]))
    print(' '.join(args))


if __name__ == '__main__':
    main()
