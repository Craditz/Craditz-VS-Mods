"""Sample clay designs, keeping reproducible, source-keyed material maps out of the ZIP."""
from concurrent.futures import ProcessPoolExecutor
from hashlib import sha256
from pathlib import Path
import inspect
import numpy as np

from .catalogue import designs, LABELS, GROVE

SOURCE = Path(__file__).resolve().parent
DIR = SOURCE.parent / "output" / "stone-garden"
CACHE = DIR / "meshes"
# Some models reuse heads or paws from other modules.
USES = {'highland': [], 'wood':['den','highland','tide','aviary'], 'den':[],
        'aviary':[], 'tide':[], 'legend':['den','highland','tide'], 'garden':['wood','den','highland']}


def name(work, tier):
    return work.slug+'-'+LABELS[tier].lower()


def cache_path(mod, work, tier, span):
    if mod in GROVE:
        h = sha256(repr((work,tier,span)).encode())
        extra={'relics':['spirit'],'wilds':['spirit'],'hollows':['altars','spirit','relics']}
        for src in [mod,'motifs','clay','garden','legend','aviary','den','wood','highland','tide']+extra.get(mod,[]):
            h.update((SOURCE/(src+'.py')).read_bytes())
        return DIR.parent/'sacred-grove'/'meshes'/f"{name(work,tier)}-{h.hexdigest()[:12]}.npz"
    h = sha256(f"{work.slug} {span} {inspect.getsource(work.pose)}".encode())
    for src in ['clay',mod,*USES[mod]]:
        h.update((SOURCE/(src+'.py')).read_bytes())
    return CACHE / f"{name(work,tier)}-{h.hexdigest()[:12]}.npz"


def sample(mod, work, tier, span):
    path = cache_path(mod, work, tier, span)
    if path.exists():
        with np.load(path) as data:
            return data['clay']
    a = work.pose(mod, span)
    path.parent.mkdir(exist_ok=True,parents=True)
    np.savez_compressed(path, clay=a)
    return a


def prepare(args):
    mod, work, tier, span = args
    try:
        a=sample(*args)
        return int(np.count_nonzero(a)), int(a.size)
    except Exception as exc:
        print(name(work,tier),repr(exc),flush=True)
        return 0,0


if __name__ == '__main__':
    CACHE.mkdir(parents=True,exist_ok=True)
    with ProcessPoolExecutor(max_workers=5) as studio:
        results = list(studio.map(prepare, designs(), chunksize=1))
    print(len(results), 'designs |',sum(x==0 for x,y in results), 'issues |',
          sum(x for x,y in results), 'occupied voxels |',sum(y for x,y in results),'total volume')
