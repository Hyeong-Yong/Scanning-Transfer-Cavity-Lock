#!/usr/bin/env python3
"""
제조사에 묶이지 않는 펌웨어 개발 환경 점검 / 설치 도구. 표준 라이브러리만 쓴다.

    python tools/setup_tools.py                     점검만 (아무것도 바꾸지 않는다)
    python tools/setup_tools.py --install           없는 것을 설치
    python tools/setup_tools.py --install nxp ti    프로젝트 기본 대신 고른 그룹만
    python tools/setup_tools.py --install all       모든 그룹
    python tools/setup_tools.py --build             이 프로젝트를 빌드
    python tools/setup_tools.py --list              그룹 목록

Windows 새 PC 는 tools/setup_windows.ps1 로 시작한다 (Python 이 없어도 된다).

    devtools.json   도구와 제조사 그룹 정의. 어느 프로젝트에서나 같다.
    project.json    이 저장소의 기본 그룹, SVD, 빌드 명령. 다른 프로젝트에서는 이것만 고친다.

zip 도구는 DEV_TOOLS_DIR (기본 C:/Dev/Tools, Linux/macOS 는 ~/dev-tools) 에 푼다.
"""
import argparse
import glob
import hashlib
import json
import os
import platform
import re
import shutil
import subprocess
import sys
import tarfile
import urllib.request
import webbrowser
import zipfile
from pathlib import Path

HERE   = Path(__file__).resolve().parent
ROOT   = HERE.parent
OS     = platform.system()
IS_WIN = OS == 'Windows'
TOOLS  = Path(os.environ.get('DEV_TOOLS_DIR') or ('C:/Dev/Tools' if IS_WIN else Path.home() / 'dev-tools'))

if IS_WIN:
    CUBE_DEFAULT = Path(os.environ.get('LOCALAPPDATA', '')) / 'stm32cube/bundles'
elif OS == 'Darwin':
    CUBE_DEFAULT = Path.home() / 'Library/Application Support/stm32cube/bundles'
else:
    CUBE_DEFAULT = Path.home() / '.local/share/stm32cube/bundles'
CUBE_BUNDLES = Path(os.environ.get('CUBE_BUNDLE_PATH') or CUBE_DEFAULT)


def say(msg=''):
    print(msg, flush=True)


def row(name, state, detail=''):
    say(f'   {name:22s} {state:10s} {detail}'.rstrip())


# ------------------------------------------------------------------ 찾기

def refresh_path():
    """설치 직후에는 이 프로세스의 PATH 가 옛것이므로 레지스트리에서 다시 읽는다."""
    if not IS_WIN:
        return
    import winreg
    parts = os.environ.get('PATH', '').split(os.pathsep)
    for root, key in ((winreg.HKEY_LOCAL_MACHINE, r'SYSTEM\CurrentControlSet\Control\Session Manager\Environment'),
                      (winreg.HKEY_CURRENT_USER, 'Environment')):
        try:
            with winreg.OpenKey(root, key) as k:
                value = winreg.QueryValueEx(k, 'Path')[0]
        except OSError:
            continue
        parts += [p for p in os.path.expandvars(value).split(os.pathsep) if p and p not in parts]
    os.environ['PATH'] = os.pathsep.join(parts)


def expand_dirs(patterns):
    values = {'TOOLS': str(TOOLS), 'HOME': str(Path.home())}
    found = []
    for pattern in patterns:
        try:
            path = re.sub(r'\{(.+?)\}', lambda m: values.get(m[1]) or os.environ[m[1]], pattern)
        except KeyError:        # 이 OS 에 없는 환경변수
            continue
        found += [Path(p) for p in sorted(glob.glob(path), reverse=True) if os.path.isdir(p)]
    return found


def find(tool):
    """(경로, 버전) 을 준다. 없으면 (None, None)."""
    dirs = expand_dirs(tool.get('dirs', []))
    if not tool['exe']:
        return (dirs[0], None) if dirs else (None, None)

    #-- PATH 의 것이 최소 버전보다 낮으면 설치 폴더의 것까지 본다
    path, version = None, None
    for where in [None] + [str(d) for d in dirs]:
        for name in tool['exe']:
            exe = shutil.which(name, path=where)
            if not exe:
                continue
            path, version = Path(exe), get_version(tool, exe)
            if is_ok(tool, version):
                return path, version
    return path, version


def get_version(tool, exe):
    if 'version' not in tool:
        return None
    try:
        res = subprocess.run([exe] + tool.get('args', ['--version']), capture_output=True, text=True, errors='replace', timeout=60)
    except (OSError, subprocess.TimeoutExpired):
        return None
    found = re.findall(tool['version'], res.stdout + res.stderr)
    return max(found, key=ver) if found and tool.get('args') else (found[0] if found else None)


