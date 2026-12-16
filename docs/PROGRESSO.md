# Vanguard: stato dei lavori

File per riprendere il lavoro in una nuova sessione. Aggiornato al **2026-12-16**.

## Dove siamo

| Milestone | Contenuto | Stato | Commit |
|---|---|---|---|
| M0 | Progetto, pacchetti, assembly, scene, event bus, test | ✅ | — |
| M1 | Griglia, A*, base, telecamera, dati JSON | ✅ | `e399787` |
| M2 | Torri, targeting, proiettili, danni, ondate, pooling | ✅ | `2b5e594` |
| M3 | EXP, level-up, scelta tra 3 carte, fusione | ✅ | `c74626d` |
| M4 | Carte Percorso, ricalcolo percorso, nemici volanti | ✅ | `ff27458` |
| M5 | Deckbuilder, collezione, salvataggi, Torre Mega, abilità | ✅ | `bd6701a` |
| M6 | Contenuti (capitolo 1, 10 torri, boss, 46 carte), bilanciamento | ✅ | `8b3df65` |
| **M7** | **Rifinitura, Kenney kit, impostazioni, build `.exe`** | **da fare** | — |
| M8 | Eroi, modalità infinita (opzionale) | da fare | — |

**Prossimo passo:** iniziare M7 dopo la conferma dell'utente (M6 è stata consegnata, conferma non ancora data).

## Regole di lavoro

- Una milestone alla volta. Alla fine di ognuna:
  1. 0 errori e 0 warning di compilazione;
  2. tutti i test verdi;
  3. spiegare come provarla;
  4. aggiornare README e `docs/DESIGN.md`;
  5. fare il commit;
  6. **aspettare la conferma** dell'utente.
- Rispondere in italiano; il codice resta in inglese.
- Mai modificare a mano i file YAML `.unity`, `.prefab` e `.asset`; mai cancellare i file `.meta`. Scene e prefab si generano con gli script *Tools → Setup*.
- Nessun asset, nome o marchio di Raid Rush: tutto deve essere originale.
- Non chiudere mai l'Editor di Unity dell'utente. Se è aperto, i comandi in batch falliscono (exit 1): chiedere all'utente di chiuderlo.

## Piano di M7 (dalla specifica)

- **Kenney Tower Defense Kit (CC0)** in `Assets/_Project/Art/Kenney/`: collegare i modelli dal `ModelRegistry`, per ID, al posto dei placeholder. Le torri a 5 livelli devono restare distinguibili.
- **Impostazioni:**
  - audio con un mixer: master, musica ed effetti;
  - risoluzione, schermo intero e vsync;
  - salvate su disco.
- **Audio:** suoni di sparo, impatto, morte, level-up, carte e boss, più la musica. Gli asset devono essere originali o CC0.
- **Rifinitura:**
  - animazioni delle carte;
  - grafica della schermata dei capitoli (oggi solo riquadri colorati);
  - menu principale;
  - anteprima delle ondate;
  - tooltip.
- **Build di rilascio:** il menu *Tools → Build → Windows* compila con IL2CPP. Obiettivo: 1080p a 60 fps su RX 6700 XT.
- **Problemi noti da guardare:**
  - in uno screenshot in auto-play la velocità mostrava "x3" in modo inatteso (causa mai trovata);
  - la barra delle abilità copre in parte la riga dei suggerimenti in basso;
  - `LiberationSans SDF.asset` risulta modificato perché Unity aggiorna l'atlante dinamico: va lasciato fuori dai commit.

## Comandi utili

Il progetto deve essere **chiuso** nell'Editor.

```bash
# Unity
"/c/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Unity.exe"

# Setup completo (compila e rigenera scene, prefab e asset)
Unity.exe -batchmode -quit -projectPath <progetto> -executeMethod Game.EditorTools.Setup.SetupAll.RunBatch -logFile <log>
#   nel log cerca: error CS|warning CS|UAL[0-9]|\[Setup\]|Exception

# Test EditMode (risultato atteso: "Result: Passed total=214")
powershell -ExecutionPolicy Bypass -File tools\run-tests.ps1

# Report di bilanciamento -> TestResults/balance.txt
Unity.exe -batchmode -quit -projectPath <progetto> -executeMethod Game.EditorTools.Balance.BalanceReport.RunBatch -logFile <log>

# Build di prova
Unity.exe -batchmode -quit -projectPath <progetto> -buildTarget Win64 -buildWindows64Player <cartella>\Vanguard.exe -logFile <log>
```

**Opzioni del player per le prove:**

| Opzione | Effetto |
|---|---|
| `-screen-fullscreen 0 -screen-width 1600 -screen-height 900` | Finestra 1600×900 |
| `-savePath <file.json>` | Salvataggio di prova |
| `-startScene Battle` (oppure `MainMenu`, `DeckBuilder`, `ChapterSelect`) | Apre subito quella scena |
| `-devMap ch1_m3` | Mappa della battaglia |
| `-seed 5` | Seme casuale |
| `-devAutoPlay 1` | Gioca il bot |
| `-devSpeed 2` | Velocità: indice, 0 = x1 |
| `-devCallWave 1` | Chiama subito la prima ondata |
| `-devTowers "x,y,livello,torre;..."` | Piazza torri di prova |
| `-captureScreenshot <png> -captureDelay <s>` | Screenshot dopo N secondi, poi chiude |

## Trappole note

- **Sostituzioni con perl:** mangiano `$"` nelle stringhe interpolate C#. Dopo ogni modifica fatta con perl, controllare il risultato con grep.
- **Unity 6.7 segnala i campi statici mutabili** (warning UAL0010/0013). Usare `static readonly` su tipi immutabili oppure proprietà `=>`.
- **Mai usare `?.` o `??` su `UnityEngine.Object`.**
- **uGUI:** `Image.Filled` non funziona senza sprite. Per le barre usare riempimenti guidati dagli anchor.
- **Font:** potrebbe non avere i glifi ★ e ▲, quindi usare testo semplice.
- **JSON:**
  - il DataLoader rifiuta i campi sconosciuti: ogni campo nuovo va aggiunto prima in `Definitions.cs`;
  - controllare ogni file con `node -e "JSON.parse(...)"`.
- **EventBus:** vive per tutto il gioco, quindi sessioni e presenter devono chiudere le proprie sottoscrizioni.
- **Interfacce generate (HUD, DeckBuilder, ChapterSelect):** per farle ricreare bisogna cambiare il loro *layout marker*. Oggi sono:
  - `_Layout_M6` per HUD e ChapterSelect;
  - `_Layout_M5` per DeckBuilder.
- **Commit:** terminano con `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Dove guardare

- `README.md`: come giocare, comandi, strumenti dell'Editor.
- `docs/DESIGN.md`: architettura, formule, regole e decisioni D1-D50, report di bilanciamento.
- `Assets/StreamingAssets/Data/`: tutti i contenuti (JSON).
- `Assets/_Project/Scripts/Core/Simulation/`: bot e simulatore per il bilanciamento.
