<img src="assets/icon.svg" width="64" height="64" alt="">

# Othéla name generator

A Windows application that draws names from the Othéla naming database. It is one file, `Othela.exe`, about 750 KB. It needs no installation and no internet connection. It runs on Windows 10 (version 1903 or later) and Windows 11.

## Download

[Download Othela.exe](https://github.com/andrewneighbor/othela/releases/latest/download/Othela.exe) and double-click it. The file is not signed, so Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**.

## Using it

Open `Othela.exe`, choose what you are naming, and press **Generate** or Enter. Changing a filter draws again. A list avoids look-alike names and repeated endings while there are other choices.

- **Person, Household, Avel, Settlement** name people, their families and the places they live.
- **Landscape, Institution, Title or ceremony** come with a short description of each name.
- **Look up a name** searches all records, including established places, reserved spellings and rejected names. Generate never draws those.
- **Save** keeps a name on this computer, in `%APPDATA%\Othela\saved-names.txt`.

The generator only gives names that are recorded in the database. It never joins an opening and an ending that have not been approved.

## Changing the names

Replace `data/catalog.json` with the new edition, then run `build.cmd`. The build uses the compiler included with Windows, checks the catalog first, and writes `dist/Othela.exe`.

| Path | Contents |
|---|---|
| `data/` | `catalog.json` and `settings.json` from the Othéla Naming Package 1.0, with the catalog expanded to edition 1.1 |
| `data/variety.json` | Look-alike names and endings to keep apart in a list |
| `src/Names.cs` | Drawing rules, search and saved names |
| `src/App.cs`, `src/Window.xaml` | The window |
| `src/check.cs` | Checks that run before each build |
