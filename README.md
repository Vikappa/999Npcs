# 999Npcs

Mod sperimentale 0.5.0 per Terraria 1.4.4.9 con **999 slot NPC nativi**, inclusi nemici, segmenti, boss e cittadini. Il pacchetto da usare è [NineNpcs.tmod](out/NineNpcs.tmod). Nel menu appare come **999Npcs**. Il nome interno parte con una lettera per rispettare le regole dei namespace C#.

La 0.5.0 riconosce automaticamente diversi usi degli indici NPC nelle altre mod, inclusi cicli a ritroso, estremi inclusivi e controlli degli indici a 16 bit. Digita `/npc999 compat` per vedere il resoconto locale. [Regole, limiti ed esiti della 0.5.0](VERIFICA-0.5.0.md) · [del 0.4.0](VERIFICA-0.4.0.md).

## Utilizzo nel menu di tModLoader

1. Usa tModLoader originale v2026.10.3.1. Il deploy effettivo su questo computer è la cartella `Mods` della **save del client** (`~/snap/steam/common/.local/share/Terraria/tModLoader/Mods`): contiene `NineNpcs.tmod` 0.5.0 (SHA-256 `0deac9a2…`, icone 512×512 e description per il Workshop) e il `DummyForge.tmod` del profilo. La cartella Mods della game dir (`steamapps/common/tModLoader/Mods`) non è letta da tML: resta copia di riserva. Attiva le mod dal menu **Gestisci mod** (il file `enabled.json` del profilo non è stato toccato). Per gli altri giocatori e il server trasferisci solo `NineNpcs.tmod` nella rispettiva cartella Mods della save. Nessun launcher, patch su disco o avvio dedicato. Il file è locale e non è pubblicato sul Workshop.
2. In **Gestisci mod** disattiva qualsiasi altra estensione del limite NPC. Se usi Calamity o Thorium accertati che il menu mostri le release ufficiali della tabella. Le copie locali 99.0.0 con lo stesso identificativo possono avere precedenza sul Workshop. Tenerle al di fuori della cartella Mods durante la prova, conservandone una copia. Non basta disattivare e riattivare il medesimo identificativo per garantire di aver cambiato versione.
3. Abilita 999Npcs e ricarica le mod. Per la prima prova usa un mondo e personaggi sacrificabili, senza altre mod opzionali. Non aprire un mondo creato con 999Npcs con un limite inferiore senza un backup completo, inclusi i file `.twld`.
4. Server e client devono avere lo stesso pacchetto. Il requisito di sincronizzazione usa `side = Both` e la verifica standard dei pacchetti di tModLoader. Il formato di alcuni messaggi cambia per tutta la sessione. Evita sessioni con versioni miste.
5. Il comando `/npc999` mostra il numero di NPC attivi e il conteggio dei boss. Nella console del server si usa `npc999`. Il limite più alto non modifica la frequenza degli spawn e il comando non genera NPC.
6. Con `/npc999 info` (oppure `/npc999 menu`) si apre il menu **Info mondo**: dati del mondo (nome, dimensione, difficoltà, seed, ora e condizioni) e censimento degli NPC attivi con slot, nome e mod di provenienza, più il riepilogo per mod. Lo stesso menu è raggiungibile con il pulsante **Config** di 999Npcs in **Gestisci mod**; dal menu principale, senza un mondo attivo, mostra lo stato della mod e degli adattamenti. In multiplayer il comando viene eseguito dal client che lo digita; su un server dedicato risponde con un testo, perché l'interfaccia non esiste.

| Componente | Build verificata |
|---|---|
| tModLoader | 2026.10.3.1 originale |
| Calamity Mod | 2.2.4 ufficiale |
| Calamity Mod Music | 2.1, dipendenza di Calamity |
| Thorium Mod | 1.7.3.0 ufficiale |

Le mod di contenuti sono facoltative. La verifica del modulo compilato (MVID) interrompe il caricamento su build diverse del motore, di Calamity e di Thorium. Due build con la stessa versione visibile possono avere MVID diversi. Le copie unofficial 99.0.0 restano escluse. DummyForge è un progetto indipendente e non è una dipendenza.

