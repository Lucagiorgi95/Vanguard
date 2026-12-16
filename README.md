# Vanguard

Tower defense 3D con struttura roguelike e deckbuilder, single-player per Windows.
Costruisci un mazzo, sconfiggi i nemici per guadagnare EXP e a ogni level-up scegli 1 carta tra 3: torri, potenziamenti o tessere strada.

Dettagli di design, formule e decisioni sono in [docs/DESIGN.md](docs/DESIGN.md).

**Stato:** M0 completata (progetto, pacchetti, assembly, scene vuote, test).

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

1. Apri la scena `Assets/_Project/Scenes/Boot.unity`.
2. Premi **Play**.
   - Boot carica subito MainMenu, che per ora mostra solo il titolo.

Le scene vanno sempre avviate da Boot: dalla milestone M1 Boot carica e valida i dati JSON prima di proseguire.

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
| *Tools → Setup → Project (M0)* | Crea cartelle e scene mancanti, configura Player e Build Settings, importa le risorse di TextMeshPro. Non sovrascrive scene già esistenti. |

Le scene e i prefab si creano solo tramite questi script o dall'Editor, mai modificando a mano i file YAML.

## Build per Windows

1. *File → Build Profiles → Windows* (le scene sono già in lista, con Boot per prima).
2. Premi **Build** e scegli una cartella fuori da `Assets/`, ad esempio `Builds/Windows/`, che è ignorata da Git.

Dalla milestone M7 ci sarà il menu *Tools → Build → Windows* per la build di rilascio con IL2CPP.

## Struttura

```
Assets/
  _Project/
    Scripts/Core/          Game.Core: regole di gioco in C# puro, senza UnityEngine
    Scripts/Presentation/  Game.Presentation: MonoBehaviour, scena, input, grafica
    Scripts/UI/            Game.UI: carte, HUD, tooltip
    Scripts/Editor/        Game.Editor: script di setup e build
    Tests/EditMode/        Game.Tests.EditMode: test delle regole (NUnit)
    Scenes/                Boot, MainMenu, DeckBuilder, ChapterSelect, Battle
    Settings/              asset URP e azioni dell'Input System
    Prefabs/ Materials/ Art/ (Art/Kenney per il Kenney Tower Defense Kit)
  StreamingAssets/Data/    contenuti JSON (da M1)
docs/DESIGN.md             design, formule, decisioni
tools/run-tests.ps1        test da riga di comando
```
