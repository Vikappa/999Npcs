# 999Npcs 0.5.0 · verifica del 29 dicembre 2026

Il file installato [NineNpcs.tmod](out/NineNpcs.tmod) corrisponde al pacchetto collaudato: SHA-256 `0deac9a24d1f387752b04409…` (955.138 byte, build 07:03 del 29 dicembre dal sorgente reale `NineNpcs/`, zero errori e zero avvisi; rebuild **solo-risorse** con icone ridotte a 512×512 — l'anteprima Workshop di tML ammette al massimo 512×512 — eseguito senza suite di test su istruzione dell'autore, perché il codice è byte-identico a H2 `1b4569cf…` già verificata 8/8 (`bundle-WN3iLo`), conservata in `backups/`): il `modSource` embedato è la cartella progetto, quindi la voce sorgente per il publish Workshop punta alla cartella vera e non più a directory di test (era la causa dell'errore di publish del client alle 06:50). È la build con immagini e description per il Workshop (`icon.png`, `icon_workshop.png`→`icon_workshop.rawimg`, `description_workshop.txt`); il codice è identico a `76809711…` (05:37, build da copia di test) e `1e9a4ba3…` (03:30) — nessuna `.cs` modificata dopo le 03:29 — quindi le ricevute netplay/probe restano riferibili al codice corrente. `76809711…` e `1e9a4ba3…` sono in `backups/` (con le precedenti `930d3089…`, `31374e36…`). Versione dichiarata in `build.txt`: 0.5.0, `side = Both`, `sortBefore = CalamityMod, ThoriumMod, DummyForge` (ordine non invertito: gli adattamenti di 999Npcs girano prima di quelli delle mod di contenuti).

## Cosa cambia nella 0.5.0

- [WormSpawns.cs](NineNpcs/WormSpawns.cs): le richieste di testa di catena con pool pieno (Eater of Worlds vanilla, Devourer of Gods di Calamity) che portano `EntitySource_BossSpawn` vengono **differite a DummyForge** solo quando nel pool esiste un `ResidentNPC` con profilo sospendibile (`ResidentPresent()`: tipo e proprietà `Profile` — internal — risolti per reflection in `PostSetupContent`). Il gate è essenziale: `ResidentBossSpace.TryMakeSpace` di DummyForge con zero residenti disponibili passa vacuamente (`available == 0 → return Away.Count == 0`, cioè `true`) e senza gate la testa spawnerebbe a metà in un pool che non può ospitare la catena. Il fallimento della matrice in modalità `dummy` del 29 dicembre (EoW parziale, `SequenceEqual` in WormTests) è stato riprodotto e risolto dal gate. Senza DummyForge, senza residenti o con tipo non trovato la rejection resta la sentinella 999 pulita (comportamento 0.4.x).
- Harness di test (non fanno parte del `.tmod`): `tools/NetProbe.cs.txt` (peer headless join/rejoin) con tre fix — tabella `Netplay.Clients` espanso a 257 slot prima del pump manuale, tabella `Main.player` completata prima di `StartTcpClient` (il thread TCP dereferenzia `player[myPlayer]` alla transizione State 5→6), `Main.mapEnabled = false` nel peer (in DedServ `Main.Map` è null e il blocco State 4 chiama `Main.Map.Load()` → NRE). `tools/netplay.py` accetta `NINE_TEST_SIZE`/`NINE_TEST_SEED`.

## Risultati

Test con tModLoader 2026.10.3.1 originale, Calamity 2.2.4 (+ Music 2.1), Thorium 1.7.3.0, DummyForge da sorgente `../DummyForge` (WIP 1.2.3, HEAD e4ef6e9). Il 29 dicembre, su decisione dell'utente, `tools/dummyforge-chain.patch` è stata applicata **permanentemente** al sorgente (`Systems/ResidentBossSpace.cs` `1b1ca247…` → `dfa48790…`, nessun altro file del WIP toccato) e le prove DummyForge/matrice sono state ri-eseguite: le ricevute pre-patch restano qui come storico. Le righe contraddistinte «storico» riguardano la build `1e9a4ba3…`; le ultime tre righe la ricompilazione con immagini `76809711…` (05:36–05:40, codice identico). Comandi dalla cartella del progetto:

| Comando | Esito | Ricevuta (`.test/`) |
|---|---|---|
| `bash tools/check.sh core` | PASSED — 218 hook tML; EoW 67/72/72 (slot 932..998 / 927..998), Destroyer 82 (917..998); WORMS e SELFTEST OK; build 0 errori/0 avvisi | `run-LGjwfT` |
| `bash tools/check.sh official` | PASSED — tML 218 hook, Calamity 237, Thorium 309; catene anche DoG 102 (897..998), DesertScourge 17, FrostWurm 24, VoltEel 18, Moray 9; SELFTEST + REPLAY 999 NPC | `run-KSiSmE` |
| `bash tools/dummy.sh` (pre-patch, storico) | PROBE PASSED 4/4 (none/thorium/calamity/both: abort, exact, 1-0 free, save and return, summon simultanei 67+102) | `dummy-Gr5pTy` |
| `DUMMY_PATCH=1 bash tools/dummy.sh` (copia temporanea, storico) | PROBE PASSED 4/4 + Variants: Revenge EoW 64/64, Death EoW 64/64, Zenith DoG 3/3; free=total → suspended 0/0; free=0 → suspended 64/64 o 3/3 | `dummy-XGP8YI` |
| `bash tools/check.sh matrix` (1ª passata, DummyForge non patchato `4c3a4753…`) | **8/8 PASS** — bundle congelato `bundle-mCyI4a` (NineNpcs `1e9a4ba3…`); capture+replay TCP loopback, 999 slot, catene complete per modalità | `results.txt` + 8 dir |
| `bash tools/check.sh patterns` | PASSED — SlotExamples: forward, reverse, inclusive, NOP, targets, Int16/UInt16, guard, spawn, scratch, byte packet, parallel arrays, aliases, projectile, duration; + SELFTEST/WORMS/boundary | `run-ZDqfX1` |
| `bash tools/check.sh reload` | PASSED — nove caricamenti consecutivi nel menu del server dedicato (bundle `bundle-7E6ibO`, NineNpcs `1e9a4ba3…`) | `reload-Eu35g0` |
| `python3 tools/netplay.py none` | PASS — join + rejoin; mondo piccolo 4200×1200 seed 999999; `SERVER CHAIN 999 head=917 tail=998`; peer a State 10 con `CLIENT PASSED … 999 active, links intact, tail=998` | `netplay-vqqpojvj` |
| `NINE_TEST_SIZE=2 python3 tools/netplay.py both` | PASS — join + rejoin; mondo medio 6400×1800 seed 999999; `SERVER CHAIN 999 head=897 tail=998` (catena 102 segmenti); `CLIENT PASSED join/rejoin` | `netplay-r0bxghft` |
| **Riverifica post-patch** `DUMMY_PATCH=1 bash tools/dummy.sh` (sorgente permanentemente patchato; dummy.sh lo riconosce e non ri-applica) | PROBE PASSED 4/4 + Variants identici: Revenge EoW 64/64, Death EoW 64/64, Zenith DoG 3/3; free=total → suspended 0/0; free=0 → suspended 64/64 o 3/3; DummyForge probe-build `00eea26e…` | `dummy-DKpkDg` |
| **Riverifica post-patch** `bash tools/check.sh matrix` (DummyForge patchato `a88b9032…`, NineNpcs `1e9a4ba3…`) | **8/8 PASS** — bundle `bundle-2JSy1e`; catene complete (EoW 67/72/72, Destroyer 82, DoG 102, DesertScourge 17, FrostWurm 24, VoltEel 18, Moray 9), WORMS/SELFTEST/REPLAY 999 in ogni modalità | `results.txt` + 8 dir (`none-SXZks1` … `dummy-both-UxMQBw`) |
| **Ricompilazione con immagini** `bash tools/check.sh core` (build `76809711…`, 05:36) | PASSED — identico a `run-LGjwfT`: 218 hook, EoW 67/72/72, Destroyer 82, WORMS/SELFTEST 999; build 0 errori/0 avvisi; pacchetto 4.043.776 byte con `icon.png`+`icon_workshop.rawimg`+`description_workshop.txt` | `run-Wr7n3c` |
| **Ricompilazione con immagini** `bash tools/check.sh official` (05:36–05:37) | PASSED — catene complete (DoG 102, DesertScourge 17, FrostWurm 24, VoltEel 18, Moray 9), CalamityMod/Crabulon slot 996, ThoriumMod/LichHeadless 997, SELFTEST + REPLAY 999; `out/` aggiornato a `76809711…`, `1e9a4ba3…` in `backups/` | `run-i2oZBH` |
| **Ricompilazione con immagini** `bash tools/check.sh matrix` (05:37–05:40) | **8/8 PASS** — bundle `bundle-4ZR4Kl` (NineNpcs `76809711…`, DummyForge clean `2f0e33d6…` stesso sorgente `dfa48790…`; il packaging tMod non è deterministico byte-a-byte, entrambe le build verificate 8/8); catene e SELFTEST/REPLAY 999 in ogni modalità | `results.txt` + 8 dir (`none-8NUD10` … `dummy-both-VfR7b6`) |
| **Build release dal sorgente reale** (06:54, `modSource` = `Progetti/999Npcs/NineNpcs`) + `bash tools/check.sh matrix` (06:56–07:00) | **8/8 PASS** — bundle `bundle-WN3iLo` (NineNpcs `1b4569cf…`, DummyForge clean `2f0e33d6…` stesso sorgente); catene complete, WORMS/SELFTEST/REPLAY 999 in ogni modalità; dopo il PASS installata nella save-side Mods del client | `bundle-WN3iLo` + 8 dir (`none-CPt8cE` … `dummy-both-Q3Z0qw`) |
| **Rebuild solo-risorse** (icone 512×512 per limite anteprima tML, 07:03) | build 0 errori/0 avvisi; **nessun re-test** su istruzione dell'autore (codice byte-identico a H2, matrix 8/8); installata in save-side Mods | `run-cnDGma` (hash `0deac9a2…`) |

Il peer netplay è un processo DedServ con NetProbe (test-only): completa handshake, sync mod, fingerprint, tile data fino a State 10 e verifica 999 NPC attivi, integrità delle catene e coda 998; il server verifica `SERVER CHAIN 999`. Non è un client grafico: resta da provare una partita completa fra giocatori (vedi Limiti).

## Limite preesistente di Calamity 2.2.4 (non causato da 999Npcs)

La worldgen di Calamity 2.2.4 su **mondo piccolo** (`-autocreate 1`, 4200×1200) muore in `CalamityMod.World.ShimmerShrine.PlaceShimmerShrine` (riga 40, scansione `Main.tile[x, y]`) con `IndexOutOfRangeException`: riprodotto con i semi 999999 e 424242. Controllo eseguito con **solo** Calamity+Music+Thorium — niente NineNpcs, niente NetProbe, stesso mondo e seed — con lo stesso crash (`.test/control-small-calamity-noNineNpcs.log`): il bug è preesistente e indipendente da 999Npcs, che non tocca tile né worldgen (`Main.tile` è una `Tilemap` che lancia IOORE su indici fuori bounds). Con mondo medio (`-autocreate 2`, 6400×1800, stesso seed, stesse mod, senza NineNpcs) la worldgen completa e il server parte (`.test/control-medium-calamity-noNineNpcs.log`). Workaround per i test: `NINE_TEST_SIZE=2`; il Tilemap di default del peer (8401×2401) copre medio e grande. Segnalabile a Calamity; non è una regressione della mod.

## Estratti dei log

```text
[03:29:20.071] [Main Thread/INFO] [NineNpcs]: tModLoader: 218 hooks
[03:29:20.536] [Main Thread/INFO] [NineNpcs]: CHAIN PASSED EaterOfWorlds mode=0 67 parts, slots 932..998
[03:29:20.571] [Main Thread/INFO] [NineNpcs]: CHAIN PASSED Destroyer mode=0 82 parts, slots 917..998
[03:29:20.580] [Main Thread/INFO] [NineNpcs]: WORMS PASSED: insufficient capacity, exact fit, interleaved summons, wrap and despawn
[03:29:20.624] [Main Thread/INFO] [NineNpcs]: SELFTEST PASSED: 999 NPCs, boss at 998, overflow sentinel, targeting
[03:29:41.131] [Main Thread/INFO] [NineNpcs]: tModLoader: 218 hooks
[03:29:44.390] [Main Thread/INFO] [NineNpcs]: CalamityMod: 237 hooks
[03:29:45.204] [Main Thread/INFO] [NineNpcs]: ThoriumMod: 309 hooks
[03:29:49.090] [Main Thread/INFO] [NineNpcs]: CHAIN PASSED DevourerOfGods mode=0 102 parts, slots 897..998
[03:30:08.257] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames
[03:31:11.822] [Main Thread/INFO] [DummyForge]: PROBE simultaneous summons: 67 + 102, replacement during fight OK
[03:31:11.822] [Main Thread/INFO] [DummyForge]: PROBE PASSED
[03:32:17.784] [Main Thread/INFO] [DummyForge]: PROBE Revengeance EoW: free=64, parts=64/64, suspended=0/0
[03:32:17.802] [Main Thread/INFO] [DummyForge]: PROBE Revengeance EoW: free=0, parts=64/64, suspended=64/64
[03:32:17.873] [Main Thread/INFO] [DummyForge]: PROBE Zenith DoG: free=0, parts=3/3, suspended=3/3
PASS none … thorium … calamity … both … dummy … dummy-thorium … dummy-calamity … dummy-both   (1ª matrix 8/8, bundle-mCyI4a/results.txt, DummyForge non patchato)
[03:58:48.314] [Main Thread/INFO] [NetProbe]: SERVER CHAIN 999 head=917 tail=998            (netplay none, mondo piccolo)
[03:58:48.333] [Main Thread/INFO] [NetProbe]: CLIENT PASSED join 999 active, links intact, tail=998
[04:15:35.849] [Main Thread/INFO] [NetProbe]: SERVER CHAIN 999 head=897 tail=998            (netplay both, mondo medio)
[04:15:35.885] [Main Thread/INFO] [NetProbe]: CLIENT PASSED join 999 active, links intact, tail=998
[04:15:57.517] [Main Thread/INFO] [NetProbe]: CLIENT PASSED rejoin 999 active, links intact, tail=998
[04:17:50.502] [Main Thread/INFO] [SlotExamples]: PATTERNS PASSED: forward, reverse, inclusive, NOP, targets, Int16/UInt16, guard, spawn, scratch, byte packet, parallel arrays, aliases, projectile and duration
PID … / load 1..9 OK   (reload: 999Npcs ± Thorium ± Calamity, nove combinazioni, reload-Eu35g0)
--- riverifica post-patch (sorgente ../DummyForge con chain patch applicata) ---
[04:35:38.908] [Main Thread/INFO] [DummyForge]: PROBE Revengeance EoW: free=64, parts=64/64, suspended=0/0
[04:35:38.950] [Main Thread/INFO] [DummyForge]: PROBE Death EoW: free=64, parts=64/64, suspended=0/0
[04:35:38.985] [Main Thread/INFO] [DummyForge]: PROBE Zenith DoG: free=0, parts=3/3, suspended=3/3
[04:35:38.985] [Main Thread/INFO] [DummyForge]: PROBE PASSED                                                        (dummy-DKpkDg, 4/4 modalità)
[04:41:03.067] [Main Thread/INFO] [NineNpcs]: WORMS PASSED: insufficient capacity, exact fit, interleaved summons, wrap and despawn
[04:41:20.315] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames
PASS none … dummy-both   (2ª matrix 8/8, bundle-2JSy1e/results.txt, DummyForge patchato a88b9032…)
--- ricompilazione con immagini (build 76809711…, codice identico a 1e9a4ba3…) ---
[05:36:15.358] [Main Thread/INFO] [NineNpcs]: SELFTEST PASSED: 999 NPCs, boss at 998, overflow sentinel, targeting     (core, run-Wr7n3c)
[05:36:46.592] [Main Thread/INFO] [NineNpcs]: CalamityMod/Crabulon active in slot 996                                    (official, run-i2oZBH)
[05:36:46.594] [Main Thread/INFO] [NineNpcs]: ThoriumMod/LichHeadless active in slot 997
[05:37:04.419] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames
[05:39:58.587] [Main Thread/INFO] [NineNpcs]: WORMS PASSED: insufficient capacity, exact fit, interleaved summons, wrap and despawn
[05:40:16.141] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames
PASS none … dummy-both   (3ª matrix 8/8, bundle-4ZR4Kl/results.txt, NineNpcs 76809711…, DummyForge 2f0e33d6…)
--- build release dal sorgente reale (1b4569cf…, modSource = cartella progetto) ---
[06:59:38.922] [Main Thread/INFO] [NineNpcs]: SELFTEST PASSED: 999 NPCs, boss at 998, overflow sentinel, targeting     (dummy-both)
[06:59:38.928] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames
PASS none … dummy-both   (matrix 8/8 su H2, bundle-WN3iLo/results.txt)
```

## Limiti della verifica

- Il netplay usa peer headless DedServ (NetProbe) su loopback: verifica handshake, mod-sync, fingerprint, trasferimento e ricostruzione di 999 NPC e catene, ma **non** è un client grafico. Battaglie complete, grafica, ingresso tardivo in partita, riconnessione su mondo reale e prestazioni a pieno carico restano da provare con client veri.
- La matrice usa capture+replay TCP loopback con bundle congelato; non esercita tutte le funzionalità delle mod di contenuti. Tre passate: `bundle-mCyI4a` (DummyForge non patchato), `bundle-2JSy1e` (DummyForge con chain patch) e `bundle-4ZR4Kl` (ricompilazione con immagini `76809711…`) — tutte 8/8.
- `tools/dummyforge-chain.patch` **è ora applicata permanentemente** al sorgente `../DummyForge` (decisione dell'utente, 29 dicembre 2026): `Systems/ResidentBossSpace.cs` `1b1ca247…` → `dfa48790…`, nessun altro file del WIP toccato. La patch fa interrogare `GetNpcChainSize` via Call API a NineNpcs ≥0.5.0 (corregge il conteggio segmenti EoW vanilla 65/70 → 67/72 e Revenge/Death con Calamity) e valida `start ≥ 1`. `tools/dummy.sh` riconosce la patch già presente nel sorgente; riverifica dummy.sh + matrice con DummyForge patchato: ricevute aggiornate sotto.
- Sono saltati tre metodi generici aperti (CalamityUtils.ReadModNPC&lt;T&gt;, EventSceneBase&lt;T&gt;.IsSceneEffectActive, BaseLotusPro&lt;T&gt;.AI) come nella 0.4.0.
- La worldgen small-world di Calamity 2.2.4 è rotta indipendentemente da questa mod (sopra): i test netplay con Calamity usano mondo medio.
