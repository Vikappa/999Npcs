# 999Npcs 0.3.0 · verifica del 27 dicembre 2026

File collaudato e installato localmente `NineNpcs.tmod` con SHA-256 `a139173b2d46de81da962cf26978ec08edfe88578e17d681bf15678574be95af`. Compilazione di tModLoader completata con zero errori e avvisi. Terraria 1.4.4.9, tModLoader 2026.10.3.1, Calamity 2.2.4, Calamity Mod Music 2.1 e Thorium 1.7.3.0.

## Cosa viene adattato

Durante il caricamento il codice in [Compatibility.cs](NineNpcs/Compatibility.cs) legge la DLL principale delle altre mod attive dopo l'apertura dei pacchetti. [NpcPatterns.cs](NineNpcs/NpcPatterns.cs) cerca cicli crescenti su Main.npc, controlli di validità prima dell'accesso, verifiche del risultato di NPC.NewNPC e tabelle locali indicizzate direttamente con gli identificativi NPC. Le correzioni vengono applicate in memoria solo quando la sequenza di istruzioni riconosciuta è presente anche al momento della modifica. L'analisi non viene ripetuta a ogni fotogramma. Il motore e le due mod principali usano gli adattamenti dedicati delle build riconosciute.

Il comando `/npc999 compat` riassume gli adattamenti locali. Un conteggio pari a zero fra i casi da verificare significa che il controllo non ha individuato altri casi sospetti. Rimangono fuori dalla sua copertura il codice già incorporato dal compilatore, altri assembly, metodi generici aperti, tabelle private persistenti, codifiche personalizzate ed eventuali usi indiretti degli indici. Non è possibile garantire la compatibilità con ogni mod.

Le altre mod possono interrogare `ModLoader.GetMod("NineNpcs")` dopo averne controllato la presenza. `Call("GetNpcLimit")` restituisce 999 e `Call("IsValidNpcSlot", indice)` controlla se l'intero è fra 0 e 998. Il secondo metodo non verifica se lo slot è occupato.

## Casi riproducibili

- `bash tools/check.sh patterns` compila una mod di prova indipendente in una cartella temporanea. Conta 999 NPC con un ciclo limitato a 200 e uno limitato a Main.maxNPCs. Verifica gli indici −1, 199, 200, 201, 255, 256, 998, 999 e 1000, lo spawn nello slot 200, il fallimento a capienza piena e una tabella locale nello slot 998. Restano invariati un confronto di durata, una tabella parallela da 200 elementi e un metodo che tronca un indice a un byte. Superato.
- `bash tools/check.sh official` compila il pacchetto, verifica i messaggi delle mod ufficiali e riproduce i 999 messaggi SyncNPC registrati su file in un secondo processo. Superato.
- `bash tools/check.sh matrix tcp` usa il pacchetto compilato e le mod aggiuntive elencate sotto. In modalità di collaudo due processi di tModLoader usano un collegamento TCP su 127.0.0.1. Il trasporto di prova invia la configurazione e i pacchetti generati da NetMessage.SendData(23) al lettore MessageBuffer.GetData in modalità client. Il secondo processo parte con gli slot vuoti e verifica indice, tipo, bersaglio, stato attivo e vita di tutti i 999 NPC. Superato.
- `bash tools/check.sh reload` esercita il menu del server dedicato senza aprire un mondo. Tutti i nove caricamenti hanno completato i controlli previsti.

| Mod aggiuntiva | Adattamenti per processo | Punti da verificare |
|---|---:|---:|
| AlchemistNPC Lite 1.9.9 | 5 | 0 |
| Bosses As NPCs 0.2.16 | 1 | 0 |
| Calamity’s Vanities 11.4.2 | 9 | 1, BoiUI.AI |

La configurazione scambiata in gioco tramite ModSystem.NetSend e NetReceive include protocollo, capacità e impronta delle mod condivise e delle correzioni automatiche applicate. Le prove rifiutano variazioni dei tre valori. Il test locale TCP non riproduce l'intera procedura di ingresso nel mondo di tModLoader. Restano da verificare una partita fra giocatori, combattimenti prolungati, riconnessione, grafica e salvataggi. Cataclysm non era disponibile per le prove.

