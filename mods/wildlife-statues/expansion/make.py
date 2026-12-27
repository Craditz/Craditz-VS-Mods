"""Generate, round-trip and package the additive 0.4.0 workshop preview."""
from studio import *
from concurrent.futures import ProcessPoolExecutor
import argparse, gzip, json, zipfile, collections, re, csv, subprocess
from architecture import GATES
from havens import THROUGH, audit, is_den
from hashlib import sha256

VERSION="0.4.0-pre.1"
import os
BASE=Path(os.environ["WILDLIFE_BASE"]).resolve()
SHAPER=Path(os.environ["STATUE_SHAPER"]).resolve()
REFS=WORK/"output"/"dependencies"
DIST=WORK/"output"/f"WildlifeStatues_v{VERSION}.zip"
DLL=HERE/"bin/Release/net10.0/WildlifeStatues.dll"
BP="assets/wildlifestatues/chiselblueprints/"
PARTS=OUT/"blueprints"
MASKS=OUT/"masks"

def digest(f): return sha256(f.read_bytes()).hexdigest()
def inspect(f):
    with zipfile.ZipFile(f) as z:
        names=z.namelist()
        assert not z.testzip() and names.count("modinfo.json")==1
        assert all("\\" not in n and not n.startswith("/") and ".." not in n.split("/") for n in names)
        assert len(names)==len({n.rstrip("/").casefold() for n in names})
        return json.loads(z.read("modinfo.json").decode("utf-8-sig"))

def inputs():
    assert digest(BASE)=="9a20dc0a76c168562c1b1f348492e1dfa087c9e3e475c669e12cbb0732df9bc7"
    assert digest(SHAPER)=="bc10557211c4ab97a0df6c6165b836bf98d190b3c502d9f9a5cfb13022d0be4d"
    assert inspect(BASE)["version"]=="0.3.0" and inspect(SHAPER)["version"]=="1.5.1"
    REFS.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(SHAPER) as z:
        for f in ("StatueShaper.dll", "LanguageExt.Core.dll"):
            ref=REFS/f
            data=z.read(f)
            if not ref.exists() or ref.read_bytes()!=data:
                ref.write_bytes(data)

def decode(raw,title,blocks):
    m=json.loads(gzip.decompress(raw))
    assert (m["name"],m["format"],m["gridResolution"],m["origin"])==(title,"cbp",16,"min")
    assert list(m["size"].values())==list(blocks) and m["version"]==1
    out=np.zeros(tuple(i*16 for i in blocks),dtype="u1")
    coords=set()
    for b in m["blocks"]:
        q=tuple(b["block"][j] for j in "xyz")
        assert q not in coords and all(0<=j<i for j,i in zip(q,blocks))
        coords.add(q)
        r=b["rle"]
        assert sum(r[::2])==4096 and set(r[1::2])<={0,1} and min(r[::2])>0
        cell=np.repeat(np.array(r[1::2],"u1"),r[::2]).reshape((16,16,16)).transpose(2,0,1)
        out[tuple(slice(16*j,16*j+16) for j in q)]=cell
    return out,len(coords)

def gate(a):
    x=a.shape[0]//2
    assert not a[x-7:x+7,:31,:].any(),"Gate obstructed"
    return int(np.flatnonzero(a[x-5:x+5,:,:].any(axis=(0,2)))[0])

def one(key_t):
    k,t=key_t
    o=load()[k]
    a=o.sample(t)
    nm=o.name(t)
    slug=o.slug(t)
    assert re.fullmatch("hh-[a-z0-9-]+",slug)
    assert np.array_equal(connect(a),a) or is_den(o)
    max_label=int(np.max(a))
    assert (max_label>1)==o.finish
    raw,blocks=encode_blueprint(nm,a!=0)
    assert blocks[0]*blocks[2]<=1024 and blocks[1]<=32
    (PARTS/(slug+".cbp")).write_bytes(raw)
    padded=np.pad(a,[(0,16*e-n) for e,n in zip(blocks,a.shape)])
    decoded,count=decode(raw,nm,blocks)
    assert np.array_equal(decoded,padded!=0)
    if o.finish:
        data=bytes(blocks)+padded.transpose(1,2,0).tobytes()
        mask=gzip.compress(data,compresslevel=8,mtime=0)
        f=MASKS/(slug+".gz")
        f.write_bytes(mask)
        assert gzip.decompress(f.read_bytes())==data
    w,h,d=a.shape
    glow=bool(np.isin(a,[AURORA,SUN,PEARL]).any())
    if is_den(o): audit(a,k in THROUGH)
    path="through" if k in THROUGH else "den" if is_den(o) else "gate" if k in GATES else ""
    return dict(id=slug,key=k,name=nm,group=o.category,tier=t,frame=blocks,shape=[w,h,d],
                solids=int(np.count_nonzero(a)),cells=count,finish=o.finish,glow=glow,
                stone=o.stone,view=o.view,passage=path,clearance=gate(a) if k in GATES else None,
                bytes=len(raw),sha256=sha256(raw).hexdigest(),geometry=sha256(bytes(blocks)+decoded.tobytes()).hexdigest())

