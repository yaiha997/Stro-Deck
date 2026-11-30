"""Local user-selected video relay. No account cookies or DRM workarounds."""
import ctypes
import os
import pathlib
import shutil
import subprocess
import sys
import time
from urllib.parse import urlparse

folder = pathlib.Path(sys.argv[1])
height = int(sys.argv[2])
parent = int(sys.argv[3])
source = (folder / "source.txt").read_text(encoding="utf-8").strip()
(folder / "source.txt").unlink()
os.chdir(folder)
k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = ctypes.c_void_p
k32.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_uint]
k32.CloseHandle.argtypes = [ctypes.c_void_p]
handle = k32.OpenProcess(0x00100000, False, parent)
CREATE_NO_WINDOW = 0x08000000

def stopped():
    return (folder / "stop.txt").exists() or not handle or k32.WaitForSingleObject(handle, 0) == 0

def run(args, capture=False, timeout=None):
    with open("worker.log", "ab") as log, open("result.tmp", "wb") as out:
        p = subprocess.Popen(args, stdin=subprocess.DEVNULL, stdout=out if capture else log,
                             stderr=log, creationflags=CREATE_NO_WINDOW)
        start = time.monotonic()
        while p.poll() is None:
            if stopped() or (timeout and time.monotonic() - start > timeout):
                subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], stdout=log,
                               stderr=log, creationflags=CREATE_NO_WINDOW)
                raise InterruptedError("Stopped or timed out")
            time.sleep(.25)
        if p.returncode:
            raise RuntimeError("Media tool failed")
    return pathlib.Path("result.tmp").read_text(encoding="utf-8", errors="replace").strip() if capture else ""

def main():
    ff = shutil.which("ffmpeg")
    if not ff:
        raise RuntimeError("FFmpeg required")
    ytd = [sys.executable, "-m", "yt_dlp", "--no-playlist", "--no-warnings",
           "--socket-timeout", "15", "--retries", "2", "--no-config"]
    fmt = f"bv[height<={height}][vcodec^=avc1]/b[height<={height}][vcodec^=avc1]/bv[height<={height}]/b[height<={height}]/bv/b"
    path = urlparse(source).path.lower()
    direct = path.endswith((".mp4", ".webm", ".mov", ".m4v", ".m3u8"))
    live = path.endswith(".m3u8")
    if not direct:
        live = run(ytd + ["--skip-download", "--print", "%(is_live)s", "--", source],
                   capture=True, timeout=90).lower() == "true"
    vf = f"scale=-2:min({height}\\,ih),fps=25"
    enc = ["-vf", vf, "-c:v", "libx264", "-preset", "veryfast", "-tune", "zerolatency",
           "-pix_fmt", "yuv420p", "-crf", "24", "-maxrate", "1100k" if height <= 480 else "2300k",
           "-bufsize", "2200k" if height <= 480 else "4600k", "-an", "-threads", "2"]
    if live:
        urls = [source] if direct else run(ytd + ["-f", f"b[height<={height}]/b", "-g", "--", source],
                                           capture=True, timeout=90).splitlines()
        if not urls or len(urls) > 2:
            raise RuntimeError("Unsupported live format")
        args = [ff, "-nostdin", "-hide_banner", "-loglevel", "error", "-y"]
        for u in urls:
            if not u.startswith(("https://", "http://")):
                raise RuntimeError("Unsupported upstream URL")
            args += ["-rw_timeout", "20000000", "-i", u]
        args += ["-map", "0:v:0"] + enc
        while not stopped():
            try:
                run(args + ["-g", "75", "-sc_threshold", "0", "-f", "hls", "-hls_time", "3",
                            "-hls_list_size", "8", "-hls_start_number_source", "epoch",
                            "-hls_flags", "delete_segments+temp_file+append_list+discont_start+omit_endlist",
                            "-hls_segment_filename", "seg%08d.ts", "index.m3u8"])
            except RuntimeError:
                pass
            if stopped():
                return
            time.sleep(5)
            if not direct:
                try:
                    fresh = run(ytd + ["-f", f"b[height<={height}]/b", "-g", "--", source],
                                capture=True, timeout=90).splitlines()
                    if len(fresh) == len(urls) and all(u.startswith(("https://", "http://")) for u in fresh):
                        args = [fresh[urls.index(a)] if a in urls else a for a in args]
                        urls = fresh
                except RuntimeError:
                    pass
        return
    if direct:
        inp = source
    else:
        run(ytd + ["-f", fmt, "--max-filesize", "250M", "--merge-output-format", "mp4",
                   "-o", "input.%(ext)s", "--", source], timeout=600)
        candidates = [x for x in folder.glob("input.*") if x.suffix not in (".part", ".ytdl")]
        if not candidates:
            raise RuntimeError("Video download unavailable or exceeds cache limit")
        inp = str(candidates[0])
    run([ff, "-nostdin", "-hide_banner", "-loglevel", "error", "-y", "-rw_timeout", "20000000",
         "-i", inp, "-map", "0:v:0"] + enc +
        ["-movflags", "+faststart", "-fs", "250M", "encoded.mp4"], timeout=1800)
    if not pathlib.Path("encoded.mp4").exists() or pathlib.Path("encoded.mp4").stat().st_size < 1024:
        raise RuntimeError("No playable video")
    os.replace("encoded.mp4", "ready.mp4")
    for x in folder.glob("input.*"):
        try: x.unlink()
        except OSError: pass
    while not stopped():
        time.sleep(.5)

try:
    main()
except InterruptedError:
    if not stopped():
        (folder / "error.txt").write_text("Preparation timed out", encoding="utf-8")
except Exception as e:
    (folder / "error.txt").write_text("Video source unavailable or preparation failed", encoding="utf-8")
    with open("worker.log", "a", encoding="utf-8") as f:
        f.write("\n" + str(e) + "\n")
finally:
    if handle:
        k32.CloseHandle(handle)
