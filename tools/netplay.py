"""Loopback-only test with tML's actual server and a headless client protocol driver."""
import os, shutil, socket, subprocess, sys, tempfile, time, json, hashlib, re
from pathlib import Path
project = Path(__file__).resolve().parents[1]
matrix = ("none","thorium","calamity","both","dummy","dummy-thorium","dummy-calamity","dummy-both")
cases = sys.argv[1:] or ["none"]
pair = os.getenv("NINE_TEST_PAIR")=="1"
if cases == ["matrix"]: cases = list(matrix)
if len(set(cases))!=len(cases) or not set(cases).issubset(matrix):
    raise SystemExit("Pass matrix or distinct names from " + ", ".join(matrix))
tml = Path(os.getenv("TML", Path.home()/"snap/steam/common/.local/share/Steam/steamapps/common/tModLoader")).resolve()
ws = Path(os.getenv("WORKSHOP", tml/"../../workshop/content/1281930")).resolve()
nine = Path(os.getenv("NINENPCS_TMOD", project/"out/NineNpcs.tmod")).resolve()
mods = {"thorium":[ws/"2909886416/2026.10/ThoriumMod.tmod"],
        "calamity":[ws/"2824688072/2026.6/CalamityMod.tmod",ws/"2824688266/2025.12/CalamityModMusic.tmod"]}
(project/".test").mkdir(exist_ok=True)
run = Path(tempfile.mkdtemp(prefix="netplay-",dir=project/".test"))
print(run,flush=True)
def setup(path):
    for sub in ("home","empty","save/Mods"):
        (path/sub).mkdir(parents=True,exist_ok=True)
    for name in ("Content","Libraries","dotnet"):
        (path/name).symlink_to(tml/name)
    for filename in ["tModLoader.dll","tModLoader.deps.json","tMLMod.targets","tModLoader.runtimeconfig.json","tModLoader.runtimeconfig.dev.json"]:
        shutil.copy(tml/filename,path)
    env = dict(os.environ, HOME=str(path/"home"), XDG_DATA_HOME=str(path/"home/data"), XDG_CONFIG_HOME=str(path/"home/config"), XDG_CACHE_HOME=str(path/"home/cache"), DOTNET_CLI_HOME=str(path/"home"),DOTNET_NOLOGO="1")
    for key in ["NINENPCS_CI","NINENPCS_REPLAY","NINENPCS_TEST_PORT_FILE"]:
        env.pop(key,None)
    cmd = ["./dotnet/dotnet","tModLoader.dll","-server","-nosteam","-noupnp","-ip","127.0.0.1","-savedirectory",str(path/"save"),"-tmlsavedirectory",str(path/"save"),"-steamworkshopfolder",str(path/"empty")]
    return cmd,env
base,env=setup(run)
src=run/"NetProbe"
src.mkdir()
(src/"build.txt").write_text("displayName = NetProbe\nauthor = Test\nversion = 1.0\nside = Both\nsortAfter = NineNpcs, CalamityMod, ThoriumMod, DummyForge\n")
shutil.copy(project/"tools/NetProbe.cs.txt",src/"NetProbe.cs")
subprocess.run(base+["-build",str(src)],cwd=run,env=env,check=True,timeout=100)
probe=run/"save/Mods/NetProbe.tmod"
bundle=run/"packages"
bundle.mkdir()
def freeze(pkg,name=None):
    dest=bundle/(name or pkg.name)
    shutil.copy(pkg,dest)
    with dest.open("rb") as stream:
        digest=hashlib.file_digest(stream, "sha256").hexdigest()
    with (run/"sha256.txt").open("a") as out:
        print(digest, dest.name, file=out)
    return dest
nine=freeze(nine,"NineNpcs.tmod")
probe=freeze(probe)
for key in mods:
    if any(key in case or "both" in case for case in cases):
        mods[key]=[freeze(p) for p in mods[key]]
if any("dummy" in case for case in cases):
    if "DUMMY_TMOD" in os.environ:
        source=Path(os.environ["DUMMY_TMOD"]).resolve(strict=True)
    else:
        source=run/"DummyForge.tmod"
        subprocess.run(["bash",str(project/"tools/build-dummy.sh"),str(source)],check=True)
    dummy=freeze(source,"DummyForge.tmod")
