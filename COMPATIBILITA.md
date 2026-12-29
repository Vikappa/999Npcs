# Compatibilità di 999Npcs 0.1.0

Prove locali del 27 dicembre 2026 con tModLoader 2026.10.3.1 originale. In tutti i casi ho usato il medesimo file `out/NineNpcs.tmod` con SHA-256 `6c040791e3bfd74da4a1e543d837cb1046ec17775ba0b24bb26766e991d83021`.

## Configurazioni verificate

In ogni riga 999Npcs era attiva. Calamity 2.2.4 include sempre la dipendenza Calamity Mod Music 2.1. Thorium è la versione 1.7.3.0. I test hanno generato 999 NPC e verificato i pacchetti SyncNPC, registrati e poi riletti in un secondo processo di tModLoader con i medesimi pacchetti installati. La prova non include connessioni di rete, combattimento o cambi di server da un client grafico.

| Mod di contenuti | 999 NPC | Ricostruzione dei 999 slot | Boss negli slot 996–998 |
|---|---|---|---|
| Nessuna | Superato | Superata | Occhio di Cthulhu |
| Thorium | Superato | Superata | LichHeadless, Occhio di Cthulhu |
| Calamity | Superato | Superata | Crabulon, Occhio di Cthulhu |
| Calamity e Thorium | Superato | Superata | Tutti e tre |
| Entrambe con Bosses As NPCs 0.2.16, AlchemistNPC Lite 1.9.9 e Calamity’s Vanities 11.4.2 | Superato | Superata | Tutti e tre |

Le tre mod aggiuntive sono state caricate. Il test sugli slot non esercita direttamente le loro funzioni specifiche.

## Ricariche

Il menu del server dedicato ha eseguito nove caricamenti consecutivi nello stesso processo, partendo dal menu di selezione del mondo. A ogni ciclo il test controlla le mod abilitate, il completamento del caricamento e che 999Npcs registri una sola installazione degli adattamenti per ciascun componente attivo. La mod stessa controlla la dimensione degli array prima e dopo l'espansione. Nessun mondo è stato aperto.

```text
PID 779657 / load 1 OK / 999Npcs
PID 779657 / load 2 OK / 999Npcs, Thorium Mod
PID 779657 / load 3 OK / 999Npcs
PID 779657 / load 4 OK / no mods
PID 779657 / load 5 OK / 999Npcs
PID 779657 / load 6 OK / 999Npcs, Calamity Mod, Calamity Mod Music
PID 779657 / load 7 OK / 999Npcs, Calamity Mod, Calamity Mod Music, Thorium Mod
PID 779657 / load 8 OK / 999Npcs, Thorium Mod
PID 779657 / load 9 OK / 999Npcs
```

L'esito vale per il ciclo normale di scaricamento e ricarica. Una chiamata diretta a `Load()` due volte senza `Unload()` fallirebbe il controllo iniziale. Il test non misura perdite di memoria o eventuali riferimenti residui.

