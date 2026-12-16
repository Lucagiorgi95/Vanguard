# Vanguard: documento di design

Documento vivo, aggiornato a ogni milestone. I numeri di gioco stanno solo nei JSON in `Assets/StreamingAssets/Data/`: qui ci sono formule, regole e il ragionamento che c'è dietro.

## 1. Visione

Tower defense 3D low-poly con struttura roguelike e deckbuilder, per Windows, single-player.

- Prima della partita il giocatore compone un mazzo.
- In battaglia l'EXP dei nemici fa salire di livello; a ogni level-up il giocatore sceglie 1 carta tra 3 estratte dal mazzo.
- Le carte piazzano torri, le potenziano o modificano la strada che percorrono i nemici.
- Tutto è originale: nomi, unità, grafica e testi non riprendono altri giochi.
- Niente microtransazioni, pubblicità o loot box: tutta la progressione si ottiene giocando.

## 2. Architettura

### Assembly

| Assembly | Contenuto | Dipende da |
|---|---|---|
| `Game.Core` | Regole di gioco in C# puro (`noEngineReferences`). Usa Newtonsoft.Json per i dati. | nessuno |
| `Game.Presentation` | MonoBehaviour, collegamento alla scena, input, pooling, rendering | Core, Input System, URP, TMP, uGUI |
| `Game.UI` | Viste: carte, HUD, tooltip | Core, Presentation |
| `Game.Editor` | Script `Tools/Setup …` e build | tutti |
| `Game.Tests.EditMode` | Test NUnit delle regole | Core |

Regole dell'architettura:

- `Game.Core` non contiene stato statico. Questo lo rende testabile e compatibile con "Enter Play Mode" senza domain reload.
  - Unity 6.7 segnala i campi statici con gli avvisi UAL0010/UAL0013.
- I sistemi si parlano tramite `IEventBus`, mai con riferimenti diretti incrociati.
- La presentazione legge lo stato di Core e reagisce ai suoi eventi; Core non conosce Unity.
- Il log di Core passa per `IGameLogger`, che in Presentation è implementato da `UnityGameLogger`.

### Event bus (`Game.Core.Events.EventBus`)

- Gli eventi sono `struct` che implementano `IGameEvent`, quindi pubblicarli non alloca memoria.
- `Subscribe<T>(handler)` restituisce un `IDisposable`: chiamare `Dispose()` annulla l'iscrizione.
- La consegna è sincrona e segue l'ordine di iscrizione.
- Un handler iscritto durante una consegna riceve gli eventi a partire dalla pubblicazione successiva.
- Un handler disiscritto durante una consegna non viene più chiamato, nemmeno nel resto di quella consegna.
- Se un handler lancia un'eccezione, gli altri handler vengono comunque eseguiti.
  - Se il bus ha un gestore degli errori, l'eccezione va lì.
  - Altrimenti la prima eccezione viene rilanciata alla fine.

### Scene

`Boot → MainMenu → DeckBuilder / ChapterSelect → Battle`. Boot è sempre la prima scena in Build Settings.

### Grafica

- I modelli sono identificati da ID (es. `tower_cannon_lv1`).
- `ModelRegistry` (ScriptableObject, da M1/M2) associa ID → prefab.
  - Fase 1: primitive Unity colorate.
  - Fase 2: Kenney Tower Defense Kit e modelli Blender in FBX.
- Cambiare modello non tocca mai la logica.
- Ogni livello di fusione (1–5) deve essere riconoscibile a colpo d'occhio.

## 3. Decisioni prese

