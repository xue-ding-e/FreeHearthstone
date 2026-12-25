"""Reject accidentally embedded local development roots, including panic locations in Rust."""
from pathlib import Path
import sys,os

def main():
    root=Path(__file__).resolve().parents[1]
    roots={str(p) for p in (Path.home(),root,root.parent)}
    roots.update(os.environ.get(key,'') for key in ('CARGO_HOME','RUSTUP_HOME','CARGO_TARGET_DIR','USERPROFILE'))
    terms={s.replace('\\','/') for s in roots if len(s)>5}
    terms.update(s.replace('/','\\') for s in list(terms))
    paths=[Path(n) for n in sys.argv[1:]]
    if not paths:raise SystemExit("expected built executable paths")
    for file in paths:
        if file.is_symlink() or file.stat().st_size>512*1024*1024:raise SystemExit("unexpected input")
        binary=file.read_bytes().lower()
        for term in terms:
            if any(term.lower().encode(enc) in binary for enc in ('utf8','utf-16-le')):
                raise SystemExit('build path found in '+file.name)
    print(f'PASS build path guard on {len(paths)} program binaries')
if __name__=='__main__':main()