def generate():
    inputs()
    for f in (PARTS,MASKS): f.mkdir(parents=True,exist_ok=True)
    items=load()
    jobs=[(k,t) for k,o in items.items() for t in o.sizes]
    rows=[]
    with ProcessPoolExecutor(max_workers=5) as pool:
        for row in pool.map(one,jobs,chunksize=2):
            rows.append(row)
            if len(rows)%80==0: print("Checked",len(rows),flush=True)
    assert len({r["geometry"] for r in rows})==len(rows)
    assert len({r["id"] for r in rows})==len(rows)
    assert len({r["name"] for r in rows})==len(rows)
    assert set(z.stem for z in MASKS.glob("*.gz"))=={r['id'] for r in rows if r['finish']}
    (OUT/"index.json").write_text(json.dumps(rows,ensure_ascii=False,indent=1),encoding="utf-8")
    (OUT/"palette.txt").write_text("\n".join(MATERIALS)+"\n",encoding="utf-8")
    with (OUT/"Hearth and Hollow.csv").open("w",encoding="utf-8-sig",newline="") as f:
        c=csv.writer(f)
        c.writerow(["Collection","Blueprint","Width","Height","Depth","Filled cells","Solid voxels","Creative finish","Light","Passage","ID"])
        for r in rows:
            c.writerow([r["group"],r["name"],*r["frame"],r["cells"],r["solids"],"yes" if r["finish"] else "","yes" if r["glow"] else "",r["passage"],r["id"]])
    stats=dict(subjects=len(items),blueprints=len(rows),tiers=dict(collections.Counter(r['tier'] for r in rows)),
               finishes=sum(r["finish"] for r in rows),glowing=sum(r["glow"] for r in rows),
               passages=dict(collections.Counter(r['passage'] for r in rows if r['passage'])),
               filled=sum(r["solids"] for r in rows),cbpBytes=sum(r["bytes"] for r in rows),
               textureBytes=sum(f.stat().st_size for f in MASKS.glob("*.gz")))
    (OUT/"counts.json").write_text(json.dumps(stats,indent=2))
    print(stats,flush=True)

def pack():
    inputs()
    rows=json.loads((OUT/"index.json").read_bytes())
    assert len(rows)==sum(len(v.sizes) for v in load().values())
    doc=(HERE/"GUIDE.md").read_text(encoding="utf-8")
    manifest={"type":"code","modid":"wildlifestatues","name":"Wildlife Statues","authors":["Craditz"],
            "description":"Hearth and Hollow. Animal homes, dogs, cats, livestock, owls and mythical guardians alongside the Sacred Grove and Stone Garden. Optional Creative finishes.",
            "version":VERSION,"side":"Universal","requiredOnClient":True,"requiredOnServer":True,
            "dependencies":{"game":"1.22.2","statueshaper":"1.5.1"}}
    guide=["# Hearth and Hollow","","The frame dimensions below are width × height × depth in blocks. The color option is available after carving in Creative.","",
            "| Design | Frame | Occupied blocks | Finish |","|---|---|---:|---|"]
    for r in rows:
        option="Light and color" if r['glow'] else "Color" if r["finish"] else ""
        guide.append(f"| {r['name']} | {' × '.join(map(str,r['frame']))} | {r['cells']} | {option} |")
    cat="\n".join(guide)+"\n"
    (OUT/"Hearth and Hollow.md").write_text(cat,encoding="utf-8")
    with zipfile.ZipFile(BASE) as old,zipfile.ZipFile(DIST,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
        def add(n,data):
            entry=zipfile.ZipInfo(n,date_time=(2026,12,27,0,0,0))
            entry.compress_type=zipfile.ZIP_DEFLATED
            z.writestr(entry,data)
        add("modinfo.json",json.dumps(manifest,indent=2,ensure_ascii=False)+"\n")
        add("WildlifeStatues.dll",DLL.read_bytes())
        add("README.md",doc)
        for p in old.namelist():
            if p not in ("modinfo.json","README.md","CATALOGUE.md"): add(p,old.read(p))
        for r in rows:
            raw=(PARTS/(r["id"]+".cbp")).read_bytes()
            assert sha256(raw).hexdigest()==r["sha256"]
            add(BP+r["id"]+".cbp",raw)
        add("CATALOGUE.md",cat+"\n"+old.read("CATALOGUE.md").decode("utf-8-sig"))
    assert inspect(DIST)==manifest and DIST.stat().st_size<40_000_000
    with zipfile.ZipFile(BASE) as old,zipfile.ZipFile(DIST) as z:
        orig=[n for n in old.namelist() if n.endswith(".cbp")]
        assert len(orig)==1111 and all(z.read(n)==old.read(n) for n in orig)
        assert sum(n.endswith(".cbp") for n in z.namelist())==1111+len(rows)
        assert z.read("WildlifeStatues.dll")==DLL.read_bytes()
        for r in rows: assert sha256(z.read(BP+r["id"]+".cbp")).hexdigest()==r["sha256"]
    output=dict(package=DIST.name,sha256=digest(DIST),bytes=DIST.stat().st_size,version=VERSION,
                modid=manifest["modid"],inherited=1111,added=len(rows),total=1111+len(rows),base=digest(BASE),
                library=digest(DLL),statueshaper=digest(SHAPER))
    print(output)
    (OUT/"package.json").write_text(json.dumps(output,indent=2))

if __name__=="__main__":
    action=sys.argv[1]
    if action=="generate": generate()
    elif action=="pack": pack()
    elif action=="build":
        generate()
        subprocess.run(["dotnet","build",str(HERE/"WildlifeStatues.csproj"),"-c","Release"],check=True)
        pack()
    else: raise SystemExit("use generate, pack or build")