def ver(text):
    return tuple(int(x) for x in text.split('.'))


def is_ok(tool, version):
    if 'version' not in tool:
        return True
    return version is not None and ver(version) >= ver(tool.get('min', '0'))


def installer(tool):
    return tool['install'].get(OS) or tool['install'].get('*')


# ------------------------------------------------------------------ 설치

def download(url, dest, sha256=None):
    say(f'   받는 중  {url}')
    dest.parent.mkdir(parents=True, exist_ok=True)
    part = dest.with_name(dest.name + '.part')
    digest = hashlib.sha256()
    req = urllib.request.Request(url, headers={'User-Agent': 'setup-tools'})
    with urllib.request.urlopen(req, timeout=60) as res, open(part, 'wb') as out:
        total = int(res.headers.get('Content-Length') or 0)
        done = shown = 0
        while chunk := res.read(1 << 20):
            out.write(chunk)
            digest.update(chunk)
            done += len(chunk)
            if total and done * 10 // total > shown:
                shown = done * 10 // total
                say(f'            {shown * 10:3d} %  ({done >> 20} / {total >> 20} MB)')
    if total and done != total:
        part.unlink()
        raise RuntimeError(f'다운로드가 중간에 끊겼다: {url}')
    if sha256 and digest.hexdigest() != sha256:
        part.unlink()
        raise RuntimeError(f'SHA-256 이 다르다. 파일을 버렸다: {url}')
    part.replace(dest)


def install_archive(spec):
    key = f'{OS}-{platform.machine().replace("AMD64", "x86_64")}'
    item = spec['files'].get(key)
    if not item:
        raise RuntimeError(f'{key} 용 배포본이 없다. 직접 설치하고 PATH 에 넣는다.')
    dest = TOOLS / spec['dest']
    if dest.exists():
        raise RuntimeError(f'{dest} 가 이미 있지만 쓸 수 없는 버전이다. 폴더 이름을 바꾼 뒤 다시 실행한다.')

    pkg = TOOLS / '_download' / item['url'].rsplit('/', 1)[1]
    download(item['url'], pkg, item['sha256'])
    say(f'   압축 해제  {dest}')
    tmp = TOOLS / '_tmp' / spec['dest']
    shutil.rmtree(tmp, ignore_errors=True)
    tmp.mkdir(parents=True)
    if pkg.suffix == '.zip':
        with zipfile.ZipFile(pkg) as z:
            z.extractall(tmp)
    else:
        with tarfile.open(pkg) as t:
            t.extractall(tmp, **({'filter': 'tar'} if hasattr(tarfile, 'tar_filter') else {}))
    #-- 최상위 폴더가 하나뿐이면 그 안을 dest 로 올린다
    items = list(tmp.iterdir())
    (items[0] if len(items) == 1 and items[0].is_dir() else tmp).replace(dest)
    shutil.rmtree(tmp, ignore_errors=True)
    pkg.unlink()


def install(tool):
    spec = installer(tool)
    say(f'\n-- {tool["name"]}')
    if spec['kind'] == 'winget':
        cmd = ['winget', 'install', '--id', spec['id'], '-e', '--silent',
               '--accept-package-agreements', '--accept-source-agreements']
        say('   ' + ' '.join(cmd))
        subprocess.run(cmd)     # 이미 최신이어도 0 이 아닐 수 있어, 성공 여부는 설치 뒤 다시 찾아서 판단한다
        refresh_path()
    elif spec['kind'] == 'archive':
        install_archive(spec)
    elif spec['kind'] == 'page':
        say('   자동 설치할 수 없다 (제조사 사이트에서 받아야 한다). 페이지를 연다.')
        say(f'   {spec["url"]}')
        if spec['text']:
            say(f'   {spec["text"]}')
        webbrowser.open(spec['url'])
    else:
        say(f'   직접 실행한다:  {spec["text"]}')


def set_user_env(name, value, append=False):
    """사용자 환경변수를 쓴다. append 는 PATH 처럼 뒤에 붙인다. Windows 만."""
    import ctypes
    import winreg
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, 'Environment') as k:
        try:
            old, kind = winreg.QueryValueEx(k, name)
        except OSError:
            old, kind = '', winreg.REG_EXPAND_SZ if append else winreg.REG_SZ
        if append:
            parts = [p for p in old.split(';') if p]
            if value.lower() in (os.path.expandvars(p).rstrip('\\').lower() for p in parts):
                return
            value = ';'.join(parts + [value])
        elif old == value:
            return
        winreg.SetValueEx(k, name, 0, kind, value)
    ctypes.windll.user32.SendMessageTimeoutW(0xFFFF, 0x1A, 0, 'Environment', 2, 5000, None)
    say(f'   환경변수 {name} 갱신')


