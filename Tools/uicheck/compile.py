"""Compile-checks staged C# changes against the project's last Unity build, without opening Unity.

Usage: python -I compile.py <project_dir> <staging_dir> <out_dir> [--only-staged=Sub/Folder] Assembly1 [Assembly2 ...]

--only-staged compiles just the staged files under that folder of the (single) assembly, with the assembly's
references: a quick type-check of new code before the rest of the assembly has been ported to it.

<staging_dir> mirrors the project ("Assets/_Project/Scripts/UI/Foo.cs"). For each assembly (in dependency order) the
script takes Unity's own compiler response file from Library/Bee, swaps in staged copies of changed files, adds new
staged files that live under the assembly's folder, drops files listed in <staging_dir>/deleted.txt, points references
at assemblies rebuilt earlier in the same run, and runs Unity's bundled Roslyn compiler.
"""
import glob
import os
import re
import subprocess
import sys

UNITY = 'D:/Unity/6000.7.0f1/Editor/Data'
DOTNET = UNITY + '/DotNetSdk/dotnet.exe'


def find_csc():
    hits = glob.glob(UNITY + '/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll')
    if not hits:
        sys.exit('csc.dll not found under ' + UNITY)
    return sorted(hits)[-1]


def asmdef_dirs(project):
    out = {}
    for path in glob.glob(os.path.join(project, 'Assets', '**', '*.asmdef'), recursive=True):
        text = open(path, encoding='utf-8').read()
        m = re.search(r'"name"\s*:\s*"([^"]+)"', text)
        if m:
            out[m.group(1)] = os.path.relpath(os.path.dirname(path), project).replace('\\', '/')
    return out


def main():
    project, staging, out_dir = sys.argv[1], sys.argv[2], sys.argv[3]
    assemblies = [a for a in sys.argv[4:] if not a.startswith('--')]
    only = None
    for a in sys.argv[4:]:
        if a.startswith('--only-staged='):
            only = a.split('=', 1)[1].strip('/')
    os.makedirs(out_dir, exist_ok=True)
    csc = find_csc()
    dirs = asmdef_dirs(project)
    deleted = set()
    del_path = os.path.join(staging, 'deleted.txt')
    if os.path.exists(del_path):
        deleted = {l.strip().replace('\\', '/') for l in open(del_path, encoding='utf-8') if l.strip()}
    rsp_dir = glob.glob(os.path.join(project, 'Library', 'Bee', 'artifacts', '*.dag'))
    rsp_dir = [d for d in rsp_dir if os.path.exists(os.path.join(d, 'DominoSmash.UI.rsp'))
               and os.path.exists(os.path.join(d, 'DominoSmash.Editor.rsp'))]
    if not rsp_dir:
        sys.exit('No Unity compile response files found; open the project in Unity once.')
    # Editor and player configurations each leave a folder of response files, and older ones stay behind: use the
    # folder of Unity's latest editor compile (only editor folders have the Editor assembly).
    rsp_dir = max(rsp_dir, key=lambda d: os.path.getmtime(os.path.join(d, 'DominoSmash.UI.rsp')))
    rebuilt = {}
    failed = False
    for asm in assemblies:
        rsp = os.path.join(rsp_dir, asm + '.rsp')
        lines = open(rsp, encoding='utf-8').read().splitlines()
        folder = dirs.get(asm)
        sources, args = [], []
        for line in lines:
            s = line.strip()
            if not s:
                continue
            if s.startswith('-out:') or s.startswith('-refout:'):
                continue
            if s.startswith('"Assets/') and s.endswith('.cs"'):
                sources.append(s.strip('"'))
                continue
            if s.startswith('-r:'):
                ref = s[3:].strip('"')
                name = os.path.basename(ref).replace('.ref.dll', '').replace('.dll', '')
                if name in rebuilt:
                    s = '-r:"' + rebuilt[name] + '"'
            args.append(s)
        staged_sources = []
        if folder:
            for path in glob.glob(os.path.join(staging, folder, '**', '*.cs'), recursive=True):
                rel = os.path.relpath(path, staging).replace('\\', '/')
                staged_sources.append(rel)
        final = []
        if only is not None:
            sources = []
            staged_sources = [r for r in staged_sources if r.startswith(folder + '/' + only + '/')]
        for src in sources:
            if src in deleted:
                continue
            staged = os.path.join(staging, src)
            final.append(staged.replace('\\', '/') if os.path.exists(staged) else src)
        for rel in staged_sources:
            if rel not in sources and rel not in deleted:
                final.append(os.path.join(staging, rel).replace('\\', '/'))
        out_dll = os.path.join(out_dir, asm + '.dll').replace('\\', '/')
        out_ref = os.path.join(out_dir, asm + '.ref.dll').replace('\\', '/')
        args += ['-out:"' + out_dll + '"', '-refout:"' + out_ref + '"']
        args += ['"' + f + '"' for f in final]
        tmp_rsp = os.path.join(out_dir, asm + '.rsp')
        with open(tmp_rsp, 'w', encoding='utf-8') as f:
            f.write('\n'.join(args))
        proc = subprocess.run([DOTNET, 'exec', csc, '/noconfig', '@' + tmp_rsp], cwd=project, capture_output=True, text=True)
        msgs = [l for l in (proc.stdout + proc.stderr).splitlines() if ': error ' in l or ': warning CS' in l]
        errors = [l for l in msgs if ': error ' in l]
        warnings = [l for l in msgs if ': warning CS' in l and 'CS1701' not in l]
        staged_count = sum(1 for f in final if f.startswith(staging.replace('\\', '/')))
        print('%-24s %s  (%d files, %d staged, %d warnings)' % (asm, 'OK' if proc.returncode == 0 else 'FAILED', len(final), staged_count, len(warnings)))
        for l in errors[:60]:
            print('   ', l.replace(staging.replace('\\', '/') + '/', ''))
        for l in warnings[:15]:
            print('   ', l.replace(staging.replace('\\', '/') + '/', ''))
        if proc.returncode != 0:
            failed = True
            if not errors:
                print(proc.stdout[-3000:], proc.stderr[-3000:])
            break
        rebuilt[asm] = out_ref
    sys.exit(1 if failed else 0)


if __name__ == '__main__':
    main()
