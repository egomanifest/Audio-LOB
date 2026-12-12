import argparse
import pathlib
import re
import sys
import traceback
import csv
import gc
import hashlib
import time

import UnityPy


def build_catalog(game_root, output_dir):
    game_root = pathlib.Path(game_root).resolve()
    output_dir = pathlib.Path(output_dir).resolve()
    data_dir = game_root / "Data"
    bundle_dir = game_root / "Bundles"
    if not data_dir.is_dir() or not bundle_dir.is_dir():
        raise ValueError("Select the Deserts of Kharak folder containing Data and Bundles.")
    output_dir.mkdir(parents=True, exist_ok=True)

    audio_paths = {}
    audio_extensions = {".ogg", ".wav", ".mp3", ".aiff", ".aif", ".flac"}
    for manifest in bundle_dir.rglob("*.manifest"):
        pack = manifest.relative_to(bundle_dir).as_posix()[:-len(".manifest")]
        try:
            with manifest.open("r", encoding="utf-8", errors="replace") as stream:
                for line in stream:
                    match = re.match(r"^\s*-\s+(Assets/.+?)\s*$", line)
                    if not match:
                        continue
                    asset_path = match.group(1).replace("\\", "/")
                    ext = pathlib.Path(asset_path).suffix.lower()
                    if ext not in audio_extensions:
                        continue
                    name = pathlib.Path(asset_path).name
                    audio_paths.setdefault(pathlib.Path(name).stem.casefold(), []).append((pack, asset_path, name))
        except OSError as exc:
            print("WARNING:manifest:" + str(manifest) + ":" + str(exc), flush=True)

    audio_rows = []
    voice_rows = []
    files = sorted(data_dir.glob("*.assets")) + sorted(p for p in bundle_dir.rglob("*") if p.is_file() and not p.suffix)
    errors = 0
    started = time.time()
    for number, source in enumerate(files, 1):
        relative = source.relative_to(game_root).as_posix()
        try:
            env = UnityPy.load(str(source))
            for obj in env.objects:
                if obj.type.name != "AudioClip":
                    continue
                clip = obj.read()
                name = str(getattr(clip, "m_Name", "") or "")
                paths = audio_paths.get(name.casefold(), [])
                path = paths[0] if paths else ("", "", "")
                resource = getattr(clip, "m_Resource", None)
                audio_rows.append([
                    relative, obj.path_id, name,
                    getattr(clip, "m_Channels", ""), getattr(clip, "m_Frequency", ""),
                    getattr(clip, "m_BitsPerSample", ""), getattr(clip, "m_CompressionFormat", ""),
                    path[0], path[1], getattr(clip, "m_Length", "")])
                if path[0].lower().startswith("vo/") and "/English/" in path[1]:
                    logical = path[1].split("/English/", 1)[1]
                    target = str(pathlib.PurePosixPath(logical).with_suffix(""))
                    voice_rows.append([path[0], name, target, path[1]])
            del env
        except Exception as exc:
            errors += 1
            print("WARNING:asset:" + relative + ":" + str(exc), flush=True)
        gc.collect()
        if number % 10 == 0 or number == len(files):
            print("PROGRESS:" + str(number) + ":" + str(len(files)) + ":" + str(len(audio_rows)), flush=True)

    audio_rows.sort(key=lambda row: str(row[2]).casefold())
    voice_rows.sort(key=lambda row: str(row[1]).casefold())
    with (output_dir / "audio-index.tsv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n")
        writer.writerow(["source_file", "path_id", "clip_name", "channels", "sample_rate_hz", "bits_per_sample", "compression_format", "manifest_pack", "manifest_asset_path", "duration_seconds"])
        writer.writerows(audio_rows)
    with (output_dir / "voice-index.tsv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n")
        writer.writerow(["pack", "clip_name", "target_reference", "asset_path"])
        writer.writerows(voice_rows)
    print("DONE:" + str(len(voice_rows)) + ":" + str(len(audio_rows)) + ":" + str(errors), flush=True)


def safe_name(value):
    value = pathlib.Path(str(value or "AudioClip")).name
    value = re.sub(r'[<>:"/\\\\|?*\x00-\x1f]+', "_", value).strip(" .")
    return value or "AudioClip"


def write_clip(obj, output_dir):
    clip = obj.read()
    samples = clip.samples
    if not samples:
        raise ValueError("No decodable audio samples were found.")
    output_dir = pathlib.Path(output_dir)
    output_dir.mkdir(parents=True, exist_ok=True)
    written = []
    for sample_name, data in samples.items():
        leaf = safe_name(sample_name)
        ext = pathlib.Path(leaf).suffix or ".wav"
        stem = pathlib.Path(leaf).stem
        target = output_dir / (stem + "__" + str(obj.path_id) + ext)
        target.write_bytes(data)
        written.append(target)
    return written


def run(args):
    game_root = pathlib.Path(args.game_root).resolve()
    source = (game_root / args.source_file).resolve()
    if game_root not in source.parents:
        raise ValueError("Source asset must stay inside the selected game folder.")
    if not source.is_file():
        raise FileNotFoundError(str(source))
    env = UnityPy.load(str(source))
    if args.mode == "one":
        wanted = int(args.path_id)
        obj = next((x for x in env.objects if x.path_id == wanted and x.type.name == "AudioClip"), None)
        if obj is None:
            raise ValueError("The selected AudioClip was not found in this asset file.")
        paths = write_clip(obj, args.output_dir)
        for path in paths:
            print("FILE:" + str(path), flush=True)
        print("DONE:1", flush=True)
        return

    objects = [x for x in env.objects if x.type.name == "AudioClip"]
    total = len(objects)
    count = 0
    errors = 0
    for index, obj in enumerate(objects, 1):
        try:
            paths = write_clip(obj, args.output_dir)
            count += 1
            for path in paths:
                print("FILE:" + str(path), flush=True)
        except Exception as exc:
            errors += 1
            print("ERROR:" + str(obj.path_id) + ":" + str(exc), flush=True)
        if index % 20 == 0 or index == total:
            print("PROGRESS:" + str(index) + ":" + str(total), flush=True)
    print("DONE:" + str(count) + ":" + str(errors), flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["catalog", "one", "bundle"])
    parser.add_argument("--game-root", required=True)
    parser.add_argument("--source-file")
    parser.add_argument("--output-dir", required=True)
    parser.add_argument("--path-id")
    args = parser.parse_args()
    try:
        if args.mode == "catalog":
            build_catalog(args.game_root, args.output_dir)
        else:
            if not args.source_file:
                raise ValueError("An asset file must be selected.")
            run(args)
    except Exception as exc:
        print("FATAL:" + str(exc), flush=True)
        traceback.print_exc(file=sys.stdout)
        sys.exit(2)


if __name__ == "__main__":
    main()