| # | Decisione | Motivo |
|---|---|---|
| D1 | Unity **6000.7.0f1** (6.7 LTS), progetto creato dal template URP Blank | È l'ultima LTS disponibile al 2026-12-16 e il template include già gli asset URP |
| D2 | La radice del repository coincide con la radice del progetto Unity | Apertura diretta da Unity Hub |
| D3 | Solo il nuovo Input System (`activeInputHandler = 1`) | Requisito del progetto |
| D4 | TextMeshPro è incluso in `com.unity.ugui` 2.x; le risorse essenziali sono importate in `Assets/TextMesh Pro` | In Unity 6 TMP fa parte di uGUI |
| D5 | Unity Version Control (`collab-proxy`) rimosso; si usa Git, con LFS per i binari | Un solo sistema di versionamento |
| D6 | Backend Mono in sviluppo, IL2CPP per la build di rilascio (M7) | Iterazione più veloce |
| D7 | Spazio colore lineare, 1920×1080, finestra a schermo intero | Target: 1080p a 60 fps su RX 6700 XT |
| D8 | Newtonsoft.Json (`com.unity.nuget.newtonsoft-json`) per i dati in Core | `JsonUtility` non gestisce dizionari, tipi polimorfici e campi opzionali |
| D9 | Asset URP e azioni di input spostati in `Assets/_Project/Settings/` con `AssetDatabase.MoveAsset` | Tutto il progetto sta sotto `_Project`; i GUID restano invariati |

### Regole di gioco confermate (2026-12-16)

| # | Decisione | Motivo |
|---|---|---|
| D10 | **Niente oro in battaglia.** Torri, potenziamenti e tessere strada arrivano solo dalle carte del level-up | L'EXP e la scelta delle carte restano il centro del gioco; un'economia in meno da bilanciare |
| D11 | **Un'unica strada che il giocatore modifica.** La Deviazione sostituisce un tratto con un'ansa più lunga; l'Incrocio a T crea un secondo ramo e i nemici si dividono a turno; il Ponte scavalca strade o ostacoli | Allungare il tragitto è una scelta leggibile, con un costo: meno celle libere per le torri |
| D12 | **Fusione tramite carta:** la carta di una torre già in campo può alzarne una di +1 livello (max 5). Regola configurabile con `cardMergeMode` in `config.json` (da M3) | Le carte duplicate restano utili anche a partita avanzata |
| D13 | **Piazzamento:** il gioco resta in pausa mentre piazzi; con il tasto destro la carta va in una riserva da 1 slot (configurabile) | Annullare non fa perdere la scelta |

### Decisioni tecniche di M1

| # | Decisione | Motivo |
|---|---|---|
| D14 | `GameRoot` (DontDestroyOnLoad) contiene dati, stringhe, event bus e logger. Ogni scena lo crea se manca (`FindOrCreate`) | Ogni scena si può avviare da sola nell'Editor, senza stato statico |
| D15 | Le azioni di input sono create in codice (`GameInputActions`) | Nessun asset `.inputactions` da modificare a mano; il cambio tasti (M7) salverà gli override in JSON |
| D16 | Il validatore considera errori i campi JSON sconosciuti (`MissingMemberHandling.Error`) | Un refuso come `"sped"` verrebbe altrimenti ignorato in silenzio |
| D17 | `link.xml` preserva `Game.Core` | Newtonsoft crea le classi dati via reflection: con IL2CPP lo stripping le eliminerebbe |

## 4. Dati (`Assets/StreamingAssets/Data/`)

Ogni file ha `"formatVersion": 1`: il loader rifiuta versioni diverse, così un formato cambiato non viene letto male in silenzio. Le chiavi JSON sono in camelCase.

| File | Contenuto | Stato |
|---|---|---|
| `config.json` | HP della base, modelli delle tessere, telecamera, spawner di test | M1 |
| `enemies.json` | Nemici: `id`, `nameKey`, `model`, `movement` (`ground`/`air`), `maxHp`, `speed` (celle/s), `baseDamage`, `exp` | M1 (1 nemico) |
| `chapters.json` | Capitoli e mappe: dimensioni, spawn, base, strade, ostacoli | M1 (1 mappa) |
| `strings_it.json` | Testi dell'interfaccia (`chiave → testo`, formato `string.Format`) | M1 |
| `towers.json`, `cards.json`, `waves.json` | Elenchi vuoti, riempiti da M2–M3 | — |

### Mappe

- Coordinate di cella `[x, y]`: `x` cresce verso est (asse X del mondo), `y` verso nord (asse Z). Una cella misura 1 unità.
- `roads` è un elenco di strade; ogni strada è una lista di punti uniti da tratti orizzontali o verticali.
  - Esempio: `[[4,19],[4,10],[7,10],[7,0]]` è una strada a "S" di 22 passi.
- Gli spawn devono stare sul bordo della mappa e su una strada. Gli ostacoli (`blocked`) non possono stare su una strada.
- Il validatore controlla con A* che ogni spawn raggiunga la base.

