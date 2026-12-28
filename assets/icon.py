from pathlib import Path
from tempfile import TemporaryDirectory
from subprocess import run

root = Path(__file__).resolve().parent
with TemporaryDirectory() as temp:
    frames = []
    for size in (16,24,32,48,64,128,256):
        out = Path(temp)/(str(size)+'.png')
        run(['inkscape',str(root/'Sight.svg'),'-w',str(size),'-o',str(out)],check=True)
        frames.append(str(out))
    run(['convert',*frames,'-depth','8','-compress','None','-type','TrueColorAlpha',str(root/'Sight.ico')],check=True)
