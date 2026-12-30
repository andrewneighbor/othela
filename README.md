<img src="assets/icon.svg" width="64" height="64" alt="">

# Othéla name generator

A Windows application that draws names from the Othéla naming database. It is one file, `Othela.exe`, about 1 MB. It needs no installation, and it works without an internet connection. It runs on Windows 10 (version 1903 or later) and Windows 11.

## Download

[Download Othela.exe](https://github.com/andrewneighbor/othela/releases/latest/download/Othela.exe) and double-click it. The file is not signed, so Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**.

### Updates

When you open Othéla, it asks GitHub if there is a newer version. If there is, it asks you if you want to update. Choose **Yes, update** to download the new version and restart. Your saved names are kept. Choose **Not now** to continue, and it asks again the next time you open it. Nothing about your names is sent.

Version 2.2.0 and earlier do not have this. Download the file again to replace them.

## Using it

Open `Othela.exe`, choose what you are naming, and press **Generate** or Enter. The sentence at the bottom holds the filters: choose an underlined part to change it, and the names are drawn again. A list avoids look-alike names and repeated endings while there are other choices.

Each name is a band. Choose a band, or use the arrow keys, to open it. Point at a closed band to copy or save its name without opening it.

- **Person, Household, Avel, Settlement** name people, their families and the places they live.
- **Landscape, Institution, Ceremony** come with a short description of each name.
- **Look up** searches all records, including established places, reserved spellings and rejected names. Generate never draws those. Names that are not available look like bare clay.
- **Patterns** turns any name you type into a tile, a flag, a family crest and more, to download as pictures.
- **Rules** explains how to make a name of your own: openings, endings, spelling and sounds.
- **Save** keeps a name on this computer, in `%APPDATA%\Othela\saved-names.txt`.

The tiles beside a name are drawn from its letters, so a name always has the same pattern. An accented letter lights the center of the tile. The colors depend on the place in the list and on the colors you choose for the window.

Three small buttons at the top right change the colors: **Light** (sun), **Night** (moon) and **Black** (circle). Until you choose one, Othéla follows Windows: Light, or Black when Windows is dark. Saved pictures use the colors on screen. Your choice is kept in `%APPDATA%\Othela\look.txt`; delete that file to follow Windows again.

The generator only gives names that are recorded in the database. It never joins an opening and an ending that have not been approved.

### Working with a list

- **Back and forward:** the arrows beside Generate return to earlier lists. Alt+Left, Alt+Right and the back button of a mouse do the same.
- **Changing tabs:** each tab keeps its names, filters and open band until you close the application. Only Generate or a new filter draws new names.
- **Hold:** keeps a given name, a household or an Avel while Generate draws the rest. What you hold is at the end of the sentence. Choose it there to release it.
- **From one family:** choose "names from one family" to give every person the same Avel. An Avel has many households, so some of these people share a household and others do not.
- **A settlement with surroundings:** draws a settlement, three landscape features and an institution to use together. Any of them can be held. The database records no link between them.
- **Names that belong together:** the underlined line in an open band lists names with the same root, or the places, institutions and ceremonies that the database links.
- **Picture:** saves a name with its tiles, or one tile alone, as a PNG file.

### Patterns

The Atanari make their flags and family crests from the tiles of a name: the name of the family, the place or whatever the flag is for. Patterns opens on the name that was on screen. Type any other name to replace it. The button beside the name types é.

- **Tile:** one tile.
- **Pattern:** the tile repeated. It has no seams, so you can repeat the picture too.
- **Flag:** one of 19 layouts. The first one, **letters**, is described below. The others are made of tiles, such as stripes, a cross, a disc or a pennant. **New layout** picks another at random. Choose the underlined layout to pick one yourself.
- **Flag, letters:** the flags of the Atanari in indigo, ivory, blue and gold, whichever color you choose on the right. They are built the way the six supplied drawings were made: every letter has its own outline, drawn for one position in one arrangement. Orsén, Atanar, Meridén, Tervain, Saldéra, Ninaran, Idror and Indén come out exactly as they were drawn. Every name of one word in the lists has its letters. Another name has no flag here, because someone has to look at each new flag first. Choose another layout for it.
- **Flag, Composed (trial):** the first trial, only kept for comparison. Each letter is one stroke that is stretched until the strokes meet. A new name takes a few seconds. A name with a space, or with one of the letters j, k, q, w, x or z, has none. New layout never picks a layout on trial.
- **Flag, Compare (trial):** the supplied drawing, the composed flag and the flag from letters side by side, with each letter alone below them.
- **Crest:** a shield, for a family.
- **Banner:** hangs from the top.
- **Seal:** a round mark, with the center of the tile repeated around it.
- **Border:** one row of tiles, for the edge of a page. It repeats without a seam.

Choose one of six colors on the right. **Download** saves the shape on screen as a PNG file with a longest side of about 2400 pixels. **Download all** saves every shape in that color in one ZIP file, with the flag in the layout on screen. Outside a crest, banner, seal or cut flag the picture is transparent.

A recorded name has the same tile here as in the lists. A full name uses its given name, so type the household or the Avel by itself for the crest of a family.

### Saved names

Each saved name can have a group and a note, written in the sentence at the bottom. **Copy all** and **Export** use the group on screen. Export writes a text file or a CSV file for a spreadsheet. **Undo remove** or Ctrl+Z puts back a name you removed, until you close the application.

Version 2.0 and earlier cannot read a saved name that has a group or a note, and lose it when they save another name. Use one version.

### Rules

Rules opens with a plain, numbered list of every rule. Five parts after it explain them: make a name, pick the parts, spell it, say it and check it. Next goes through them in order. "Pick the parts" opens on the kind of name you were looking at. A name you make this way is your own. It is not added to the database, and Generate never draws it.

## Changing the names

Replace `data/catalog.json` with the new edition, then run `build.cmd`. The build uses the compiler included with Windows, checks the catalog first, and writes `dist/Othela.exe`.

| Path | Contents |
|---|---|
| `data/` | `catalog.json` and `settings.json` from the Othéla Naming Package 1.0, with the catalog expanded to edition 1.1 |
| `data/variety.json` | Look-alike names and endings to keep apart in a list |
| `data/rules.json` | The text of the rules. The build stops if an example or a claim no longer fits the catalog |
| `src/Names.cs` | Drawing rules, search and saved names |
| `src/Rules.cs` | Arranges the rules for the window |
| `src/Tile.cs` | The colors, the tiles, the lettering and the bands |
| `src/Emblem.cs` | The shapes in Patterns: flag, crest, banner and others |
| `src/Heraldry.cs` | The Atanari flags: the strokes of the letters, and how they are composed |
| `data/flags.json` | The six supplied flag drawings |
| `flags.cmd`, `src/flags.cs` | Draws the Atanari flags beside the supplied drawings in `dist/flags`. `flags catalog` measures the flag of every name, which takes about an hour |
| `src/Fitted.cs` | The Atanari flags from letters: the letters of the supplied drawings, and how the group of each arrangement repeats |
| `data/letters.txt` | The other letters for these flags, and the arrangement of each name |
| `src/Whirl.cs` | Finds joints that look like a swastika: four arms that bend the same way. No composed flag with one is used |
| `rebuild.cmd`, `src/rebuild.cs` | Builds the flags from letters without the saved drawings, compares the supplied ones with `assets/flags/` pixel by pixel, checks the flag of every name, and puts pictures and a report in `dist/rebuilt`. Takes almost an hour |
| `audit.cmd`, `src/audit.cs` | Looks for such joints in the tile and the flags of every name, in `dist/audit`. Takes one to two hours |
| `assets/flags/` | The six supplied drawings and the corrected Idror and Indén as SVG, only for comparison |
| `src/App.cs`, `src/Window.xaml` | The window |
| `assets/fonts/` | Bricolage Grotesque and Gabarito, under the SIL Open Font License |
| `src/Update.cs` | Finds and installs a newer version |
| `src/check.cs` | Checks that run before each build |
