# 999Npcs 0.4.0 · verifica del 27 dicembre 2026

Il file installato [NineNpcs.tmod](out/NineNpcs.tmod) corrisponde al pacchetto collaudato. SHA-256 `121248c6df1ed684ea3ee2959785e84c931b14d1c16743b1211229eed1d96594`. È disponibile la [copia locale della 0.3.0](backups/a139173b2d46de81da962cf26978ec08edfe88578e17d681bf15678574be95af/NineNpcs.tmod).

## Copertura

Le regole generiche ora riconoscono i cicli sugli NPC che partono da 199 o da `Main.maxNPCs - 1` e scendono fino a zero, i limiti inclusivi, i controlli diretti di indici a 16 bit e le chiamate ai due metodi di lettura del bersaglio NPC. I cicli che usano lo stesso contatore per una tabella parallela restano esclusi. La regola per i controlli a 16 bit non altera la dimensione dei campi di rete.

Un metodo può avere già subito modifiche da altre mod. Prima di applicare le regole 999Npcs verifica ancora le istruzioni. Il confronto delle posizioni tollera istruzioni NOP esterne alla sequenza riconosciuta. Una modifica rifiutata all'inizio resta esclusa fino alla ricarica. Il registro di debug indica i metodi da verificare. In gioco `/npc999 compat` mostra il riepilogo.

## Risultati

Test con tModLoader 2026.10.3.1, Calamity 2.2.4, Calamity Mod Music 2.1 e Thorium 1.7.3.0. Compilazione senza errori o avvisi. Sono ancora esclusi i tre metodi generici aperti indicati nel [README](README.md).

| Altra mod nel test TCP | Adattamenti automatici per processo |
|---|---:|
| AlchemistNPC Lite 1.9.9 | 5 |
| Bosses As NPCs 0.2.16 | 1 |
| Calamity’s Vanities 11.4.2 | 9 |
| MarriageMod 1.0.6 | 2 |

In Calamity’s Vanities, `BoiUI.AI` a IL_0224 limita un ciclo che accede a `Main.projectile` a IL_01e4. La 0.4.0 conserva il comportamento originale e non lo conta fra i cicli NPC sospetti. I due adattamenti di MarriageMod riguardano i controlli in `HandlePacket`. I test non esercitano tutte le funzionalità delle singole mod.

I seguenti comandi si eseguono dalla cartella del progetto con i pacchetti locali indicati.

- `bash tools/check.sh patterns` ha verificato in una mod separata i nuovi cicli, gli indici a 16 bit, i bersagli fino a 998, la sentinella 999 e una modifica IL precedente. Ha verificato che le tabelle parallele, il ciclo sui proiettili, una durata e la conversione in byte conservino il comportamento originale.
- `bash tools/check.sh official` ha compilato la mod e verificato i 999 NPC nei due processi con riproduzione da file.
- `bash tools/check.sh matrix tcpplus` ha verificato il trasferimento di 999 messaggi SyncNPC fra due processi su TCP locale con tutte le mod in tabella.
- `bash tools/check.sh reload` ha completato nove caricamenti consecutivi nel menu del server dedicato.

Il trasporto di prova usa la scrittura e la lettura dei pacchetti del gioco. Restano da provare il collegamento effettivo fra giocatori, le battaglie, la riconnessione e i salvataggi. L'analisi automatica non garantisce il supporto per ogni mod, specialmente per protocolli a un byte, tabelle persistenti e logica indiretta. Cataclysm non era disponibile in locale.

## Estratti dei log

```text
[13:54:47.674] [Main Thread/INFO] [NineNpcs]: AlchemistNPCLite · 5 adattamenti automatici · 0 da verificare
[13:54:47.696] [Main Thread/INFO] [NineNpcs]: BossesAsNPCs · 1 adattamenti automatici · 0 da verificare
[13:54:47.759] [Main Thread/INFO] [NineNpcs]: CalValEX · 9 adattamenti automatici · 0 da verificare
[13:54:47.767] [Main Thread/INFO] [NineNpcs]: CalamityModMusic · 0 adattamenti automatici · 0 da verificare
[13:54:47.780] [Main Thread/INFO] [NineNpcs]: MarriageMod · 2 adattamenti automatici · 0 da verificare
[13:54:49.327] [Main Thread/INFO] [NineNpcs]: CalamityMod/Crabulon active in slot 996
[13:54:49.327] [Main Thread/INFO] [NineNpcs]: ThoriumMod/LichHeadless active in slot 997
[13:55:09.218] [Main Thread/INFO] [NineNpcs]: SELFTEST PASSED: 999 NPCs, boss at 998, overflow sentinel, targeting
[13:55:07.380] [Main Thread/INFO] [NineNpcs]: AlchemistNPCLite · 5 adattamenti automatici · 0 da verificare
[13:55:07.406] [Main Thread/INFO] [NineNpcs]: BossesAsNPCs · 1 adattamenti automatici · 0 da verificare
[13:55:07.509] [Main Thread/INFO] [NineNpcs]: CalValEX · 9 adattamenti automatici · 0 da verificare
[13:55:07.512] [Main Thread/INFO] [NineNpcs]: CalamityModMusic · 0 adattamenti automatici · 0 da verificare
[13:55:07.573] [Main Thread/INFO] [NineNpcs]: MarriageMod · 2 adattamenti automatici · 0 da verificare
[13:55:09.241] [Main Thread/INFO] [NineNpcs]: REPLAY PASSED: 999 NPCs reconstructed from server frames

PID 506824 / load 1 OK / 999Npcs
PID 506824 / load 2 OK / 999Npcs, Thorium Mod
PID 506824 / load 3 OK / 999Npcs
PID 506824 / load 4 OK / no mods
PID 506824 / load 5 OK / 999Npcs
PID 506824 / load 6 OK / 999Npcs, Calamity Mod, Calamity Mod Music
PID 506824 / load 7 OK / 999Npcs, Calamity Mod, Calamity Mod Music, Thorium Mod
PID 506824 / load 8 OK / 999Npcs, Thorium Mod
PID 506824 / load 9 OK / 999Npcs
```
