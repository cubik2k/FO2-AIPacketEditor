# Fallout 2 AI Packet Editor

A Windows editor for the AI packets in Fallout 2's `data\ai.txt`, for modders.
It works with the original game, Fallout 2 CE and mods. The format is described at
[fodev.net](https://fodev.net/files/fo2/ai_txt.html).

> The user interface is in Polish. A Polish manual is in [Instrukcja.txt](Instrukcja.txt).

## Download

Get the zip from [Releases](https://github.com/cubik2k/FO2-AIPacketEditor/releases), unzip it anywhere and run
`AIPacketEditor.exe`. It needs Windows 7 or newer with .NET Framework 4, which Windows 10 and 11 already have.
Nothing is installed; settings are kept in `AIPacketEditor.ini` next to the program.

## Features

- **Packet list** with a filter by name, packet number or `key=value` (for example `attack_who=closest`).
  Packets with errors are shown in red, changed ones in blue.
- **Every key of a packet** with a description and a list of allowed values. Values the engine does not
  recognise (`no_pref`, `never`, `random`) are marked.
- **Combat messages:** the message ranges with a preview of the texts from `combatai.msg`.
- **Critters using the packet,** read from the unpacked `proto\critters\*.pro` files with their names from
  `pro_crit.msg`.
- **Checking the whole file:** duplicate packet numbers and names, unknown values, `secondary_freq` or
  `called_freq` set to 0, empty or reversed message ranges, packets without a constant in `aipacket.h`.
- **New, duplicate, rename and delete packets.** New packets get the first free number.
- **`scripts\headers\aipacket.h`:** adds the constant of a packet, for example
  `#define AI_NUKE_TEMPLE_MONK_GUARD               (191)`, aligned like the other lines.
- **Compare with another `ai.txt`** (for example a mod against the original game) and take over chosen
  values or whole packets.
- **Game file paths** can be set by hand for each `ai.txt`: data folder, text language, `AIBDYMSG.TXT` and
  `AIGENMSG.TXT`, `itempid.h`, `aipacket.h` and the critter PRO folder.
- **Safe saving:** a file saved without changes is identical byte for byte, new keys go to their
  alphabetical place, and a backup `ai.txt.bak_<date>` is made before the first save of a session.
  The same goes for `aipacket.h`.

## Where the game files are looked for

By default relative to `ai.txt`, which normally is `<data>\data\ai.txt`:

| File | Default place |
|---|---|
| `combatai.msg`, `pro_crit.msg` | `<data>\text\english\game` (or the first language found) |
| `AIBDYMSG.TXT`, `AIGENMSG.TXT` | next to `ai.txt`; a built-in list from Fallout 2 is used without them |
| `itempid.h`, `aipacket.h` | `<data>\scripts\headers` |
| critter PRO files | `<data>\proto\critters` |

Each place can be changed in **Plik > Ścieżki do plików gry** (File > Game file paths).

## Building

Run `Build.ps1` in PowerShell. It needs nothing but .NET Framework 4, whose `csc.exe` comes with Windows.

```powershell
.\Build.ps1                                   # tests use the ai.txt files listed in samples.local.txt
.\Build.ps1 -Samples D:\Fallout2\data\data\ai.txt
.\Build.ps1 -SkipTests
```

The tests only read the given `ai.txt` files; saving is tested on copies in the temp folder.

## License

[MIT](LICENSE). Fallout 2 and its files belong to their owners and are not part of this project.