def export_env(tool, exe):
    """TOOLS 아래에 푼 도구만 등록한다. 다른 방법으로 깐 것은 건드리지 않는다."""
    if TOOLS.resolve() not in exe.resolve().parents:
        return
    values = {k: str((exe.parent / rel).resolve()) for k, rel in tool.get('env', {}).items()}
    if IS_WIN:
        for k, v in values.items():
            set_user_env(k, v)
        if tool.get('user_path'):
            set_user_env('Path', str(exe.parent), append=True)
    else:
        for k, v in values.items():
            say(f'   셸 설정에 추가:  export {k}="{v}"')
        if tool.get('user_path'):
            say(f'   셸 설정에 추가:  export PATH="$PATH:{exe.parent}"')


# ------------------------------------------------------------------ VSCode 확장, ST 번들

def extensions(code, wanted, do_install):
    if not wanted:
        return True
    say('\n== VSCode 확장')
    if not code:
        row('code', '건너뜀', 'VSCode 를 설치한 뒤 다시 실행한다')
        return False

    def installed():
        res = subprocess.run([str(code), '--list-extensions'], capture_output=True, text=True, errors='replace')
        return res.stdout.lower().split()

    have = installed()
    if do_install:
        for ext in wanted:
            if ext.lower() not in have:
                subprocess.run([str(code), '--install-extension', ext])
        have = installed()
    ok = True
    for ext in wanted:
        hit = ext.lower() in have
        row(ext, 'OK' if hit else '없음')
        ok = ok and hit
    return ok


def find_cube():
    """STM32CubeIDE for VSCode 확장에 들어 있는 cube CLI."""
    exe = shutil.which('cube')
    if exe:
        return exe
    base = Path.home() / '.vscode/extensions'
    name = 'cube.exe' if IS_WIN else 'cube'
    hits = glob.glob(str(base / f'stmicroelectronics.stm32cube-ide-core-*/resources/binaries/*/*/{name}'))
    return max(hits, key=os.path.getmtime) if hits else None


def cube_wanted(project_dir):
    store = project_dir / '.settings/bundles.store.json'
    if not store.exists():
        return []
    return [(b['name'], b['version']) for b in json.loads(store.read_text(encoding='utf-8'))['bundles']]


def cube_bundles(project_dir, do_install):
    """프로젝트의 .settings 에 적힌 버전 그대로 ST 툴체인 / 프로그래머 / GDB 서버를 준비한다."""
    say('\n== ST 번들 (STM32CubeIDE for VSCode)')
    wanted = cube_wanted(project_dir)
    if not wanted:
        row('bundles', '건너뜀', f'{project_dir.name}/.settings 가 없다. VSCode 확장이 프로젝트를 열 때 받는다')
        return True

    def missing():
        return [b for b in wanted if not (CUBE_BUNDLES / b[0] / b[1]).is_dir()]

    if do_install and missing():
        cube = find_cube()
        if cube:
            subprocess.run([cube, 'bundle', 'install', '--yes', '--project'], cwd=project_dir)
        else:
            say('   cube 를 찾지 못했다. VSCode 를 한 번 열어 STM32 확장 설치를 끝낸 뒤 다시 실행한다.')
    lost = missing()
    for name, version in wanted:
        row(name, '없음' if (name, version) in lost else version)
    return not lost


# ------------------------------------------------------------------ 빌드

def build(project, dirs):
    env = dict(os.environ)
    env['PATH'] = os.pathsep.join([str(d) for d in dirs] + [env.get('PATH', '')])
    ok = True
    for job in project.get('build', []):
        say(f'\n== 빌드: {job["title"]}')
        if job.get('os', OS) != OS:
            say(f'   건너뜀 ({job["os"]} 에서만 빌드한다)')
            continue
        good = True
        for cmd in job['commands']:
            exe = shutil.which(cmd[0], path=env['PATH'])
            if not exe:
                say(f'   {cmd[0]} 이 없다')
            good = bool(exe) and subprocess.run([exe] + cmd[1:], cwd=ROOT / job['cwd'], env=env).returncode == 0
            if not good:
                break
        good = good and (ROOT / job['output']).exists()
        say(f'   {"성공" if good else "실패"}: {job["output"]}')
        ok = ok and good
    return ok