### Cosa controlla il validatore

- File mancanti e JSON malformato, con riga e posizione dell'errore.
- Campi obbligatori mancanti, campi sconosciuti e decimali in un campo intero.
- ID vuoti o duplicati; gli ID delle mappe sono unici in tutti i capitoli.
- Riferimenti rotti: `debug.testEnemyId` deve esistere e ogni `nameKey` deve essere in `strings_it.json`.
- Valori fuori range.
  - I limiti stanno in `ValidationLimits`: non sono valori di bilanciamento, servono solo a intercettare refusi come una velocità 500 al posto di 5.0.
- Geometria delle mappe: confini, spawn sul bordo, tratti non diagonali, ostacoli fuori dalla strada, collegamento spawn→base.

Il test `ShippedDataTests` valida i file veri a ogni esecuzione dei test: un errore nei contenuti fa fallire la suite.

## 5. Regole implementate

### Percorso e movimento (M1)

- **Pathfinding:** A* su griglia a 4 direzioni, costo 1 per passo, euristica Manhattan (quindi trova sempre il percorso più breve).
  - Le celle percorribili sono Strada, Spawn e Base.
  - A parità di costo vince l'euristica più bassa, poi l'ordine di inserimento; i vicini si esplorano sempre in ordine N, E, S, O. Lo stesso input dà sempre lo stesso percorso.
- **Rotta:** la sequenza dei centri delle celle; il nemico memorizza solo la distanza percorsa.
  - `distanza += velocità × dt`, poi posizione e direzione si ricavano dalla rotta.
  - All'arrivo (`distanza ≥ lunghezza della rotta`) il nemico infligge `baseDamage` alla base e viene rimosso.
- **Base:** `config.base.maxHp` (20). I danni sono limitati a 0. A 0 HP la partita è persa: la simulazione si ferma ed esce l'evento `BaseDestroyed`.
- **Spawner di test (solo M1):** un `debug.testEnemyId` ogni `debug.testSpawnIntervalSeconds` (2,5 s). In M2 lo sostituiscono le ondate di `waves.json`.

Con i valori attuali un predone (1,5 celle/s) percorre i 22 passi della mappa 1 in circa 14,7 s. Senza torri la base cade dopo circa 65 s.

### Telecamera

- Rig con pitch 55° e yaw libero; la telecamera è figlia del rig, arretrata della distanza di zoom.
- **Spostamento:** WASD o frecce, bordo dello schermo, trascinamento col tasto centrale.
  - La velocità è proporzionale allo zoom, così lo spostamento sembra uguale a ogni distanza.
- **Zoom:** rotella, un passo (`zoomStep`) per scatto, smorzamento esponenziale indipendente dal frame rate.
- **Rotazione:** Q/E.
- **Limiti:** il punto inquadrato resta entro la griglia più `boundsPadding`.
- **Inquadratura iniziale:** centro della mappa, spostato di `initialFocusBackOffset` celle verso la telecamera, così la base resta visibile.
- **Scorrimento a bordo schermo:** parte solo dopo il primo movimento del mouse nella finestra (prima la posizione vale (0,0) e farebbe scorrere la vista da sola). A schermo intero il cursore resta confinato nella finestra.
- La telecamera usa il tempo non scalato, quindi funziona anche in pausa.

## 6. Milestone

| Milestone | Contenuto | Stato |
|---|---|---|
| M0 | Progetto, pacchetti, assembly, cartelle, scene, event bus, test, Git | ✅ |
| M1 | Griglia, telecamera, percorso minimo, A*, nemico che arriva alla base, HP della base, DataLoader e validazione | ✅ |
| M2 | Torre, targeting, proiettili, danni, ondate da JSON, pooling | — |
| M3 | EXP, level-up, scelta tra 3 carte, fusione | — |
| M4 | Carte Percorso, ricalcolo del percorso, nemici aerei | — |
| M5 | Deckbuilder, collezione, salvataggio, Torre Mega, abilità attive | — |
| M6 | Contenuti e bilanciamento | — |
| M7 | Rifinitura, Kenney kit, impostazioni, build `.exe` | — |
| M8 | Eroi, modalità infinita (opzionale) | — |
