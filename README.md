# AudioLOB

AudioLOB is an unofficial Windows utility for managing a single voice-line replacement in **Homeworld: Deserts of Kharak**. It builds a searchable catalog from a game installation on your computer, applies a replacement WAV through a BepInEx plugin, and can export audio clips from local game assets.

## At a glance

| Item | Details |
|---|---|
| Platform | Windows |
| Runtime | .NET Framework 4.7.2 or newer |
| Game | Homeworld: Deserts of Kharak |
| Runtime dependency | BepInEx, installed and configured separately |
| Replacement format | Uncompressed PCM WAV |
| Active replacements | One voice-line mapping at a time |
| Clip preview | Play selected voice lines inside the main window; Ogg Vorbis and PCM WAV are decoded by bundled libraries. |
| Game audio included | No. AudioLOB does not distribute game recordings or a prebuilt game sound catalog. |
| Catalog generation | Created locally by scanning the selected game installation. |

## Important disclaimer

AudioLOB is an independent fan project. It is not affiliated with, endorsed by, or sponsored by Gearbox, Blackbird Interactive, or the other rights holders. Names and marks associated with the game belong to their respective owners.

AudioLOB is provided “as is,” without a promise that it will work with every game version, installation, system, or mod setup. This README is not legal advice and does not grant permission to modify or use game content. Before using the tool, review the EULA and platform rules that apply to your copy of the game and your location. You are responsible for having the rights to any replacement audio you select and for complying with those terms and applicable law. The project does not grant rights to game or third-party audio.

