"""Checks tools/refpack.py: every layout of resources/layouts and its ui_add compressed and read back."""
import glob
import os
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
import dbpf          # noqa: E402
import refpack       # noqa: E402

for path in sorted(glob.glob(os.path.join(os.path.dirname(__file__), '..', 'resources', 'layouts', '*.xml'))
                   + glob.glob(os.path.join(os.path.dirname(__file__), '..', 'resources', 'layouts', 'ui_add', '*.xml'))):
    data = open(path, 'rb').read()
    started = time.time()
    packed = refpack.compress(data)
    assert dbpf.refpack(packed) == data, path
    print('%-40s %8d -> %7d  %.1fs' % (os.path.basename(path), len(data), len(packed), time.time() - started))
