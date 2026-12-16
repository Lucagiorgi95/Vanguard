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

## 4. Proposte in attesa di conferma

Queste sono le proposte avanzate in fase di pianificazione. Verranno confermate o cambiate prima della milestone indicata.

| Tema | Proposta | Alternativa | Entro |
|---|---|---|---|
| Economia in battaglia | Niente oro: torri e potenziamenti arrivano solo dalle carte del level-up | Oro dai nemici e costo per ogni torre | M2 |
| Modello delle strade | Un'unica strada che il giocatore modifica: la Deviazione sostituisce un tratto con un'ansa, l'Incrocio a T divide i nemici a turno tra due rami, il Ponte scavalca strade o ostacoli | Rete libera in cui i nemici seguono sempre il percorso più breve | M4 |
| Fusione tramite carta | `cardMergeMode` in `config.json`. Default: la carta alza di +1 livello una torre di quel tipo | La carta vale come una copia di livello 1 | M3 |
| Annullare il piazzamento | Il gioco resta in pausa durante il piazzamento; con il tasto destro la carta va in una riserva (1 slot) | La carta va persa | M3 |

## 5. Milestone

| Milestone | Contenuto | Stato |
|---|---|---|
| M0 | Progetto, pacchetti, assembly, cartelle, scene, event bus, test, Git | ✅ |
| M1 | Griglia, telecamera, percorso minimo, A*, nemico che arriva alla base, HP della base, DataLoader e validazione | — |
| M2 | Torre, targeting, proiettili, danni, ondate da JSON, pooling | — |
| M3 | EXP, level-up, scelta tra 3 carte, fusione | — |
| M4 | Carte Percorso, ricalcolo del percorso, nemici aerei | — |
| M5 | Deckbuilder, collezione, salvataggio, Torre Mega, abilità attive | — |
| M6 | Contenuti e bilanciamento | — |
| M7 | Rifinitura, Kenney kit, impostazioni, build `.exe` | — |
| M8 | Eroi, modalità infinita (opzionale) | — |
