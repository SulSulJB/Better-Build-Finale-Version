"""Prints the source files the Visual Studio project compiles (for tools/build.sh)."""
import re
import sys

text = open(sys.argv[1], encoding='utf-8-sig').read()
print(' '.join(name.replace('\\', '/') for name in re.findall(r'<Compile Include="([^"]+)"', text)))
