"""Generate only requested new shapes and report every disconnected part."""
from pathlib import Path
import sys
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from sculptures.catalogue import designs, GROVE
from sculptures.studio import prepare, name
if __name__=='__main__':
    tasks=[d for d in designs() if d[0] in (sys.argv[1:] or GROVE)]
    with ProcessPoolExecutor(max_workers=7) as pool:
        issues=[]
        for i,(d,result) in enumerate(zip(tasks,pool.map(prepare,tasks))):
            if not result[0]:issues.append(name(d[1],d[2]))
            if i%30==29:print(i+1,'of',len(tasks),flush=True)
        print('done',len(tasks),len(issues),'failed',issues)
        if issues:sys.exit(1)