## Estratti dei log dei due processi

```text
[13:45:25.806] [Main Thread/INFO] [NineNpcs]: tModLoader: 218 hooks
[13:45:25.806] [Main Thread/INFO] [NineNpcs]: CalamityMod 2.2.4
[13:45:29.564] [Main Thread/INFO] [NineNpcs]: CalamityMod: 237 hooks
[13:45:29.564] [Main Thread/INFO] [NineNpcs]: ThoriumMod 1.7.3.0
[13:45:30.335] [Main Thread/INFO] [NineNpcs]: ThoriumMod: 309 hooks
[13:45:32.942] [Main Thread/INFO] [NineNpcs]: AlchemistNPCLite · 5 adattamenti automatici · 0 da verificare
[13:45:32.974] [Main Thread/INFO] [NineNpcs]: BossesAsNPCs · 1 adattamenti automatici · 0 da verificare
[13:45:33.036] [Main Thread/INFO] [NineNpcs]: CalValEX · 9 adattamenti automatici · 1 da verificare
[13:45:33.037] [Main Thread/INFO] [NineNpcs]: CalamityModMusic · 0 adattamenti automatici · 0 da verificare
[13:45:34.492] [Main Thread/INFO] [NineNpcs]: Network configuration checks OK
[13:45:34.534] [Main Thread/INFO] [NineNpcs]: CalamityMod/Crabulon active in slot 996
[13:45:34.534] [Main Thread/INFO] [NineNpcs]: ThoriumMod/LichHeadless active in slot 997
[13:45:34.537] [Main Thread/INFO] [NineNpcs]: Packet checks OK for loaded mod helpers, 999 slots
[13:45:51.944] [Main Thread/INFO] [NineNpcs]: SyncNPC packet checks OK, 999 slots
[13:45:51.944] [Main Thread/INFO] [NineNpcs]: SELFTEST PASSED: 999 NPCs, boss at 998, overflow sentinel, targeting
[13:45:43.841] [Main Thread/INFO] [NineNpcs]: tModLoader: 218 hooks
[13:45:43.841] [Main Thread/INFO] [NineNpcs]: CalamityMod 2.2.4
[13:45:47.064] [Main Thread/INFO] [NineNpcs]: CalamityMod: 237 hooks
[13:45:47.064] [Main Thread/INFO] [NineNpcs]: ThoriumMod 1.7.3.0
[13:45:47.764] [Main Thread/INFO] [NineNpcs]: ThoriumMod: 309 hooks
[13:45:50.377] [Main Thread/INFO] [NineNpcs]: AlchemistNPCLite · 5 adattamenti automatici · 0 da verificare
[13:45:50.415] [Main Thread/INFO] [NineNpcs]: BossesAsNPCs · 1 adattamenti automatici · 0 da verificare
[13:45:50.584] [Main Thread/INFO] [NineNpcs]: CalValEX · 9 adattamenti automatici · 1 da verificare
[13:45:50.587] [Main Thread/INFO] [NineNpcs]: CalamityModMusic · 0 adattamenti automatici · 0 da verificare
[13:45:51.908] [Main Thread/INFO] [NineNpcs]: Network configuration checks OK
[13:45:51.961] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames
```

## Caricamenti consecutivi

```text
PID 447406 / load 1 OK / 999Npcs
PID 447406 / load 2 OK / 999Npcs, Thorium Mod
PID 447406 / load 3 OK / 999Npcs
PID 447406 / load 4 OK / no mods
PID 447406 / load 5 OK / 999Npcs
PID 447406 / load 6 OK / 999Npcs, Calamity Mod, Calamity Mod Music
PID 447406 / load 7 OK / 999Npcs, Calamity Mod, Calamity Mod Music, Thorium Mod
PID 447406 / load 8 OK / 999Npcs, Thorium Mod
PID 447406 / load 9 OK / 999Npcs
```