999Npcs usa [ModSide.Both di tModLoader](https://github.com/tModLoader/tModLoader/blob/stable/patches/tModLoader/Terraria/ModLoader/ModSide.cs). Il client deve allineare le mod di questo tipo a quelle del server. Se il server non usa 999Npcs, il client la disattiva. Se il server la usa e il client ne è sprovvisto, il client deve poter ricevere e attivare il pacchetto per entrare.

## Altre mod

Il campo `Main.maxNPCs` rimane a 200. 999Npcs adatta i metodi individuati nelle build supportate di tModLoader, Calamity e Thorium. Il codice di altre mod può usare ancora il valore originale. Un indice codificato in un byte può inoltre rappresentare solo 0–255.

L'analisi statica seguente individua letture del campo, alcune conversioni a byte e confronti o allocazioni con il valore 200 in metodi che interagiscono con gli NPC. Un risultato positivo richiede una verifica del metodo. Un risultato vuoto non dimostra compatibilità. La scansione non esegue né modifica i pacchetti esaminati.

```text
FancyLighting 1.2.13 (tML 2026.10.3.1)
FancyLighting  maxNPCs=0  possible byte=0  possible limit=0
AlchemistNPCLite 1.9.9 (tML 2025.10.3.1)
  possible limit 200  AlchemistNPCLite.AlchemistNPCLitePlayer::ProcessTriggers IL_007d
  possible limit 200  AlchemistNPCLite.AlchemistNPCLiteWorld/<>c::<ModifyInterfaceLayers>b__20_9 IL_01d3
  possible limit 200  AlchemistNPCLite.Items.AlchemistGlobalItem::UseItem IL_025d
  possible limit 200  AlchemistNPCLite.Items.HeartAttackPotion::CanUseItem IL_0023
  possible limit 200  AlchemistNPCLite.Buffs.FishingComb::Update IL_01b6
AlchemistNPCLite  maxNPCs=0  possible byte=0  possible limit=5
MarriageMod 1.0.6 (tML 2026.8.3.0)
  Main.maxNPCs  MarriageMod.MarriageMod::HandlePacket IL_022d
  Main.maxNPCs  MarriageMod.MarriageMod::HandlePacket IL_02bc
MarriageMod  maxNPCs=2  possible byte=0  possible limit=0
INeedMore 0.2 (tML 2025.3.3.1)
INeedMore  maxNPCs=0  possible byte=0  possible limit=0
BossesAsNPCs 0.2.16 (tML 2026.10.3.1)
  Main.maxNPCs  BossesAsNPCs.NPCs.NPCHelper::GetNearbyResidentNPCs IL_0138
BossesAsNPCs  maxNPCs=1  possible byte=0  possible limit=0
NpcsLiveInEvils 0.1.1 (tML 2023.8.3.0)
NpcsLiveInEvils  maxNPCs=0  possible byte=0  possible limit=0
CalValEX 11.4.2 (tML 2026.6.3.4)
  Main.maxNPCs  CalValEX.CalValEX::MountNerf IL_0025
  Main.maxNPCs  CalValEX.CalValEXPlayer::OnHitByProjectile IL_0053
  Main.maxNPCs  CalValEX.CalValEXPlayer::PostUpdateMiscEffects IL_0025
  Main.maxNPCs  CalValEX.CalValEXGlobalNPC::AI IL_00de
  Main.maxNPCs  CalValEX.NPCs.Oracle.OracleNPCPet_Pet::AI IL_02eb
  Main.maxNPCs  CalValEX.Projectiles.Pets.Buppy::CustomBehaviour IL_003c
  Main.maxNPCs  CalValEX.Projectiles.Pets.Junko::CustomBehaviour IL_00a3
  Main.maxNPCs  CalValEX.Projectiles.Boi.BoiUI::AI IL_0224
  Main.maxNPCs  CalValEX.AprilFools.Amogus::CustomBehaviour IL_0dfd
  Main.maxNPCs  CalValEX.AprilFools.Jharim.Jharim::AI IL_0143
CalValEX  maxNPCs=10  possible byte=0  possible limit=0
```

[Cataclysm Mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3028584450) richiede Calamity e altre dipendenze. Il pacchetto non era presente in locale. Non è stato esaminato né provato. Per verificarlo serve includere i suoi boss, l'IA, i proiettili e i messaggi di rete, in particolare negli slot 200, 255, 256 e 998.

## Riproduzione

Dalla cartella del progetto, con i pacchetti Workshop delle versioni elencate disponibili e il file compilato in `out/`, eseguire i comandi seguenti. La prova di ricarica richiede Python 3. La scansione richiede lo stesso SDK e Mono.Cecil dell'audit.

```bash
bash tools/check.sh matrix
bash tools/check.sh matrix extras
bash tools/check.sh reload
bash tools/check.sh scan /percorso/Mod.tmod
```

Gli output rimangono in `.test/` nelle sottocartelle create a ogni esecuzione. Per ogni configurazione i file `capture.log` e `replay.log` contengono i risultati dei due processi. Il test di ricarica produce `steps.log` e `menu.log`. I test non modificano la mod installata.
