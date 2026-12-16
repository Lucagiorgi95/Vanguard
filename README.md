# Vanguard

Tower defense 3D con struttura roguelike e deckbuilder, single-player per Windows.
Costruisci un mazzo, sconfiggi i nemici per guadagnare EXP e a ogni level-up scegli 1 carta tra 3: torri, potenziamenti o tessere strada.

Dettagli di design, formule e decisioni sono in [docs/DESIGN.md](docs/DESIGN.md).

**Stato:** M6 completata. Dal menu scegli **Mazzi e collezione** per comporre i mazzi e migliorare le carte, poi **Gioca** e una mappa del Capitolo 1. In battaglia i nemici danno EXP e a ogni livello scegli 1 carta tra 3:

- **Struttura:** piazza una delle 10 torri oppure alza di un livello una torre dello stesso tipo;
- **Potenziamento:** migliora le torri fino a fine battaglia;
- **Percorso:** cambia la strada (Deviazione, Grande Ansa, Incrocio a T, Ponte, Viadotto), e i nemici già in marcia ricalcolano il tragitto.

Trascinando una torre su una uguale le fondi nel livello successivo, fino al 5. I nemici volanti ignorano la strada: li colpiscono solo le torri antiaeree (Arcieri, Bobina Voltaica, Vedetta Antiaerea, Guglia del Fulmine, Torre delle Braci). Il mazzo ha anche 2 abilità attive (tasti 1 e 2) e una Torre Mega, che può uscire dal livello 8. A fine battaglia guadagni stelle, monete e frammenti, salvati su disco.

## Requisiti

| Cosa | Versione |
|---|---|
| Unity Hub | 3.x o successivo |
| Unity Editor | **6000.7.0f1** (Unity 6.7 LTS) con il modulo *Windows Build Support (IL2CPP)* |
| Git + Git LFS | Git LFS serve per i modelli FBX, le immagini e l'audio |
| Sistema | Windows 10/11 64-bit |

## Installare Unity

1. Scarica Unity Hub da <https://unity.com/download> e installalo.
2. Apri Unity Hub, accedi con un account Unity e attiva la licenza gratuita **Personal** (*Preferences → Licenses → Add license*).
3. In *Installs → Install Editor* scegli **6000.7.0f1** e seleziona il modulo *Windows Build Support (IL2CPP)*.
   - In alternativa, da terminale:
     `& "C:\Program Files\Unity Hub\Unity Hub.exe" -- --headless install --version 6000.7.0f1 --module windows-il2cpp`

## Aprire il progetto

1. Clona il repository ed esegui `git lfs install` una volta sola.
2. In Unity Hub: *Projects → Add → Add project from disk* e seleziona la cartella del repository (quella che contiene `Assets/`).
3. Apri il progetto con la versione 6000.7.0f1. Il primo avvio importa i pacchetti e richiede qualche minuto.

## Giocare nell'Editor

1. Apri la scena `Assets/_Project/Scenes/Boot.unity` e premi **Play**.
   - Boot carica e valida i dati JSON, poi apre il menu principale.
2. Premi **Gioca** (battaglia con il mazzo attivo) oppure **Mazzi e collezione**.
   - In alternativa, apri direttamente `Battle.unity` e premi Play: ogni scena funziona anche da sola.

### Comandi in battaglia

| Tasto | Azione |
|---|---|
| W A S D / frecce | Sposta la telecamera |
| Mouse sul bordo dello schermo | Sposta la telecamera |
| Tasto centrale + trascina | Sposta la telecamera |
| Rotella | Zoom |
| Q / E | Ruota la telecamera |
| Clic sinistro | Durante il piazzamento: gioca la carta. Altrimenti: seleziona una torre |
| Trascina una torre su una uguale | Fusione: resta una torre del livello successivo |
| Tasto destro / Esc | Durante il piazzamento: la carta va in riserva. Altrimenti: annulla la selezione |
| Spazio | Pausa / riprendi |
| 1 / 2 | Usa la prima / seconda abilità del mazzo. Meteora va puntata: clic sinistro per lanciarla, tasto destro o Esc per annullare |
| R | Ricomincia la battaglia |

Nell'HUD:

- **Chiama ondata (+N EXP)** fa partire subito l'ondata successiva. Dà 0,5 EXP per ogni secondo saltato, arrotondati per difetto.
- **Livello e barra EXP** (in alto a sinistra): a ogni livello si apre la scelta delle carte.
- **Riserva** (in basso a destra): contiene una carta Struttura messa da parte. Cliccala per piazzarla quando vuoi.
- **x1 / x2 / x3** cambia la velocità del gioco.
- **Pausa** ferma la simulazione.
- Il pannello in basso a sinistra mostra la torre selezionata. Il suo pulsante cambia il bersaglio: Primo, Ultimo, Più forte, Più vicino.
- **Abilità** (in basso al centro): nome, tasto e secondi di ricarica. Non si usano mentre scegli o piazzi una carta.
- **Fine battaglia:** stelle (in base alla vita rimasta alla base), monete e frammenti guadagnati, con i pulsanti Menu e Riprova.

### Carte

- A inizio battaglia scegli 2 carte, poi 1 a ogni livello. Se sali di più livelli insieme, le scelte arrivano una dopo l'altra.
- **Rimescola** estrae altre 3 carte; hai 3 rimescolamenti per battaglia.
- Le carte non si consumano: la stessa carta può tornare.
- Mentre scegli o piazzi una carta il gioco è fermo (D13).
- **Struttura:**
  - su una cella libera piazza una torre di livello 1;
  - su una torre dello stesso tipo la alza di un livello (D12).

  Cella verde: mossa valida; rossa: non valida. Il cerchio mostra la gittata.
- **Potenziamento:** vale subito e fino a fine battaglia. Ogni carta ha un massimo di prese, indicato sulla carta.
- **Percorso:** muovi il mouse sul lato della strada dove vuoi l'ansa e clicca.
  - Anteprima: verde = valida, rossa = non valida, ambra = caselle di strada che spariscono.
  - Si lavora su 3 caselle di strada dritta. L'ansa non può toccare altre strade né passare su torri, e ogni nemico deve poter ancora raggiungere la base.
  - **Deviazione:** sostituisce le 3 caselle con un'ansa 2 caselle più in là: strada più lunga di 4 caselle, e le 3 caselle diventano terreno per le torri.
  - **Incrocio a T:** affianca le 3 caselle con un secondo ramo e le tiene. I nemici si alternano tra i due rami. Massimo 2 per battaglia.
  - **Ponte:** un'ansa a 3 caselle di distanza (strada più lunga di 6) che può passare sopra le rocce e scavalcare altre strade.
  - Una carta Percorso viene offerta solo se sulla mappa c'è un posto valido per giocarla.

- **Torre Mega** (una per mazzo): può comparire tra le carte dal livello 8 della battaglia, compare di sicuro dal livello 10 e si prende una sola volta. Non si fonde e non sale di livello.
- **Abilità:** non escono mai tra le carte; si usano con i tasti 1 e 2.
  - **Meteora:** danno da fuoco e bruciatura nel cerchio scelto.
  - **Gelo Improvviso:** danno da ghiaccio e forte rallentamento a tutti i nemici.
  - **Tamburi di Guerra:** per qualche secondo tutte le torri sparano più veloci.
  - **Riparazione:** la base recupera vita.

### Mazzi e collezione

