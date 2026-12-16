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

### Decisioni tecniche di M2

| # | Decisione | Motivo |
|---|---|---|
| D18 | La casualità delle regole passa da `IGameRandom` (`SeededRandom`); il seme si sceglie con `-seed` | Battaglie e test riproducibili |
| D19 | Dispose dei presenter: tolgono solo le iscrizioni e non restituiscono i modelli al pool | Gira alla chiusura della scena, quando Unity sta già distruggendo gli oggetti |
| D20 | Le statistiche di un proiettile si copiano allo sparo | Se la torre si fonde mentre il colpo è in volo, il colpo non cambia |
| D21 | L'HUD di Battle è generato da `SceneSetup` e porta un marcatore di versione del layout | Un HUD vecchio viene ricreato da capo, senza modificare a mano il YAML della scena |

### Decisioni tecniche di M3

| # | Decisione | Motivo |
|---|---|---|
| D22 | Fino al deckbuilder (M5) il mazzo era `config.starterDeck`; `BattleSession` accetta un mazzo esterno (dal M5 il mazzo attivo del profilo) | Quando arriva il deckbuilder non cambia nulla nella battaglia |
| D23 | La pausa durante scelta e piazzamento è una regola di `BattleSession` (Core), non della presentazione | È testabile, e nessuna vista può farla saltare per errore |
| D24 | La sessione si iscrive al bus condiviso e va chiusa con `Dispose` all'uscita dalla scena | Il bus vive in `GameRoot` per tutta la partita: senza `Dispose` una battaglia vecchia riceverebbe ancora eventi |
| D25 | `-devAutoPlay` gioca le carte da solo | Permette screenshot e prove automatiche di partite avanzate senza mouse |

### Decisioni tecniche di M4

| # | Decisione | Motivo |
|---|---|---|
| D26 | Il Ponte è una Deviazione più ampia che può passare sopra rocce e strade, non una tessera libera | Resta una carta "da piazzare con un clic" come le altre, ma ha un vantaggio chiaro: arriva dove la Deviazione non può |
| D27 | Le carte Percorso modificano la griglia in Core (`PathService`); la vista ricostruisce solo le celle cambiate (`RoadsChanged`) | Regole testabili senza Unity; nessun ricaricamento della mappa |
| D28 | Le anse non possono toccare altre strade | Niente scorciatoie involontarie: una carta Percorso allunga sempre il tragitto o lo divide, mai lo accorcia |
| D29 | Ramo dell'Incrocio a T deciso alla nascita del nemico (variante di percorso), non al bivio | Percorsi deterministici e precalcolati; nessuna decisione durante il movimento |
| D30 | I volanti usano la stessa coppia spawn-base dei nemici di terra, in linea retta | Niente dati di mappa in più; la minaccia è chiara: la strada lunga non li rallenta |

### Decisioni tecniche di M5

| # | Decisione | Motivo |
|---|---|---|
| D31 | Abilità e Torre Mega sono carte di `cards.json` (`type: ability` / `mega`); un mazzo è una lista di ID di carte | Un solo formato per mazzi, collezione, livelli e frammenti |
| D32 | I limiti del mazzo (`config.deck`) sono massimi, con almeno 1 Struttura | Con i contenuti di M5 non ci sono 8 Strutture; il mazzo resta valido mentre il contenuto cresce |
| D33 | La Torre Mega è una torre con `mega: true` e un solo livello: niente fusione né salita di livello con le carte | È già forte; un solo modello chiaro da riconoscere |
| D34 | Le abilità non escono mai tra le carte; si usano con i tasti 1-2 e hanno una ricarica in tempo di battaglia (scala con x2/x3, si ferma in pausa) | Sono la parte "attiva" del mazzo, sempre disponibili |
| D35 | Potenza di una carta = 1 + `powerPerLevel` × (livello − 1); moltiplica il danno della torre, il bonus del Potenziamento, la forza dell'abilità. Le carte Percorso non hanno livelli | Una sola formula, facile da bilanciare in M6 |
| D36 | Salvataggio JSON con `formatVersion` e migrazioni sul JSON grezzo (`SaveMigrations`), un passo per versione | Si può cambiare il formato senza perdere i salvataggi vecchi |
| D37 | File rovinato: copia `save.corrupt-<data>.json` e profilo nuovo; file di una versione più nuova: lasciato intatto e sessione non salvata | Nessuna perdita di dati in nessun caso |
| D38 | Scrittura atomica (file temporaneo + `File.Replace`) e `-savePath` per le prove automatiche | Un crash a metà scrittura non rovina il salvataggio; i test non toccano il salvataggio vero |
| D39 | Al caricamento il profilo viene ripulito (carte sconosciute tolte, livelli limitati, almeno 1 mazzo) | Un salvataggio modificato a mano o di un'altra versione dei contenuti non blocca il gioco |
| D40 | Se il mazzo attivo non è giocabile, la battaglia usa `starterDeck` con un avviso | Il gioco non si blocca mai per un mazzo sbagliato |
| D41 | Il menu "Gioca" apre la prima mappa finché la selezione dei capitoli non arriva (M6) | Le stelle per mappa sono già salvate. Superata da D48 |

