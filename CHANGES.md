# Changes

## 1.2

First public release.

- Editing of all AI packet keys from `data\ai.txt`, with descriptions and allowed values.
- Combat message ranges with a preview of the texts from `combatai.msg`.
- Critters using a packet, read from `proto\critters\*.pro`.
- Checking of the whole file.
- New, duplicate, rename and delete packets.
- Adding packet constants to `scripts\headers\aipacket.h`.
- Comparing with another `ai.txt` and taking over values or packets.
- Game file paths set for each `ai.txt`; the edited `ai.txt` follows the chosen data folder.
- Saving that keeps the file layout, with a backup before the first save.