print((run/"sha256.txt").read_text(),flush=True)
def start(case,role,port,packages):
    path=run/case/role
    cmd,env=setup(path)
    for pkg in packages:
        (path/"save/Mods"/pkg.name).symlink_to(pkg)
    (path/"save/Mods/enabled.json").write_text(json.dumps([p.stem for p in packages]))
    env.update(NINE_TEST_ROLE=role,NINE_TEST_PORT=str(port))
    cmd+=["-port",str(port)]
    if role=="server":
        # Calamity 2.2.4 PlaceShimmerShrine overruns the array on some small-world
        # seeds (IndexOutOfRange during generation), so size/seed are configurable.
        size = os.getenv("NINE_TEST_SIZE", "2" if "calamity" in case or "both" in case else "1")
        cmd+=["-world",str(path/"save/Probe.wld"),"-worldname","Probe","-autocreate",size,"-seed",os.getenv("NINE_TEST_SEED","999999"),"-maxplayers","4"]
    else:
        cmd+=["-testservermodloading","NetProbe"]
    with (path/"output").open("wb") as out:
        return subprocess.Popen(cmd,cwd=path,env=env,stdin=subprocess.PIPE,stdout=out,stderr=subprocess.STDOUT)
def stop(child):
    if child.poll() is None:
        child.terminate()
        try: child.wait(10)
        except subprocess.TimeoutExpired:
            child.kill()
            child.wait()
def check_log(case,role,packages):
    path=run/case/role
    log=path/"tModLoader-Logs/server.log"
    data=log.read_text(errors="replace") if log.exists() else (path/"output").read_text(errors="replace")
    # NetMessage.CheckBytes catches exceptions even after the connection state
    # advanced. A success marker by itself would miss a failed InitialSpawn.
    error=re.search(r"^.*?/(?:ERROR|FATAL)\]|^System\.(?:NullReference|IndexOutOfRange|ArgumentNull|IO\.(?:EndOfStream|InvalidData))Exception:",data,re.M)
    if error or (path/"client-crashlog.txt").exists():
        raise RuntimeError(f"{log}\n"+(data[error.start():error.start()+1500] if error else "client-crashlog.txt"))
    loaded=set(re.findall(r"Sandboxing: (\w+) ",data))
    expected={pkg.stem for pkg in packages}
    if loaded!=expected: raise RuntimeError(f"{log}: loaded {loaded}, expected {expected}")
    return data
def test(case):
    packages=[nine,probe]
    if "dummy" in case: packages.append(dummy)
    if "thorium" in case or "both" in case: packages+=mods["thorium"]
    if "calamity" in case or "both" in case: packages+=mods["calamity"]
    with socket.socket() as sock:
        sock.bind(("127.0.0.1",0))
        port=sock.getsockname()[1]
    print(case,port,flush=True)
    server=start(case,"server",port,packages)
    try:
        log=run/case/"server/output"
        for _ in range(1200):
            if server.poll() is not None: raise RuntimeError(log.read_text()[-1600:])
            if "Listening on port" in log.read_text() or "Server started" in log.read_text(): break
            time.sleep(.25)
        else: raise RuntimeError(log.read_text()[-1600:])
        def verify(role,peer,target):
            status=peer.wait(timeout=175)
            data=check_log(case,role,packages)
            if status or f"CLIENT PASSED {role} 999 active, links intact, tail=998, target={target}" not in data:
                raise RuntimeError(data[-1800:])
            if pair and role=="join" and "PAIR RECEIVED" not in data:
                raise RuntimeError(data[-1800:])
            print(case,role,"PASS",flush=True)
        for role in ["join","rejoin"]:
            peer=start(case,role,port,packages)
            try:
                if pair and role=="join":
                    ready=run/case/role/"tModLoader-Logs/server.log"
                    for _ in range(600):
                        if peer.poll() is not None: raise RuntimeError(check_log(case,role,packages)[-1500:])
                        if ready.exists() and "PAIR READY" in ready.read_text(errors="replace"): break
                        time.sleep(.2)
                    else: raise RuntimeError("First player not ready")
                    visitor=start(case,"visitor",port,packages)
                    try: verify("visitor",visitor,996)
                    finally: stop(visitor)
                verify(role,peer,998 if role=="join" else 997)
            finally: stop(peer)
            time.sleep(2)
        if server.poll() is not None: raise RuntimeError(f"Server exited in {case}")
        result=check_log(case,"server",packages)
        if pair and ("SERVER PAIR saw 7 damage" not in result or "ChainVisitor has joined." not in result):
            raise RuntimeError(result[-1500:])
        if result.count("SERVER CHAIN 999")!=1 or result.count("ChainTester has joined.")!=2 or \
            any(result.count(f"SERVER CONFIRMED target={target}")!=1 for target in [998,997]):
            raise RuntimeError(result[-1500:])
    finally: stop(server)
    check_log(case,"server",packages)
    with (run/"results.txt").open("a") as f:
        print(case,"PASS join + rejoin + minion 998/997", "+ pair + damage 512" if pair else "",file=f)
for case in cases:
    test(case)