- Fino a 5 mazzi. Il mazzo evidenziato è quello attivo, usato in battaglia.
- Limiti per mazzo: 8 Strutture (almeno 1), 4 Potenziamenti, 3 Percorsi, 2 Abilità, 1 Torre Mega, nessun doppione. Il mazzo iniziale ha 8 Strutture, 4 Potenziamenti, 3 Percorsi, 2 Abilità e la Torre Mega. I mazzi salvati con una versione precedente restano com'erano.
- **Livelli delle carte (1-10):** si comprano con monete e frammenti della carta. Ogni livello dà +6% di potenza: danno delle torri, bonus dei Potenziamenti, forza delle abilità. Le carte Percorso non hanno livelli.
- **Ricompense:** vittoria = 100 monete + 30 per stella e 10 frammenti divisi tra 2 carte a caso del mazzo; sconfitta = 25 monete.
- **Eliminare un mazzo** chiede un secondo clic di conferma; l'ultimo mazzo non si può eliminare.
- **Salvataggio:** `save.json` nella cartella dati del gioco (`%USERPROFILE%\AppData\LocalLow\Vanguard Dev\Vanguard\`), scritto dopo ogni modifica. Se il file è rovinato viene conservato come `save.corrupt-<data>.json` e si riparte da un profilo nuovo.

### Capitolo 1 e contenuti

- **Capitolo 1 "La Marca di Confine":** 5 mappe. La prima è sempre aperta; le altre si aprono vincendo la precedente (almeno 1 stella). Le mappe 3 e 5 hanno due spawn.
- **Boss:** il Colosso di Pietra (mappa 3, e mappa 5 all'ondata 6) e la Regina dello Sciame (mappa 5, ultima ondata), che vola ed evoca Planatori. Quando un boss è in campo compare la sua barra della vita e la telecamera trema al suo arrivo, alla sua morte e quando colpisce la base.
- **Torri (10 + 2 Mega):** Cannone, Arcieri, Obelisco del Gelo, Braciere, Bobina Voltaica (fulmine che salta tra i nemici), Ampolla Velenosa, Mortaio, Vedetta Antiaerea, Guglia del Fulmine, Torre delle Braci; Mega: Faro Solare e Cittadella di Ghiaccio.
- **Nemici (9 + 2 boss):** oltre ai 4 di prima, lo Scudiero (molto corazzato), il Mistico (cura i vicini), la Melma (si divide in 3 Melmine) e l'Ala di Tempesta (volante corazzata).
- **Carte:** 46 in tutto (10 Strutture, 2 Mega, 23 Potenziamenti, 5 Percorsi, 6 Abilità).
- **Bilanciamento:** *Tools → Balance → Simulate All Maps* fa giocare ogni mappa a un bot e scrive le percentuali di vittoria in `TestResults/balance.txt`. Obiettivo con carte a livello 1: mappe 1-2 facili, 3-4 medie, 5 difficile.

### Se i dati hanno errori

Al Play, ogni problema nei JSON compare in console come `[Data] [file.json] …`, con il file e la voce colpevole. Con errori il gioco si ferma in Boot. I file stanno in `Assets/StreamingAssets/Data/`: il formato è descritto in [docs/DESIGN.md](docs/DESIGN.md#4-dati-assetsstreamingassetsdata).

## Test

- **Nell'Editor:** *Window → General → Test Runner → EditMode → Run All*.
- **Da terminale**, con il progetto chiuso nell'Editor:

  ```powershell
  powershell -ExecutionPolicy Bypass -File tools\run-tests.ps1
  ```

  Risultati e log finiscono in `TestResults/`, che è ignorata da Git.

## Strumenti dell'Editor

| Menu | Cosa fa |
|---|---|
| *Tools → Setup → Run All* | Esegue tutti i passi qui sotto, in ordine. Si può ripetere senza rischi. |
| *Tools → Setup → Project (M0)* | Crea cartelle e scene mancanti, configura Player e Build Settings, importa le risorse di TextMeshPro. Non sovrascrive scene già esistenti. |
| *Tools → Setup → Placeholder Art* | Rigenera materiali e prefab placeholder fatti di primitive (`Prefabs/Placeholder`): tessere (anche il ponte), nemici e boss, i 5 livelli di ogni torre, le 2 Torri Mega, i proiettili. Li registra in `Settings/ModelRegistry.asset`. Non sostituisce le voci del registro che puntano già a un prefab. |
| *Tools → Setup → Battle Visuals* | Crea i materiali degli overlay (barre della vita, gittata, cella di piazzamento) e le particelle di impatto e morte. Li collega a `Settings/BattleVisuals.asset`, dove si regolano anche durata del flash, numeri di danno e altri parametri estetici. |
| *Tools → Setup → Deck Builder Scene* | Genera l'interfaccia della scena DeckBuilder (ricreata quando il layout cambia versione). |
| *Tools → Setup → Chapter Select Scene* | Genera l'interfaccia della scena ChapterSelect (mappe del capitolo con le stelle). |
| *Tools → Balance → Simulate All Maps* | Il bot gioca ogni mappa con il mazzo iniziale, a livello carta 1, 3 e 5 con 6 semi diversi, e scrive il riepilogo in `TestResults/balance.txt` (anche in batch: `-executeMethod Game.EditorTools.Balance.BalanceReport.RunBatch`). |
| *Tools → Setup → Scenes* | Prepara menu (Gioca, Mazzi, monete), DeckBuilder, ChapterSelect e la scena Battle (telecamera, luce, bootstrap, HUD). Crea solo gli oggetti mancanti. L'HUD è generato: viene ricreato quando il suo layout cambia versione. |

Le scene e i prefab si creano solo tramite questi script o dall'Editor, mai modificando a mano i file YAML.

### Cambiare un modello

I dati nominano i modelli con un ID (es. `"model": "enemy_raider"`). Per usare un modello diverso:

1. Apri `Assets/_Project/Settings/ModelRegistry.asset`.
2. Trascina il nuovo prefab sulla voce con quell'ID.

La logica di gioco non cambia. Un ID senza prefab compare in gioco come un cubo magenta, con un avviso in console.

### Opzioni da riga di comando (per i test automatici)

| Opzione | Effetto |
|---|---|
| `-startScene Battle` | Boot salta il menu e apre la scena indicata |
| `-captureScreenshot C:\percorso\shot.png` | Salva uno screenshot dopo qualche secondo, poi chiude il gioco |
| `-captureDelay 20` | Secondi prima dello screenshot (default 8) |
| `-seed 42` | Seme del generatore casuale della battaglia (critici): stessa sequenza a ogni avvio |
| `-devTowers "5,15;8,6,3;6,6,1,sun_beacon"` | Piazza torri di prova nelle celle `x,y` (livello e ID torre opzionali; default Cannone) e seleziona l'ultima |
| `-devCallWave 1` | Chiama subito la prima ondata |
| `-devAutoPlay 1` | Gioca da solo con il bot del bilanciamento: sceglie le carte più utili, piazza le torri dove coprono più strada, fonde le torri uguali e usa le abilità quando conviene |
| `-devMap ch1_m3` | Gioca la mappa indicata invece di quella scelta nel menu |
| `-devPaths card_detour,card_bridge` | All'avvio gioca le carte Percorso indicate, dove allungano di più la strada |
| `-devSpeed 2` | Velocità iniziale: indice in `gameSpeed.steps` (0 = x1) |
| `-savePath C:\percorso\save.json` | Usa questo file di salvataggio invece di quello del giocatore |

## Build per Windows

1. *File → Build Profiles → Windows* (le scene sono già in lista, con Boot per prima).
2. Premi **Build** e scegli una cartella fuori da `Assets/`, ad esempio `Builds/Windows/`, che è ignorata da Git.

Dalla milestone M7 ci sarà il menu *Tools → Build → Windows* per la build di rilascio con IL2CPP.

## Struttura

```
Assets/
  _Project/
    Scripts/Core/          Game.Core: regole di gioco in C# puro, senza UnityEngine
                           (Collection: mazzi, livelli, ricompense; Save: salvataggio; Abilities;
                           Simulation: bot e simulatore per il bilanciamento)
    Scripts/Presentation/  Game.Presentation: MonoBehaviour, scena, input, grafica
    Scripts/UI/            Game.UI: carte, HUD, tooltip
    Scripts/Editor/        Game.Editor: script di setup, build e report di bilanciamento
    Tests/EditMode/        Game.Tests.EditMode: test delle regole (NUnit)
    Scenes/                Boot, MainMenu, DeckBuilder, ChapterSelect, Battle
    Settings/              asset URP, azioni dell'Input System, ModelRegistry
    Prefabs/Placeholder/   modelli placeholder generati (primitive)
    Materials/Placeholder/ materiali URP a tinta unita generati
    Materials/Overlay/     materiali unlit di barre della vita, gittata, piazzamento, particelle
    Prefabs/Vfx/           particelle di impatto e morte generate
    Art/Kenney/            qui va il Kenney Tower Defense Kit (fase 2)
  StreamingAssets/Data/    contenuti JSON: config, enemies, towers, cards, waves, chapters, strings_it
docs/DESIGN.md             design, formule, decisioni
tools/run-tests.ps1        test da riga di comando
```
