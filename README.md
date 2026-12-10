# Audio(LOB)

Audio(LOB) is a Windows utility for replacing one voice clip at a time in **Deserts of Kharak**.

The main window lets you search the voice-line catalog, choose one line, and assign a replacement WAV. The tool installs a small BepInEx plugin that redirects that selected line to the replacement audio while the game runs.

## Before you start
- BepInEx must already be installed in the game folder. Audio(LOB) does not install or configure BepInEx.
- Close the game before installing or removing a replacement.
- Keep a backup of any replacement WAV you care about. The mod folder stores a copy while the replacement is installed.

## Disclaimer
- This utility is still in development. A lot of the features are at risk of not working.
- If they do not work, please contact me on my discord @gunsmith.cats and be kind enough to inform me where the utility fails
- This tool cannot yet implement new audio files to function at different times. We are simply replacing existing files here for new audio.
- This tool is a simple fan made utility, no copyrighted assets are shipped with it. Nor is this tool affiliated with Blackbird interactive or Take Two publishing.
- The tool does possess a numerical list of the names of assets for selected audio for comparison with the actual files themselves.  

## Replacing a voice line

1. Start `Audio(LOB).exe`.
2. Check the **Game folder** field. If needed, select the Deserts of Kharak installation folder with **Browse...**.
3. Type part of a voice line, unit, faction, or clip reference into **Find a voice clip**.
4. Select the exact line you want from the results. Audio(LOB) applies one voice-line replacement at a time.
5. Select your replacement audio with **Choose WAV...**.
6. Choose **Install replacement** and read the confirmation. Start the game to hear the change.

The game’s original asset bundles are not edited. Audio(LOB) places its plugin and the selected replacement in `BepInEx\plugins\DoKSoundSwap` under the chosen game folder. The plugin uses the mapping file there to direct the selected clip to your WAV.

## Replacement audio requirements

The replacement must be a `.wav` file containing uncompressed PCM audio:

- Mono or stereo
- 8-bit or 16-bit samples
- 8,000 to 192,000 Hz sample rate
- Smaller than 64 MB

If a WAV is rejected, re-export it from an audio editor using these settings. Compressed WAV formats such as ADPCM are not accepted.

## Removing a replacement

1. Close Deserts of Kharak.
2. Open Audio(LOB) and make sure **Game folder** points to the same installation where the replacement was installed.
3. Choose **Remove replacement** and confirm.

This removes Audio(LOB)’s owned plugin folder and its installed replacement. It does not remove BepInEx or alter the original game bundles. If the tool finds an unrecognized folder at its plugin location, it leaves that folder untouched.

## Audio extraction

Open **Tools > Audio extractor**. Search the indexed AudioClips, choose an output folder, then select a clip and choose **Extract selected clip**, or select an asset and choose **Extract all from this asset**. Extracted files are written to the chosen folder. Some formats or damaged assets may not decode; when extracting a whole asset, the tool skips failed clips and continues with the others.

## Interface and identity

- The main window is fixed-size and square, with a dark theme.
- Audio(LOB) uses the supplied logo as its application and window icon.
- The footer reads **Made by EgoManifest**.

## Troubleshooting

**The game folder is rejected:** Select the folder containing the game’s `Data` and `BepInEx` folders, not the Steam library folder above it.

**BepInEx is not found:** Install and configure BepInEx for Deserts of Kharak first, then reopen Audio(LOB). The tool expects `BepInEx\core\BepInEx.dll` in the game folder.

**The selected voice asset is missing:** Confirm that the selected game folder is the same game version and installation represented by the catalog.

**The game does not use the replacement:** Close the game before installing, check that the replacement is still listed in Audio(LOB), and confirm that BepInEx loads the Audio(LOB) plugin on startup. Replacements take effect when the game loads the matching voice clip.

**An audio clip cannot be extracted:** Some game audio encodings or incomplete assets may not be supported by the bundled decoder. Try another clip or asset; successful exports are kept even when another clip fails.

## Current limitations

- Only one replacement mapping is supported at a time.
- Replacement input is limited to PCM WAV.
- Audio(LOB) requires BepInEx to be installed separately.

## Credits

Audio(LOB) · Made by EgoManifest
