"""Prepare an isolated build directory. Never writes into the installed Capri."""
import argparse
from pathlib import Path
import hashlib, tarfile, zipfile, shutil, urllib.request, os

def sha(data):
    return hashlib.sha256(data).hexdigest().upper()

def acquire(file, url, digest):
    src = cache / file
    if not src.exists():
        urllib.request.urlretrieve(url, src)
    if sha(src.read_bytes()) != digest:
        raise ValueError('SHA-256 mismatch: ' + str(src))
    return src

def write(name, data):
    dst = out / name
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_bytes(data)

if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--out', type=Path, required=True)
    p.add_argument('--cache', type=Path, required=True)
    p.add_argument('--game', type=Path, required=True, help='Trusted self-contained HTML game')
    p.add_argument('--runtime', type=Path, default=Path(os.environ['LOCALAPPDATA']) / 'Capri/voice/capri-voice-1')
    args = p.parse_args()
    out, cache = args.out.resolve(), args.cache.resolve()
    installed = (Path(os.environ['LOCALAPPDATA']) / 'Capri').resolve()
    for dest in (out, cache):
        if dest == installed or installed in dest.parents:
            raise ValueError('Use a separate working directory')
        dest.mkdir(parents=True, exist_ok=True)
    # Only these two redistributable native libraries are reused.
    for name, digest in {
        'onnxruntime.dll': '7F66F939A881BAF4F46A2216496798EDF4A1429878B646D12674AA62F27D8A25',
        'sherpa-onnx-c-api.dll': '300E0C88400903FC4CFC88BE88A8AE587A24CC658653E0E1FD1C2B8DBBC68557'
    }.items():
        data = (args.runtime / name).read_bytes()
        if sha(data) != digest:
            raise ValueError('Expected matching x64 Capri voice runtime: ' + name)
        write(name, data)
    feed = 'https://api.nuget.org/v3-flatcontainer/'
    with zipfile.ZipFile(acquire('sdk.zip', feed + 'microsoft.windows.sdk.contracts/10.0.19041.1/microsoft.windows.sdk.contracts.10.0.19041.1.nupkg',
                                 '7DC674587605F02B0B22266071834DD6E23EFAEED0D615C2A7F1C2601C18698D')) as z:
        for n in z.namelist():
            if n.lower().endswith('.winmd') and n.startswith('ref/netstandard2.0/'):
                write('sdk/' + Path(n).name, z.read(n))
    with zipfile.ZipFile(acquire('webview.zip', feed + 'microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg',
                                 'EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74')) as z:
        for n in ('lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.WinForms.dll',
                  'runtimes/win-x64/native/WebView2Loader.dll', 'LICENSE.txt'):
            write('WebView2-LICENSE.txt' if n == 'LICENSE.txt' else Path(n).name, z.read(n))
    archive = acquire('vietnamese.tar.bz2',
        'https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-zipformer-vi-30M-int8-2026-02-09.tar.bz2',
        'DA8B637947091829D7EE9EDA23DA2A4EC7CAA399233A3F4E34EB719FB2EA6B9B')
    with tarfile.open(archive) as t:
        for f in t:
            rel = f.name.partition('/')[2]
            if f.isfile() and rel in ('encoder.int8.onnx','decoder.onnx','joiner.int8.onnx','tokens.txt','README.md',
                                     'test_wavs/0.wav','test_wavs/1.wav','test_wavs/2.wav','test_wavs/README.md'):
                write('ears/vi/' + rel, t.extractfile(f).read())
    write('games/Riftward.html', args.game.read_bytes())
    write('games/Signal.html', (Path(__file__).parent / 'examples/Signal.html').read_bytes())
    for name in ('LICENSE.md','THIRD-PARTY-NOTICES.md'):
        shutil.copyfile(Path(__file__).resolve().parents[1] / name, out / name)
