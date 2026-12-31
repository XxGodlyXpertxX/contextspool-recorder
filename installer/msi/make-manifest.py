"""Inventory a reviewed payload without modifying it. Python 3.11+."""
import argparse
import hashlib
import json
from pathlib import Path
import stat

parser = argparse.ArgumentParser()
parser.add_argument('--payload', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True)
args = parser.parse_args()
root = args.payload.resolve()
out = args.output.resolve()
if not root.is_dir() or out.is_relative_to(root) or out.exists():
    parser.error('Use an existing payload and a new manifest path outside it.')
if args.payload.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
    parser.error('Redirected payload root is not allowed.')
files = {}
def visit(directory):
    for path in sorted(directory.iterdir()):
        if path.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError(f'Redirected entry: {path}')
        if path.is_dir():
            visit(path)
        elif path.is_file():
            name = path.relative_to(root).as_posix()
            if name.split('/')[0] not in ('Studio', 'Reporter', 'runtime', 'Notices'):
                raise ValueError(f'Unexpected payload path: {name}')
            with path.open('rb') as f:
                files[name] = hashlib.file_digest(f, 'sha256').hexdigest()
        else:
            raise ValueError(f'Unexpected entry: {path}')
visit(root)
if not files:
    parser.error('Payload is empty.')
with out.open('x', encoding='utf-8') as f:
    json.dump({'files': files}, f, indent=2)
    f.write('\n')