### Decisioni tecniche di M6

| # | Decisione | Motivo |
|---|---|---|
| D42 | Le abilità dei nemici sono blocchi facoltativi in `enemies.json`: `split` (alla morte), `summon` (ogni `interval` s), `heal` (aura). I figli nascono sul percorso del genitore, poco dietro di lui | Nessun codice per nemico: un nuovo nemico speciale è solo dati |
| D43 | I nemici creati durante un aggiornamento entrano in una coda e vengono aggiunti a fine passo | La lista dei nemici attivi non cambia mentre la si scorre |
| D44 | `boss: true` è solo un'etichetta per la presentazione (barra, scossa della telecamera); la resistenza ai controlli è un campo a parte (`controlResist`) | I boss restano nemici normali per le regole; la resistenza si può dare anche a nemici non boss |
| D45 | Un bot deterministico in `Game.Core.Simulation` gioca le battaglie per il bilanciamento e per `-devAutoPlay` | Lo stesso codice misura la difficoltà in batch e si guarda giocare nel player |
| D46 | Il fulmine a catena è una proprietà del livello di torre (`chainTargets`, `chainRange`, `chainFalloff`); è incompatibile con `splashRadius` | Due forme di danno ad area insieme sarebbero difficili da leggere e da bilanciare |
| D47 | I modelli delle torri nuove nascono da un basamento comune che cambia per livello (altezza, anello, borchie, stendardo, fascia d'oro) più una cima propria che cresce | 35 modelli con livelli riconoscibili senza disegnarli uno per uno; con il kit Kenney (M7) si sostituiscono dal registro |
| D48 | "Gioca" apre la scena ChapterSelect; la mappa scelta passa alla battaglia in `GameRoot.SelectedMapId`. Una mappa si apre con almeno 1 stella sulla precedente dello stesso capitolo | Progressione lineare semplice; le stelle sono già nel salvataggio |
| D49 | Il mazzo iniziale ha 8 Strutture; i mazzi già salvati non vengono cambiati | Il nuovo giocatore vede subito la varietà; il giocatore esistente non perde le sue scelte |
| D50 | Il bilanciamento si misura sul bot con il mazzo iniziale: 6 semi per mappa, livelli carta 1, 3 e 5. Obiettivo a livello 1: mappe 1-2 vinte sempre, 3-4 quasi sempre, 5 circa metà delle volte | Un giocatore umano sceglie meglio del bot; la mappa 5 deve restare una sfida |

## 4. Dati (`Assets/StreamingAssets/Data/`)

Ogni file ha `"formatVersion": 1`: il loader rifiuta versioni diverse, così un formato cambiato non viene letto male in silenzio. Le chiavi JSON sono in camelCase.

| File | Contenuto | Stato |
|---|---|---|
| `config.json` | HP della base, modelli delle tessere (anche `tiles.bridge`, il ponte), telecamera, regole di combattimento (`combat`), ondate (`waves`), torri (`towers.maxLevel`), EXP (`experience`), regole delle carte (`cards`), mazzo iniziale (`starterDeck`), velocità di gioco (`gameSpeed`), torre di prova (`debug.testTowerId`) | M2 |
| `enemies.json` | Nemici: `id`, `nameKey`, `model`, `movement` (`ground`/`air`), `maxHp`, `speed` (celle/s), `baseDamage`, `exp`, `armor` e `magicResist` (0–0,95, facoltativi), `boss`, `controlResist` (0–1), `split` (`enemy`, `count`), `summon` (`enemy`, `count`, `interval`), `heal` (`radius`, `amount`, `interval`) | M6 (9 nemici e 2 boss) |
| `chapters.json` | Capitoli e mappe: dimensioni, `waveSet`, spawn, base, strade, ostacoli | M6 (1 capitolo, 5 mappe) |
| `strings_it.json` | Testi dell'interfaccia (`chiave → testo`, formato `string.Format`) | M1 |
| `towers.json` | Torri: `id`, `nameKey`, `descriptionKey`, `tags`, `targets`, `defaultPriority`, `levels` (uno per livello: `model`, `damage`, `damageType`, `range`, `fireInterval`, `projectileModel`, `projectileSpeed`, `splashRadius`, `critChance`, `critMultiplier`, `chainTargets`, `chainRange`, `chainFalloff`, `effects`), `mega` | M6 (10 torri e 2 Torri Mega) |
| `waves.json` | Set di ondate: `firstWaveDelay`, `timeBetweenWaves`, crescita per ondata, `waves` → `groups` (`enemy`, `count`, `interval`, `delay`, `spawn`) | M6 (5 set, uno per mappa) |
| `cards.json` | Carte: `id`, `nameKey`, `descriptionKey` (per i Potenziamenti `{0}` = bonus in %), `type` (`structure`, `upgrade`, `path`), `rarity`, `tower` (Struttura), `upgrade` (`scope`, `tag`, `tower`, `stat`, `value`), `path` (`kind`, `span`, `depth`; descrizione con `{0}` = caselle in più e `{1}` = caselle del tratto), `maxStacks` (Potenziamenti e Percorsi), `ability` (Abilità) | M6 (46 carte: 10 Strutture, 2 Mega, 23 Potenziamenti, 5 Percorsi, 6 Abilità) |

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
- Riferimenti rotti: `debug.testTowerId`, i nemici delle ondate, il `waveSet` di ogni mappa e gli spawn nominati dai gruppi devono esistere. Ogni `nameKey` e `descriptionKey` deve essere in `strings_it.json`.
- Torri (non Mega) con un numero di livelli diverso da `config.towers.maxLevel`; ondate senza gruppi; gruppi con `count` < 1; effetti con magnitudo fuori range.
- Carte: Struttura con torre inesistente, Potenziamento senza blocco `upgrade` o con valore fuori range (`critChance` al massimo 1), carte Percorso senza blocco `path`, con `span` pari o fuori range (1–9), `depth` fuori range (1–6; per l'Incrocio a T almeno 2). Blocchi non pertinenti (`upgrade` su una Struttura, `path` su un Potenziamento…). Mazzo iniziale vuoto, senza Strutture, con doppioni, con carte inesistenti o oltre i limiti di `config.deck`.
- Abilità senza blocco `ability`, con ricarica sotto 1 s o con parametri mancanti per il loro tipo (raggio, danno, durata, cura). Carte Mega che non puntano a una torre `mega`, Strutture che puntano a una torre `mega`, torri Mega con più di un livello.
- Configurazione: `collection.levelCosts` con `maxCardLevel` − 1 voci, `rewards.starHpThresholds` con 3 soglie crescenti tra 0 e 1, `megaGuaranteedLevel` ≥ `megaMinLevel`.
- Valori fuori range.
  - I limiti stanno in `ValidationLimits`: non sono valori di bilanciamento, servono solo a intercettare refusi come una velocità 500 al posto di 5.0.
- Geometria delle mappe: confini, spawn sul bordo, tratti non diagonali, ostacoli fuori dalla strada, collegamento spawn→base.
- Nemici speciali (M6): `split` e `summon` verso nemici esistenti, con `count` 1-20; nessun ciclo di figli (A si divide in B che si divide in A); `summon.interval` ≥ 1 s, `heal.interval` ≥ 0,5 s, raggio dell'aura ≤ 10; `controlResist` tra 0 e 1.
- Fulmine a catena (M6): `chainTargets` 0-10, con `chainRange` > 0, `chainFalloff` in (0, 1] e senza `splashRadius`.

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
- Lo spawner di test di M1 è stato sostituito dalle ondate di `waves.json` (M2).

Con i valori attuali un predone (1,5 celle/s) percorre i 22 passi della mappa 1 in circa 14,7 s.

### Torri e combattimento (M2)

- **Piazzamento:** una torre occupa una cella di terreno libero. Strada, spawn, base, ostacoli e celle già occupate sono rifiutati (`BuildService.CanPlace`).
- **Statistiche per livello:** ogni livello in `towers.json` ha modello, danno, tipo di danno, gittata, cadenza, proiettile, raggio ad area, critico ed effetti.
  - Il numero di livelli deve essere uguale a `config.towers.maxLevel` (5).
- **Bersaglio:** solo i nemici vivi entro la gittata (distanza tra i centri, in celle) e dello strato giusto (`targets`: `ground`, `air`, `both`). La priorità si cambia in partita:

  | Priorità | Chi sceglie |
  |---|---|
  | Primo | Il nemico con meno strada da fare |
  | Ultimo | Il nemico con più strada da fare |
  | Più forte | Il nemico con più HP attuali |
  | Più vicino | Il nemico più vicino alla torre |

  A parità vince il nemico più vecchio (id più basso): la scelta è deterministica.
- **Cadenza:** quando `cooldown ≤ 0` e c'è un bersaglio, la torre spara e fa `cooldown += fireInterval`, così la cadenza media resta esatta. Senza bersaglio il cooldown resta a 0: la torre spara appena un nemico entra in gittata, ma non accumula colpi.
- **Critico:** si tira al momento dello sparo, con il generatore seminato della battaglia. Danno × `critMultiplier`.
- **Proiettili:** inseguono il bersaglio. Se muore prima, atterrano dove si trovava. Colpiscono entro `combat.projectileHitRadius`.
  - Con `splashRadius > 0` colpiscono ogni nemico dello strato giusto entro il raggio, altrimenti solo il bersaglio.
  - Prima applicano gli effetti, poi il danno: così una riduzione armatura vale già per il colpo che la applica.
- **Mitigazione:**
  - danno fisico: `danno × (1 − clamp(armatura − riduzioneArmatura, 0, maxDamageReduction))`;
  - danno elementale (fuoco, ghiaccio, elettrico, veleno): `danno × (1 − clamp(resistenzaMagica, 0, maxDamageReduction))`;
  - `maxDamageReduction` vale 0,9: nessun nemico è mai immune.
- **Effetti di stato:** un solo slot per tipo, senza accumulo. Riapplicando un effetto restano la magnitudo più alta e la durata residua più lunga.

  | Effetto | Magnitudo |
  |---|---|
  | Rallentamento | Velocità × (1 − m), massimo 0,9 |
  | Stordimento | Velocità 0 |
  | Veleno | m danni da veleno al secondo |
  | Bruciatura | m danni da fuoco al secondo |
  | Riduzione armatura | Armatura − m |

  I danni nel tempo contano solo per la parte del frame in cui l'effetto era ancora attivo.
- **Morte:** esce subito `EnemyKilled`, con EXP e torre responsabile (−1 per veleno e bruciatura), poi il nemico viene rimosso a fine tick.
- **Ordine di un tick:** ondate → effetti e movimento dei nemici → torri e proiettili → rimozione dei morti → controllo vittoria o sconfitta. Un frame lungo viene diviso in passi da al massimo 1/30 s.

### Ondate (M2)

- **Fasi:** conto alla rovescia (`firstWaveDelay`) → generazione → conto alla rovescia (`timeBetweenWaves`) → … → finite.
  - Il conto alla rovescia dell'ondata successiva parte quando la precedente ha generato l'ultimo nemico, anche se i suoi nemici sono ancora vivi.
- **Gruppi:** ogni gruppo genera `count` nemici, uno ogni `interval` secondi, a partire da `delay` secondi dall'inizio dell'ondata.
  - Se `spawn` manca, i nemici ruotano tra tutti gli spawn della mappa.
- **Crescita:** l'ondata `i` (da 0) ha HP × `(1 + hpGrowthPerWave × i) × hpMultiplier` e velocità × `(1 + speedGrowthPerWave × i) × speedMultiplier`.
  - I moltiplicatori della singola ondata servono per ondate speciali, come i boss.
- **Chiama ondata:** solo durante il conto alla rovescia. Dà `floor(secondi rimasti × waves.earlyCallExpPerSecond)` EXP, comunicati con l'evento `WaveStarted` e sommati all'EXP della battaglia.
- **Vittoria:** tutte le ondate generate, nessun nemico vivo e base in piedi. **Sconfitta:** base a 0 HP.

### EXP e livelli (M3)

- **Fonti di EXP:** i nemici uccisi danno la loro `exp`; "Chiama ondata" dà il bonus di anticipo.
- **Curva:** per passare dal livello L al livello L+1 servono `firstLevelExp + expIncreasePerLevel × (L − 1)` EXP, cioè 4, 6, 8, 10… con i valori attuali.
  - L'EXP in eccesso resta, quindi un guadagno grande può dare più livelli insieme: esce un evento `LeveledUp` per ogni livello.
- A inizio battaglia si ricevono `experience.startingPicks` scelte (2), per piazzare le prime torri prima della prima ondata.

### Carte (M3)

- **Offerta:** ogni livello aggiunge una scelta in coda. Una scelta mostra `cards.offerSize` (3) carte diverse estratte dal mazzo.
  - L'estrazione è pesata per rarità e senza reinserimento, quindi niente doppioni nella stessa offerta.
  - Pesi per rarità in `cards.rarityWeights`:

    | Comune | Rara | Epica | Leggendaria |
    |---|---|---|---|
    | 60 | 28 | 10 | 2 |

  - Una rarità con peso 0 non esce mai.
- **Le carte non si consumano.** Un Potenziamento che ha raggiunto il suo `maxStacks` non viene più offerto.
- **Rimescola:** `cards.rerollsPerBattle` (3) volte per battaglia; ogni rimescolamento estrae un'offerta nuova.
- **Pausa:** finché un'offerta è aperta o una Struttura aspetta la sua cella, `BattleSession.Tick` non avanza (`IsWaitingForPlayer`). La regola D13 vive in Core ed è testata.
- **Struttura:**
  - su una cella libera piazza la torre al livello 1;
  - con `cardMergeMode: placeOrUpgrade`, su una torre dello stesso tipo sotto il livello massimo la alza di 1 (D12);
  - con `placeOnly` piazza sempre una torre nuova.
- **Riserva:** con tasto destro o Esc la Struttura va nella riserva (`cards.reserveSlots` = 1). Se la riserva è piena, la carta va piazzata.
  - La carta in riserva si riprende quando nessun'altra scelta è in corso.
- **Potenziamento:** si applica subito e vale fino a fine battaglia.
  - Ambito: tutte le torri (`all`), un tag (`tag`) o un tipo di torre (`tower`).
  - Statistica migliorata:

    | Statistica | Effetto |
    |---|---|
    | `damage`, `range`, `splashRadius` | × (1 + somma dei bonus) |
    | `fireRate` | Colpi al secondo × (1 + somma); l'intervallo si divide |
    | `critChance` | + somma, massimo 1 |

  - I dati delle torri non cambiano: le statistiche effettive si calcolano a ogni richiesta (`UpgradeService.GetStats`).
  - Un colpo già sparato conserva le statistiche che aveva al momento dello sparo.
- **Percorso:** vedi la sezione "Carte Percorso".

### Fusione (M3)

- Si trascina una torre su un'altra dello stesso tipo e dello stesso livello, sotto il livello massimo.
- Resta la torre di destinazione, che sale di un livello; quella trascinata sparisce e libera la sua cella.
- Ogni livello ha un modello proprio: la torre cambia aspetto e compaiono un effetto e la scritta "Lv N".
- Anche una carta Struttura usata su una torre esistente produce lo stesso cambio di livello.

### Carte Percorso (M4)

Una sola strada, che il giocatore rimodella (D11).

**Forma** (blocco `path` della carta):
- La carta lavora su un tratto dritto di `span` caselle di strada (dispari: la casella puntata è quella centrale).
- Costruisce un'ansa a `depth` caselle di distanza dal tratto: parte dalla casella prima del tratto, lo costeggia e rientra nella casella dopo.
- L'ansa è lunga `span + 2 × depth` caselle; la strada si allunga quindi di `2 × depth`.

| Tipo (`kind`) | Effetto |
|---|---|
| `detour` (Deviazione) | Il tratto viene tolto e diventa terreno libero (edificabile) |
| `junction` (Incrocio a T) | Il tratto resta: due rami. I nemici di terra si alternano: il nemico n° *i* di ogni spawn prende, all'incrocio *j*, il ramo indicato dal bit *j* di *i* (0 = dritto, 1 = ansa). `depth` ≥ 2, così tra i rami resta del terreno |
| `bridge` (Ponte) | Come la Deviazione, ma l'ansa può passare sopra ostacoli (cella `Bridge`) e scavalcare un'altra strada dritta (cella `Crossing`) |

**Puntamento:**
- Sopra una casella di strada dritta, l'ansa va dal lato della casella in cui si trova il mouse.
- Sopra il terreno, si usa la strada dritta più vicina entro `depth` caselle, e l'ansa va verso il mouse.

**Validità:**
1. Il tratto è strada semplice, dritta e senza diramazioni laterali. Le caselle prima e dopo sono percorribili e non sono incroci di ponte. Il tratto non appartiene a un Incrocio a T.
2. Ogni casella dell'ansa sta nella mappa ed è terreno libero, senza torre. Fa eccezione il Ponte:
   - può passare sopra un ostacolo;
   - può scavalcare una strada dritta, ma solo andando dritto e mai alla prima o all'ultima casella dell'ansa.
3. L'ansa non tocca altre strade: ogni vicino percorribile di una sua casella è la casella precedente o la successiva (sul ponte, anche la strada scavalcata). Così non nascono scorciatoie.
4. Dopo la modifica, ogni spawn raggiunge ancora la base.

**Offerta:** una carta Percorso è offerta solo se ha almeno una posizione valida e non ha raggiunto `maxStacks`. Altrimenti il giocatore potrebbe restare bloccato con una carta impiazzabile.

**Ricalcolo:**
- Dopo la modifica si ricalcolano i percorsi.
- Ogni nemico di terra già in marcia riparte da dove si trova: verso la casella davanti o verso quella dietro, scegliendo il tragitto più corto fino alla base. Se le ha perse entrambe, va alla casella percorribile più vicina.
- La posizione resta continua: il nuovo percorso parte dal punto esatto del nemico.

**Incroci di ponte (`Crossing`):** chi ci entra deve uscire nella stessa direzione. Per queste celle lo stato dell'A* è (cella, direzione), per le altre è solo la cella. Su mappe senza ponti la ricerca dà quindi gli stessi percorsi di prima.

### Nemici volanti (M4)

- **Percorso:** i nemici con `movement: air` volano in linea retta dallo spawn alla base e ignorano strade e carte Percorso.
- **Bersagli:** li colpiscono solo le torri con `targets` `air` o `both` (Arcieri, Bobina Voltaica, Vedetta Antiaerea, Guglia del Fulmine, Torre delle Braci e le Torri Mega). Anche il danno ad area colpisce solo lo strato giusto.
- **Grafica:**
  - il modello vola a `flyerHeight` e la sua ombra (figlio `Shadow`) resta a terra;
  - i proiettili salgono verso di lui mentre si avvicinano.

### Mazzi e collezione (M5)

- **Mazzo:** lista di ID di carte (`DeckRules`). Limiti in `config.deck`: `maxStructures` 8 (almeno 1), `maxUpgrades` 4, `maxPaths` 3, `maxAbilities` 2, `maxMegas` 1, `maxDecks` 5. Niente doppioni.
- **Profilo** (`PlayerProfile`): monete, livelli e frammenti per carta, mazzi, mazzo attivo, stelle migliori per mappa. Un profilo nuovo ha `collection.startingCoins` (300) monete e un mazzo con `starterDeck`.
- **Livelli delle carte:** da 1 a `collection.maxCardLevel` (10). Il passaggio dal livello L a L+1 costa `collection.levelCosts[L-1]` (monete + frammenti della carta).
- **Potenza:** 1 + `collection.powerPerLevel` (0,06) × (livello − 1).
  - Strutture e Torre Mega: danno della torre × potenza (`UpgradeService.SetTowerPower`).
  - Potenziamenti: bonus × potenza.
  - Abilità: danno, bonus di Tamburi di Guerra e vita riparata × potenza.
- **Ricompense** (`RewardCalculator`, `config.rewards`):
  - stelle = soglie di `starHpThresholds` ([0; 0,5; 1]) raggiunte dalla vita rimasta alla base, in frazione del massimo; 0 in sconfitta;
  - vittoria: `victoryCoins` (100) + `coinsPerStar` (30) × stelle, e `fragmentsPerVictory` (10) frammenti divisi tra `fragmentCards` (2) carte a caso del mazzo che hanno livelli;
  - sconfitta: `defeatCoins` (25);
  - si tengono le stelle migliori di ogni mappa.

### Torre Mega (M5)

- Al massimo una per mazzo; la torre ha `mega: true` e un solo livello.
- Nelle offerte: dal livello di battaglia `cards.megaMinLevel` (8) con peso `cards.megaWeight`; da `cards.megaGuaranteedLevel` (10) occupa sempre uno dei 3 posti, finché non viene presa.
- Si prende una sola volta per battaglia (`CardService.MegaTaken`). Si piazza come una Struttura, ma non si fonde e non sale di livello.
- Contenuto M5: Faro Solare (fuoco, area, bruciatura, terra e aria).

### Abilità attive (M5)

- Le carte Abilità del mazzo occupano gli slot 1 e 2 (`AbilityService`). Non sono mai offerte al level-up.
- Ogni abilità ha `cooldown` e `initialCooldown` (secondi di battaglia). Non si usano a battaglia finita né mentre una carta è in scelta o in piazzamento.

  | Tipo | Effetto |
  |---|---|
  | `areaDamage` | Danno ed effetti ai nemici entro `radius` dal punto scelto (va puntata col mouse) |
  | `nova` | Danno ed effetti a tutti i nemici dello strato `targets` |
  | `towerBoost` | +`value` alla statistica `stat` di tutte le torri per `duration` secondi |
  | `repairBase` | La base recupera `heal` punti vita, senza superare il massimo |

- Contenuto M5: Meteora, Gelo Improvviso, Tamburi di Guerra, Riparazione.

### Salvataggio (M5)

- File `save.json` in `Application.persistentDataPath` (oppure `-savePath`), scritto dopo ogni modifica del profilo e a fine battaglia.
- Formato: `formatVersion`, `coins`, `cardLevels`, `fragments`, `decks` (nome e carte), `activeDeck`, `mapStars`.
- Versioni: vedi D36-D39. Le migrazioni vanno aggiunte a `SaveMigrations.All` e `SaveData.CurrentVersion` va alzato.

### Nemici speciali e boss (M6)

- **Divisione (`split`):** alla morte nascono `count` nemici `enemy` sul percorso del genitore, distanziati di 0,3 celle all'indietro (mai prima dell'inizio del percorso). Ereditano i moltiplicatori di HP e velocità dell'ondata.
- **Evocazione (`summon`):** ogni `interval` secondi di battaglia, a partire dal primo intervallo, nello stesso modo.
- **Cura (`heal`):** ogni `interval` secondi il nemico cura di `amount` (× moltiplicatore HP dell'ondata) sé stesso e i vicini entro `radius`, senza superare gli HP massimi. Il numero di cura appare in verde.
- **Resistenza ai controlli:** rallentamento × (1 − `controlResist`) e stordimento più corto dello stesso fattore. Veleno, bruciatura e rottura dell'armatura non cambiano.
- **Boss:** barra della vita in alto al centro e scossa della telecamera (in `BattleVisuals`: arrivo, morte, colpo alla base).

### Fulmine a catena (M6)

- Dopo il colpo sul bersaglio, il fulmine salta al nemico vivo più vicino non ancora colpito, entro `chainRange` dall'ultimo colpito, fino a `chainTargets` salti.
- Ogni salto moltiplica il danno per `chainFalloff`. Rispetta lo strato (terra/aria) della torre; gli effetti si applicano a tutti i colpiti.
- Grafica: una linea spezzata tra i nemici colpiti (`ChainLightning`), visibile per `chainLifetime`.

### Capitolo e bilanciamento (M6)

- Mappe del Capitolo 1:

| Mappa | Dimensioni | Spawn | Ondate | Novità |
|---|---|---|---|---|
| 1. Guado dei Salici | 12×20 | 1 | 5 | Base del gioco |
| 2. Passo del Corvo | 12×22 | 1 | 7 | Strada a serpentina, Scudieri e Melme |
| 3. Rovine di Pietrafonda | 14×20 | 2 | 8 | Due ingressi, Mistici, boss Colosso di Pietra |
| 4. Cieli di Cenere | 14×22 | 1 | 9 | Molti volanti, Ali di Tempesta |
| 5. Trono della Regina | 16×22 | 2 | 10 | Colosso a metà, boss Regina dello Sciame |

- Il bot sceglie le carte con priorità fisse: Torre Mega, poi una torre antiaerea se non ne ha, poi fino a 3 tipi di torre, poi i livelli delle torri e i Potenziamenti utili. Piazza le torri dove coprono più strada, fonde le torri uguali, usa le abilità su gruppi di nemici o sui boss.
- Ultimo report (6 semi per riga):

| Mappa | Vittorie a livello carta 1 | Livello 3 | Livello 5 |
|---|---|---|---|
| 1 | 6/6 | 6/6 | 6/6 |
| 2 | 6/6 | 6/6 | 6/6 |
| 3 | 5/6 | 6/6 | 6/6 |
| 4 | 5/6 | 6/6 | 5/6 |
| 5 | 3/6 | 2/6 | 2/6 |

- I livelli carta pesano poco (+6% a livello) per scelta: la progressione aiuta ma non sostituisce le scelte in battaglia. Sulla mappa 5 il risultato dipende soprattutto da come esce il mazzo.

### Ritmo del gioco

- `config.gameSpeed.steps` ([1, 2, 3]): il pulsante passa da una velocità alla successiva.
- La pausa (Spazio o pulsante) e il piazzamento fermano la simulazione. Telecamera, UI e animazioni degli effetti continuano.

### Grafica ed effetti di M2

- **Pooling:** modelli di nemici, torri, proiettili e fantasma di piazzamento passano da `PrefabPool`, con un `ObjectPool` per ogni ID modello. Anche i numeri di danno (TextMeshPro 3D) e le particelle hanno un pool.
- **Nemici:** un flash bianco quando vengono colpiti, applicato con `MaterialPropertyBlock` (nessun materiale duplicato). La barra della vita è sempre rivolta alla telecamera e resta nascosta a vita piena.
- **Numeri di danno:**
  - normali in bianco;
  - critici più grandi, gialli e con "!";
  - i danni nel tempo vengono sommati per nemico e mostrati ogni 0,5 s, in verde.
- **Particelle:** l'impatto è scalato sul diametro dell'area, più la particella di morte.
- **Cannone:** ogni livello è più alto e aggiunge un elemento: anello di bronzo, merli, fascia blu, finiture d'oro e cristallo. Ha anche più canne, così una fusione si riconosce subito.
  - La torretta (figlio `Turret` del modello) ruota verso il bersaglio.
- I parametri solo estetici (durate, colori, dimensioni) stanno in `Settings/BattleVisuals.asset`. Le regole di gioco restano tutte nei JSON.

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
| M2 | Torre, targeting, proiettili, danni, ondate da JSON, pooling | ✅ |
| M3 | EXP, level-up, scelta tra 3 carte, fusione | ✅ |
| M4 | Carte Percorso, ricalcolo del percorso, nemici aerei | ✅ |
| M5 | Deckbuilder, collezione, salvataggio, Torre Mega, abilità attive | ✅ |
| M6 | Contenuti e bilanciamento | ✅ |
| M7 | Rifinitura, Kenney kit, impostazioni, build `.exe` | — |
| M8 | Eroi, modalità infinita (opzionale) | — |