## Cosa ho verificato

**0.5.0** · Matrice completa 8/8 (nessuna mod, Thorium, Calamity, entrambe, ciascuna con DummyForge): 999 slot, catene di boss segmentati intere (EoW 67/72/72, Destroyer 82, DoG 102, DesertScourge 17, FrostWurm 24, VoltEel 18, Moray 9), capture+replay TCP loopback. Server tML reale con due peer headless in join e rejoin: 999 NPC trasferiti e ricostruiti via TCP, catene intatte, coda 998. Probe DummyForge (senza e con patch temporanea) su 4 modalità. [Rapporto delle prove](VERIFICA-0.5.0.md). Limiti: peer senza grafica; la worldgen di Calamity 2.2.4 su mondo piccolo è rotta indipendentemente da questa mod (i test con Calamity usano un mondo medio).

**0.4.0** · Due processi con Calamity, Thorium e quattro mod aggiuntive hanno applicato 17 adattamenti automatici ciascuno e trasferito 999 NPC via TCP locale. [Rapporto delle prove](VERIFICA-0.4.0.md).

**0.3.0** · Due processi di tModLoader hanno trasferito e ricostruito 999 NPC via TCP locale. Le tre mod aggiuntive hanno ricevuto 15 adattamenti su ciascun lato. Resta da provare una partita completa fra giocatori.

### Prove precedenti

[Prove con una, entrambe o nessuna mod di contenuti, ricariche e analisi di altre mod](COMPATIBILITA.md).

[Esiti delle prove del 27 dicembre 2026, versione 0.1.0 e 0.2.0](TESTS.txt). La mod è stata compilata da tModLoader con zero errori e avvisi. Sono stati eseguiti test in modalità server senza interfaccia grafica, con dati temporanei, separatamente con la sola 999Npcs e con il set ufficiale della tabella.

- Nel test con le due mod sono stati occupati tutti i 999 slot. Il gioco ha restituito 999 al tentativo successivo, con la sentinella inattiva. Sono stati verificati ricerca, conteggio, bersagli e dimensioni delle principali tabelle di immunità.
- Crabulon, LichHeadless e l'Occhio di Cthulhu sono stati creati rispettivamente negli slot 996, 997 e 998. Gli altri slot contenevano nemici vanilla.
- Le funzioni ufficiali adattate `WriteWhoAmI/ReadNPC` di Calamity e `NPCAIToPacket/NPCAIFromPacket` di Thorium hanno codificato e riletto correttamente ciascun indice da 0 a 998.
- Il test ha inviato i 999 NPC attraverso il codice di scrittura di `NetMessage.SendData(23)` e il lettore di `MessageBuffer.GetData`. Un secondo processo di tModLoader, con array vuoto e lettore in modalità client, ha ricostruito i 999 NPC dai pacchetti registrati dal primo.

**Limiti della verifica.** La riproduzione dei pacchetti usa un file fra due processi di test. Non c'è stata una connessione fra giocatori. Non sono stati verificati grafica, ingresso tardivo in partita, riconnessione, comportamento completo dei boss, persistenza di un mondo reale o prestazioni a pieno carico. Il menu Info mondo della 0.2.0 è verificato solo per il caricamento: la config viene creata e serializzata durante il caricamento della mod senza crash, ma la grafica non è testabile in modalità server e non è stata provata con l'interfaccia. La versione 0.2.0 va considerata sperimentale anche in multiplayer.

## Progettazione e limiti