# ------------------------------------------------------------------ main

def main():
    for stream in (sys.stdout, sys.stderr):     # 한글 / 영문 콘솔 어디서도 출력 때문에 죽지 않게
        stream.reconfigure(errors='replace')
    if sys.version_info < (3, 8):
        sys.exit('Python 3.8 이상이 필요하다')

    groups  = json.loads((HERE / 'devtools.json').read_text(encoding='utf-8'))['groups']
    project = json.loads((HERE / 'project.json').read_text(encoding='utf-8'))

    ap = argparse.ArgumentParser(description='펌웨어 개발 환경 점검 / 설치')
    ap.add_argument('groups', nargs='*', help='그룹 이름 또는 all (없으면 project.json 의 기본)')
    ap.add_argument('--install', action='store_true', help='없는 것을 설치한다')
    ap.add_argument('--build', action='store_true', help='끝나고 이 프로젝트를 빌드한다')
    ap.add_argument('--list', action='store_true', help='그룹 목록을 보여 준다')
    args = ap.parse_args()

    if args.list:
        for key, group in groups.items():
            say(f'   {key:8s} {"*" if key in project["groups"] else " "} {group["title"]}')
        say('\n   * 이 프로젝트의 기본 그룹')
        return 0

    names = list(groups) if 'all' in args.groups else args.groups or project['groups']
    unknown = [n for n in names if n not in groups]
    if unknown:
        ap.error(f'모르는 그룹: {", ".join(unknown)} (있는 그룹: {", ".join(groups)}, all)')
    names = ['common'] + [n for n in dict.fromkeys(names) if n != 'common']

    refresh_path()
    say(f'== 도구 ({OS} {platform.machine()}, 그룹: {", ".join(names)})')
    if args.install and IS_WIN and not shutil.which('winget'):
        sys.exit("winget 이 없다. Microsoft Store 에서 '앱 설치 관리자' 를 설치한 뒤 다시 실행한다.")

    ok, paths, code, seen = True, [], None, set()
    failures = []
    for tool in (t for n in names for t in groups[n]['tools']):
        if tool['name'] in seen:
            continue
        seen.add(tool['name'])
        path, version = find(tool)
        if args.install and not (path and is_ok(tool, version)):
            try:
                install(tool)
            except (OSError, RuntimeError, zipfile.BadZipFile, tarfile.TarError) as e:
                say(f'   실패: {e}')
            path, version = find(tool)
        good = bool(path) and is_ok(tool, version)
        if good:
            row(tool['name'], version or 'OK', str(path))
            if tool['exe']:
                paths.append(path.parent)
            if args.install:
                export_env(tool, path)
            if tool['name'] == 'vscode':
                code = path
        else:
            state = '없음' if not path else (version or '버전 ?')
            need = f'{tool["min"]} 이상 필요' if path and 'min' in tool else ''
            row(tool['name'], state, ' '.join(filter(None, [need, '(선택)' if tool.get('optional') else ''])))
            if not tool.get('optional'):
                failures.append(tool['name'])

    exts = [e for n in names for e in groups[n].get('extensions', [])]
    if not extensions(code, exts, args.install):
        failures.append('VSCode 확장')

    if any(groups[n].get('cube') for n in names):
        cube_dir = ROOT / project.get('cube_project', '.')
        if not cube_bundles(cube_dir, args.install):
            failures.append('ST 번들')
        #-- 빌드는 프로젝트가 정한 ST 번들을 먼저 쓴다
        paths = [d for n, v in cube_wanted(cube_dir) if (d := CUBE_BUNDLES / n / v / 'bin').is_dir()] + paths

    if project.get('files'):
        say('\n== 프로젝트 파일')
    for item in project.get('files', []):
        dest = ROOT / item['dest']
        if args.install and not dest.exists():
            try:
                download(item['url'], dest)
            except OSError as e:
                say(f'   실패: {e}')
        row(dest.name, 'OK' if dest.exists() else '없음', item['dest'])
        if not dest.exists():
            failures.append(dest.name)

    ok = not failures
    if args.build:
        built = build(project, paths)
        ok = ok and built
        if not built:
            failures.append('빌드')

    say()
    if ok:
        say('준비 완료.')
    else:
        say(f'남은 것: {", ".join(failures)}')
        say('설치한 뒤 다시 실행한다.' if args.install else
            '설치:  ' + ' '.join(['python tools/setup_tools.py --install'] + args.groups))
    if args.install and IS_WIN:
        say('환경변수가 바뀌었을 수 있으니 열려 있던 VSCode 와 터미널은 새로 연다.')
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main())
