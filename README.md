# Apsara Clip Queue — Windows FIFO / FILO Clipboard Manager

**Apsara Clip Queue** is a lightweight, standalone Windows desktop application designed for documentation and repetitive copy-paste workflows.

## Key Features

- **Starts OFF (Standby) by Default**: The clipboard window does not open and custom copy/paste keys stay completely inactive until you press **`F11`** or **`F12`**.
- **Two Ordering Modes**:
  - **FIFO · Queue (First In, First Out)**: Copy `apple` → `mango` → `cat`. Pasting outputs **`apple`**, then **`mango`**, then **`cat`**.
  - **FILO · Stack (First In, Last Out)**: Copy `apple` → `mango` → `cat`. Pasting outputs **`cat`**, then **`mango`**, then **`apple`**.
- **Fully Customized Keys**: Assign any key or combination for:
  - **Activation Toggle** (`F11 or F12` by default; can be set to `F11 only`, `F12 only`, or a custom key combo)
  - **Queue Copy** (`Ctrl + Shift + C` by default)
  - **Queue Paste** (`Ctrl + Shift + V` by default)
  - **Switch FIFO / FILO** (`Ctrl + Shift + M` by default, optional)
  - **Clear Queue** (`Ctrl + Shift + X` by default, optional)
- **Preserves Regular Clipboard**: By default, your normal Windows `Ctrl + C` / `Ctrl + V` stays separate from Apsara Clip Queue.
- **Visual Queue Window**: Shows a bright **`NEXT`** badge on the exact item that will paste next, dynamically updating as you switch between FIFO and FILO. Includes reorder (`↑`/`↓`), edit (`✎`), delete (`×`), manual add (`+`), click-to-copy, **Undo**, **Clear All**, and an always-on-top pin.
- **Zero Dependencies**: Single native Windows executable (`Apsara Clip Queue.exe`) built with built-in .NET Framework & WPF — runs on Windows 10 / 11 with no extra installs.

## How to Use

1. Double-click **`Apsara Clip Queue.exe`**. It launches quietly in the Windows **system tray** in **OFF** mode.
2. Press **`F11`** or **`F12`** whenever you want to turn Apsara Clip Queue **ON**. The compact queue window appears without stealing focus from your document.
3. Select text anywhere and press **`Ctrl + Shift + C`** (or your custom copy key) to store items.
4. Click where you want to paste and press **`Ctrl + Shift + V`** (or your custom paste key). Items paste in **FIFO** or **FILO** order.
5. Switch between **FIFO · Queue** and **FILO · Stack** anytime from the window, the tray menu, or **`Ctrl + Shift + M`**.
6. Press **`F11`** or **`F12`** again to turn Apsara Clip Queue **OFF** and hide the window.

## Settings & Persistence

Click the gear icon (`⚙`), click the hotkey bar in the main window, or right-click the **Apsara Clip Queue** tray icon → **Settings & Custom Keys...**.

Settings are saved automatically to:
`%APPDATA%\ApsaraClipQueue\settings.json`

## Rebuilding from Source

Run in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