- [NineNpcs.cs](NineNpcs/NineNpcs.cs) allarga gli array a runtime e adatta con `MonoModHooks.Modify` i punti verificati del motore e delle due mod. Il campo originale in sola lettura `Main.maxNPCs` rimane a 200. Altre mod e chiamate che il runtime ha già incorporato possono ancora vedere 200. L'array contiene 1.000 elementi, gli indici validi sono 0–998 e l'elemento 999 indica il fallimento di uno spawn. Allo scaricamento tModLoader rimuove gli hook e la mod riporta la capacità degli array principali a 200.
- [Network.cs](NineNpcs/Network.cs) adatta in memoria i formati NPC identificati nelle due mod con indici a 16 bit. Copre anche riferimenti fra NPC di Thorium, la lista degli attacchi del Brain of Cthulhu e un messaggio di effetto visivo del Mimic. Restano da provare tutte le combinazioni di questi percorsi in una partita.
- [WormSpawns.cs](NineNpcs/WormSpawns.cs) gestisce le catene segmentate (testa + corpo) vicino al cap: una richiesta di testa che non trova spazio con `EntitySource_BossSpawn` viene rifiettata con la sentinella 999, oppure — solo con [DummyForge](../DummyForge) presente e un residente sospendibile nel pool (`ResidentNPC` con profilo) — differita alla sospensione dei residenti. Il gate sul residente evita che DummyForge accetti la testa a vuoto quando non può sospendere nulla (con zero residenti disponibili `TryMakeSpace` passa vacuamente) e la catena spawnerebbe a metà. DummyForge non è una dipendenza: senza, vale il comportamento 0.4.x.
- [WorldInfo.cs](NineNpcs/WorldInfo.cs) definisce **Info mondo**: una `ModConfig` ClientSide che non salva valori, il cui elemento personalizzato (`CustomModConfigItem`) disegna ogni frame i dati live leggendo `Main` e `Main.npc`. L'altezza del pannello segue il censimento, le righe fuori dallo viewport scorrevole vengono eliminate e la provenienza di ogni NPC è risolta via `ModNPC`/`ModContent.GetModNPC` con nome mod pulito dai tag chat. Non sovrascrive `OnLoaded`/`OnChanged` e non tocca gli hook esistenti.
- Sono stati saltati tre metodi generici aperti. Il wrapper `CalamityUtils.ReadModNPC<T>` delega a `ReadNPC`, che è stato adattato. In Thorium `EventSceneBase<T>.IsSceneEffectActive` e `BaseLotusPro<T>.AI` possono ancora trascurare gli slot alti. Questi percorsi e ulteriori mod non sono garantiti.
- I molti hook possono aumentare tempi di avvio, costo CPU e memoria. L'ordine e il contenuto delle modifiche IL di altre mod possono generare conflitti. In caso di incompatibilità segnalata interrompere la prova e controllare il log. Non disabilitare le verifiche di versione per forzare l'avvio.

## Sviluppo

Per giocare basta il file `.tmod`. La cartella `tools` serve solo a chi sviluppa la mod. Il file `tools/engine.txt` deriva dall'audit di un'altra estensione del limite NPC e aggiunge verifiche specifiche per bersagli, proiettili ed eventi. Il progetto non dipende dalla presenza di altre estensioni del limite NPC.

Dal progetto, su Linux, i comandi riproducibili sono i seguenti. La variabile `TML` può indicare il percorso dell'installazione e `WORKSHOP` la cartella dei contenuti 1281930.

```bash
bash tools/check.sh audit
bash tools/check.sh core
bash tools/check.sh official
bash tools/check.sh patterns
bash tools/check.sh reload
bash tools/check.sh matrix        # 8 combinazioni, bundle congelato in .test/
bash tools/dummy.sh               # probe DummyForge da sorgente (DUMMY_PATCH=1 per la patch temporanea)
python3 tools/netplay.py none both   # server reale + peer headless; NINE_TEST_SIZE=2 per Calamity (worldgen small rotta)
```

La prima fase usa SDK .NET 10 e Mono.Cecil 0.11.6 in cache per generare i manifest delle istruzioni delle sole build verificate. Va usata solo dopo una revisione delle posizioni e dei metodi di rete. La seconda fase prova la mod da sola. La terza compila, prova le release ufficiali locali senza eseguirne i fork, riproduce i pacchetti e copia il risultato in `out/` solo a test superati. I test usano la modalità interna `-testservermodloading` con log temporanei in `.test/`. Non avviano un server in ascolto e non richiedono modifiche all'installazione.