Useful starting points: [Deserts of Kharak on Steam](https://store.steampowered.com/app/281610/) and [Gearbox EULA](https://www.gearboxsoftware.com/eula/). The agreement presented with your copy of the game is the one to check; terms can change and may differ by product or region.

## What AudioLOB does

| Feature | What it does |
|---|---|
| Local sound catalog | Scans the selected game folder and generates searchable clip and asset entries on your computer. |
| Search and filters | Searches clip names and supports filters such as `faction:coalition`, `unit:cruiser_support`, `action:attack`, and `asset:opscombat`. Filters can be combined with ordinary search text. |
| Favorites | Saves clips with the star control and filters the list with the Favorites button. |
| Replacement | Installs one selected PCM WAV for one selected voice line through the AudioLOB BepInEx plugin. |
| Main-list preview | **Play selected clip** extracts the selected voice line temporarily, decodes it within AudioLOB, and sends it to the Windows audio output. It does not launch Windows Media Player or depend on its codecs. |
| Replacement history | Keeps up to 100 successful replacement records so a prior clip and WAV path can be loaded again. |
| Audio extractor | Exports selected clips or all clips in selected source assets to a folder you choose. |
| Full screen | Toggles full screen from **View > Full screen** or with **F11**; **Esc** exits. |

## Requirements

| Requirement | Notes |
|---|---|
| Windows PC | AudioLOB is a Windows desktop application. |
| Installed game | Point AudioLOB at the folder containing the Deserts of Kharak game files, typically the folder with `Data`. |
| BepInEx | Install and configure BepInEx for the game separately. AudioLOB expects `BepInEx\\core\\BepInEx.dll` in the game folder and does not install BepInEx. |
| Replacement WAV | Use uncompressed PCM meeting the specifications below. |

### Replacement WAV specifications

| Property | Supported input |
|---|---|
| Encoding | Uncompressed PCM (compressed WAV formats such as ADPCM are not supported) |
| Channels | Mono or stereo |
| Sample size | 8-bit or 16-bit |
| Sample rate | 8,000–192,000 Hz |
| File size | Under 64 MB |

## Getting started

1. Start `AudioLOB.exe`.
2. Set **Game folder** to your Deserts of Kharak installation. Use **Browse...** if needed.
3. On first use, let AudioLOB scan the installation and generate the local sound catalog. Later launches reuse the catalog. If the game files change or results are stale, use **Tools > Regenerate local sound lists**.
4. Search for a clip by name, or use field filters. Select the exact result you want to replace.
5. To listen before replacing, choose **Play selected clip** in the main panel. Use **Stop preview** to stop it.
6. Choose a compatible WAV with **Choose WAV...**, then select **Install replacement** and confirm.
7. Start the game and check the result.

Close the game before installing or removing a replacement. The original game asset bundles are not edited. AudioLOB places its plugin, mapping, and installed replacement under `BepInEx\\plugins\\DoKSoundSwap` in the selected game folder.

Preview uses the locally generated clip catalog to find the selected voice line's AudioClip, extracts that clip to a temporary AudioLOB folder, decodes it in-process, and deletes the temporary file when stopped or finished. It detects WAV or Ogg from the extracted data itself because UnityPy can convert some compressed Unity clips to WAV during extraction. It currently plays Ogg Vorbis and PCM WAV clips. No Windows Media Player installation or media codec is used for these formats.

## Search, filters, and favorites

Enter ordinary words in the search field. Filters can be entered in the same field and combined:

| Filter | Example | Searches |
|---|---|---|
| `faction:` | `faction:coalition` | Faction metadata |
| `unit:` | `unit:cruiser_support` | Unit metadata |
| `action:` | `action:attack` | Action metadata |
| `asset:` | `asset:opscombat` | Asset path or name |

Select a clip and use the star beside the search field to add or remove it from favorites. Use **Favorites** to switch between the full catalog and saved clips. Favorites are kept locally in `%LOCALAPPDATA%\\AudioLOB\\favorites.txt`.

## Audio extraction

The extractor is in the left side of the main window. It reads audio from the selected installation and saves exports to a folder you choose.

| Task | How |
|---|---|
| Find clips | Search the indexed AudioClips in the extractor list. |
| Select several clips | Use **Select visible**, Ctrl-click, or Shift-click. |
| Export selected clips | Choose **Extract selected clips**. |
| Export every clip in selected assets | Select one or more asset rows, then choose **Extract all from selected assets**. |
| Choose output location | Set **Save extracts to** or use **Browse...**. |

Extraction runs sequentially. Exported files are grouped into subfolders by source asset. The extractor may skip clips it cannot decode; some encodings or damaged/incomplete assets are unsupported. Successfully exported clips remain available if another clip fails.


## Replacement history

Open **Tools > Replacement history** to review up to 100 successful installs. Select an entry and choose **Load selected** to return its clip and WAV path to the main window. Then choose **Install replacement** to apply it again.

History is stored in `%LOCALAPPDATA%\\AudioLOB\\replacement-history.tsv`. It saves the WAV file path, not a copy of the WAV. If you moved or deleted the original file, browse to a replacement WAV before reinstalling.

## Removing a replacement

1. Close Deserts of Kharak.
2. Open AudioLOB and point **Game folder** at the same installation used for the replacement.
3. Choose **Remove replacement** and confirm.

This removes AudioLOB’s managed plugin folder and installed replacement. It does not uninstall BepInEx or modify the original game bundles. If an unrecognized folder is found at the plugin location, AudioLOB leaves it untouched.

## Known limitations

| Limitation | Effect |
|---|---|
| One active mapping | Only one voice line can be replaced at a time. |
| WAV input only | Replacement audio must be uncompressed PCM WAV in the supported channel, bit-depth, sample-rate, and size range. |
| Preview format support | Native preview currently supports Ogg Vorbis and PCM WAV. Other extracted encodings are not played in the main list. |
| Audio output | Playback uses the Windows audio output device and requires a functioning audio driver/device. |
| Replacement WAV preview | AudioLOB previews the selected original game voice line, not the replacement WAV. |
| Separate BepInEx setup | BepInEx must already be installed and working; AudioLOB does not set it up. |
| Game/version dependent | Catalog entries and replacement behavior depend on the installed game files and the plugin loading correctly. A game update may require regenerating the catalog, and compatibility is not guaranteed. |
| Extraction coverage varies | Some game audio formats or damaged assets may not be exportable. |
| History does not archive WAVs | History records the original WAV path only. |
| No bundled game catalog or recordings | Catalogs are generated locally; AudioLOB does not ship the game-derived sound list or game audio files. |
| No in-game verification claim | A successful install message does not guarantee that the selected line will play in every game context. |

## Troubleshooting

| Problem | What to check |
|---|---|
| Game folder is rejected | Choose the actual game folder containing `Data`, not the parent Steam library folder. |
| BepInEx is not found | Install and configure BepInEx for this game, then confirm `BepInEx\\core\\BepInEx.dll` exists in the selected game folder. |
| Search results look stale | Use **Tools > Regenerate local sound lists** and confirm the correct game folder is selected. |
| Replacement does not take effect | Close the game before installing; check BepInEx startup/logs and confirm AudioLOB is pointed at the same installation where the plugin was installed. |
| WAV is rejected | Re-export as uncompressed PCM WAV within the supported format limits. |
| Main-list preview cannot find the voice clip | Regenerate the local sound lists and confirm the selected game folder is correct. |
| Main-list preview cannot play the audio | The preview supports Ogg Vorbis and PCM WAV. Other encodings are currently unsupported. |
| Extraction reports failures | Try other clips or assets. Unsupported or incomplete source audio can fail while other exports succeed. |
| History item cannot be reinstalled | The WAV must still exist at its recorded path; choose the file again if it moved. |

## Local data

| Data | Location | Contents |
|---|---|---|
| Favorites | `%LOCALAPPDATA%\\AudioLOB\\favorites.txt` | Saved clip identifiers |
| Replacement history | `%LOCALAPPDATA%\\AudioLOB\\replacement-history.tsv` | Recent replacement records and WAV paths |
| Generated catalogs | `%LOCALAPPDATA%\\AudioLOB\\catalogs\\<install-id>` | Search metadata generated from the selected game installation; separate catalog folders are keyed to the install path |
| Installed replacement | `<Game folder>\\BepInEx\\plugins\\DoKSoundSwap` | AudioLOB plugin, mapping, and active replacement WAV |

AudioLOB does not package a prebuilt catalog of game sounds. Keep backups of replacement WAVs you want to preserve; the history does not store audio copies.

## Building from source

Open `AudioLOB.csproj` in Visual Studio with the **.NET Framework 4.7.2 Developer Pack** installed, then build the Release configuration. The project bundles the audio libraries from `lib/`, the extractor helper from `dist/`, and the replacement plugin from this source folder. License details are in `THIRD-PARTY-NOTICES.md` and `Licenses/`.

## Project identity

**AudioLOB** — *Audio-Library of Babel Toolkit*  
Made by EgoManifest · [github.com/egomanifest](https://github.com/egomanifest)

Audio playback dependencies and license notices are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); full license texts are in `Licenses/`.
